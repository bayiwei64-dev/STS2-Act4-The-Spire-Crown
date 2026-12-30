using Godot;
using static HeartLab.TowerFx;

namespace HeartLab;

// Three new victory motifs drawn in the same space as the classic effects.
// The important silhouettes sit on either side of the score, not under it.
internal sealed partial class VictoryArt
{
    private static Line2D Brush(Node2D owner,Color ink,float width,Vector2[] path)
    {
        var stroke=Stroke(owner,ink,width,path);
        var taper=new Curve();
        taper.AddPoint(new(0,0));taper.AddPoint(new(.38f,1));taper.AddPoint(new(.85f,.55f));taper.AddPoint(new(1,0));
        stroke.WidthCurve=taper;
        stroke.Material=Add;
        return stroke;
    }

    // Regent: a spray of stars above the throne resolves into a single crown.
    private void Crown()
    {
        var gold=new Color("ffc362");
        Glow(field,new(1200,0),new(2720,1250),new Color("71325499"));
        for(int i=0;i<87;i++)
        {
            float x=Range(0,1920),y=Range(15,1000),size=Range(.08f,.48f),rate=Range(.42f,1.4f);
            var star=Sprite("shine1",new(x,y));
            star.Modulate=new Color("ffe8ab");
            frames.Add(t=>star.Scale=Vector2.One*size*Rise(t,x/4200,.42f)*(.67f+.32f*Mathf.Sin(x+t*rate)));
        }
        foreach(int side in new[]{-1,1})
        {
            bool crown=side==1;
            var at=crown?new Vector2(1528,422):new Vector2(299,286);
            var cluster=Group(field,at);
            cluster.Rotation=crown?.16f:-.32f;
            Glow(cluster,default,new(1080,751),new Color("bc502354"));
            Vector2[] points=crown?[new(-237,-119),new(-92,-9),new(0,-204),new(92,-9),new(237,-119),
                              new(139,117),new(0,80),new(-139,117),new(-237,-119)]
                            :[new(-200,-142),new(-124,9),new(16,-22),new(110,59),new(224,5)];
            for(int i=0;i<points.Length-(crown?1:0);i++)
            {
                var a=points[i];
                var glint=Group(cluster,a);
                Glow(glint,default,new(185,162),new Color("f19836be"));
                float r=crown ? (i==2?63:i%2==0?40:23) : (i==2?41:18);
                Paint(glint,gold,new(0,-r),new(8,-9),new(r*.67f,0),new(8,7),new(0,r),new(-8,8),new(-r*.67f,0),new(-8,-7));
                Paint(glint,new Color("fff6c6"),new(0,-r*.72f),new(5,0),new(0,r*.72f),new(-5,0));
                float birth=(crown?.24f:.05f)+i*.14f;
                if(i+1<points.Length)
                {
                    var b=points[i+1];
                    var link=Stroke(cluster,new Color("e5ae549b"),2.8f,[a,a]);
                    link.Material=Add;
                    frames.Add(t=>link.SetPointPosition(1,a.Lerp(b,Rise(t,birth+.06f,.19f))));
                }
                float phase=i*.58f;
                frames.Add(t=>{
                    glint.Scale=Vector2.One*Rise(t,birth,.22f)*(.86f+.2f*Mathf.Sin(t*2-phase));
                });
            }
            for(int i=0;crown && i<3;i++)
            {
                var path=Enumerable.Range(0,58).Select(j=>
                    Vector2.Right.Rotated(.32f+j*.044f)*new Vector2(380,172+i*13)+new Vector2(0,41)).ToArray();
                var arc=Brush(cluster,new Color("ebb4638a"),i==1?4f:2.25f,path);
                float start=1.1f+i*.09f;
                frames.Add(t=>arc.Modulate=new Color(1,1,1,Rise(t,start,.42f)));
            }
            frames.Add(t=>cluster.Position=at+Vector2.Down*9*Mathf.Sin(t*.77f+side));
        }
        for(int i=0;i<8;i++)
        {
            var ray=Group(field);
            Brush(ray,gold,3,[new(-265,-110),new(-80,-32),new(-20,-8),new(0,0)]);
            Glow(ray,default,new(99,60),gold);
            float life=Range(4,7);
            Vector2 start=default;
            Cycle(ray,life,Range(0,life),()=>start=new(Range(-900,1460),Range(-260,270)),t=>{
                ray.Position=start+new Vector2(583,244)*t;
                ray.Modulate=new Color(1,1,1,.71f*Mathf.Sin(t/life*Mathf.Pi));
            });
        }
    }

    // Necrobinder: candle wisps peel off a bank of violet soul-fire.
    private void Procession()
    {
        Glow(field,new(960,1040),new(3110,1700),new Color("57278fb5"));
        foreach(int side in new[]{-1,1})
        {
            float x=960+side*608;
            Glow(field,new(x,849),new(990,1150),new Color("6034a39d"));
            for(int i=0;i<11;i++)
            {
                float stem=x+Range(-368,370),height=Range(219,605),phase=Range(0,6.28f),w=Range(25,121);
                var path=new Vector2[61];
                var flame=Paint(field,new Color(i%2==0?"b456c542":"622e985b"));
                flame.Material=Add;
                float birth=Range(0,.36f);
                frames.Add(t=>{
                    float lift=Rise(t,birth,.83f);
                    for(int j=0;j<=30;j++)
                    {
                        float u=j/30f;
                        var axis=new Vector2(stem+u*(75*Mathf.Sin(u*9-t*1.3f+phase)-92*side),
                            1150-height*lift*u*(1+.12f*Mathf.Sin(t+phase)));
                        var edge=Vector2.Right*w*(.22f+.44f*Mathf.Sin(u*3.14f))*(1-u*u);
                        path[j]=axis-edge;
                        path[60-j]=axis+edge;
                    }
                    flame.Polygon=path;
                });
            }
        }
        for(int i=0;i<26;i++)
        {
            var wisp=Group(field);
            var spirit=Sprite("res://images/vfx/vfx_heal_osty/spirit_asset.png");
            spirit.Reparent(wisp,false);
            spirit.Hframes=4;
            spirit.Modulate=new Color("ffdaff");
            spirit.Scale=Vector2.One*(205/Mathf.Max(1f,spirit.Texture.GetWidth()));
            Glow(wisp,default,new(211,237),new Color("cf60ee8a"));
            float life=Range(5,9),phase=Range(0,6.28f),seed=Range(.33f,1.22f);
            float x=0;
            Cycle(wisp,life,i<7 ? .35f+i*.11f : Range(1.1f,life),()=>x=960+Side()*Range(360,923),age=>{
                float u=age/life;
                spirit.Frame=(int)(age*7+phase)%4;
                wisp.Position=new(x+57*Mathf.Sin(phase+u*7),985-1020*u-100*Rise(age,0,1));
                wisp.Rotation=Mathf.Cos(u*7+phase)*.32f;
                wisp.Scale=Vector2.One*seed*(.88f+.10f*Mathf.Cos(age*3));
                wisp.Modulate=new Color(1,1,1,.83f*Rise(age,0,.7f)*Rise(life-age,0,1.8f));
            });
        }
    }

    // Fool: leaves skip in a gust with three-beat clusters of notes.
    private void Wind()
    {
        Glow(field,new(250,1030),new(1880,1560),new Color("137450aa"));
        Glow(field,new(1770,140),new(1350,1460),new Color("8e473b94"));
        Vector2 Path(float u)=>new(-180+2260*u,610+226*Mathf.Cos(6.4f*u)-238*u);
        float sweep=0;
        frames.Add(t=>sweep=Rise(t,0,1.86f));
        for(int i=-2;i<=2;i++)
        {
            int strand=i;
            var trace=new Vector2[82];
            var line=Brush(field,new Color(i==0?"fdd87570":"6adeb84a"),i==0?4.3f:2.6f,trace);
            frames.Add(t=>{
                for(int j=0;j<trace.Length;j++)
                {
                    float u=j/81f*sweep;
                    trace[j]=Path(u)+Vector2.Down*(strand*29+16*Mathf.Sin(u*17-t*1.64f+strand*.3f));
                }
                line.Points=trace;
            });
        }
        for(int i=0;i<62;i++)
        {
            bool note=i%6==0;
            string stem=note?"note":i%3==0?"magic_leaf":"leaf";
            var leaf=Sprite("res://images/vfx/characters/fool_"+stem+".png",default,note);
            if(!note)
            {
                leaf.Hframes=2;
                leaf.Frame=rng.Next(2);
            }
            float life=Range(7,15),scale=Range(.38f,1.17f)*(note?76:81)/leaf.Texture.GetWidth();
            float shift=Range(-350,353),phase=Range(0,6.28f);
            var color=note?new Color("ffe09d"):new Color(new[]{"fee69e","aaffc5","ffb1a0","abdfbc"}[i%4]);
            // Send the first wave in from the left, then keep the wind flowing.
            Cycle(leaf,life,-Range(0,life),()=>{},age=>{
                float u=age/life,spin=phase+age*1.62f;
                leaf.Position=Path(u+sweep-1)+new Vector2(27*Mathf.Sin(spin),shift+65*Mathf.Cos(spin));
                leaf.Rotation=note?.27f*Mathf.Sin(spin):spin;
                leaf.Scale=scale*new Vector2(note?1:Mathf.Sin(spin*.88f),1);
                leaf.Modulate=new Color(color,Mathf.Clamp(Mathf.Sin(u*Mathf.Pi)*1.6f,0,1));
            });
        }
    }
}
