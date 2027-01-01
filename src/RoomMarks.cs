using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using static HeartLab.TowerFx;

namespace HeartLab;

internal sealed partial class RoomAura
{
    private Node2D? behind,hand;
    private void Inscribe(NCreature actor)
    {
        if(kind==Sign.Heart)return;
        if(Speed<4)
            root.CreateTween().SetSpeedScale(Speed).TweenProperty(root,"modulate:a",1f,.21).From(0f);
        switch(kind)
        {
            case Sign.Guardian: Shell(actor); break;
            case Sign.Slime: Sludge(ReplaceFlame(actor));break;
            case Sign.Collector: Torch(ReplaceFlame(actor));break;
            case Sign.Automaton: Coil(Nib(actor));break;
            case Sign.Champ: Fury();break;
            case Sign.Clock: Clock(Rear(actor));break;
            case Sign.Twins: Orbit(Rear(actor));break;
        }
    }

    private Node2D? blue;
    private Node2D ReplaceFlame(NCreature actor)
    {
        var tip=Nib(actor);
        if(actor.Visuals.GetNodeOrNull<Node2D>("Visuals/FireSlot/Fire_Particles") is {Visible:true} flames)
        {
            blue=flames;
            flames.Hide();
            root.TreeExiting+=RestoreFlame;
        }
        return tip;
    }
    private void RestoreFlame()
    {
        if(blue!=null && GodotObject.IsInstanceValid(blue))blue.Show();
        blue=null;
    }
    private Node2D Nib(NCreature actor)
    {
        var tip=Group(root,new(-180,-248));
        if(actor.Visuals.SpineBody is not {} spine)return tip;
        void Follow(GodotObject _)
        {
            if(spine.GetGlobalBoneTransform("flame") is {} f)
                tip.Position=root.ToLocal(f.Origin);
        }
        Follow(spine.BoundObject);
        var hook=Callable.From<GodotObject>(Follow);
        spine.ConnectWorldTransformsChanged(hook);
        root.TreeExiting+=()=>{if(GodotObject.IsInstanceValid(spine.BoundObject))spine.DisconnectWorldTransformsChanged(hook);};
        return tip;
    }
    private Node2D Rear(NCreature actor)
    {
        behind=Group(actor.GetParent());
        actor.GetParent().MoveChild(behind,actor.GetIndex());
        behind.GlobalTransform=root.GlobalTransform;
        behind.Position+=new Vector2(4,-100)*behind.Scale;
        behind.CreateTween().SetSpeedScale(Speed).TweenProperty(behind,"modulate:a",1f,.28).From(0f);
        return behind;
    }
    internal void Retract(Node2D tip,RoomTiming timing)
    {
        if(!GodotObject.IsInstanceValid(root))return;
        foreach(var node in new[]{root,behind})
        {
            if(node==null)continue;
            var retract=timing.Animate(node).SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            retract.TweenProperty(node,"global_position",tip.GlobalPosition,.31);
            retract.TweenProperty(node,"scale",node.Scale*.09f,.31);
            retract.TweenProperty(node,"modulate:a",0,.24).SetDelay(.06);
        }
    }

    private void Coil(Node2D nib)
    {
        Glow(nib,default,new(184,185),new Color("449dfab4"));
        for(int i=0;i<3;i++)
        {
            var arc=Group(nib);
            var line=Stroke(arc,new Color("458fffaf"),7,[]);
            var core=Stroke(arc,new Color("b8ffff"),2.6f,[]);
            core.Material=Add;
            var phase=i*2.1f;
            var duration=1.42+i*.35;
            var points=new Vector2[10];
            int frame=-1;
            var t=arc.CreateTween().SetLoops();
            t.TweenMethod(Callable.From<float>(u=>{
                int next=(int)(u*4);
                if(next==frame)return;
                frame=next;
                var start=phase+u;
                var span=Random.Shared.NextSingle()*.84f+.65f;
                var radius=Random.Shared.Next(38,58);
                for(int k=0;k<10;k++)
                    points[k]=Vector2.Right.Rotated(start+k*span/9)*(radius+Random.Shared.Next(-12,12));
                if(Random.Shared.Next(3)==0)points[0]=default;
                line.Points=core.Points=points;
                arc.Modulate=new Color(1,1,1,.38f+Random.Shared.NextSingle()*.62f);
            }),0,Mathf.Tau,duration);
        }
    }
    private void Fury()
    {
        for(int i=0;i<10;i++)
        {
            float x=(i-4.5f)*33;
            var ray=Particle(root,"combat/verticalAura",new(x,109),new(60,191),new Color("ff392d00"));
            var rise=ray.CreateTween().SetLoops();
            rise.TweenInterval(i*.079);
            rise.TweenProperty(ray,"position:y",-100-Math.Abs(x)*.44f,.76).From(110);
            rise.Parallel().TweenProperty(ray,"modulate:a",.68,.18).From(0);
            rise.Parallel().TweenProperty(ray,"modulate:a",0,.42).From(.68).SetDelay(.34);
            var ember=Particle(root,"env/fire1",new(x,90),new(18,40),new Color("ff683700"));
            var sparks=ember.CreateTween().SetLoops();
            sparks.TweenProperty(ember,"position:y",-256,.93+i*.04).From(90);
            sparks.Parallel().TweenProperty(ember,"modulate:a",0,1f).From(.92);
        }
    }
}
