using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HeartLab;

internal static class SignArt
{
    private static readonly Lazy<Dictionary<string,Texture2D>> classic=new(Load);
    private static readonly Dictionary<Sign,Texture2D> symbols=new();

    private static Dictionary<string,Texture2D> Load()
    {
        var art=new Dictionary<string,Texture2D>();
        using var game=ClassicUi.OpenArt();
        foreach(string page in new[]{"powers","vfx"})
        {
            var table=ClassicRooms.ReadAtlas(game.GetEntry($"{page}/{page}.atlas")!);
            foreach(var (key,slice) in table)
                art[key]=ClassicUi.Texture(game.GetEntry($"{page}/{slice.Page}")!,true);
        }
        return art;
    }
    internal static Texture2D? Effect(string key)=>classic.Value.GetValueOrDefault(key);
    internal static Texture2D Icon(Sign kind)
    {
        if(symbols.TryGetValue(kind,out var icon))return icon;
        Texture2D? game=kind switch
        {
            Sign.Ritual=>ModelDb.Power<RitualPower>().Icon,
            Sign.Glass=>GD.Load<Texture2D>("res://images/powers/aeonglass_dominion_power.png"),
            Sign.Pain=>ModelDb.Power<DisintegrationPower>().Icon,
            Sign.Memory=>GD.Load<Texture2D>("res://images/atlases/power_atlas.sprites/no_draw_power.tres"),
            Sign.Ward or Sign.Invincible=>Effect("128/forcefield"),
            Sign.Clock=>Effect("128/time"),
            Sign.Heart=>Effect("128/beat"),
            Sign.Guardian=>Effect("128/sharpHide"),
            Sign.Awakened=>ModelDb.Power<CallOfTheVoidPower>().Icon,
            _=>null
        };
        return symbols[kind]=game??Draw(kind);
    }

    // Small, asymmetric silhouettes. Each has an ink edge, a warm or cool
    // shadow mass, and one clean light plane that reads at 24 screen pixels.
    private static ImageTexture Draw(Sign kind)
    {
        static string Cut(string color,string path,bool outline=false)=>
            $"<path fill='#{color}' d='{path}'"+(outline?" stroke='#1c1324' stroke-width='7' stroke-linejoin='round'":"")+"/>";
        string art=kind switch
        {
            Sign.Hexaghost=>
                Cut("9d4328","M16 31L79 18 96 94 31 112Z",true)+
                Cut("ffbf59","M20 33L66 24 30 49 34 97 26 80Z")+
                Cut("148362","M86 119Q48 117 41 85Q35 64 56 43L55 65Q79 50 69 9Q98 26 91 62L109 42Q124 85 99 106Z",true)+
                Cut("71ff99","M84 115Q41 100 50 73L65 83Q61 68 82 41L85 81 103 64Q101 97 84 115")+
                Cut("fffdbb","M82 111Q60 91 79 77L80 93 91 82Z"),
            Sign.Slime=>
                Cut("54842e","M9 72Q14 20 71 19Q116 16 119 66L107 73 101 102Q85 119 75 98L72 72Q59 61 48 78L41 91Q21 98 19 73Z",true)+
                Cut("a8dc4b","M14 66Q28 9 90 29L110 52Q83 45 88 84Q76 47 42 67L31 78 29 60Z")+
                Cut("effd8f","M31 49Q40 28 70 30L57 41ZM88 91L94 85 92 100 86 99Z"),
            Sign.Automaton=>
                Cut("a25726","M21 105L54 59 31 40 57 9 115 53 89 88 68 71 39 119Z",true)+
                Cut("f8be4a","M37 39L59 14 102 46 85 66ZM59 59L66 66 36 110 29 104Z")+
                Cut("ffefab","M40 37L58 16 96 43 58 30 48 44ZM89 68L109 52 90 82Z")+
                Cut("5dfbfd","M60 46L72 35 81 50 71 59Z",true),
            Sign.Collector=>
                Cut("67358b","M42 111L37 89Q2 80 16 49L8 12 40 31Q62 21 82 30L115 9 107 47Q125 73 92 85L84 110 64 103Z",true)+
                Cut("dca1fd","M28 54Q32 22 82 34L101 48 94 65 79 76 76 96 68 86 60 100 54 80 47 94 43 74Z")+
                Cut("31223e","M30 48L57 59 43 72 31 67ZM68 60L95 47 87 68 74 73Z")+
                Cut("a8ff6d","M36 57L50 61 42 66ZM74 62L88 56 80 67Z"),
            Sign.Champ or Sign.Resolve=>
                Cut("ac3027","M9 67L59 9 109 58 85 58 101 90 64 76 46 112 38 77 18 90 28 61Z",true)+
                Cut("ff8541","M19 58L59 15 100 53 70 43 82 72 59 60 44 90 48 48Z")+
                Cut("ffe496","M25 53L59 18 87 43 58 30Z"),
            Sign.Twins or Sign.Rest=>
                Cut(kind==Sign.Twins?"ffd855":"776790","M8 49L35 8 74 17 83 55 48 88 19 78Z",true)+
                Cut("5a304a","M29 48L42 26 58 32 59 50 43 65Z")+
                Cut(kind==Sign.Twins?"b697ff":"c9bfa8","M57 72L86 37 118 59 110 103 72 113Z",true)+
                Cut("fff3bc","M64 71L87 44 83 78 74 102ZM16 46L35 14 46 16 24 41Z"),
            Sign.Heart=>
                Cut("c12850","M13 60Q-3 5 60 35Q116-3 116 50Q114 76 66 114Z",true)+
                Cut("ffe5c7","M8 61L47 59 59 38 74 78 79 60 119 57 113 68 86 71 70 97 57 58 53 69 14 70Z"),
            Sign.Guardian=>Cut("dda250","M11 89L10 45 40 71 54 11 72 65 111 24 95 94 62 112Z",true)+
                Cut("fff0b4","M53 23L55 89 44 70ZM99 48L76 86 75 69Z"),
            Sign.Clock=>Cut("cc8c3e","M9 63Q14 3 68 10Q125 16 117 71Q108 123 54 116Q10 108 9 63",true)+
                Cut("342442","M23 61Q33 23 64 24Q105 25 102 68Q96 108 60 102Q23 98 23 61")+
                Cut("fff1aa","M53 31L66 32 68 63 90 78 81 85 54 70Z"),
            Sign.Ward or Sign.Invincible=>Cut("4775a6","M15 30L64 10 112 27 96 86 63 117 31 90Z",true)+
                Cut("c6f9fb","M23 35L60 17 61 105 37 84ZM67 20L104 30 64 50Z"),
            _=>throw new InvalidDataException(kind.ToString())
        };
        using var image=new Image();
        var svg="<svg xmlns='http://www.w3.org/2000/svg' width='128' height='128' viewBox='0 0 128 128'>"+art+"</svg>";
        if(image.LoadSvgFromString(svg)!=Error.Ok)throw new InvalidDataException(kind.ToString());
        image.GenerateMipmaps();
        var result=ImageTexture.CreateFromImage(image);
        result.ResourceName="HeartLab"+kind;
        return result;
    }
}
