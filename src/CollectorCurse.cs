using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using static HeartLab.TowerFx;

namespace HeartLab;

// One clock for the whole volley. A dropped render frame must not delay the
// last stake, the debuffs or the following draw. No combat RNG is consumed.
internal static partial class CollectorCurse
{
    private static readonly Lazy<AudioStream[]> sounds=new(()=>
    {
        using var art=ClassicUi.OpenArt();
        AudioStream Load(string name)
        {
            var entry=art.GetEntry($"audio/sound/{name}_v2.ogg")!;
            using var sound=entry.Open();
            byte[] bytes=new byte[entry.Length];
            sound.ReadExactly(bytes);
            return AudioStreamOggVorbis.LoadFromBuffer(bytes);
        }
        return [Load("STS_SFX_CollectorDebuff"),Load("SOTE_SFX_HeavyAtk"),Load("SOTE_SFX_FastAtk")];
    });

    internal static void Prepare()=>_=sounds.Value;
    static partial void Monitor(AudioStreamPlayer source,int cue);

    private static void Voice(Node room,int cue,float pitch)
    {
        var options=SaveManager.Instance.SettingsSave;
        float volume=options.VolumeMaster*options.VolumeSfx;
        if(volume<=0)return;
        // The game's normal audio goes through FMOD. Use the same pair of
        // squared volume controls for the embedded Vorbis clips.
        var voice=new AudioStreamPlayer{Stream=sounds.Value[cue],PitchScale=pitch,
            VolumeDb=Mathf.LinearToDb(volume*volume*.80f)};
        Monitor(voice,cue);
        room.AddChild(voice);
        voice.Finished+=voice.QueueFree;
        voice.Play();
    }

    private static float Range(float a,float b)=>Mathf.Lerp(a,b,Random.Shared.NextSingle());
    private static float Smooth(float x)
    {
        x=Mathf.Clamp(x,0,1);
        return x*x*x*(10+x*(6*x-15));
    }
    private sealed class Stake
    {
        private readonly Vector2 hit=new(Range(-50,50),Range(-60,60));
        private readonly Vector2 offset;
        private readonly float angle,spin=Range(-Mathf.Pi,Mathf.Pi);
        private readonly float size=Range(.4f,1.1f),cut=Range(0,Mathf.Pi),length=Range(3,5);
        private readonly Color color=new(Range(.5f,1),Range(0,.4f),Range(.5f,1));
        private readonly Node2D nail,flash;
        private bool struck;

        internal Stake(Node2D group)
        {
            float a=Mathf.DegToRad(Range(-50,230));
            offset=new(Mathf.Cos(a)*Range(200,600),-Mathf.Sin(a)*Range(200,500));
            angle=(-offset).Angle()-Mathf.Pi/2;
            nail=Group(group);
            flash=Group(group,hit);
            flash.Rotation=cut;
            nail.Visible=flash.Visible=false;
            for(int i=0;i<2;i++)
            {
                nail.AddChild(new Sprite2D{Texture=SignArt.Effect("combat/stake"),Material=Add,
                    Scale=Vector2.One*(i==0?1:Range(1.04f,1.23f))});
                flash.AddChild(new Sprite2D{Texture=SignArt.Effect("ui/impactLineThick"),Material=Add,
                    Rotation=i*Mathf.Pi/2,Scale=new Vector2(.65f,i==0?1:.5f)});
            }
        }

        internal void Step(float age,NCombatRoom room)
        {
            if(age<0)return;
            nail.Visible=age<1;
            if(nail.Visible)
            {
                float birth=Mathf.Min(1,age*2);
                float spring=Mathf.Pow(2,-10*birth)*Mathf.Cos(birth*7*Mathf.Pi);
                nail.Rotation=angle+spin*spring;
                nail.Scale=Vector2.One*Mathf.Abs(size+(10*size-size)*spring);
                nail.Modulate=new Color(color,.6f*Smooth(birth));
                float travel=age<.5f ? 0 : Mathf.Pow(2,20*(age-1));
                nail.Position=hit+offset*(1-travel);
            }
            float t=age-59f/60;
            flash.Visible=t is >=0 and <.4f;
            if(flash.Visible)
            {
                float width=Smooth(t/.2f);
                flash.Scale=new(.06f+.94f*width,length*(1-.87f*Smooth(t/.4f)));
                flash.Modulate=new Color(color,.8f*(1-Smooth((t-.2f)/.2f)));
            }
            if(struck || age<61f/60)return;
            struck=true;
            Voice(room,2,Range(.8f,1.2f));
            NGame.Instance?.ScreenShake(ShakeStrength.Medium,ShakeDuration.Short,20);
        }
    }

    internal static void Play(NCombatRoom room,Node2D stage,Vector2 target)
    {
        var shade=new ColorRect{Size=new(1920,1080),Color=Colors.Black,MouseFilter=Control.MouseFilterEnum.Ignore};
        stage.AddChild(shade);
        var tex=SignArt.Effect("borderGlow2")!;
        var border=new Sprite2D{Texture=tex,Centered=false,Material=Add,Scale=shade.Size/tex.GetSize()};
        stage.AddChild(border);
        var hits=Group(room.CombatVfxContainer,room.CombatVfxContainer.GetGlobalTransform().AffineInverse()*target);
        hits.Name="CollectorStakes";
        var stakes=Enumerable.Range(0,13).Select(_=>new Stake(hits)).ToArray();
        Voice(room,0,1);
        Voice(room,1,.5f);
        void Frame(float t)
        {
            shade.Modulate=new Color(1,1,1,.8f*Smooth(t<1 ? .5f+.5f*t : 2-t));
            border.Modulate=new Color(1,0,1,.7f*Smooth(10*t)*(1-.25f*t*t));
            for(int i=0;i<stakes.Length;i++)stakes[i].Step(t-i*.05f,room);
        }
        Frame(0);
        var clock=stage.CreateTween();
        clock.TweenMethod(Callable.From<float>(Frame),0f,2f,2);
        clock.TweenCallback(Callable.From(()=>{hits.QueueFree();stage.QueueFree();}));
    }
}
