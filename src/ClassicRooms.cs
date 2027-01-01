using Godot;
using System.IO.Compression;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace HeartLab;

internal static class ClassicRooms
{
    internal readonly record struct Slice(string Page,Rect2 Region,Vector2 Offset);

    internal static Node2D? Create(Chamber chamber,Dictionary<string,Texture2D>? cache=null)
    {
        string folder=chamber switch
        {
            Chamber.Guardian or Chamber.Hexaghost or Chamber.Slime=>"bottomScene/",
            Chamber.Automaton or Chamber.Collector or Chamber.Champ=>"cityScene/",
            Chamber.Awakened or Chamber.Twins or Chamber.Clock=>"beyondScene/",
            _=>"endingScene/"
        };
        using var archive=ClassicUi.OpenArt();
        var root=new Node2D{Name="Classic"+chamber,TextureFilter=CanvasItem.TextureFilterEnum.Linear};
        try
        {
            ZipArchiveEntry File(string path)=>archive.GetEntry(folder+path)
                ?? throw new InvalidDataException(folder+path);
            var atlas=ReadAtlas(File("scene.atlas"));
            var pages=cache??new Dictionary<string,Texture2D>();
            var light=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
            Sprite2D Layer(string key,Color? tint=null,bool lit=false)
            {
                if(!atlas.TryGetValue(key=="bg"?key:"mod/"+key,out var part))
                    throw new InvalidDataException(folder+key);
                if(!pages.TryGetValue(folder+part.Page,out var page))
                    pages[folder+part.Page]=page=ClassicUi.Texture(File(part.Page));
                var sprite=new Sprite2D{Name=key,Texture=page,RegionEnabled=true,RegionRect=part.Region,
                    RegionFilterClipEnabled=true,Position=new Vector2(part.Offset.X,1080-part.Offset.Y-part.Region.Size.Y)
                        +part.Region.Size/2,SelfModulate=tint??Colors.White};
                if(lit)sprite.Material=light;
                root.AddChild(sprite);
                return sprite;
            }
            void Layers(string names,Color? tint=null)
            {
                foreach(string name in names.Split(' ')) Layer(name,tint);
            }
            // Each boss gets a stable arrangement of its act's scenery. These
            // choices are decorative and never consume the encounter's RNG.
            switch(folder)
            {
                case "bottomScene/":
                    Layers("bg mg");
                    if(chamber!=Chamber.Hexaghost) Layer("midWall");
                    else Layer("mod2");
                    if(chamber==Chamber.Slime) Layer("mod1");
                    Layer("ceiling");
                    Layers(chamber switch {
                        Chamber.Guardian=>"ceilingMod1 ceilingMod3 ceilingMod6",
                        Chamber.Slime=>"ceilingMod2 ceilingMod4 ceilingMod5",
                        _=>"ceilingMod1 ceilingMod4 ceilingMod6"
                    });
                    Layer("fg");
                    break;
                case "cityScene/":
                    bool dusk=chamber==Chamber.Collector;
                    Color sky=dusk ? new("9fb5db") : new("d7dafa");
                    Layer("bg1",sky);
                    Layer("bgGlowv2",sky,true);
                    if(dusk)Layer("bgGlowBlur",Colors.White,true);
                    if(chamber==Chamber.Automaton)
                    {
                        Layer("bg2",sky);
                        Layer("bg2Glow",sky,true);
                    }
                    Layers("floor ceiling mg1",sky);
                    Layer("mg1Glow",sky,true);
                    if(chamber==Chamber.Champ)Layers("mg2 p1 p2 p3 p4 p5",sky);
                    else if(!dusk)Layers("p1 p5",sky);
                    if(dusk)
                    {
                        Layer("throne",sky);
                        Layer("throneGlow",sky,true);
                    }
                    Layer("fg");
                    Layer("fgGlow",Colors.White,true);
                    break;
                case "beyondScene/":
                    Color tint=chamber switch {
                        Chamber.Awakened=>new("c1d5fb"),Chamber.Twins=>new("c7e2db"),_=>new("dfbeee")};
                    Layers("floor ceiling",tint);
                    string skyline=chamber switch {
                        Chamber.Awakened=>"bg1 mod2 mod4 c1 c4 s1 s2 s5",
                        Chamber.Twins=>"bg1 bg2 s1 s3 s5",
                        _=>"bg1 mod1 mod3 c1 c2 c4 s1 s3 s4"
                    };
                    Layers(skyline,tint);
                    foreach(var name in skyline.Split(' '))Layer(name,new Color(tint,.12f),true);
                    Layers(chamber==Chamber.Clock?"i1 i3 i5":"i2 i4",tint);
                    var shard=Layer(chamber==Chamber.Twins?"f1":chamber==Chamber.Clock?"f4":"f3",tint);
                    root.Ready+=()=>{
                        var drift=shard.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                        drift.TweenProperty(shard,"position:y",shard.Position.Y-16,3.2);
                        drift.TweenProperty(shard,"position:y",shard.Position.Y,3.2);
                    };
                    Layer("fg",tint.Lerp(Colors.White,.5f));
                    break;
                default:
                    Layer("bg");
                    if(archive.GetEntry("images/vfx/orb.png") is {} orb)
                        Motes(root,ClassicUi.Texture(orb),light);
                    break;
            }
            return root;
        }
        catch
        {
            root.Free();
            throw;
        }
    }

    // Shield and Spear use the Ending combat plate, not the campfire or
    // event variant. Attach it to the room once, not to either gate form.
    internal static void GuardPost(NCombatRoom room)
    {
        void Mount()
        {
            if(!GodotObject.IsInstanceValid(room) || !room.IsInsideTree() || room.Background is not {} bg)return;
            try
            {
                if(Create(Chamber.Heart) is not {} view)return;
                view.Name="ClassicGuardPost";
                Attach(view,bg,room);
                bg.Hide();
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                GD.PushWarning("HeartLab: 无法读取终幕战场："+ex.Message);
            }
        }
        if(room.Background!=null)Mount();
        else Callable.From(Mount).CallDeferred();
    }

    // Place the backdrop inside the native camera stack, behind units and
    // effects. The bottom of the floor stays fixed even on a wider viewport.
    internal static void Attach(Node2D view,Control original,Control room)
    {
        original.AddSibling(view);
        void Fit()
        {
            float scale=Math.Max(room.Size.X/1920,room.Size.Y/1080);
            var offset=new Vector2((room.Size.X-1920*scale)/2,room.Size.Y-1080*scale);
            view.GlobalTransform=room.GetGlobalTransform()*new Transform2D(0,Vector2.One*scale,0,offset);
        }
        room.Resized+=Fit;
        view.TreeExiting+=()=>room.Resized-=Fit;
        Fit();
    }

    internal static Dictionary<string,Slice> ReadAtlas(ZipArchiveEntry entry)
    {
        using var reader=new StreamReader(entry.Open());
        var slices=new Dictionary<string,Slice>();
        string page="";
        Vector2 Pair(string field)
        {
            var text=reader.ReadLine()?.Trim()??"";
            if(!text.StartsWith(field+":",StringComparison.Ordinal))throw new InvalidDataException(text);
            var parts=text[(field.Length+1)..].Split(',');
            if(parts.Length!=2 || !int.TryParse(parts[0],out int x) || !int.TryParse(parts[1],out int y))
                throw new InvalidDataException(text);
            return new Vector2(x,y);
        }
        while(reader.ReadLine() is {} line)
        {
            if(string.IsNullOrWhiteSpace(line)) {page="";continue;}
            if(page.Length==0){page=line.Trim();continue;}
            if(line.Contains(':'))continue;
            if(reader.ReadLine()?.Trim()!="rotate: false")throw new InvalidDataException(entry.FullName+" : "+line);
            var region=new Rect2(Pair("xy"),Pair("size"));
            Pair("orig");
            slices[line.Trim()]=new Slice(page,region,Pair("offset"));
        }
        return slices;
    }

    private static void Motes(Node2D view,Texture2D orb,CanvasItemMaterial glow)
    {
        var alpha=new Gradient{Offsets=[0,.25f,.72f,1],
            Colors=[new Color("ff809c00"),new Color("f76d9c68"),new Color("ed578250"),new Color("ff809c00")]};
        var dust=new CpuParticles2D{Texture=orb,Amount=58,Lifetime=7,Preprocess=7,Material=glow,
            Position=new Vector2(960,650),EmissionShape=CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents=new Vector2(985,590),Gravity=Vector2.Zero,Direction=Vector2.Up,Spread=35,
            InitialVelocityMin=20,InitialVelocityMax=70,ColorRamp=alpha,
            ScaleAmountMin=4f/orb.GetWidth(),ScaleAmountMax=24f/orb.GetWidth()};
        view.AddChild(dust);
    }
}
