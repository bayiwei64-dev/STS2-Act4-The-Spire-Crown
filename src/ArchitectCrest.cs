using Godot;

namespace HeartLab;

// One white ink plate. NBossMapPoint handles the visited / unvisited tints.
internal static class ArchitectCrest
{
    private static readonly Lazy<ImageTexture> face=new(()=>Render(false));
    private static readonly Lazy<ImageTexture> border=new(()=>Render(true));
    internal static Texture2D Face=>face.Value;

    private static ImageTexture Render(bool outline)
    {
        using var stream=typeof(ArchitectCrest).Assembly.GetManifestResourceStream("HeartLab.ArchitectMap")!;
        using var reader=new StreamReader(stream);
        string ink=reader.ReadToEnd();
        if(outline) ink=ink.Replace("<g fill=", "<g stroke=\"#fff\" stroke-width=\"13\" stroke-linejoin=\"round\" fill=");
        using var bitmap=new Image();
        if(bitmap.LoadSvgFromString(ink)!=Error.Ok) throw new InvalidDataException(Words.Pick("无法读取建筑师地图图标。","Failed to load the Architect map icon."));
        bitmap.GenerateMipmaps();
        var texture=ImageTexture.CreateFromImage(bitmap);
        texture.ResourceName=outline?"ArchitectOutline":"Architect";
        return texture;
    }

    internal static void Bind(Node node,string iconPath,string outlinePath)
    {
        var icon=node.GetNode<TextureRect>(iconPath);
        var edge=node.GetNode<TextureRect>(outlinePath);
        icon.ExpandMode=edge.ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize;
        icon.StretchMode=edge.StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered;
        icon.TextureFilter=edge.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        icon.Texture=Face;
        edge.Texture=border.Value;
    }
}
