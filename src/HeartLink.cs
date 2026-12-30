using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using static HeartLab.TowerFx;

namespace HeartLab;

// The heart is already alive in the workshop's Spine layer. Accents
// follow its veins and the tip of the pen; no emblem or second heart.
internal static class HeartLink
{
    private static readonly Color Wine=new("4c0a21"), Blood=new("ec2438"), Hot=new("ffb159");

    internal static Vector2 Origin(Node2D stage,NCombatRoom room)
    {
        // Local to the lab, not the player's monitor: account for the native
        // camera, which crops this wide background differently on ultrawide.
        if(room.Background.FindChild("SpineSprite",true,false) is Node2D anatomy)
            return stage.ToLocal(anatomy.ToGlobal(new Vector2(-267,-384)));
        return new(790,310);
    }

    private static float Beat(float time)
    {
        static float Strike(float t)=>t<0 ? 0 : Mathf.Min(t*20,1)*Mathf.Exp(-t*5.8f);
        return Strike(time)+Strike(time-.245f)*.61f;
    }

    // A tapered stroke with a cut edge, an ink shadow and a hot filament.
    private static Action<Vector2[]> Vessel(Node2D node,float size)
    {
        var taper=new Curve();
        taper.AddPoint(new(0,0)); taper.AddPoint(new(.39f,.84f));
        taper.AddPoint(new(.82f,1)); taper.AddPoint(new(1,0));
        Line2D Layer(float w,Color color)
        {
            var stroke=Stroke(node,color,size*w,[]);
            stroke.WidthCurve=taper;
            return stroke;
        }
        var back=Layer(1.5f,Wine);
        var rim=Layer(1f,Blood);
        var light=Layer(.28f,Hot);
        light.Material=Add;
        return pts=>back.Points=rim.Points=light.Points=pts;
    }

    private static Node2D Arteries(Node2D layer,Vector2 anchor)
    {
        var web=Group(layer,anchor);
        Glow(web,default,new(735,453),new Color("f20831b2"));
        Glow(web,new(-17,10),new(320,149),new Color("ff1b17b0"));
        // The feed rises above the heart, turns back and flows to the nib.
        Vessel(web,9)([new(-110,42),new(-71,36),new(-43,18),new(-26,19),new(0,0),new(54,-8),new(70,-29)]);
        Vessel(web,5)([new(-68,-13),new(-28,-9),new(0,0),new(21,22),new(25,57)]);
        return web;
    }

    internal static void Draw(NCombatRoom room,Node2D layer,Node2D staff,RoomTiming clock)
    {
        var origin=Origin(layer,room);
        var web=Arteries(layer,origin);
        web.Modulate=new Color(1,1,1,0);
        var shock=Glow(layer,origin,new(2420,1370),new Color("ca112a00"));
        var intake=Glow(staff,default,new(406,376),new Color("d6102d00"));
        for(int i=-1;i<=1;i++)
        {
            int strand=i;
            var branch=Group(layer);
            var paint=Vessel(branch,i==0?22:9);
            var trail=new Vector2[30];
            var tip=Glow(branch,default,new(90,73),Hot);
            var t=clock.Animate(branch);
            branch.Hide();
            t.TweenInterval(.70+.09*(i+1));
            t.TweenCallback(Callable.From(branch.Show));
            t.TweenMethod(Callable.From<float>(v=>{
                float head=Mathf.Min(v,1),tail=Mathf.Max(0,v-.96f);
                for(int k=0;k<trail.Length;k++)
                {
                    float u=Mathf.Lerp(tail,head,k/(trail.Length-1f));
                    float wave=24*Mathf.Sin(7*u+v*2+strand)+42*strand-81;
                    trail[k]=origin.Lerp(staff.Position,u)+Vector2.Down*Mathf.Sin(u*Mathf.Pi)*wave;
                }
                branch.Modulate=new Color(1,1,1,Mathf.Clamp(v*5,0,1));
                paint(trail);
                tip.Position=trail[^1];
            }),0f,1.96f,1.21-.09*i);
            t.TweenCallback(Callable.From(branch.Hide));
        }
        clock.Animate(layer).TweenMethod(Callable.From<float>(t=>{
            float beat=Beat(t-.57f)+Beat(t-1.53f);
            float rise=Mathf.Clamp((t-.54f)*4,0,1);
            shock.Modulate=new Color(1,1,1,.42f*beat);
            web.Modulate=new Color(1,1,1,.24f*rise+.92f*beat);
            intake.Modulate=new Color(1,1,1,Mathf.Clamp((t-1.10f)*2,0,.82f));
        }),0f,clock.Length,clock.Length);
        var seal=clock.Animate(layer);
        seal.TweenInterval(1.60);
        seal.TweenCallback(Callable.From(()=>{
            Star(staff,default,Blood,233,-.19f);
            Splinters(staff,default,Blood,23,282);
            NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,36);
        }));
    }

    internal static void Pulse(NCombatRoom room)
    {
        var ember=new Node2D{Name="LastHeartbeat"};
        ClassicRooms.Attach(ember,room.Background,room);
        ember.GetParent().MoveChild(ember,-1);
        var web=Arteries(ember,Origin(ember,room));
        ember.CreateTween().SetLoops().TweenMethod(Callable.From<float>(t=>{
            web.Modulate=new Color(1,1,1,.06f+.33f*Beat(t));
        }),0f,1.84f,1.84);
    }
}
