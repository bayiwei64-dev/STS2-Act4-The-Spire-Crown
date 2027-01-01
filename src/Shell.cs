using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using static HeartLab.TowerFx;

namespace HeartLab;

internal sealed partial class RoomAura
{
    private sealed record Plate(string Id,float[] Region,float[][] Keys);
    private static readonly Lazy<Plate[]> Plates = new(() => {
        using var stream=Part("Guardian.json");
        return System.Text.Json.JsonSerializer.Deserialize<Plate[]>(stream)!;
    });
    private static readonly Lazy<Texture2D> shellArt=new(()=>Drawing("Guardian"));
    private static readonly Lazy<Shader> cut=new(()=>Brush("Jaws").Shader);
    private Tween? lash;
    private float close,unfold,burst,pulse;
    private bool dispersing;

    private void Shell(NCreature actor)
    {
        var shell=Group(root,new(16,-3));
        shell.Name="Shell";
        shell.Scale=new Vector2(root.Scale.Y/root.Scale.X,1)*1.21f;
        var parts=Plates.Value;
        for(int side=-1;side<=1;side+=2)
            Carapace(shell,side,parts);
        if(Speed>=4)unfold=1;
        else root.CreateTween().SetSpeedScale(Speed).TweenMethod(Callable.From<float>(v=>unfold=v),0,1,.50)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void Carapace(Node2D shell,int side,Plate[] parts)
    {
        var half=Group(shell);
        var edge=new ShaderMaterial{Shader=cut.Value};
        edge.SetShaderParameter("side",(float)side);
        var pieces=new List<(Plate plate,Sprite2D sprite)>();
        foreach(var p in parts)
        {
            var r=p.Region;
            if(p.Id!="base" && (p.Keys[0][0]<0?-1:1)!=side)continue;
            var sprite=new Sprite2D{
                Texture=shellArt.Value,RegionEnabled=true,RegionRect=new Rect2(r[0],r[1],r[2],r[3]),
                RegionFilterClipEnabled=true,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps
            };
            if(p.Id=="base")sprite.Material=edge;
            half.AddChild(sprite);
            pieces.Add((p,sprite));
        }
        void Frame(float time)
        {
            float k=time*24;
            int j=Math.Min((int)k,95);
            float u=k-j,spread=1-close;
            float wind=Mathf.Sin(Mathf.Tau*time/4+side*.57f);
            float track=Mathf.Sin(close*Mathf.Pi);
            edge.SetShaderParameter("spread",spread);
            half.Position=new Vector2(side*(62+wind*3),wind*7-12-side*7)*spread+new Vector2(0,-10*track);
            half.Rotation=(.13f*side-.055f+.018f*wind)*spread;
            half.Scale=Vector2.One.Lerp(new(.69f,.65f),spread)*(.55f+.45f*unfold);
            half.Modulate=new Color(1,1,1,unfold*(1-burst));
            int i=0;
            foreach(var (p,sprite) in pieces)
            {
                var l=p.Keys[j];var r=p.Keys[j+1];
                var pos=new Vector2(Mathf.Lerp(l[0],r[0],u),Mathf.Lerp(l[1],r[1],u));
                float idle=p.Id switch{
                    "m14" or "f14" or "f1" or "f13" or "b3" or "f11" or "f16" or "f12" or "m11"=>0,
                    "base"=>.95f,
                    _=>1
                };
                float rim=Mathf.SmoothStep(90,162,pos.Length());
                if (p.Id!="base" && idle>0)
                {
                    // Tuck the inner scales against the curve of their own half.
                    float y=Mathf.Clamp(Mathf.Abs(pos.Y)/180,0,1);
                    float arc=119-87*Mathf.Pow(y,1.75f);
                    pos.X+=side*Mathf.Max(0,arc-Mathf.Abs(pos.X))*spread;
                    if(p.Id=="f15")pos+=new Vector2(-8,-11)*spread;
                }
                float drift=(i%2==0?1:-1)*(.23f+.07f*(i%5));
                var outward=pos.Normalized();
                sprite.Position=pos+outward*(rim*13*pulse+burst*(55+14*(i%7)));
                sprite.Rotation=Mathf.Lerp(l[2],r[2],u)+drift*(unfold-1+burst*2);
                float scale=(1+.07f*pulse*rim)*(1-.27f*burst);
                sprite.Scale=Vector2.One*scale;
                float alpha=Mathf.Lerp(idle,p.Id=="base"?.87f:1f,close);
                sprite.Modulate=new Color(1f+.38f*pulse,.94f+.28f*pulse,.89f+.17f*pulse,alpha);
                i++;
            }
        }
        Frame(0);
        half.CreateTween().SetLoops().TweenMethod(Callable.From<float>(Frame),0,4,4);
    }

    private void Counter()
    {
        if(dispersing)return;
        if(lash?.IsValid()==true)lash.Kill();
        var clamp=Callable.From<float>(v=>close=v);
        var impact=Callable.From<float>(v=>pulse=v);
        lash=root.CreateTween();
        lash.TweenMethod(clamp,close,1f,.165).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        lash.TweenMethod(impact,pulse,1f,.045).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        lash.TweenMethod(impact,1f,0f,.205).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        lash.Parallel().TweenMethod(clamp,1f,0f,.394).SetDelay(.105).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }

    private bool Scatter()
    {
        if(!GodotObject.IsInstanceValid(root) || !root.IsInsideTree() || root.Modulate.A<.1f)return false;
        if(dispersing)return true;
        dispersing=true;
        var t=root.CreateTween();
        t.TweenMethod(Callable.From<float>(v=>burst=v),0,1,.32).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        t.TweenCallback(Callable.From(()=>root.QueueFree()));
        return true;
    }
}
