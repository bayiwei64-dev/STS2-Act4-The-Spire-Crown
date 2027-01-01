using System.Text;
using Godot;
using static HeartLab.TowerFx;

namespace HeartLab;

internal sealed partial class RoomAura
{
    private const float FaceSize=500f;
    private static readonly Lazy<Texture2D> hours=new(OpenDial);
    private Tween? advance;
    private int position;

    // A single antialiased mask shared by all instances. No font dependency:
    // top and bottom serifs follow separate arcs of the chapter ring.
    private static Texture2D OpenDial()
    {
        var svg=new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' width='1200' height='1200' viewBox='0 0 500 500'><g transform='translate(250 250)' fill='white'>");
        void Ring(int radius,string width)=>svg.Append($"<circle r='{radius}' stroke-width='{width}' fill='none' stroke='white'/>");
        Ring(235,"8");
        Ring(228,"1.2");
        Ring(218,"1.4");
        Ring(199,"1.5");
        Ring(185,"1.1");
        Ring(179,"3.5");
        Ring(125,"4.6");
        Ring(112,"2");
        Ring(82,"1.4");
        for(int i=0;i<60;i++)
        {
            svg.Append($"<g transform='rotate({6*i})'>");
            if(i%5==0)
            {
                svg.Append("<path d='M0 -231 L5 -220 L2 -208 L1 -179 H-1 L-2 -208 L-5 -220 Z'/>");
                svg.Append("<path fill='none' stroke='white' stroke-width='2.4' d='M-2 -204 Q-9 -221 -12 -212 L-10 -205 M2 -204 Q9 -221 12 -212 L10 -205'/>");
            }
            else svg.Append("<path d='M0 -232 V-180' stroke='white' stroke-width='1.45'/>");
            svg.Append("</g>");
        }

        string[] roman=["XII","I","II","III","IV","V","VI","VII","VIII","IX","X","XI"];
        for(int i=0;i<roman.Length;i++)
        {
            var mark=roman[i];
            for(int j=0;j<mark.Length;j++)
            {
                var path=mark[j] switch {
                    'I'=>"M-9 -179 H9 L3.5 -173 L2.4 -131 L7 -125 H-7 L-2.4 -131 L-3.5 -173 Z",
                    'V'=>"M-11 -179 H1 L-3 -173 L1 -140 L7 -174 L3 -179 H12 L10 -173 L2 -125 H-2 L-9 -174 Z",
                    _=>"M-11 -179 H1 L-2 -174 L9 -125 H-2 L2 -130 L-9 -174 Z M3 -179 H12 L9 -174 L-6 -130 L-3 -125 H-10 L6 -174 Z"
                };
                double angle=30*i+7.4*(j-(mark.Length-1)*.5);
                svg.Append(FormattableString.Invariant($"<path transform='rotate({angle:F1})' d='{path}'/>"));
            }
        }
        svg.Append("</g></svg>");
        using var mask=new Image();
        if(mask.LoadSvgFromString(svg.ToString())!=Error.Ok)throw new InvalidDataException("clock dial");
        mask.GenerateMipmaps();
        return ImageTexture.CreateFromImage(mask);
    }

    private void Clock(Node2D rear)
    {
        var frame=Group(rear,new(18,71));
        frame.Scale=new Vector2(rear.Scale.Y/rear.Scale.X,1);
        var center=Group(frame);
        center.Name="Timepiece";
        var disk=Enumerable.Range(0,144).Select(k=>Vector2.Up.Rotated(k*Mathf.Tau/144)*235).ToArray();
        Paint(center,new Color("291b1c72"),disk);
        Movement(center);
        var front=Group(center);
        front.Name="ChapterRing";
        var halo=Glow(front,default,new(690,690),new Color("ffae54"));
        var breath=halo.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        breath.TweenProperty(halo,"modulate:a",.18,1.73).From(.10);
        breath.TweenProperty(halo,"modulate:a",.10,1.73);
        var dial=new Sprite2D{Texture=hours.Value,Scale=Vector2.One*(FaceSize/hours.Value.GetWidth()),
            TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Material=gilding.Value};
        front.AddChild(dial);
        hand=Group(front);
        var gold=new Color("ffc55d");
        var hot=new Color("fff5b3");
        Paint(hand,gold,new(0,51),new(-9,33),new(-3,-110),new(3,-110),new(9,33));
        Paint(hand,hot,new(0,44),new(-5,33),new(-2,-111),new(2,-111),new(3,33));
        Paint(hand,gold,new(-5,-135),new(-3,-214),new(-8,-222),new(0,-237),new(8,-222),new(3,-214),new(5,-135));
        Paint(hand,hot,new(-3,-135),new(-2,-215),new(-5,-222),new(0,-233),new(5,-222),new(2,-215),new(3,-135));
        var eye=Enumerable.Range(0,40).Select(k=>new Vector2(0,-124)+Vector2.Up.Rotated(k*Mathf.Tau/40)*14).ToArray();
        Stroke(hand,gold,8,eye,true);
        Stroke(hand,hot,5,eye,true);
        Glow(hand,new(0,-124),new(94,94),new Color("ffc24892"));
        Glow(hand,new(0,-179),new(54,176),new Color("ffcb4bc5"));
        Glow(hand,new(0,-222),new(64,66),new Color("fff49d"));
        if(Speed<4)
        {
            var arrive=center.CreateTween().SetSpeedScale(Speed).SetParallel()
                .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            arrive.TweenProperty(center,"scale",Vector2.One,.50).From(Vector2.One*.72f);
            arrive.TweenProperty(dial,"rotation",0f,.50).From(-.39f);
        }
    }

    internal void Tick(int count)
    {
        if(position==count || hand==null || !GodotObject.IsInstanceValid(hand))return;
        position=count;
        if(advance?.IsValid()==true)advance.Kill();
        float step=count*Mathf.Tau/TowerProgress.ClockLimit;
        advance=hand.CreateTween();
        advance.TweenProperty(hand,"rotation",step+.026f,.123).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        advance.TweenProperty(hand,"rotation",step,.068);
    }
    // ClockFor still reads 12 after the rules have disarmed the clock. Let
    // the pointer arrive at XII before the native time-warp cut-in.
    internal void Midnight()
    {
        if(Speed>=4 || behind==null || hand==null || !GodotObject.IsInstanceValid(hand)){Clear();return;}
        Tick(TowerProgress.ClockLimit);
        var echo=new Sprite2D{Texture=hours.Value,Material=Add,Modulate=new Color("ffbb5900"),
            Scale=Vector2.One*(FaceSize/hours.Value.GetWidth()),TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps};
        hand.GetParent().AddChild(echo);
        var t=behind.CreateTween();
        t.TweenInterval(.12);
        t.TweenProperty(echo,"modulate:a",.92,.065);
        t.TweenProperty(echo,"scale",echo.Scale*1.28f,.32).SetTrans(Tween.TransitionType.Sine);
        t.Parallel().TweenProperty(behind,"modulate:a",0,.32);
        t.TweenCallback(Callable.From(Clear));
    }
}
