using Godot;
using MegaCrit.Sts2.Core.Commands;
using static HeartLab.TowerFx;

namespace HeartLab;

// The field is a fold in the air on the attacker's side of the staff.
// Keep the centre, face and intent open, even during a multi-hit attack.
internal sealed class ArchitectWard
{
    private readonly Node2D field;
    private readonly ShaderMaterial veil;
    private Tween? flash;
    private ulong lastHit;

    private static readonly Lazy<Shader> fold=new(()=>new Shader{Code="""
        shader_type canvas_item;
        render_mode unshaded;
        uniform float impact=0.;
        uniform float height=0.;
        float cut(float d,float w){
            return 1.-smoothstep(w*.45,w,abs(d));
        }
        void fragment(){
            vec2 p=UV*2.-1.;
            float y=p.y;
            float t=TIME*1.5;
            float point=abs(y);
            float end=1.-smoothstep(.51,.98,point);
            float sweep=sin(6.*y+t)*.5+.5;
            float curl=sin(y*13.+t*1.2)*.009+sin(y*7.-t)*.016;
            float x=p.x+.48-y*y*.99+curl;
            float shell=exp(-abs(x)*6.)*(.52+.48*sweep);
            float arc=cut(x,.011+.025*end*sweep);
            float stroke=cut(x-.11+.087*sin(4.*y+t),.018)*smoothstep(.27,.83,sweep);
            float fleck=cut(x+.088-.047*sin(6.*y-t),.009)*(1.-sweep);
            float ripple=length(vec2(x,(y-height)*1.44))-(1.-impact)*1.35;
            float hit=impact*(cut(ripple,.043)+.65*exp(-abs(ripple)*10.));
            float wash=step(-.01,x)*exp(-max(x,0.)*3.6);
            vec3 col=mix(vec3(.035,.28,.42),vec3(.10,.69,.86),shell+wash*.25);
            col+=vec3(.78,.75,.58)*(arc+stroke+fleck+hit);
            float a=(.17*wash+.6*shell+.87*arc+.73*stroke+.58*fleck+hit)*end;
            a*=smoothstep(-.55,-.03,x)*(1.-smoothstep(.8,1.,abs(p.x)));
            COLOR=vec4(col,min(1.,a)*COLOR.a);
        }
        """});

    internal ArchitectWard(Control hitbox,RoomTiming timing)
    {
        field=Group(hitbox,hitbox.Size*new Vector2(.34f,.65f));
        field.Name="ArchitectWard";
        field.Scale=hitbox.Size/new Vector2(470,706);
        veil=new ShaderMaterial{Shader=fold.Value};
        field.AddChild(new ColorRect{Size=new(272,483),Position=new(-136,-242),Material=veil,
            MouseFilter=Control.MouseFilterEnum.Ignore});
        // Let the lethal hit resolve and the glass break before the ward
        // settles. An actual blocked hit can light it immediately.
        field.Modulate=new Color(1,1,1,0);
        if(timing.Skip)field.Modulate=new Color(1,1,1,.83f);
        else
        {
            flash=timing.Animate(field);
            flash.TweenProperty(field,"modulate:a",.83f,.28).SetDelay(RoomTiming.Collapse);
        }
    }

    internal void Strike()
    {
        ulong now=Time.GetTicksMsec();
        if(!GodotObject.IsInstanceValid(field) || now-lastHit<103)return;
        lastHit=now;
        flash?.Kill();
        float y=Random.Shared.NextSingle()*.45f-.225f;
        veil.SetShaderParameter("height",y);
        flash=field.CreateTween().SetParallel().SetSpeedScale(Speed);
        flash.TweenMethod(Callable.From<float>(v=>veil.SetShaderParameter("impact",v)),1f,0f,.4);
        flash.TweenProperty(field,"modulate:a",.83f,.29).From(1f);
        var point=new Vector2(-65+135*y*y,y*241);
        Star(field,point,Ice,110,-.3f);
        Splinters(field,point,Ice,12,152,Mathf.Pi,1.08f);
        SfxCmd.Play("event:/sfx/block_hit",.52f);
    }

    internal void Release(RoomTiming timing)
    {
        if(!GodotObject.IsInstanceValid(field))return;
        flash?.Kill();
        if(timing.Skip){field.Hide();field.QueueFree();return;}
        var recall=timing.Animate(field).SetParallel();
        recall.TweenProperty(field,"position",field.Position+new Vector2(-22,-284)*field.Scale,.30)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        recall.TweenProperty(field,"scale",field.Scale*.03f,.31);
        recall.TweenProperty(field,"modulate:a",0,.12).SetDelay(.19);
        recall.Chain().TweenCallback(Callable.From(field.QueueFree));
    }
}
