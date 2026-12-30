using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using static HeartLab.TowerFx;
namespace HeartLab;

// Pose the staff hand over the idle animation. This is not an attack cue.
// Remove the offset before Spine samples its next pose, including on exit.
internal static class StaffCast
{
    internal static Node2D Raise(Node2D stage,NCombatRoom room,TowerKeeper boss,RoomTiming clock,bool final,Vector2 fallback)
    {
        var tip=Group(stage,fallback);
        tip.Name="Nib";
        var actor=room.GetCreatureNode(boss.Creature);
        var spine=actor?.Visuals.SpineBody;
        var hand=spine?.GetSkeleton()?.FindBone("arm_b_ik")?.BoundObject;
        float lift=0;
        float windup=final?clock.SecondBeat+.16f:0;
        if(spine!=null && hand!=null && hand.Call("get_parent").AsGodotObject() is {} parent)
        {
            float x=0,y=0;
            bool posed=false;
            void Restore(GodotObject _)
            {
                if(!posed || !GodotObject.IsInstanceValid(hand))return;
                hand.Call("set_x",x);
                hand.Call("set_y",y);
                posed=false;
            }
            void RaiseHand(GodotObject sender)
            {
                Restore(sender);
                if(lift==0)return;
                // Convert an upward stroke into this IK target's parent axes.
                float a=parent.Call("get_a").AsSingle(),b=parent.Call("get_b").AsSingle();
                float c=parent.Call("get_c").AsSingle(),d=parent.Call("get_d").AsSingle();
                float det=a*d-b*c;
                if(Mathf.Abs(det)<.001f)return;
                x=hand.Call("get_x").AsSingle(); y=hand.Call("get_y").AsSingle();
                hand.Call("set_x",x+(17*d+147*b)*lift/det);
                hand.Call("set_y",y-(17*c+147*a)*lift/det);
                posed=true;
            }
            void Follow(GodotObject _)
            {
                if(spine.GetGlobalBoneTransform("flame") is {} flame)
                    tip.Position=stage.ToLocal(flame.Origin);
            }
            var before=Callable.From<GodotObject>(Restore);
            var apply=Callable.From<GodotObject>(RaiseHand);
            var after=Callable.From<GodotObject>(Follow);
            spine.ConnectBeforeAnimationStateApply(before);
            spine.ConnectBeforeWorldTransformsChange(apply);
            spine.ConnectWorldTransformsChanged(after);
            stage.TreeExiting+=()=>{
                if(!GodotObject.IsInstanceValid(spine.BoundObject))return;
                Restore(spine.BoundObject);
                spine.DisconnectBeforeAnimationStateApply(before);
                spine.DisconnectBeforeWorldTransformsChange(apply);
                spine.DisconnectWorldTransformsChanged(after);
            };
            var gesture=clock.Animate(tip);
            void Sweep(float from,float to,float length,Tween.EaseType ease)=>
                gesture.TweenMethod(Callable.From<float>(v=>lift=v),from,to,length)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(ease);
            if(final)gesture.TweenInterval(windup);
            Sweep(0,1,.60f,Tween.EaseType.Out);
            gesture.TweenInterval(final?RoomTiming.Surge-windup-.78f:.26f);
            Sweep(1,-.28f,.18f,Tween.EaseType.In);
            Sweep(-.28f,0,.34f,Tween.EaseType.Out);
        }

        // Two broken arcs close around the nib, then lock to the stone.
        var gleam=Glow(tip,default,new(535,476),new Color("74e9ffcc"));
        gleam.Modulate=new Color(gleam.Modulate,0);
        var arc=Group(tip);
        for(int k=0;k<2;k++)
        {
            var path=Enumerable.Range(0,23).Select(i=>Vector2.Right.Rotated(k*Mathf.Pi+i*.113f)*96).ToArray();
            Stroke(arc,new Color("072038"),9,path);
            Stroke(arc,k==0?Ice:Sun,3.5f,path);
        }
        arc.Scale=Vector2.One*1.74f;
        arc.Modulate=new Color(1,1,1,0);
        var t=clock.Animate(arc).SetParallel();
        t.TweenProperty(arc,"modulate:a",1f,.19).SetDelay(windup);
        t.TweenProperty(arc,"rotation",4.37f,.62).SetDelay(windup);
        t.TweenProperty(arc,"scale",Vector2.One*.09f,.64).SetDelay(windup);
        t.TweenProperty(arc,"modulate:a",0f,.12).SetDelay(windup+.55);
        t.TweenProperty(gleam,"modulate:a",.88f,.42).SetDelay(windup);
        t.TweenProperty(gleam,"modulate:a",final?0f:.32f,.34).SetDelay(windup+.49);
        if(!final)
        {
            var seal=clock.Animate(tip);
            seal.TweenInterval(1.04);
            seal.TweenCallback(Callable.From(()=>Star(tip,default,Sun,202,-.1f)));
        }
        return tip;
    }
}
