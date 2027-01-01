using Godot;
using static HeartLab.TowerFx;
namespace HeartLab;

internal sealed partial class RoomAura
{
    private static readonly Lazy<ShaderMaterial> gilding=new(()=>Brush("Gilt"));
    private static readonly Lazy<ShaderMaterial> escapement=new(()=>Brush("Escapement"));

    // Pitch radii and phase are calculated from tooth counts rather than
    // rotating independent decorations at approximately the right speed.
    private readonly record struct Wheel(Vector2 Center,int Teeth,float Phase,int Direction)
    {
        public const float Pitch=1.63f;
        public Wheel Engage(int teeth,float degrees)
        {
            var bearing=Mathf.DegToRad(degrees);
            var contact=Center+Vector2.Right.Rotated(bearing)*((Teeth+teeth)*Pitch);
            float phase=(Teeth+teeth)*bearing+Mathf.Pi*(teeth-1)-Phase;
            return new(contact,teeth,Mathf.PosMod(phase,Mathf.Tau),-Direction);
        }
    }

    private void Movement(Node2D center)
    {
        var train=Group(center);
        train.Name="Escapement";
        var gears=new List<ShaderMaterial>();
        void Mount(Wheel gear,float patina,int spokes)
        {
            var size=gear.Teeth*Wheel.Pitch*2.72f;
            var m=new ShaderMaterial{Shader=escapement.Value.Shader};
            m.SetShaderParameter("teeth",(float)gear.Teeth);
            m.SetShaderParameter("spokes",(float)spokes);
            m.SetShaderParameter("direction",(float)gear.Direction);
            m.SetShaderParameter("offset",gear.Phase);
            m.SetShaderParameter("patina",patina);
            var cog=new ColorRect{Size=new(size,size),Material=m,
                Position=gear.Center-new Vector2(size,size)*.5f,MouseFilter=Control.MouseFilterEnum.Ignore};
            gears.Add(m);
            train.AddChild(cog);
        }

        // All eighteen wheels sit *inside* the open chapter ring. The small
        // slotted drums (zero spokes) interrupt the larger pierced wheels.
        var main=new Wheel(new(-48,-53),48,0,1);
        var east=main.Engage(40,24);
        var south=main.Engage(36,94);
        var crown=main.Engage(20,304);
        var west=south.Engage(16,210);
        var foot=south.Engage(24,56);
        var returnWheel=east.Engage(20,111);
        Mount(main,.20f,5);
        Mount(east,.65f,4);
        Mount(south,.28f,6);
        Mount(main.Engage(28,171),.55f,5);
        Mount(main.Engage(24,262),.41f,4);
        Mount(east.Engage(32,283),.12f,5);
        Mount(east.Engage(24,50),.38f,6);
        Mount(south.Engage(20,155),.48f,4);
        Mount(foot,.26f,0);
        Mount(crown,.79f,0);
        Mount(east.Engage(24,-15),.66f,5);
        Mount(west,.39f,0);
        Mount(returnWheel,.49f,5);
        Mount(main.Engage(16,220),.73f,0);
        Mount(returnWheel.Engage(20,52),.32f,4);
        Mount(west.Engage(14,170),.13f,4);
        Mount(crown.Engage(14,-62),.53f,4);
        Mount(foot.Engage(16,162),.57f,5);

        // LCM of the tooth counts. The loop closes at the same spoke angles.
        train.CreateTween().SetLoops().TweenMethod(Callable.From<float>(phase=>{
            float drive=phase+(hand?.Rotation??0)*3;
            foreach(var m in gears)m.SetShaderParameter("drive",drive);
        }),0f,10080f*Mathf.Tau,3600.0);
    }
}
