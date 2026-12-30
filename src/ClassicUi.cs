using System.IO.Compression;
using Godot;

namespace HeartLab;

internal static class ClassicUi
{
    private static readonly Lazy<Dictionary<string,Texture2D>> textures=new(Load);
    internal static Texture2D? Get(string path)=>textures.Value.GetValueOrDefault(path);

    private static IEnumerable<string> Images()
    {
        yield return "ui/topPanel/key_slots";
        foreach(string color in new[]{"red","green","blue"}) yield return "ui/topPanel/key_"+color;
        yield return "ui/campfire/recall";
        foreach(string gem in new[]{"ruby","emerald","sapphire"}) yield return "largeRelics/"+gem+"_key";
        for(int i=0;i<6;i++) yield return $"vfx/map/flame_1_{i}";
    }

    // Each consumer owns a seekable view into the same embedded resource.
    internal static ZipArchive OpenArt() => new(typeof(ClassicUi).Assembly
        .GetManifestResourceStream("HeartLab.Art") ?? throw new InvalidDataException("HeartLab.Art"),
        ZipArchiveMode.Read);

    internal static ImageTexture Texture(ZipArchiveEntry entry,bool mipmaps=false)
    {
        using var image=Decode(entry,mipmaps);
        return ImageTexture.CreateFromImage(image);
    }

    internal static Image Decode(ZipArchiveEntry entry,bool mipmaps)
    {
        using var stream=entry.Open();
        var data=new byte[entry.Length];
        stream.ReadExactly(data);
        var image=new Image();
        var result=entry.Name.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)
            ? image.LoadJpgFromBuffer(data) : image.LoadPngFromBuffer(data);
        if(result!=Error.Ok)throw new InvalidDataException(entry.FullName+" : "+result);
        if(mipmaps) image.GenerateMipmaps();
        return image;
    }

    private static Dictionary<string,Texture2D> Load()
    {
        var result=new Dictionary<string,Texture2D>();

        try
        {
            using var archive=OpenArt();
            foreach(string path in Images())
            {
                if(archive.GetEntry("images/"+path+".png") is not {} entry) continue;
                result[path]=Texture(entry,true);
            }
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            GD.PushWarning("HeartLab: 无法读取一代界面资源："+e.Message);
        }
        return result;
    }

    internal static TextureRect Place(Control parent, Texture2D texture, Vector2 center,float size)
    {
        var rect=new TextureRect{Texture=texture,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,MouseFilter=Control.MouseFilterEnum.Ignore,
            Position=center-Vector2.One*(size/2),Size=Vector2.One*size,PivotOffset=Vector2.One*(size/2)};
        parent.AddChild(rect);
        return rect;
    }

    // A wisp is grey ink fading into the map, not a bright fire decal.
    // Use a visual-only generator: opening the map must never advance run RNG.
    internal static void Ignite(Control point)
    {
        if(point.HasNode("HeartLabEmeraldFire")) return;
        var fire=new Node2D{Name="HeartLabEmeraldFire",Position=point.Size/2,ShowBehindParent=true};
        point.AddChild(fire);
        var frames=new SpriteFrames();
        const string anim="default";
        for(int i=0;i<6;i++)
        {
            if(Get($"vfx/map/flame_1_{i}") is not {} frame) break;
            frames.AddFrame(anim,frame);
        }
        var grey=new Color(.34f,.34f,.34f);
        if(frames.GetFrameCount(anim)!=6)
        {
            fire.AddChild(new Sprite2D{Texture=GD.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/map/icons/map_rest.tres"),
                Position=new Vector2(0,-42),SelfModulate=grey});
            return;
        }
        frames.SetAnimationLoop(anim,false);
        frames.SetAnimationSpeed(anim,10);
        var timer=new Godot.Timer{OneShot=true};
        fire.AddChild(timer);
        bool flip=true;
        var symbols=point.GetNode<Control>("%IconContainer");
        void Spawn()
        {
            if(!fire.IsVisibleInTree()) return;
            var rng=Random.Shared;
            float Range(float low,float high)=>low+(high-low)*rng.NextSingle();
            flip=!flip;
            float size=.76f*symbols.Scale.X*Range(.9f,1.3f);
            var sprite=new AnimatedSprite2D{SpriteFrames=frames,FlipH=flip,
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                SelfModulate=grey,Position=new Vector2((flip?1:-1)*Range(0,8),-Range(-3,14)),
                Scale=Vector2.One*size,RotationDegrees=Range(-30,30)};
            fire.AddChild(sprite);
            sprite.Play(anim);
            var fade=sprite.CreateTween();
            fade.TweenProperty(sprite,"self_modulate:a",0,.5);
            fade.Parallel().TweenCallback(Callable.From(sprite.Hide)).SetDelay(.4);
            fade.TweenCallback(Callable.From(sprite.QueueFree));
            timer.Start(Range(.2f,.4f));
        }
        timer.Timeout+=Spawn;
        fire.VisibilityChanged+=()=>{
            if(fire.IsVisibleInTree()) Spawn();
            else timer.Stop();
        };
        Spawn();
    }
}
