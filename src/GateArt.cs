using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HeartLab;

// Keep the four supplied images intact, including the soft floor shadows.
// Native combat markers handle targeting, health, intents, hit sparks and arrows.
internal static class GateArt
{
    private static readonly Dictionary<GateForm,ImageTexture> textures=new();
    private static ImageTexture TextureFor(GateForm form)
    {
        if (textures.TryGetValue(form,out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
        string resource=$"HeartLab.door_maker_placeholder_{(int)form}.png";
        using var stream=typeof(GateArt).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException(Words.Pick($"找不到门扉立绘：{resource}",$"Missing Doormaker art: {resource}"));
        using var buffer=new MemoryStream();
        stream.CopyTo(buffer);
        using var image=new Image();
        if (image.LoadPngFromBuffer(buffer.ToArray())!=Error.Ok)
            throw new InvalidDataException(Words.Pick($"无法读取门扉立绘：{resource}",$"Failed to load Doormaker art: {resource}"));
        image.GenerateMipmaps();
        var texture=ImageTexture.CreateFromImage(image);
        texture.ResourceName=form.ToString();
        return textures[form]=texture;
    }

    internal static bool CreateVisuals(MonsterModel __instance, ref NCreatureVisuals __result)
    {
        if (__instance is not GateUnit unit) return true;
        bool door=unit.Form==GateForm.Door;
        var group=new NCreatureVisuals { Name="Doormaker" };
        void Add(Node child, string name)
        {
            child.Name=name;
            group.AddChild(child);
            child.Owner=group;
            child.UniqueNameInOwner=true;
        }
        var texture=TextureFor(unit.Form);
        // The door has a deep transparent gap below the levitating stones.
        float scale=door ? .29f : .224f;
        var sprite=new Sprite2D {
            Texture=texture,
            TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            Scale=Vector2.One*scale, Position=new(door?9:0,-texture.GetHeight()*scale/2)
        };
        Add(sprite,"Visuals");
        float w=door ? 275 : 362;
        Add(new Control { Size=new(w,420), Position=new(-w/2,-420),
            MouseFilter=Control.MouseFilterEnum.Ignore },"Bounds");
        Add(new Marker2D { Position=new(0,-479) },"IntentPos");
        Add(new Marker2D { Position=new(0,door ? -256 : -222) },"CenterPos");
        __result=group;
        return false;
    }

    internal static void Arrive(GateUnit unit, NCreature actor)
    {
        var body=actor.Body;
        var tween=body.CreateTween().SetParallel();
        bool gate=unit is SealedGate;
        tween.TweenProperty(body,"scale",body.Scale,.34).From(body.Scale*(gate?1.2f:.55f))
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(body,"modulate",Colors.White,.31).From(new Color(1.6f,1.25f,.62f,0));
        var drift=body.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        drift.TweenProperty(body,"position:y",body.Position.Y-9,1.45);
        drift.TweenProperty(body,"position:y",body.Position.Y,1.45);
    }

    internal static void Lunge(NCreature actor, int hits)
    {
        var body=actor.Body;
        var tween=body.CreateTween();
        float x=body.Position.X;
        tween.TweenProperty(body,"position:x",x+22,.14);
        for (int i=0;i<hits;i++)
        {
            tween.TweenProperty(body,"position:x",-82f,.12).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tween.TweenProperty(body,"position:x",x,.21).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }
    }

    internal static void Hit(NCreature actor)
    {
        var glow=actor.Body.CreateTween();
        glow.TweenProperty(actor.Body,"self_modulate",Colors.White,.17).From(new Color(1.65f,1.25f,1));
        glow.Parallel().TweenProperty(actor.Body,"rotation",0f,.18).From(.046f);
    }

    internal static void Withdraw(NCreature actor)
    {
        var pull=actor.Body.CreateTween().SetParallel();
        pull.TweenProperty(actor.Body,"scale",actor.Body.Scale*.34f,.24);
        pull.TweenProperty(actor.Body,"modulate:a",0f,.24);
    }

    internal static void Break(NCreature actor, bool gate)
    {
        if (!gate) { Withdraw(actor); return; }
        // The ring of stones flies outwards as the new form opens behind it.
        var body=actor.Body;
        var toss=body.CreateTween().SetParallel();
        toss.TweenProperty(body,"scale",body.Scale*1.68f,.28).SetTrans(Tween.TransitionType.Quad);
        toss.TweenProperty(body,"rotation",.22f,.28);
        toss.TweenProperty(body,"modulate:a",0f,.23).SetDelay(.04);
    }
}
