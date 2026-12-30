using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Ui;
using static HeartLab.TowerFx;

namespace HeartLab;

// The Architect's own buff action, independent of room entry and ambient powers.
internal static class ArchitectSurge
{
    private static readonly Lazy<AudioStream> sound=new(()=>RoomTiming.LoadCue("strengthen"));

    internal static bool Play(NCombatRoom room,NCreature actor,bool final)
    {
        float speed=Speed;
        if(speed>=4)return false;
        // The cue already mixes BUFF_2 at 0.4x with the Strength impact at +32 ms.
        // Match the score's base gain, leaving the two user sliders independent.
        var voice=new AudioStreamPlayer{Name="ArchitectBuffSound",Bus="SFX",Stream=sound.Value,
            VolumeDb=Mathf.LinearToDb(SummitMusic.BossGain)};
        room.AddChild(voice);
        voice.Finished+=voice.QueueFree;
        voice.Play();

        var screen=Group(room);
        screen.Name="ArchitectSurge";
        screen.TopLevel=true;
        var border=new Sprite2D{Texture=SignArt.Effect("borderGlow2")!,Centered=false,Material=Add};
        screen.AddChild(border);
        var rim=final?new Color(.8f,.5f,1):new Color("63caff");
        var tint=final?new Color("ed3b99"):new Color("37c5ff");
        var box=actor.Hitbox;
        var center=Group(box,box.Size*new Vector2(.56f,.59f));
        center.Scale=box.Size/new Vector2(470,706);
        var core=Glow(center,default,new(470,460),tint);
        var streams=Enumerable.Range(0,20).Select(i=>new Streamer(center,i,final)).ToArray();
        void Frame(float t)
        {
            if(!GodotObject.IsInstanceValid(center))return;
            border.Scale=room.GetViewportRect().Size/border.Texture.GetSize();
            float u=Mathf.Clamp(t*10,0,1);
            border.Modulate=new Color(rim,.82f*u*u*(3-2*u)*Mathf.Max(0,1-t*t));
            core.Modulate=new Color(tint,.87f*Mathf.Min(t*7,1)*Mathf.Max(0,1-t));
            foreach(var stream in streams)stream.Draw(t);
        }
        Frame(0);
        screen.TreeExiting+=()=>{if(GodotObject.IsInstanceValid(center))center.QueueFree();};
        var tween=screen.CreateTween().SetSpeedScale(speed);
        tween.TweenMethod(Callable.From<float>(Frame),0f,2f,2);
        tween.TweenCallback(Callable.From(screen.QueueFree));
        return true;
    }

    // Use the game's localized flying label, icon echo and green streaks. Only
    // the two stock audio triggers are replaced by the combined cue.
    internal static void ShowGain(PowerModel power,int gained)
    {
        if(gained<=0 || NCombatRoom.Instance is not {} room ||
            room.GetCreatureNode(power.Owner) is not {} actor ||
            NPowerAppliedVfx.Create(power,gained,true) is not {} flash)return;
        bool first=power is StrengthPower;
        if(first && NPowerAppliedBuffVfx.Create(actor.PowerAppliedVfxSpawnPosition) is {} sparks)
        {
            sparks.Modulate=new Color(1,1,1,.35f);
            room.CombatVfxContainer.AddChild(sparks);
        }
        room.CombatVfxContainer.AddChild(flash);
        var label=flash.GetNode<MegaLabel>("Label");
        label.SetTextAutoSize($"+{gained} {power.Title.GetFormattedText()}");
        if(power is CombatSignPower {Kind:Sign.Heart})
        {
            // RoomAura already supplies the animated Beat icon.
            flash.GetNode<TextureRect>("Icon").Hide();
            flash.Name="DeathBeatGain";
        }
        flash.Position+=Vector2.Down*(first?-32:18);
        // The second gain arrives before the first label has faded. Keep
        // both lines readable but only one icon over the Architect's chest.
        var green=label.Modulate;
        var text=flash.CreateTween().SetParallel();
        text.TweenProperty(label,"modulate:r",green.R,.42).From(1f);
        text.TweenProperty(label,"modulate:g",green.G,.42).From(1f);
        text.TweenProperty(label,"modulate:b",green.B,.42).From(1f);
        if(first)
        {
            double delay=Speed>1?.26:.42;
            var icon=flash.GetNode<TextureRect>("Icon");
            text.TweenProperty(icon,"self_modulate:a",0f,.14).SetDelay(delay);
            text.TweenProperty(icon.GetNode<TextureRect>("IconEcho"),"self_modulate:a",0f,.14).SetDelay(delay);
        }
    }

    // Sample the recent arc instead of emitting a new sprite on every frame.
    // The duration and trail length stay stable at low frame rates.
    private sealed class Streamer
    {
        private readonly Node2D group;
        private readonly Line2D shadow,light;
        private readonly Sprite2D spark;
        private readonly Vector2[] points=new Vector2[16];
        private readonly float start,life,phase,spin,radius;

        internal Streamer(Node2D parent,int i,bool final)
        {
            static float Roll()=>Random.Shared.NextSingle();
            start=(i/2)*.05f;
            life=1f+.50f*Roll();
            phase=i*2.4f+.5f*Roll();
            spin=(i%2==0?1:-1)*(4.7f+1.8f*Roll());
            radius=185+Roll()*153;
            var hue=final?new Color(1,.13f+.2f*Roll(),.21f+.56f*Roll())
                :new Color(.24f+.42f*Roll(),.68f+.29f*Roll(),1);
            group=Group(parent,Vector2.Right.Rotated(phase)*(30+Roll()*78));
            var taper=new Curve();
            taper.AddPoint(new(0,0));
            taper.AddPoint(new(.8f,.94f));
            taper.AddPoint(new(1,1));
            shadow=Stroke(group,new Color("100c2380"),12,[]);
            light=Stroke(group,hue,7,[]);
            shadow.WidthCurve=light.WidthCurve=taper;
            light.Material=Add;
            var glow=SignArt.Effect("glowSpark2")!;
            spark=new Sprite2D{Texture=glow,Material=Add,Modulate=hue,Scale=new Vector2(64,64)/glow.GetSize()};
            group.AddChild(spark);
        }

        internal void Draw(float t)
        {
            float age=t-start;
            group.Visible=age>0 && age<life;
            if(!group.Visible)return;
            float v=age/life;
            group.Modulate=new Color(1,1,1,Mathf.Min(1,(life-age)*2.4f));
            for(int i=0;i<points.Length;i++)
            {
                float time=Mathf.Max(0,age-(1-i/(points.Length-1f))*.128f);
                float q=time/life;
                points[i]=Vector2.Right.Rotated(phase+spin*time)*(radius*q*(1.65f-.65f*q));
            }
            shadow.Points=light.Points=points;
            spark.Position=points[^1];
            light.Width=3+6*(1-v);
            shadow.Width=light.Width*1.6f;
        }
    }
}
