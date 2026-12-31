using System.IO.Compression;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace HeartLab;

// Times are relative to the first frame of the Heart event's door, not the
// main-menu unlock. Fast mode changes the beats, not the pitch or flash length.
internal sealed class SummitDoor
{
    private readonly record struct Timing(float Reveal,float Light,float Step,float Turn,float Slide,float Hold,float Black)
    {
        internal float Unlock=>Reveal+Light;
        internal float Open=>Unlock+Turn;
        internal float Music=>Open+Slide+Hold+Black;
    }
    private static readonly Timing Normal=new(3,3,.5f,3,5,.5f,.8f);
    private static readonly Timing Fast=new(1,1,.25f,1,2,.01f,.001f);

    private readonly CanvasLayer layer=new(){Name="SummitDoor",Layer=90};
    private readonly ColorRect back=new();
    private readonly Node2D door=new();
    private readonly ColorRect black=new(){Color=Colors.Black};
    private readonly Node2D effects=new();
    private readonly List<Action<float>> frames=[];
    private readonly Random rng=new();
    private readonly float shake=NScreenshakePaginator.GetShakeMultiplier(SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex);
    private readonly Timing clock;

    // Decode the ten full-size layers while the hero gets up. Keep all GPU
    // uploads and scene-tree work on the game thread.
    internal static async Task<SummitDoor?> Prepare(RunState state)
    {
        if(NRun.Instance is not {} run)return null;
        using var art=ClassicUi.OpenArt();
        var images=await Task.Run(()=>art.Entries.Where(e=>e.FullName.StartsWith("images/ui/door/",StringComparison.Ordinal)
            && e.Name.EndsWith(".png",StringComparison.Ordinal))
            .ToDictionary(e=>Path.GetFileNameWithoutExtension(e.Name),e=>ClassicUi.Decode(e,true)));
        try
        {
            if(NRun.Instance!=run || Summit.State!=state)return null;
            var speed=SaveManager.Instance.PrefsSave.FastMode;
            // Co-op shares the short timeline, regardless of local speed settings.
            var scene=new SummitDoor(state.Players.Count>1 || speed!=FastModeType.Normal ? Fast : Normal,art,images);
            scene.layer.Hide();
            run.AddChild(scene.layer);
            return scene;
        }
        finally {foreach(var image in images.Values)image.Dispose();}
    }

    internal async Task Cross(RunState state,Func<Task> enter)
    {
        var run=NRun.Instance!;
        var speed=SaveManager.Instance.PrefsSave.FastMode;
        try
        {
            Fit();
            var music=SummitMusic.PrepareDoor();
            layer.Show();
            var tree=run.GetTree();
            // Let the native room fade run underneath the final black frames.
            float lead=speed switch {FastModeType.Instant=>0, FastModeType.Fast=>.6f, _=>1.1f};
            Task? entering=null;
            ulong start=Time.GetTicksUsec();
            while(Summit.State==state && NRun.Instance==run && run.IsInsideTree())
            {
                float t=(Time.GetTicksUsec()-start)*.000001f;
                Draw(t);
                music?.Hush(Fade(1-t/4));
                if(entering==null && t>=clock.Music-lead)entering=enter();
                if(t>=clock.Music)
                {
                    music?.OpenDoor();
                    // Never expose the previous room while the native curtain
                    // is catching up on a slow frame.
                    while(!entering!.IsCompleted && state.CurrentActIndex==2 && NRun.Instance==run)
                        await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    if(GodotObject.IsInstanceValid(layer))layer.Hide();
                    await entering;
                    return;
                }
                await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            }
            if(entering!=null)await entering;
        }
        finally
        {
            if(GodotObject.IsInstanceValid(layer))layer.QueueFree();
        }
    }

    private SummitDoor(Timing timing,ZipArchive art,Dictionary<string,Image> images)
    {
        clock=timing;
        layer.AddChild(back);
        layer.AddChild(door);
        layer.AddChild(black);
        layer.AddChild(effects);
        back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        back.Resized+=Fit;

        Texture2D Image(string name)=>ImageTexture.CreateFromImage(images[name]);
        var left=Sprite(door,Image("door_left"));
        var right=Sprite(door,Image("door_right"));
        var ringRight=Sprite(door,Image("circle_right"));
        var ringLeft=Sprite(door,Image("circle_left"));
        frames.Add(t=>{
            float p=Mathf.Clamp((t-clock.Open)/clock.Slide,0,1);
            float edge=Mathf.Min(p,1-p);
            float offset=t<clock.Open ? 1 : 1200*(p<.5f ? 4*p*p*p : 1-4*edge*edge*edge);
            left.Position=ringLeft.Position=new(-offset,0);
            right.Position=ringRight.Position=new(offset,0);
            ringRight.RotationDegrees=ringLeft.RotationDegrees=45*Fade((clock.Open-t)/clock.Turn);
        });

        var light=Sound(art,"SOTE_SFX_SlowMagic_2_v1");
        void Key(string color,int index,Vector2 exit)
        {
            var gem=Sprite(door,Image("lock_"+color));
            var texture=Image("glow_"+color);
            var glow=Sprite(door,texture,true);
            var flash=Sprite(effects,texture,true);
            var halo=Sprite(effects,texture,true);
            float at=clock.Reveal+index*clock.Step;
            Cue(light,at,2);
            frames.Add(t=>{
                float travel=1-Mathf.Pow(Mathf.Clamp(1-(t-clock.Unlock)/2,0,1),5);
                gem.Position=glow.Position=exit*travel;
                glow.Modulate=new Color(1,1,1,(3+Mathf.Cos(Mathf.Tau*t/1.44f))/4);
                flash.Visible=halo.Visible=t>=at && t<at+1.3f;
                if(!flash.Visible)return;
                float u=1-(t-at)/1.3f;
                flash.Modulate=halo.Modulate=new Color(1,1,1,Fade(u));
                flash.Scale=Vector2.One*(.95f+.35f*u*u*(3*u-2));
                halo.Scale=flash.Scale*1.1f;
            });
        }
        Key("red",0,new(-1000,700));
        Key("green",1,new(0,-800));
        Key("blue",2,new(1000,700));
        Cue(Sound(art,"SOTE_SFX_HeavyAtk_v2"),clock.Unlock,1.4f);
        Cue(Sound(art,"STS_SFX_Shackled_v1"),clock.Unlock,1.1f);
        var rock=Sound(art,"SOTE_SFX_DropRelic_Rocky");
        Cue(rock,clock.Open,1.3f);
        Cue(rock,clock.Open,.4f);
        Cue(Sound(art,"STS_SFX_GoldenIdolBoulder_v1"),clock.Open,.7f);
        Cue(Sound(art,"STS_SFX_WindingHalls_v1"),clock.Open,1.5f);
        var streak=ClassicUi.Texture(art.GetEntry("vfx/strikeLine3.png")!,true);
        var spark=SignArt.Effect("glowSpark2")!;
        for(int i=0;i<50;i++)Spark(rng.Next(2)==0 ? streak : spark);
    }

    private void Fit()
    {
        float scale=Mathf.Max(back.Size.X/1920,back.Size.Y/1080);
        door.Scale=effects.Scale=Vector2.One*scale;
    }

    // libGDX Interpolation.fade (quintic smootherstep).
    internal static float Fade(float t)
    {
        // Evaluate the nearer endpoint to keep both audio gains in [0,1]
        // even within one float rounding error of full volume.
        float x=Mathf.Clamp(Mathf.Min(t,1-t),0,.5f);
        float y=x*x*x*(x*(x*6-15)+10);
        return t<=.5f ? y : 1-y;
    }

    private void Draw(float t)
    {
        float reveal=Fade((clock.Reveal-t)/3);
        float dark=Mathf.Exp(-3*Mathf.Max(0,t-clock.Open));
        back.Color=new Color(20/255f*dark,23/255f*dark,35/255f*dark);
        black.Modulate=new Color(1,1,1,reveal);
        float hit=t-clock.Unlock, slide=t-clock.Open;
        Vector2 shift=default;
        if(hit>=0 && hit<.3f)
            shift.Y=50*Fade(1-hit/.3f)*Mathf.Abs(Mathf.Cos(hit*Mathf.Tau/.108f));
        if(slide>=0 && slide<clock.Slide-.25f)
            shift.X=3*Fade(1-slide/(clock.Slide-.25f))*Mathf.Cos(slide*Mathf.Tau/.252f);
        door.Position=effects.Position=back.Size/2+(new Vector2(0,48)+shift*shake)*door.Scale;
        foreach(var frame in frames)frame(t);
    }

    private static Sprite2D Sprite(Node parent,Texture2D texture,bool add=false)
    {
        var sprite=new Sprite2D{Texture=texture,Material=add ? TowerFx.Add : null};
        parent.AddChild(sprite);
        return sprite;
    }

    private float Range(float a,float b)=>Mathf.Lerp(a,b,rng.NextSingle());

    private void Spark(Texture2D texture)
    {
        var a=Sprite(effects,texture,true);
        var b=Sprite(effects,texture,true);
        float life=Range(.2f,1),scale=Range(.5f,1.5f);
        Color tint=new(Range(.7f,1),Range(.6f,.7f),Range(.1f,.3f));
        Vector2 origin=new(Range(-96,96),Range(-54,54)-48);
        Vector2 speed=new(Range(-2000,2000),Range(-2500,1500));
        Vector2 gravity=new(0,3000/scale);
        frames.Add(t=>{
            float age=t-clock.Unlock, remain=life-age;
            a.Visible=b.Visible=age>=0 && remain>0;
            if(!a.Visible)return;
            a.Position=b.Position=origin+(speed+gravity*age*.5f)*age;
            a.Rotation=b.Rotation=(speed+gravity*age).Angle();
            a.Modulate=b.Modulate=new Color(tint,remain>.9f ? Fade((1-remain)*10) : remain*(2-remain));
            a.Scale=new Vector2(Range(.9f,1.1f),Range(.9f,1.1f))*scale;
            b.Scale=new Vector2(Range(.9f,1.1f),Range(.9f,1.1f))*scale;
        });
    }

    private static AudioStream Sound(ZipArchive art,string name)
    {
        var file=art.GetEntry($"audio/sound/{name}.ogg")!;
        using var stream=file.Open();
        var data=new byte[file.Length];
        stream.ReadExactly(data);
        var sound=AudioStreamOggVorbis.LoadFromBuffer(data);
        sound.ResourceName=name;
        return sound;
    }

    private void Cue(AudioStream stream,float at,float pitch)
    {
        bool played=false;
        frames.Add(t=>{
            if(played || t<at)return;
            played=true;
            // The low rock roll trails into the map. Don't cut it off with the layer.
            var player=new AudioStreamPlayer{Name="DoorChime",Bus="SFX",Stream=stream,PitchScale=pitch};
            layer.GetParent().AddChild(player);
            player.Finished+=player.QueueFree;
            player.Play();
        });
    }
}
