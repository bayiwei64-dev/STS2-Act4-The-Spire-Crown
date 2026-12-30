using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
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

    private static float Strike(float t)=>t<0 ? 0 : Mathf.Min(t*20,1)*Mathf.Exp(-t*5.8f);
    private static float Beat(float time)=>Strike(time)+Strike(time-.245f)*.61f;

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
        Vessel(web,9)([new(-106,49),new(-74,36),new(-44,31),new(-32,17),new(0,0),new(36,-2),new(65,-12),new(94,-33)]);
        Vessel(web,7)([new(19,81),new(29,40),new(44,12),new(65,-12),new(85,-23)]);
        Vessel(web,5)([new(-68,-13),new(-28,-9),new(0,0),new(21,22),new(25,57)]);
        return web;
    }

    internal static Node2D Dormant(NCombatRoom room)
    {
        var ember=new Node2D{Name="DormantHeart"};
        ClassicRooms.Attach(ember,room.Background,room);
        ember.GetParent().MoveChild(ember,-1);
        var web=Arteries(ember,Origin(ember,room));
        web.Modulate=Colors.Transparent;
        ember.CreateTween().SetLoops().TweenMethod(Callable.From<float>(t=>{
            web.Modulate=new Color(1,1,1,.04f+.29f*Beat(t));
        }),0f,1.88f,1.88);
        return ember;
    }

    private static void Trace(Vector2[] trail,Vector2 origin,Vector2 staff,float head,float tail,int strand)
    {
        for(int k=0;k<trail.Length;k++)
        {
            float u=Mathf.Lerp(tail,head,k/(trail.Length-1f));
            float wave=24*Mathf.Sin(7*u+head*2+strand)+42*strand-81;
            trail[k]=origin.Lerp(staff,u)+Vector2.Down*Mathf.Sin(u*Mathf.Pi)*wave;
        }
    }

    internal static void Draw(NCombatRoom room,Node2D layer,Node2D staff,RoomTiming clock)
    {
        var origin=Origin(layer,room);
        var web=Arteries(layer,origin);
        web.Modulate=Colors.Transparent;
        var shock=Glow(layer,origin,new(2100,1250),new Color("dc304000"));
        var intake=Group(staff);
        intake.ZIndex=2;
        intake.Modulate=Colors.Transparent;
        Glow(intake,default,new(445,376),new Color("ef102d"));
        // The game's glow is black-backed for additive blending. Use a
        // transparent radial core to cover the cyan flame at full charge.
        var core=new GradientTexture2D{
            Width=108,Height=150,Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new(.5f,.5f),FillTo=new(1f,.5f),
            Gradient=new Gradient{
                Offsets=[0,.25f,.58f,1],
                Colors=[new Color("ff9b49"),new Color("f61a18"),new Color("c100206b"),new Color("a5001800")]
            }
        };
        intake.AddChild(new Sprite2D{Texture=core,Position=new(-3,-10),Rotation=-.22f});
        Glow(intake,default,new(75,94),Hot);
        float draw=clock.SecondBeat+.78f;
        for(int i=-1;i<=1;i++)
        {
            int strand=i;
            var branch=Group(layer);
            var paint=Vessel(branch,i==0?22:9);
            var trail=new Vector2[30];
            var tip=Glow(branch,default,new(90,73),Hot);
            var t=clock.Animate(branch);
            branch.Hide();
            float start=draw+.08f*(i+1);
            t.TweenInterval(start);
            t.TweenCallback(Callable.From(branch.Show));
            t.TweenMethod(Callable.From<float>(v=>{
                float head=Mathf.Min(v*1.82f,1),tail=Mathf.Max(0,(v-.66f)/.34f);
                Trace(trail,origin,staff.Position,head,tail,strand);
                branch.Modulate=new Color(1,1,1,Mathf.Clamp(v*7,0,1));
                paint(trail);
                tip.Position=trail[^1];
            }),0f,1f,RoomTiming.Surge-start);
            t.TweenCallback(Callable.From(branch.Hide));
        }
        clock.Animate(layer).TweenMethod(Callable.From<float>(t=>{
            float beat=.78f*Beat(clock.Seconds(t-clock.FirstBeat))+1.32f*Beat(clock.Seconds(t-clock.SecondBeat))
                +1.6f*Beat(clock.Seconds(t-RoomTiming.Surge));
            float flow=Mathf.Clamp((t-draw)*3,0,1);
            shock.Modulate=new Color(shock.Modulate,.32f*beat);
            web.Modulate=new Color(1,1,1,.04f+.36f*flow+beat);
            float charge=Mathf.Clamp(((t-draw)/(RoomTiming.Surge-draw)-.46f)*5,0,1);
            intake.Modulate=new Color(1,1,1,charge*Mathf.Clamp((clock.Length-t)*1.55f,0,1));
        }),0f,clock.Length,clock.Length);
        var seal=clock.Animate(layer);
        seal.TweenInterval(clock.SecondBeat);
        seal.TweenCallback(Callable.From(()=>NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,19)));
        seal.TweenInterval(RoomTiming.Surge-clock.SecondBeat);
        seal.TweenCallback(Callable.From(()=>{
            Star(intake,default,Blood,271,-.19f);
            Splinters(intake,default,Blood,23,282);
            NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,45);
        }));
    }

    internal static Action Pulse(NCombatRoom room,TowerKeeper boss)
    {
        var ember=new Node2D{Name="LastHeartbeat"};
        ClassicRooms.Attach(ember,room.Background,room);
        ember.GetParent().MoveChild(ember,-1);
        var origin=Origin(ember,room);
        var web=Arteries(ember,origin);
        web.Modulate=Colors.Transparent;
        var sound=new AudioStreamPlayer{Name="HeartThump",Bus="SFX",Stream=RoomTiming.LoadCue("heartbeat"),
            VolumeDb=Mathf.LinearToDb(.75f*SummitMusic.BossGain)};
        ember.AddChild(sound);
        // One clock for the veins, audio and camera. The original idle has a
        // maxbeat and two silent smallbeats in two seconds at 1.5x playback.
        const float period=2/1.5f, peak=.3666f/1.5f;
        bool fired=false;
        var clock=ember.CreateTween().SetLoops();
        clock.TweenMethod(Callable.From<float>(t=>{
            float light=Strike(t-peak)+.56f*Strike(t-.9333f/1.5f)+.38f*Strike(t-1.3f/1.5f);
            web.Modulate=new Color(1,1,1,.07f+.5f*light);
            if(t<peak || fired)return;
            fired=true;
            if(!ember.IsVisibleInTree() || !boss.Creature.IsAlive || NMapScreen.Instance?.IsOpen==true ||
               NOverlayStack.Instance?.ScreenCount>0 || NCapstoneContainer.Instance?.CurrentCapstoneScreen!=null)return;
            sound.PitchScale=.95f+Random.Shared.NextSingle()*.1f;
            sound.Play();
            Punch(room,5,.30,0,ambient:true);
        }),0f,period,period);
        clock.TweenCallback(Callable.From(()=>fired=false));
        var line=Group(ember);
        var paint=Vessel(line,8);
        var path=new Vector2[18];
        Tween? pulse=null;
        return ()=>{
            if(!GodotObject.IsInstanceValid(ember) || !ember.IsVisibleInTree() ||
                room.GetCreatureNode(boss.Creature)?.Visuals.SpineBody is not {} spine)return;
            if(pulse!=null && pulse.IsValid())pulse.Kill();
            line.Show();
            pulse=ember.CreateTween().SetSpeedScale(Speed);
            pulse.TweenMethod(Callable.From<float>(v=>{
                if(!GodotObject.IsInstanceValid(spine.BoundObject) || spine.GetGlobalBoneTransform("flame") is not {} flame)return;
                Trace(path,origin,ember.ToLocal(flame.Origin),Mathf.Min(v,1),Mathf.Max(0,v-.52f),0);
                paint(path);
            }),0f,1.52f,.38);
            pulse.TweenCallback(Callable.From(line.Hide));
        };
    }
}
