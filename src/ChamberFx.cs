using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using static HeartLab.TowerFx;

namespace HeartLab;

// Shatter only the painted scenery; player, boss, intent and hand stay live.
internal static partial class ChamberFx
{
    private static Texture2D? Plate(Node2D stage,CanvasItem source)
    {
        var studio=source is Control ? source.FindChild("SpineSprite",true,false)?.GetParent() as Control : null;
        if(source is not Node2D && (studio==null || string.IsNullOrEmpty(studio.SceneFilePath)))return null;
        var view=new SubViewport{Size=new(1920,1080),Disable3D=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Once};
        stage.AddChild(view);
        if(studio!=null)
        {
            // Freeze only the game's own workshop layer, without capturing
            // the hero, UI or a second copy of the foreground ash.
            var native=GD.Load<PackedScene>(studio.SceneFilePath).Instantiate<Control>();
            view.AddChild(native);
            var placement=stage.GlobalTransform.AffineInverse()*studio.GetGlobalTransform();
            native.Position=placement.Origin;
            native.Scale=placement.Scale;
        }
        else foreach(var layer in source.GetChildren().OfType<Sprite2D>())
            view.AddChild(layer.Duplicate(0));
        return view.GetTexture();
    }

    private static Node2D Stage(NCombatRoom room,string name)
    {
        var root=new Node2D{Name=name};
        ClassicRooms.Attach(root,room.Background,room);
        root.GetParent().MoveChild(root,-1);
        return root;
    }

    private static readonly Color Brass=new("ffc66b"), Chalk=new("fff4be"), Deep=new("060b18");
    private static readonly Vector2 Staff=new(1256,316);
    private static void At(Node owner,RoomTiming clock,float at,Action action)
    {
        var timer=clock.Animate(owner);
        timer.TweenInterval(at);
        timer.TweenCallback(Callable.From(action));
    }

    // Walls and floor have mass: each cut has an inked edge, a dark return
    // behind it and one thin sliver of reflected light on the broken face.
    private static Node2D Slab(Node stage,Texture2D plate,Vector2[] points,Color light,out Node2D edge,out Polygon2D lip)
    {
        var center=points.Aggregate(Vector2.Zero,(a,b)=>a+b)/points.Length;
        var tile=Group(stage,center);
        var local=points.Select(p=>p-center).ToArray();
        lip=Paint(tile,Deep,local);
        lip.Position=new(0,14);
        var face=Paint(tile,Colors.White,local);
        face.Antialiased=false;
        face.Texture=plate;
        face.UV=points;
        edge=Group(tile);
        Stroke(edge,Deep,10,local,true);
        Stroke(edge,new Color(light,.16f),15,local,true).Material=Add;
        Stroke(edge,new Color(light,.41f),6,local,true).Material=Add;
        Stroke(edge,light,2.2f,local,true);
        for(int i=0;i<local.Length;i++)
        {
            var a=local[i];
            var b=local[(i+1)%local.Length];
            if(a.DistanceTo(b)<30 || a.X>b.X)continue;
            var corner=a.Lerp(b,.23f).MoveToward(Vector2.Zero,Mathf.Min(13,a.DistanceTo(b)*.13f));
            Paint(edge,new Color(light,.58f),a,a.Lerp(b,.84f),corner).Material=Add;
            Paint(edge,Chalk,a,a.Lerp(b,.77f),a.Lerp(corner,.4f));
            if(i%4!=1 || light!=Ice)continue;
            var fork=a.Lerp(b,.42f);
            var split=fork.MoveToward(Vector2.Zero,34);
            Paint(edge,Deep,fork,split,fork.MoveToward(b,11));
            Paint(edge,light,fork,split,fork.MoveToward(b,4));
            Paint(edge,light,split,split+(b-a).Normalized()*22+split.DirectionTo(Vector2.Zero)*7,split.MoveToward(fork,4));
        }
        return tile;
    }

    // Three irregular fault lines. Neighbours share their actual torn
    // silhouette so the floor and walls fit until the moment of collapse.
    private static IEnumerable<Vector2[]> Chunks(Random rng,Vector2 focus)
    {
        Vector2[][] v=[
            [new(0,0),new(479,0),new(1102,0),new(1584,0),new(1920,0)],
            [new(0,465),new(552,398),focus,new(1532,484),new(1920,297)],
            [new(0,761),new(397,685),new(951,584),new(1452,789),new(1920,710)],
            [new(0,1080),new(602,1080),new(858,1080),new(1610,1080),new(1920,1080)]
        ];
        var cuts=new Dictionary<(Vector2,Vector2),Vector2[]>();
        IEnumerable<Vector2> Cut(Vector2 a,Vector2 b)
        {
            if(cuts.TryGetValue((b,a),out var back))return back.Reverse();
            if((a.X==b.X && a.X is 0 or 1920) || (a.Y==b.Y && a.Y is 0 or 1080))return [a,b];
            var n=(b-a).Orthogonal().Normalized()*Mathf.Min(44,a.DistanceTo(b)*.1f);
            var path=new Vector2[8];
            path[0]=a; path[^1]=b;
            for(int i=1;i<7;i++)path[i]=a.Lerp(b,(i+rng.NextSingle()*.58f)/7.6f)+n*(rng.NextSingle()*2-1);
            return cuts[(a,b)]=path;
        }
        Vector2[] Shape(params Vector2[] corners)=>corners.SelectMany((p,i)=>
            Cut(p,corners[(i+1)%corners.Length]).SkipLast(1)).ToArray();
        for(int y=0;y<3;y++)
        for(int x=0;x<4;x++)
        {
            var a=v[y][x]; var b=v[y][x+1]; var c=v[y+1][x+1]; var d=v[y+1][x];
            if((x,y) is (1,0) or (2,1) or (3,0)){yield return Shape(a,b,c);yield return Shape(a,c,d);}
            else if((x,y) is (1,1) or (0,2)){yield return Shape(a,b,d);yield return Shape(b,c,d);}
            else yield return Shape(a,b,c,d);
        }
    }

    internal static Node2D Fracture(NCombatRoom room,CanvasItem outgoing,RoomTiming clock)
    {
        var stage=Stage(room,"Sundering");
        var roll=new Random(Random.Shared.Next());
        var plate=Plate(stage,outgoing);
        bool victory=outgoing==room.Background;
        var focus=victory?HeartLink.Origin(stage,room):Staff+new Vector2(-48,99);
        var tint=victory?Brass:Ice;
        if(plate!=null)
        foreach(var shape in Chunks(roll,focus))
        {
            var tile=Slab(stage,plate,shape,tint,out var edge,out var lip);
            lip.Position=Vector2.Zero;
            var delta=tile.Position-focus;
            float near=Mathf.Clamp(delta.Length()/1200,0,1);
            float delay=.14f+.49f*near;
            float release=RoomTiming.Collapse+.15f*near+.06f*roll.NextSingle();
            float duration=.70f+.19f*roll.NextSingle();
            var shift=delta.Normalized()*(155+roll.NextSingle()*185);
            var start=tile.Position;
            float spin=(roll.NextSingle()-.5f)*1.1f;
            // Crack, catch the light, hold, then slide and fall. The
            // widening gap shows the real unlit chamber, not a black card.
            edge.Modulate=Colors.Transparent;
            var t=clock.Animate(tile).SetParallel();
            t.TweenProperty(edge,"modulate:a",1f,.07).SetDelay(delay);
            t.TweenProperty(edge,"modulate:a",.62f,.18).SetDelay(delay+.09f);
            t.TweenProperty(edge,"modulate:a",1f,.13).SetDelay(release-.13f);
            t.TweenProperty(edge,"modulate:a",.16f,.31).SetDelay(release+.05f);
            t.TweenProperty(lip,"position",new Vector2(0,14),.13).SetDelay(delay);
            t.TweenProperty(tile,"position",start+shift*.032f,.08).SetDelay(delay);
            t.TweenProperty(tile,"position:x",start.X+shift.X,duration).SetDelay(release)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            t.TweenProperty(tile,"position:y",start.Y+shift.Y+868,duration).SetDelay(release)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            t.TweenProperty(tile,"rotation",spin,duration).SetDelay(release);
            t.TweenProperty(tile,"modulate",new Color("36446400"),duration*.76).SetDelay(release+duration*.24);
        }
        var flare=Glow(stage,focus,new(1250,990),new Color(victory?"ef6b3ac2":"46baffe0"));
        clock.Animate(flare).TweenProperty(flare,"modulate:a",0,.34);
        Star(stage,focus,tint,310,-.23f);
        Splinters(stage,focus,tint,26,460);
        clock.Cue(room,"rend");
        NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,28);
        At(stage,clock,RoomTiming.Collapse,()=>{
            NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,48);
            Splinters(stage,focus,Brass,24,819);
        });
        At(stage,clock,1.84f,()=>Dust(stage,new(940,736),clock));
        At(stage,clock,clock.Length,stage.QueueFree);
        return stage;
    }

    private static void Dust(Node2D stage,Vector2 origin,RoomTiming clock)
    {
        for(int i=-6;i<=6;i++)
        {
            var p=origin+new Vector2(i*139,Random.Shared.Next(-29,31));
            var puff=Glow(stage,p,new(325,92),new Color("b6d7f537"));
            var t=clock.Animate(puff).SetParallel();
            t.TweenProperty(puff,"position",p+new Vector2(i*24,-Random.Shared.Next(43,136)),.59);
            t.TweenProperty(puff,"scale",puff.Scale*new Vector2(1.45f,2.4f),.62);
            t.TweenProperty(puff,"modulate:a",0,.55);
        }
    }

    // Draw the next room as a load-bearing vault, then its outer walls and
    // three floor stones. All faces sample the same source in room space.
    private static void Vault(Node2D stage,Texture2D image,RoomTiming clock)
    {
        Vector2 a=new(0,718), b=new(584,683), c=new(1336,683), d=new(1920,718);
        Vector2 e=new(476,0), f=new(1444,0), g=new(602,306), h=new(1318,306);
        Vector2 l=new(346,1080), r=new(1574,1080);
        void Fit(Vector2 shift,float stop,params Vector2[] points)
        {
            var slab=Slab(stage,image,points,Brass,out var edge,out var lip);
            var at=slab.Position;
            slab.Position=at+shift;
            slab.Modulate=new Color("66849a00");
            var t=clock.Animate(slab).SetParallel();
            float start=stop-.51f;
            t.TweenProperty(slab,"modulate",Colors.White,.40).SetDelay(start);
            t.TweenProperty(slab,"position",at,.51).SetDelay(start)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            t.TweenProperty(edge,"modulate:a",0,.19).SetDelay(stop);
            t.TweenProperty(lip,"position",Vector2.Zero,.14).SetDelay(stop-.09f);
        }
        var key=new Vector2(960,394);
        Fit(new(0,282),1.43f,g,new(832,306),new(887,381),key,new(1033,381),new(1088,306),h,c,b);
        Fit(new(0,-369),1.50f,e,f,h,new(1088,306),new(1033,381),key,new(887,381),new(832,306),g);
        Fit(new(-430,-30),1.57f,new(0,0),e,g,b,a);
        Fit(new(430,-30),1.61f,f,new(1920,0),d,c,h);
        Fit(new(-240,235),1.70f,a,b,l,new(0,1080));
        Fit(new(240,235),1.70f,c,d,new(1920,1080),r);
        Fit(new(0,326),RoomTiming.Floor,b,c,r,l);
        At(stage,clock,RoomTiming.Floor,()=>{
            NGame.Instance?.ScreenShake(ShakeStrength.Weak,ShakeDuration.Short,35);
            var flash=Glow(stage,new(952,699),new(2240,188),new Color("ffdb8fc8"));
            clock.Animate(flash).TweenProperty(flash,"modulate:a",0,.29);
            Dust(stage,new(960,716),clock);
            for(int i=0;i<2;i++)
                Splinters(stage,i==0?b:c,Brass,13,227,-Mathf.Pi/2,.99f);
        });
    }

    internal static Node2D Arrive(NCombatRoom room,CanvasItem next,Node2D? heart,bool final,
        RoomTiming clock,TowerKeeper boss)
    {
        var stage=Stage(room,final?"HeartConduit":"ChamberVault");
        var hold=Group(stage);
        if(!final && heart!=null && Plate(hold,heart) is {} old)
            hold.AddChild(new Sprite2D{Texture=old,Centered=false});
        var shade=Paint(hold,new Color("060617"),new(0,0),new(1920,0),new(1920,1080),new(0,1080));
        shade.Modulate=new Color(1,1,1,0);
        clock.Animate(shade).TweenProperty(shade,"modulate:a",final?.17f:.72f,final?.48:.40).SetDelay(final?0:.55);
        if(final)clock.Animate(next).TweenProperty(next,"modulate",Colors.White,.87).SetDelay(RoomTiming.Surge);
        SummitMusic.Duck(stage,clock,final);
        var design=Group(stage);
        var staff=StaffCast.Raise(stage,room,boss,clock,final,Staff);
        clock.Cue(room,final?"systole":"forge");
        if(final) HeartLink.Draw(room,design,staff,clock);
        else if(Plate(design,next) is {} target)Vault(design,target,clock);
        var finish=clock.Animate(stage);
        finish.TweenInterval(clock.Length-.18f);
        finish.TweenProperty(stage,"modulate:a",0f,.18);
        finish.TweenCallback(Callable.From(stage.QueueFree));
        return stage;
    }

    internal static async Task Curse(NCombatRoom room,Creature speaker,Creature player)
    {
        float speed=Speed;
        if(speed>=4f)return;
        if(!GodotObject.IsInstanceValid(room) || NCombatRoom.Instance!=room ||
            room.GetCreatureNode(player) is not {} hero || player.IsDead || speaker.IsDead)return;

        var line=new LocString("monsters",ModelDb.GetId<TowerKeeper>().Entry+".collector");
        if(speaker.GetVfxContainer() is {} container &&
           NSpeechBubbleVfx.Create(line.GetFormattedText(),speaker,2.1,VfxColor.Purple) is {} bubble)
        {
            bubble.Name="CollectorVoice";
            container.AddChild(bubble);
        }
        CollectorCurse.Prepare();
        await Cmd.CustomScaledWait(.5f,2f);
        if(!GodotObject.IsInstanceValid(room) || NCombatRoom.Instance!=room ||
           !GodotObject.IsInstanceValid(hero) || player.IsDead || speaker.IsDead)return;
        CollectorCurse.Play(room,Stage(room,"CollectorsNight"),hero.Hitbox.GetGlobalRect().GetCenter());
        await Cmd.Wait(2f);
    }
}
