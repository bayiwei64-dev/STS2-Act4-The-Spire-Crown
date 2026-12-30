using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

// Resolve on the local client when a table or UI is populated. Model IDs,
// multiplayer actions and saved choices never use translated names.
internal static class Words
{
    // The first SetLanguageInternal runs inside the LocManager constructor,
    // before its singleton is assigned. The game has already resolved the setting.
    internal static bool Chinese =>
        (LocManager.Instance?.Language ?? SaveManager.Instance?.SettingsSave?.Language) is "zhs" or "zht";
    internal static string Pick(string zh, string en) => Chinese ? zh : en;

    internal static string Act => Pick("塔冠","The Spire's Crown");
    internal static string Victory => Pick("塔冠胜利","Act IV Victory");
    internal static string Total => Pick("总分","Total Score");
    internal static string Architect => Pick("建筑师","The Architect");
    internal static string Doormaker => Pick("门扉缔造者","The Doormaker");
    internal static string Rematch => Pick("再战","Rematch");
    internal static string Sapphire => Pick("放弃遗物，取得蓝钥匙","Take the Sapphire Key instead");
}
