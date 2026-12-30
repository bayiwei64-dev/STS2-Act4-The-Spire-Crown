using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using static HeartLab.TowerFx;

namespace HeartLab;

// Behind the native summary (score lines, discoveries and buttons). Every
// particle is owned by this screen, and only uses cosmetic randomness.
internal sealed partial class VictoryArt
{
    private readonly Node2D field=new();
    private readonly Random rng=new();
    private readonly List<Action<float>> frames=[];
    private readonly Dictionary<string,Texture2D> textures=new();

    internal static void Mount(NGameOverScreen screen,string hero)
    {
        var art=new VictoryArt();
        var layer=art.field;
        layer.Name="VictoryArt_"+hero;
        var back=screen.GetNode<ColorRect>("%Backstop");
        back.AddSibling(layer);
        void Fit()=>layer.Scale=screen.Size/new Vector2(1920,1080);
        screen.Resized+=Fit;
        Fit();
        switch(hero)
        {
            case "IRONCLAD":art.Fire();break;
            case "SILENT":
                screen.GetNode<Control>("%CreatureContainer").Hide();
                art.Night();
                break;
            case "DEFECT":art.Data();break;
            case "REGENT":art.Crown();break;
            case "NECROBINDER":art.Procession();break;
            case "FOOL":art.Wind();break;
            default:return;
        }

        // Feather the centre rather than placing a panel over the effects.
        var clear=new Color("030b1500");
        var shade=new Color(clear,hero switch { "IRONCLAD"=>.62f, "DEFECT"=>.91f, _=>.76f });
        var gradient=new Gradient();
        gradient.SetColor(0,clear);
        gradient.SetColor(1,clear);
        gradient.AddPoint(.183f,clear);
        gradient.AddPoint(.337f,shade);
        gradient.AddPoint(.663f,shade);
        gradient.AddPoint(.817f,clear);
        layer.AddChild(new Sprite2D{
            Texture=new GradientTexture1D{Gradient=gradient,Width=960},
            Scale=new Vector2(2,1080),Position=new(960,540)
        });
        layer.CreateTween().SetLoops().TweenMethod(Callable.From<float>(t=>{
            foreach(var draw in art.frames)draw(t);
        }),0f,3600f,3600);
    }

    private float Range(float min,float max)=>Mathf.Lerp(min,max,rng.NextSingle());
    private float Side()=>rng.Next(2)==0?-1:1;
    private static float Smooth(float t)=>t*t*t*(t*(6*t-15)+10);
    private static float Rise(float t,float start,float length)=>Smooth(Mathf.Clamp((t-start)/length,0,1));

    private Texture2D ImageOf(string name)
    {
        if(textures.TryGetValue(name,out var texture))return texture;
        if(name.StartsWith("res://",StringComparison.Ordinal))
            return textures[name]=GD.Load<Texture2D>(name);
        if(SignArt.Effect(name) is {} bundled)return bundled;
        using var file=typeof(VictoryArt).Assembly.GetManifestResourceStream("HeartLab.Finale."+name)
            ?? throw new InvalidDataException(name);
        using var image=new Image();
        var bytes=new byte[file.Length];
        file.ReadExactly(bytes);
        if(image.LoadPngFromBuffer(bytes)!=Error.Ok)throw new InvalidDataException(name);
        image.GenerateMipmaps();
        return textures[name]=ImageTexture.CreateFromImage(image);
    }

    private Sprite2D Sprite(string texture,Vector2 at=default,bool add=true)
    {
        var node=new Sprite2D{Texture=ImageOf(texture),Position=at,Material=add?Add:null};
        field.AddChild(node);
        return node;
    }

    // Start with an empty scene. A particle only joins its pool at birth,
    // then recycles without creating or freeing nodes during the summary.
    private void Cycle(CanvasItem item,float life,float start,Action reset,Action<float> draw)
    {
        item.Hide();
        float previous=-1;
        frames.Add(t=>{
            if(t<start)return;
            float age=(t-start)%life;
            if(previous<0 || previous>age)
            {
                reset();
                item.Show();
            }
            previous=age;
            draw(age);
        });
    }

    // The first three effects are ports of the supplied VictoryScreen VFX.
    // The source uses a bottom-left origin and degrees, Godot uses top-left.
    private void Fire()
    {
        Glow(field,new(960,1160),new(1870,1050),new Color("c3401d82"));
        // Two SlowFireParticleEffects and three IroncladVictoryFlameEffects per 0.1 s.
        for(int i=0;i<40;i++)
        {
            var ember=Sprite("glowSpark");
            Vector2 p=default,v=default;
            Color tint=default;
            float size=0;
            Cycle(ember,2,i/2*.1f,()=>{
                ember.Texture=ImageOf(rng.Next(2)==0?"glowSpark":"glowSpark2");
                p=new(Range(0,1920),1180);
                v=new(Range(-120,120),-Mathf.Pow(Range(5,30),2));
                tint=new(Range(.3f,.4f),Range(.3f,.7f),Range(.8f,1));
                ember.RotationDegrees=Mathf.Sign(v.X)*Range(0,15);
                size=Range(.3f,3f);
            },age=>{
                ember.Position=p+age*v;
                ember.Scale=new Vector2(Range(.8f,1.2f),Range(.8f,1.2f))*size;
                ember.Modulate=new Color(tint,.7f*(1-age*age/4));
            });
        }
        for(int i=0;i<30;i++)
        {
            var flame=Sprite("combat/flame4");
            Vector2 p=default,v=default;
            Color tint=default;
            float size=0;
            Cycle(flame,1,.18f+i/3*.1f,()=>{
                flame.Texture=ImageOf("combat/flame"+rng.Next(4,7));
                flame.FlipH=rng.Next(2)==1;
                p=new(Range(600,1320),1380);
                v=new((p.X>960?-1:1)*Range(0,120),-Range(600,800));
                size=Range(6,7);
                tint=new(Range(.4f,.8f),Range(.1f,.4f),Range(.4f,.9f));
            },age=>{
                flame.Position=p+v*age;
                flame.Scale=Vector2.One*(size+age);
                flame.Modulate=new Color(tint,.8f*(1-age*age*age));
            });
        }
    }

    private void Night()
    {
        Glow(field,new(690,160),new(2150,1390),new Color("237b8780"));
        for(int i=0;i<100;i++)
        {
            var star=Sprite("shine1");
            float life=Range(10,20),size=0;
            Color tint=default;
            Vector2 p=default,v=default;
            Cycle(star,life,i/4*.055f,()=>{
                bool sharp=rng.Next(2)==0;
                star.Texture=ImageOf(sharp?"shine1":"glowSpark2");
                star.RotationDegrees=sharp?Range(-5,5):0;
                float h=Range(.15f,.9f);
                p=new(Range(-100,1870),(1-h)*1080-star.Texture.GetHeight()/2f);
                v=new(Range(12,20),Range(-5,5));
                tint=new(Range(.55f,.6f),Range(.8f,1),Range(.95f,1));
                size=h*Range(1.5f,1.8f);
            },age=>{
                star.Position=p+v*age;
                star.Scale=new Vector2(Range(.9f,1.1f),Range(.8f,1.3f))*size;
                float twinkle=.5f+.5f*Mathf.Sin(age*1.3f+p.X);
                float light=Rise(age,0,.55f)*Rise(life-age,0,1.5f);
                star.Modulate=new Color(tint,light*(.12f+.78f*twinkle));
            });
        }
        var shoulder=Sprite("shoulder2",new(960,512),false);
        shoulder.Scale=new Vector2(1920,1136)/shoulder.Texture.GetSize();
        frames.Add(t=>{
            float reveal=Rise(t,.34f,.96f);
            shoulder.Position=new(960,512+35*(1-reveal));
            shoulder.Modulate=new Color(1,1,1,reveal);
        });
    }

    private void Data()
    {
        Glow(field,new(960,590),new(2180,1130),new Color("163c8995"));
        for(int i=0;i<2;i++)
        {
            int j=i;
            var eye=Sprite("eyes2",new(1510,520));
            eye.Modulate=new Color(.5f,.8f,1,.5f);
            frames.Add(t=>eye.Scale=1.17f*new Vector2(1+Mathf.Cos(t*(4+j))/(20+j*10),
                Range(.99f,1.01f)*Rise(t,.08f+j*.08f,.58f)));
        }
        string[] messages=["H3110","D00T D00T","<ERR0R>"];
        var font=new SystemFont{FontNames=["Consolas","DejaVu Sans Mono"],FontWeight=700};
        for(int i=0;i<14;i++)
        {
            var line=new Label{Material=Add,MouseFilter=Control.MouseFilterEnum.Ignore};
            line.AddThemeFontOverride("font",font);
            line.AddThemeFontSizeOverride("font_size",33);
            field.AddChild(line);
            float life=Range(2,4),next=0;
            Color tint=default;
            Cycle(line,life,.42f+i*.075f,()=>{
                line.Position=new(rng.Next(2)==0?Range(0,434):Range(1260,1760),Range(90,1000));
                line.Scale=Vector2.One*Range(.7f,1.3f);
                tint=new(Range(.5f,1),Range(.5f,1),Range(.5f,1));
                int n=rng.Next(101);
                line.Text=n<3?messages[n]:"";
                next=n<3?life:Range(.02f,.1f);
            },age=>{
                while(age>=next){line.Text+=rng.Next(2)==0?"0":"1";next+=Range(.1f,.4f);}
                float opacity=Mathf.Min(Mathf.Clamp(age*5,0,1),Mathf.Min(1,life-age));
                line.Modulate=new Color(tint,.5f*opacity);
            });
        }
    }
}
