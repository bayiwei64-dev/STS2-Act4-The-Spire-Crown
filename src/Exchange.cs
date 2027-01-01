using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using static HeartLab.TowerFx;
namespace HeartLab;

internal static partial class ChamberFx
{
    private static readonly Lazy<AudioStream> swipe=new(()=>{
        using var art=ClassicUi.OpenArt();
        using var src=art.GetEntry("audio/sound/SOTE_SFX_FastAtk_v2.ogg")!.Open();
        using var bytes=new MemoryStream();
        src.CopyTo(bytes);
        return AudioStreamOggVorbis.LoadFromBuffer(bytes.ToArray());
    });

    // All exchange cues share this source timeline, including the staff and outgoing aura.
    internal static RoomTiming ExchangeTiming
    {
        get
        {
            const float clip = .91f;
            const float normalSeconds = 1.5f, fastSeconds = 1f;
            return new RoomTiming(clip, Speed switch
            {
                >= 4 => 0,
                > 1 => clip / fastSeconds,
                _ => clip / normalSeconds
            });
        }
    }

    // Unlike a fracture, the intact plates slide on parallel rails.
    internal static Node2D Exchange(NCombatRoom room,CanvasItem outgoing,TowerKeeper boss,RoomTiming timing,RoomAura? previous)
    {
        var stage=Stage(room,"RoomExchange");
        var tip=StaffCast.Raise(stage,room,boss,new RoomTiming(1.40f,timing.Rate*1.54f),false,Staff);
        previous?.Retract(tip,timing);
        if(Plate(stage,outgoing) is {} plate)
        {
            var mask=Group(stage);
            stage.MoveChild(mask,0);
            Paint(mask,new Color("10132e99"),new(0,0),new(1920,0),new(1920,1080),new(0,1080));
            timing.Animate(mask).TweenProperty(mask,"modulate:a",0f,.30).SetDelay(.55);
            float[] cuts=[-250,260,674,1076,1470,2010];
            for(int i=0;i<cuts.Length-1;i++)
            {
                float x=cuts[i],y=cuts[i+1],sign=i%2==0?-1:1;
                var points=new Vector2[]{new(x+190,0),new(y+190,0),new(y-122,1080),new(x-122,1080)};
                // Intersect the outer plates with the bounds of the painting.
                if(i==0) {points[0].X=0;points[3].X=0;}
                if(i==4){points[1].X=1920;points[2].X=1920;}
                var tile=Slab(stage,plate,points,i%2==0?Brass:Ice,out var edge,out var lip);
                float delay=.045f*Math.Abs(i-3);
                edge.Modulate=new Color(1,1,1,0);
                lip.Hide();
                var rail=timing.Animate(tile);
                var center=tile.Position;
                var axis=new Vector2(-.289f,1)*sign;
                rail.TweenInterval(.17+delay);
                rail.TweenCallback(Callable.From(lip.Show));
                rail.TweenProperty(edge,"modulate:a",1f,.09);
                rail.Parallel().TweenProperty(tile,"position",center+axis*36,.15).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                rail.TweenProperty(tile,"position",center+axis*1180,.39).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            }
        }
        float pitch=Speed>1?1.14f:.91f;
        At(stage,timing,.23f,()=>{
            var air=new AudioStreamPlayer{Bus="SFX",Stream=swipe.Value,VolumeDb=-9,PitchScale=pitch};
            stage.AddChild(air);air.Play();
            Star(tip,default,Ice,149,-.26f);
        });
        timing.Animate(stage).TweenCallback(Callable.From(stage.QueueFree)).SetDelay(timing.Length);
        return stage;
    }
}
