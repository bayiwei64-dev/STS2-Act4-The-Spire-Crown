using Godot;
using static HeartLab.TowerFx;

namespace HeartLab;

internal sealed partial class RoomAura
{
    private static Stream Part(string file) => typeof(RoomAura).Assembly
        .GetManifestResourceStream("HeartLab.Rotation."+file) ?? throw new FileNotFoundException(file);
    private static Texture2D Drawing(string name)
    {
        using var src=Part(name+".png");
        using var bytes=new MemoryStream();
        src.CopyTo(bytes);
        using var image=new Image();
        if(image.LoadPngFromBuffer(bytes.ToArray())!=Error.Ok)throw new InvalidDataException(name);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static ShaderMaterial Brush(string name)
    {
        using var file=new StreamReader(Part(name+".gdshader"));
        return new ShaderMaterial { Shader=new Shader{Code=file.ReadToEnd()} };
    }
    private static readonly Lazy<ShaderMaterial> sludge=new(()=>Brush("Viscous"));
    private static void Sludge(Node2D tip)
    {
        tip.Scale=new(.72f,.76f);
        tip.AddChild(new ColorRect { Material=sludge.Value, Position=new(-74,-78),Size=new(148,322),
            MouseFilter=Control.MouseFilterEnum.Ignore });
    }

    private static void Torch(Node2D tip)
    {
        // Borrow the game's own four green emitters, not the monster or its controller.
        var scene=GD.Load<PackedScene>("res://scenes/creature_visuals/torch_head_amalgam.tscn");
        var source=scene.Instantiate();
        try
        {
            var plume=source.GetNode<Node2D>("Visuals/torch1Slot/fire1_small_green");
            plume.GetParent().RemoveChild(plume);
            plume.Position=new(0,6);
            plume.Scale=new(.64f,.73f);
            plume.GetNode<CpuParticles2D>("light_small").Modulate=new Color(.52f,1,1,.28f);
            var back=plume.GetNode<CpuParticles2D>("fire_vfx_back_small");
            back.Modulate=new Color(.57f,.96f,1.6f,.93f);
            var front=plume.GetNode<CpuParticles2D>("fire_vfx_front_small");
            front.Amount=15;
            front.Modulate=new Color(.59f,.91f,1,.27f);
            front.ColorRamp=new Gradient{
                Offsets=[0,.24f,.48f,.71f],
                Colors=[new("cafc85e8"),new("88ee8ddb"),new("00bf8295"),new("00735e00")]};
            plume.GetNode<CpuParticles2D>("fire_spark_small").Amount=12;
            plume.Name="CollectorTorch";
            tip.AddChild(plume);
        }
        finally{source.Free();}
    }

    private static readonly Lazy<Texture2D> donut=new(()=>Drawing("donu")),diamond=new(()=>Drawing("deca"));
    private const double Circuit=7.4;
    private static void Orbit(Node2D rear)
    {
        // Cancel the nonuniform scale of the hitbox before rotating. The two
        // body regions share one rigid pivot: no per-frame integer angle steps.
        var frame=Group(rear,new(20,72));
        frame.Scale=new Vector2(rear.Scale.Y/rear.Scale.X,1);
        var pivot=Group(frame);
        pivot.Name="TwinWheel";
        void Body(Texture2D atlas,Rect2 body,float x,Color light)
        {
            var spot=Group(pivot,new(x,0));
            Glow(spot,default,new(180,168),light);
            var sprite=new Sprite2D{Texture=atlas,RegionEnabled=true,RegionRect=body,
                RegionFilterClipEnabled=true,Scale=Vector2.One*(100f/body.Size.X),
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
            spot.AddChild(sprite);
        }
        // Only the body rectangles in the supplied first-game atlases.
        Body(donut.Value,new(2,156,332,296),-193,new Color("a5ec9542"));
        Body(diamond.Value,new(2,162,325,317),193,new Color("ff9e4749"));
        pivot.CreateTween().SetLoops().TweenProperty(pivot,"rotation",Mathf.Tau,Circuit)
            .From(0f).SetTrans(Tween.TransitionType.Linear);
    }
}
