using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using static HeartLab.TowerFx;

namespace HeartLab;

internal static class ClassicCombatFx
{
    private static float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,Random.Shared.NextSingle());
    private static float Smooth(float x)=>x*x*x*(10+x*(6*x-15));

    // The portrait lights the staff-side slit, just below the first gold
    // plate. Keep every shimmer in that plate's space, even during recoil.
    internal static void AwakenedEye(Node2D aura,NCreature actor)
    {
        if(actor.Visuals.SpineBody is not {} spine ||
           spine.GetGlobalBoneTransform("mask1") is not {} plate)return;
        var shine=SignArt.Effect("shine2")!;
        var eye=Group(aura);
        eye.Name="AwakenedEye";
        eye.TopLevel=true;
        void Align(Transform2D mask)
        {
            // Local +X on the plate points up the mask.
            eye.GlobalTransform=new Transform2D(mask.Y,-mask.X,mask*new Vector2(-11,1));
        }
        Align(plate);
        var follow=Callable.From<GodotObject>(_=>{
            if(spine.GetGlobalBoneTransform("mask1") is {} mask)Align(mask);
        });
        spine.ConnectWorldTransformsChanged(follow);
        eye.TreeExiting+=()=>{
            if(GodotObject.IsInstanceValid(spine.BoundObject))spine.DisconnectWorldTransformsChanged(follow);
        };

        // Thin, unequal diagonals like the glint in The Architect's portrait.
        var star=Group(eye);
        var fade=new Gradient
        {
            Offsets=[0,.5f,1],
            Colors=[new("75e7ff00"),new("c3fcff"),new("75e7ff00")]
        };
        void Ray(float radius,float angle)
        {
            // Line2D samples its gradient at the vertices, including the lit center.
            var ray=Stroke(star,Colors.White,5,[new(-radius,0),Vector2.Zero,new(radius,0)]);
            ray.Gradient=fade;
            ray.RotationDegrees=angle;
        }
        Ray(82,54);
        Ray(54,-39);
        var pulse=star.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        pulse.TweenProperty(star,"scale",Vector2.One*.79f,.43);
        pulse.TweenProperty(star,"scale",Vector2.One,.62);

        // Keep the point source small, but let the Awakened One's light reach
        // past the mask. The plate is scaled to 0.35 in the combat scene.
        // Aim for half the original flare's length and a third of its thickness.
        const float reach=.52f/.35f, thickness=.33f/.35f;
        void Emit()
        {
            var glint=Group(eye);
            var horizontal=new Sprite2D{Texture=shine,Material=Add};
            var vertical=new Sprite2D{Texture=shine,Material=Add};
            glint.AddChild(horizontal);
            glint.AddChild(vertical);
            float size=Range(.5f,1);
            var tint=new Color(Range(.2f,.4f),Range(.8f,1),Range(.8f,1));
            void Step(float remaining)
            {
                glint.Modulate=new Color(tint,.5f*Smooth(remaining));
                horizontal.Scale=new Vector2(Range(6,12)*reach,Range(.7f,.8f)*thickness)*size;
                vertical.Scale=new Vector2(Range(.2f,.5f)*thickness,Range(2,3)*reach)*size;
                horizontal.GlobalRotationDegrees=Range(-1,1);
                vertical.GlobalRotationDegrees=Range(-1,1);
            }
            Step(1);
            var tween=glint.CreateTween();
            tween.TweenMethod(Callable.From<float>(Step),1f,0f,Range(.5f,1));
            tween.TweenCallback(Callable.From(glint.QueueFree));
        }
        var emitter=eye.CreateTween().SetLoops();
        emitter.TweenCallback(Callable.From(Emit));
        emitter.TweenInterval(.1);
    }

    private static readonly Lazy<AudioStream> timeWarpSound=new(()=>
    {
        using var art=ClassicUi.OpenArt();
        var cue=art.GetEntry("audio/sound/STS_SFX_TimeWarp_v2.ogg")!;
        using var input=cue.Open();
        var data=new byte[cue.Length];
        input.ReadExactly(data);
        return AudioStreamOggVorbis.LoadFromBuffer(data);
    });

    // TimeWarpTurnEndEffect and BorderFlashEffect play concurrently with
    // the forced turn end. The clock should outlive a broken room's aura.
    internal static void TimeWarp(NCombatRoom room)
    {
        if(SaveManager.Instance.PrefsSave.FastMode==FastModeType.Instant)return;
        var stage=Group(room);
        stage.Name="TimeWarp";
        stage.TopLevel=true;
        // The native enemy-turn banner normally sits at the dial's lower
        // edge. Center only this turn's banner below the clock.
        void PlaceBanner(Node node)
        {
            if(node is not NEnemyTurnBanner banner)return;
            banner.Position+=Vector2.Down*(room.GetViewportRect().Size.Y*.075f);
        }
        room.ChildEnteredTree+=PlaceBanner;
        stage.TreeExiting+=()=>room.ChildEnteredTree-=PlaceBanner;
        var glow=SignArt.Effect("borderGlow2")!;
        var rim=new Sprite2D{Texture=glow,Centered=false,Material=Add};
        var dial=new Sprite2D{Texture=SignArt.Effect("128/time")!,ZIndex=100};
        stage.AddChild(rim);
        stage.AddChild(dial);
        // TimeWarpPower plays the same cue twice with independent pitch jitter.
        for(int i=0;i<2;i++)
        {
            var sound=new AudioStreamPlayer{Bus="SFX",Stream=timeWarpSound.Value,PitchScale=Range(.95f,1.05f)};
            stage.AddChild(sound);
            sound.Play();
        }
        void Frame(float t)
        {
            Vector2 size=room.GetViewportRect().Size;
            float u=Mathf.Max(1-t,0);
            float swingIn=u*u*(3*u-2);
            dial.Position=size*new Vector2(.5f,.3f+.7f*swingIn);
            dial.Scale=Vector2.One*(3*size.Y/1080f);
            dial.Rotation=t*Mathf.Tau;
            dial.Modulate=new Color(1,1,1,t<=1 ? 1:Smooth(2-t));
            rim.Scale=size/glow.GetSize();
            rim.Modulate=new Color("ffd700",t<.1f ? Smooth(t*10):Mathf.Max(0,1-t*t));
        }
        Frame(0);
        var animation=stage.CreateTween();
        animation.TweenMethod(Callable.From<float>(Frame),0f,2f,2);
        animation.TweenCallback(Callable.From(stage.QueueFree));
    }
}
