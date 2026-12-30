using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using static HeartLab.TowerFx;

namespace HeartLab;

// A room may outlive a single attack, but never its own break animation.
// Coordinates are local to the visible portion of the Architect's hitbox.
internal sealed class RoomAura
{
    private readonly Node2D root;
    private readonly Sign kind;
    private readonly List<Node2D> flames=[];
    private readonly Color tint;
    private static readonly Color Blood=new("ff3651"), Green=new("64ff96"), Violet=new("cd85ff");

    internal RoomAura(NCreature actor,Sign sign)
    {
        var box=actor.Hitbox;
        kind=sign;
        tint=kind switch
        {
            Sign.Heart or Sign.Champ=>Blood,
            Sign.Hexaghost=>Green,
            Sign.Slime=>new("c1e34f"),
            Sign.Collector or Sign.Twins=>Violet,
            _=>Sun
        };
        root=Group(box,box.Size*new Vector2(.56f,.65f));
        root.Name="RoomAura";
        root.Scale=box.Size/new Vector2(470,706);
        if(kind==Sign.Awakened)
        {
            ClassicCombatFx.AwakenedEye(root,actor);
            return;
        }
        if(kind==Sign.Hexaghost) LightFlames();
        // The room is already locked in; this is the beat that restores HP.
        Empower(kind==Sign.Heart);
    }

    private Sprite2D Particle(Node2D parent,string region,Vector2 pos,Vector2 size,Color hue)
    {
        if(SignArt.Effect(region) is not {} art)return Glow(parent,pos,size,hue);
        var sprite=new Sprite2D{Position=pos,Texture=art,Scale=size/art.GetSize(),Modulate=hue,Material=Add};
        parent.AddChild(sprite);
        return sprite;
    }

    private void LightFlames()
    {
        // Six separate green fires, like the six braziers in the Exordium.
        for(int i=0;i<6;i++)
        {
            var anchor=new Vector2(i<3?-1:1,1)*new Vector2(i%3==1?177:135,(i%3-1)*132+17);
            var fire=Group(root,anchor);
            flames.Add(fire);
            fire.Modulate=new Color(1,1,1,0);
            fire.CreateTween().SetSpeedScale(Speed).TweenProperty(fire,"modulate:a",1,.22).SetDelay(.23+.068*i);
            Glow(fire,default,new(126,115),new Color("23d88dcd"));
            Paint(fire,new Color("053c39bd"),new(-20,4),new(-11,-17),new(2,-35),new(13,-23),
                new(21,-5),new(17,10),new(4,18),new(-13,14));
            for(int k=0;k<3;k++)
            {
                float h=78-k*13;
                var sprite=Particle(fire,"combat/flame"+(4+k),new((k-1)*9,9-h*.5f),
                    new(37-k*4,h),k==2?new Color("dcff7bbc"):new Color("3edc8fbd"));
                sprite.Offset=new(0,-sprite.Texture.GetHeight()*.5f);
                sprite.Position=new((k-1)*8,11);
                float d=.22f+Random.Shared.NextSingle()*.24f;
                var drift=sprite.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                drift.TweenProperty(sprite,"rotation",.22f,d).From(-.22f);
                drift.Parallel().TweenProperty(sprite,"scale:y",sprite.Scale.Y*.59f,d);
                drift.TweenProperty(sprite,"rotation",-.22f,d);
                drift.Parallel().TweenProperty(sprite,"scale:y",sprite.Scale.Y,d);
            }
            Glow(fire,new(0,-4),new(58,56),new Color("c7f493b9"));
            for(int k=0;k<3;k++)
            {
                var ember=Particle(fire,"env/fire"+(k+1),default,new(13,27),new Color("a1ff48"));
                float spread=(k-1)*15, duration=.47f+.09f*k+.12f*Random.Shared.NextSingle();
                var lift=ember.CreateTween().SetLoops();
                lift.TweenProperty(ember,"position",new Vector2(spread*1.24f,-67-k*8),duration)
                    .From(new Vector2(spread,0));
                lift.Parallel().TweenProperty(ember,"modulate:a",0,duration).From(.78f);
                lift.Parallel().TweenProperty(ember,"rotation",-.53f,duration).From(.47f);
            }
            var floatUp=fire.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            floatUp.TweenProperty(fire,"position:y",anchor.Y-11,.72+i*.07);
            floatUp.TweenProperty(fire,"position:y",anchor.Y,.72+i*.07);
        }
    }

    // Draw the inward blood spiral with the installed glow-spark texture.
    // Ribbons taper at the tail and disappear into the chest, never the HUD.
    private void HeartBuff()
    {
        var blood=Group(root,new(26,-43));
        for(int i=0;i<19;i++)
        {
            float direction=i*Mathf.Tau/19;
            float size=215+Random.Shared.NextSingle()*103;
            float offset=Random.Shared.NextSingle()*.31f;
            var stream=Group(blood);
            stream.Hide();
            var head=Particle(stream,"glowSpark2",default,new(38,38),new Color("ff263a"));
            var glint=Particle(stream,"glowSpark2",default,new(14,14),new Color("ffbf83"));
            var points=new Vector2[13];
            var trail=Stroke(stream,new Color("c00b2ae4"),i%3==0?11:6,[]);
            var light=Stroke(stream,new Color("ff644faa"),2.4f,[]);
            var curve=new Curve();
            curve.AddPoint(new(0,0));
            curve.AddPoint(new(.81f,1));
            curve.AddPoint(new(1,.61f));
            trail.WidthCurve=light.WidthCurve=curve;
            light.Material=Add;
            var whirl=stream.CreateTween().SetSpeedScale(Speed);
            whirl.TweenInterval(offset);
            whirl.TweenMethod(Callable.From<float>(t=>{
                stream.Show();
                for(int k=0;k<points.Length;k++)
                {
                    float u=Mathf.Max(0,t-.014f*(points.Length-1-k));
                    float angle=direction+u*(1.8f+u);
                    points[k]=Vector2.Right.Rotated(angle)*new Vector2(1,.71f)*(size*(1-u*u));
                }
                head.Position=glint.Position=points[^1];
                trail.Points=light.Points=points;
                stream.Modulate=new Color(1,1,1,Mathf.Clamp(Mathf.Min(t*4,(1-t)*7),0,1));
            }),0f,1f,.78);
            whirl.TweenCallback(Callable.From(stream.QueueFree));
        }
        var beat=blood.CreateTween().SetSpeedScale(Speed);
        beat.TweenInterval(.36);
        beat.TweenCallback(Callable.From(()=>{
            Particle(blood,"glowSpark2",default,new(192,174),new Color("ff1b44"));
            var core=new Sprite2D{Texture=SignArt.Icon(Sign.Heart),Modulate=new Color("ff768a")};
            blood.AddChild(core);
            core.Scale=Vector2.One*(89f/core.Texture.GetWidth());
            core.CreateTween().SetSpeedScale(Speed).TweenProperty(core,"scale",core.Scale,.26)
                .From(core.Scale*1.48f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }));
        Fade(blood,.80,.26);
    }

    private void Empower(bool final)
    {
        if(final){HeartBuff();return;}
        var pulse=Group(root,new(4,26));
        for(int i=0;i<7;i++)
        {
            float x=(i-3)*44;
            var light=Particle(pulse,"combat/verticalAura",new(x,141-Mathf.Abs(x)*.34f),
                new(78,148),new Color(tint,0));
            var t=light.CreateTween().SetSpeedScale(Speed).SetParallel();
            float delay=.04f*(i%3);
            t.TweenProperty(light,"position:y",-95,.61).SetDelay(delay);
            t.TweenProperty(light,"modulate:a",.52f,.14).SetDelay(delay);
            t.TweenProperty(light,"modulate:a",0,.41).From(.52f).SetDelay(delay+.15);
        }
        Fade(pulse,.62,.18);
    }

    internal void Trigger()
    {
        if(!GodotObject.IsInstanceValid(root))return;
        if(kind==Sign.Hexaghost)
        {
            foreach(var flame in flames)
                flame.CreateTween().SetSpeedScale(Speed).TweenProperty(flame,"scale",Vector2.One,.48)
                    .From(new Vector2(1.6f,1.95f)).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            Splinters(root,new(-151,-75),Green,18,210,Mathf.Pi,.64f);
            return;
        }
        if(kind==Sign.Champ){Empower(false);return;}
        if(kind is Sign.Clock or Sign.Automaton or Sign.Awakened)return;
        var burst=Group(root,new(-65,-20));
        if(kind==Sign.Guardian)
        {
            for(int j=-1;j<=1;j++)
            {
                var spike=Particle(burst,"combat/spike",new(-28,j*40),new(41,131),Sun);
                spike.Rotation=-Mathf.Pi/2-.38f*j;
                spike.CreateTween().SetSpeedScale(Speed).TweenProperty(spike,"position",new Vector2(-129,72*j),.18);
            }
        }
        else if(kind==Sign.Heart)
        {
            var beat=Particle(burst,"whiteRing",default,new(96,96),Blood);
            beat.CreateTween().SetSpeedScale(Speed).TweenProperty(beat,"scale",beat.Scale*2.1f,.33);
            Glow(burst,default,new(221,210),new Color("ff12349b"));
        }
        else
        {
            var seal=new Sprite2D{Texture=SignArt.Icon(kind),Position=new(-78,0)};
            seal.Scale=Vector2.One*(98f/seal.Texture.GetWidth());
            burst.AddChild(seal);
            Glow(burst,seal.Position,new(208,186),new Color(tint,.56f));
            seal.CreateTween().SetSpeedScale(Speed).TweenProperty(seal,"position:y",-66,.53);
            Splinters(burst,seal.Position,tint,10,117);
        }
        Fade(burst,.12,kind==Sign.Heart?.18:.32);
    }

    internal void Clear()
    {
        if(!GodotObject.IsInstanceValid(root))return;
        root.Hide();
        root.QueueFree();
    }
}
