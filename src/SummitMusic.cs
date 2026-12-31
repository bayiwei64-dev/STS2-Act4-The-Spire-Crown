using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

// Music belongs to the run, not to a room background or a monster's HP bar.
// The Ending keeps its main loop even at the camp, merchant and elite.
internal sealed class SummitMusic
{
    internal const float BossGain=.70f;
    private static SummitMusic? active;
    private readonly NRunMusicController owner;
    private readonly AudioStreamPlayer music=new(){Name="HeartLabScore"};
    private readonly AudioStreamPlayer accent=new(){Name="HeartLabAccent",Bus="SFX",VolumeDb=-3f};
    private float bgm;
    private float nativeGain, scoreGain=1;
    private bool boss, ended;

    internal static void Install(Harmony harmony)
    {
        void Prefix(Type type,string name,string hook) =>
            harmony.Patch(AccessTools.Method(type,name),prefix:new HarmonyMethod(typeof(SummitMusic),hook));
        Prefix(typeof(NRunMusicController),nameof(NRunMusicController.UpdateMusic),nameof(Choose));
        harmony.Patch(AccessTools.Method(typeof(NRunMusicController),nameof(NRunMusicController.UpdateTrack),[typeof(RoomType)]),
            prefix:new HarmonyMethod(typeof(SummitMusic),nameof(CampTrack)));
        Prefix(typeof(NRunMusicController),nameof(NRunMusicController.TriggerCampfireGoingOut),nameof(CampTrack));
        Prefix(typeof(RunManager),nameof(RunManager.OnEnded),nameof(RunEnded));
        Prefix(typeof(NAudioManager),nameof(NAudioManager.SetBgmVol),nameof(Bgm));
    }

    // Replacement acts can stop the native ambience and unload its bank.
    // Never send fire-on/off to that stale event at the Crown's only camp.
    // The Crown's continuous score does not require a rest-site transition.
    private static bool CampTrack() =>
        Summit.State is not {CurrentRoom:RestSiteRoom,CurrentActIndex:3} state ||
        !Summit.IsFourth(state.Act) || state.Acts.Take(3).All(a=>a.GetType().Assembly==typeof(RunManager).Assembly);

    private static void Choose(NRunMusicController __instance)
    {
        if(Summit.Current?.InSummit!=true && Practice.Fight is not (GateTrial or TowerTrial))return;
        if(active?.owner==__instance)return;

        // Keep the game's FMOD events and banks alive: campfires and shops
        // still set parameters on them. Route only the BGM fader to our player.
        active=new SummitMusic(__instance,Practice.Fight is TowerTrial ||
            Summit.State?.CurrentRoom is CombatRoom {Encounter:TowerTrial});
        NAudioManager.Instance!.SetBgmVol(active.bgm);
    }

    private SummitMusic(NRunMusicController controller,bool atBoss,bool waitingForDoor=false)
    {
        owner=controller;
        owner.AddChild(music);
        owner.AddChild(accent);
        bgm=SaveManager.Instance.SettingsSave.VolumeBgm;
        boss=atBoss;
        if(waitingForDoor)
        {
            nativeGain=1;
            scoreGain=0;
            music.Stream=Track("summit",true);
        }
        else Play(boss?"heart":"summit",true);
        CombatManager.Instance.CombatWon+=Won;
        owner.TreeExiting+=Close;
    }

    // Keep the cue on the door's clock. The map can finish loading on either
    // side of the cue; UpdateMusic sees the same owner and won't replay it.
    internal static SummitMusic? PrepareDoor()
    {
        if(NRunMusicController.Instance is not {} run)return null;
        return active=new SummitMusic(run,false,waitingForDoor:true);
    }

    internal void Hush(float gain)
    {
        if(active!=this || nativeGain==gain)return;
        nativeGain=gain;
        NAudioManager.Instance?.SetBgmVol(bgm);
    }

    internal void OpenDoor()
    {
        if(active!=this || ended)return;
        Hush(0);
        ApplyVolume();
        music.Play();
        music.CreateTween().SetIgnoreTimeScale().TweenMethod(Callable.From<float>(t=>{
            if(boss || ended)return;
            scoreGain=SummitDoor.Fade(t);
            ApplyVolume();
        }),0f,1f,4);
    }

    private void Close()
    {
        CombatManager.Instance.CombatWon-=Won;
        owner.TreeExiting-=Close;
        music.Stop();
        accent.Stop();
        if(active!=this)return;
        active=null;
        NAudioManager.Instance?.SetBgmVol(bgm);
    }

    private static AudioStreamOggVorbis Track(string name,bool loop)
    {
        using var file=typeof(SummitMusic).Assembly.GetManifestResourceStream("HeartLab.Score."+name)
            ?? throw new InvalidDataException("Missing score: "+name);
        byte[] data=new byte[file.Length];
        file.ReadExactly(data);
        var track=AudioStreamOggVorbis.LoadFromBuffer(data);
        track.Loop=loop;
        track.ResourceName=name;
        return track;
    }

    private void Play(string name,bool loop,string? hit=null)
    {
        scoreGain=1;
        var track=Track(name,loop);
        if(hit!=null)accent.Stream=Track(hit,false);
        music.Stream=track;
        ApplyVolume();
        music.Play();
        if(hit!=null)accent.Play();
    }

    internal static void EnterBoss()
    {
        if(active is not {boss:false,ended:false} score)return;
        score.boss=true;
        score.Play("heart",true);
    }

    internal static void Duck(Node stage,RoomTiming clock,bool final)
    {
        if(active is not {boss:true,ended:false} score)return;
        void Gain(float value)
        {
            if(active!=score || score.ended)return;
            score.scoreGain=value;
            score.ApplyVolume();
        }
        float low=final?.22f:.55f;
        var t=clock.Animate(stage);
        t.TweenMethod(Callable.From<float>(Gain),1f,low,.35).SetDelay(final?0:.32);
        float impact=final?RoomTiming.Surge:RoomTiming.Floor;
        t.Parallel().TweenMethod(Callable.From<float>(Gain),low,1f,clock.Length-impact).SetDelay(impact);
        stage.TreeExiting+=()=>Gain(1);
    }

    private void Won(CombatRoom room)
    {
        if(room.Encounter is TowerTrial)End(true);
    }

    private static void RunEnded(bool isVictory)
    {
        if(active!=null && !RunManager.Instance.IsAbandoned)active.End(isVictory);
    }

    private void End(bool won)
    {
        if(ended)return;
        ended=true;
        if(won)Play("victory",false,"victory-hit");
        else Play("defeat-"+Random.Shared.Next(1,5),false,"defeat-hit");
    }

    private static void Bgm(ref float __0)
    {
        if(active==null)return;
        active.bgm=__0;
        // SetBgmVol squares its input before passing it on to FMOD.
        __0*=Mathf.Sqrt(active.nativeGain);
        active.ApplyVolume();
    }

    private void ApplyVolume()
    {
        // The game already sets Godot's Master and SFX buses, including
        // background mute. Apply the BGM slider only, not Master twice.
        music.VolumeDb=Mathf.LinearToDb(bgm*bgm*scoreGain*(boss && !ended ? BossGain : .82f));
    }
}
