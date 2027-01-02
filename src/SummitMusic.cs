using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes;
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
    private const float BossFade=.25f;
    private static SummitMusic? active;
    private readonly NRunMusicController owner;
    private readonly AudioStreamPlayer music=new(){Name="HeartLabScore"};
    private readonly AudioStreamPlayer accent=new(){Name="HeartLabAccent",Bus="SFX",VolumeDb=-3f};
    private float bgm;
    private float nativeGain, scoreGain=1;
    private bool boss, ended;
    private ulong bossStart;

    internal static void Install(Harmony harmony)
    {
        void Prefix(Type type,string name,string hook) =>
            harmony.Patch(AccessTools.Method(type,name),prefix:new HarmonyMethod(typeof(SummitMusic),hook));
        Prefix(typeof(NRunMusicController),nameof(NRunMusicController.UpdateMusic),nameof(Choose));
        Prefix(typeof(CombatRoom),nameof(CombatRoom.EnterInternal),nameof(PrepareBoss));
        // Room travel and Rematch use RoomFadeIn; Continue uses FadeIn.
        // Both methods return a Task after scheduling the reveal, not after it finishes.
        foreach(var fade in new[]{nameof(NTransition.RoomFadeIn),nameof(NTransition.FadeIn)})
            harmony.Patch(AccessTools.Method(typeof(NTransition),fade),
                postfix:new HarmonyMethod(typeof(SummitMusic),nameof(RevealBoss)));
        harmony.Patch(AccessTools.Method(typeof(NRunMusicController),nameof(NRunMusicController.UpdateTrack),[typeof(RoomType)]),
            prefix:new HarmonyMethod(typeof(SummitMusic),nameof(CampTrack)));
        Prefix(typeof(NRunMusicController),nameof(NRunMusicController.TriggerCampfireGoingOut),nameof(CampTrack));
        Prefix(typeof(RunManager),nameof(RunManager.OnEnded),nameof(RunEnded));
        Prefix(typeof(NAudioManager),nameof(NAudioManager.SetBgmVol),nameof(Bgm));
    }

    // Boss replacements can retire the ambience even in vanilla acts.
    // The Crown's score runs continuously across its camp; skip both fire cues.
    private static bool CampTrack() =>
        Summit.State is not {CurrentRoom:RestSiteRoom,CurrentActIndex:3} state ||
        !Summit.IsFourth(state.Act);

    private static void Choose(NRunMusicController __instance)
    {
        if(Summit.Current?.InSummit!=true && Practice.Fight is not (GateTrial or TowerTrial))return;
        if(active?.owner==__instance)return;

        // Leave the game's FMOD events alone. Route only the BGM fader to our player.
        // On Continue, NRun starts before the map and combat scene are rebuilt.
        // Don't briefly restart the map score while loading the boss save.
        bool waitForBoss=Practice.Fight is TowerTrial ||
            Summit.State?.CurrentRoom is CombatRoom {Encounter:TowerTrial} ||
            (Summit.Current?.InSummit==true && Summit.State?.CurrentMapCoord==SummitMap.BossCoord);
        active=new SummitMusic(__instance,waitForBoss);
        NAudioManager.Instance!.SetBgmVol(active.bgm);
    }

    private SummitMusic(NRunMusicController controller,bool waitForBoss,bool waitingForDoor=false)
    {
        owner=controller;
        owner.AddChild(music);
        owner.AddChild(accent);
        bgm=SaveManager.Instance.SettingsSave.VolumeBgm;
        if(waitingForDoor)
        {
            nativeGain=1;
            scoreGain=0;
            music.Stream=Track("summit",true);
        }
        else if(!waitForBoss)Play("summit",true);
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

    private static void PrepareBoss(CombatRoom __instance)
    {
        if(__instance.Encounter is not TowerTrial || __instance.IsPreFinished ||
            active is not {boss:false,ended:false} score)return;
        score.music.Stop();
        score.music.Stream=Track("heart",true);
    }

    private static void RevealBoss(NTransition __instance)
    {
        if(active is not {boss:false,ended:false} score || __instance!=NGame.Instance?.Transition ||
            Summit.State?.CurrentRoom is not CombatRoom {Encounter:TowerTrial,IsPreFinished:false})return;
        score.boss=true;
        score.scoreGain=0;
        score.ApplyVolume();
        // The first tween delta can include the entire loading stall. Start
        // our clock when the reveal actually renders, not when it is queued.
        RenderingServer.FramePostDraw+=score.FadeBoss;
    }

    private void FadeBoss()
    {
        // Own the subscription here only; Close may run after the fade
        // already disconnected, or while we're waiting on the first frame.
        if(active!=this || ended)
        {
            RenderingServer.FramePostDraw-=FadeBoss;
            return;
        }
        if(bossStart==0)
        {
            music.Play();
            bossStart=Time.GetTicksUsec();
            return;
        }
        float t=(Time.GetTicksUsec()-bossStart)*.000001f/BossFade;
        scoreGain=SummitDoor.Fade(t);
        ApplyVolume();
        if(t>=1)RenderingServer.FramePostDraw-=FadeBoss;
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
