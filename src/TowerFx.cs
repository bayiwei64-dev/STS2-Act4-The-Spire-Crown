using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace HeartLab;

// Room-local effects. No combat hooks wait for these animations.
internal static class TowerFx
{
    internal static readonly Color Ice=new("75e7ff"), Sun=new("ffdc86"), Ink=new("112038");
    internal static float Speed=>SaveManager.Instance.PrefsSave.FastMode switch
    {
        FastModeType.Instant=>4f, FastModeType.Fast=>1.45f, _=>1f
    };
    internal static readonly CanvasItemMaterial Add=new(){BlendMode=CanvasItemMaterial.BlendModeEnum.Add};

    // Use the game's single punch channel. Its duration presets skip from
    // .30 to .80 s; the slam needs .50 s. A heartbeat never cancels a hit.
    internal static void Punch(NCombatRoom room,float strength,double seconds,float angle,bool ambient=false)
    {
        if(NGame.Instance is not {} game || game.ScreenshakeTarget!=room.SceneContainer)return;
        var channel=game.GetNode<NScreenShake>("ScreenShake");
        ref var current=ref AccessTools.FieldRefAccess<NScreenShake,ScreenPunchInstance>(channel,"_shakeInstance");
        if(ambient && current!=null)return;
        float scale=NScreenshakePaginator.GetShakeMultiplier(SaveManager.Instance.PrefsSave.ScreenShakeOptionIndex);
        if(scale>0)current=new ScreenPunchInstance(strength*scale,seconds,angle);
    }

    internal static Node2D Group(Node owner,Vector2 position=default)
    {
        var group=new Node2D { Position=position };
        owner.AddChild(group);
        return group;
    }

    internal static Polygon2D Paint(Node owner,Color color,params Vector2[] points)
    {
        var p=new Polygon2D{Polygon=points,Color=color,Antialiased=true};
        owner.AddChild(p);
        return p;
    }

    internal static Line2D Stroke(Node owner,Color color,float width,Vector2[] points,bool closed=false)
    {
        var p=new Line2D{Width=width,DefaultColor=color,Points=points,Closed=closed,Antialiased=true,
            JointMode=Line2D.LineJointMode.Bevel};
        owner.AddChild(p);
        return p;
    }

    internal static Sprite2D Glow(Node parent,Vector2 position,Vector2 size,Color tint)
    {
        var tex=GD.Load<Texture2D>("res://images/vfx/common/common_glow.png");
        var s=new Sprite2D{Texture=tex,Position=position,Scale=size/tex.GetSize(),Modulate=tint,Material=Add};
        parent.AddChild(s);
        return s;
    }

    internal static void Fade(Node2D node,double delay,double length)
    {
        var t=node.CreateTween().SetSpeedScale(Speed);
        t.TweenProperty(node,"modulate:a",0f,length).SetDelay(delay);
        t.TweenCallback(Callable.From(node.QueueFree));
    }

    // Long, tapered glints with a warm edge and a cold core.
    internal static void Star(Node2D parent,Vector2 point,Color color,float radius,float turn=0)
    {
        var star=Group(parent,point);
        star.Rotation=turn;
        Glow(star,default,new(radius*3,radius*2),new Color(color,.78f));
        for(int i=0;i<3;i++)
        {
            float r=radius*(i==0?1:i==1?.59f:.34f), w=radius*(i==0?.068f:.043f);
            var ray=Paint(star,i==2?color:new Color("fffce0"),new(-r,0),new(-w*.7f,-w),new(r,0),new(w*.7f,w));
            ray.Rotation=i*1.22f;
            ray.Material=Add;
        }
        var tween=star.CreateTween().SetSpeedScale(Speed);
        tween.TweenProperty(star,"scale",Vector2.One,.075).From(Vector2.One*.12f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(star,"scale",new Vector2(.3f,.03f),.28).SetTrans(Tween.TransitionType.Quad);
        tween.Parallel().TweenProperty(star,"modulate:a",0,.28);
        tween.TweenCallback(Callable.From(star.QueueFree));
    }

    internal static void Splinters(Node2D parent,Vector2 center,Color light,int count,float reach,float direction=0,float spread=Mathf.Pi)
    {
        var rng=Random.Shared;
        for(int i=0;i<count;i++)
        {
            var dir=Vector2.Right.Rotated(direction+(rng.NextSingle()*2-1)*spread);
            float length=reach*(.23f+.77f*rng.NextSingle());
            float w=Mathf.Clamp(length*.019f,1.6f,7),h=w*(1.8f+3*rng.NextSingle());
            var c=i%3==0?Sun:light;
            var chip=Group(parent,center+dir*reach*.04f);
            chip.Rotation=dir.Angle();
            Paint(chip,c,new(-h,0),new(.5f*h,-w),new(h,0),new(0,w*.7f));
            Paint(chip,new Color("fff8de"),new(-h,0),new(.5f*h,-w),new(h,0),new(h*.16f,-.25f*w));
            if(i%3==0)Glow(chip,default,new(h*4,w*9),new Color(c,.7f));
            float end=.42f+rng.NextSingle()*.39f;
            var tween=chip.CreateTween().SetSpeedScale(Speed).SetParallel();
            tween.TweenProperty(chip,"position",center+dir*length+new Vector2(0,reach*.13f),end)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(chip,"rotation",chip.Rotation+rng.NextSingle()*4-2,end);
            tween.TweenProperty(chip,"scale",Vector2.One*.015f,end*.7f).SetDelay(end*.3f);
            tween.Chain().TweenCallback(Callable.From(chip.QueueFree));
        }
    }
}
