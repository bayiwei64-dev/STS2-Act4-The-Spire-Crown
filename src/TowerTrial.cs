using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;

namespace HeartLab;

public sealed class TowerDominion : DominionModel { }

// Training and the custom fourth act share this encounter. It is never rolled
// in the ordinary boss pool.
public sealed partial class TowerTrial : EncounterModel
{
    public override string BossNodePath => "res://images/ui/run_history/ancient";
    public override RoomType RoomType => RoomType.Boss;
    public override DominionModel GetDominion() => ModelDb.Dominion<TowerDominion>();
    public override bool ShouldGiveRewards => false;
    public override IEnumerable<MonsterModel> AllPossibleMonsters => [ModelDb.Monster<TowerKeeper>()];
    internal BackgroundAssets[] Rooms { get; private set; } = [];
    public override IEnumerable<string> ExtraAssetPaths => Rooms.SelectMany(r => r.AssetPaths)
        .Append(NHyperbeamVfx.scenePath).Append(NHyperbeamImpactVfx.scenePath);

    static partial void SelectTestRoute(ref TowerRoute route);

    private static string Scene(Chamber room) => room switch
    {
        Chamber.Guardian => "ceremonial_beast_boss",
        Chamber.Hexaghost => "the_insatiable_boss",
        Chamber.Slime => "vantom_boss",
        Chamber.Automaton => "test_subject_boss",
        Chamber.Collector => "the_kin_boss",
        Chamber.Champ => "kaiser_crab_boss",
        Chamber.Awakened => "knowledge_demon_boss",
        Chamber.Twins => "queen_boss",
        Chamber.Clock => "glory",
        _ => "the_architect_event_encounter"
    };

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var state=MegaCrit.Sts2.Core.Runs.RunManager.Instance.DebugOnlyGetState();
        var index=state?.CurrentActIndex==3
            ? new MegaCrit.Sts2.Core.Random.Rng(state.Rng.Seed,"HeartLab.tower").NextInt(27)
            : Random.Shared.Next(27);
        var route=TowerRoute.FromIndex(index);
        SelectTestRoute(ref route);
        Rooms = [new(Scene(Chamber.Summit),Rng), new(Scene(route.First),Rng),
                 new(Scene(route.Second),Rng), new(Scene(route.Third),Rng)];
        // EncounterModel's built-in custom background option requires an asset
        // folder named after this mod's ID. Bind the game's existing scene instead.
        AccessTools.Field(typeof(EncounterModel), "_backgroundAssets").SetValue(this, Rooms[0]);
        var keeper=(TowerKeeper)ModelDb.Monster<TowerKeeper>().ToMutable();
        keeper.Prepare(route,state?.Rng.Seed ?? 0);
        return [(keeper, null)];
    }

}

internal static class PracticeTrials
{
    internal static void Install(Harmony harmony)
    {
        SealedGate.Install(harmony);
        harmony.Patch(AccessTools.Method(typeof(LocManager), "SetLanguageInternal"),
            postfix: new HarmonyMethod(typeof(PracticeTrials), nameof(Localize)));
        harmony.Patch(AccessTools.Method(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals)),
            prefix: new HarmonyMethod(typeof(GateArt), nameof(GateArt.CreateVisuals)));
        if (LocManager.Instance != null) Localize(LocManager.Instance);
    }

    private static void Localize(LocManager __instance)
    {
        __instance.GetTable("ascension").MergeWith(new()
        {
            ["DREAD.TOWER.description"]=Words.Pick("每当门被击破时，将[blue]1[/blue]张[gold]晕眩[/gold]放入你的弃牌堆。",
                "Whenever the door breaks, add [blue]1[/blue] [gold]Dazed[/gold] to your discard pile.")
        });
        string key = ModelDb.GetId<TowerTrial>().Entry;
        __instance.GetTable("encounters").MergeWith(new()
        {
            [key+".title"] = Words.Architect,
            [key+".loss"] = Words.Pick("建筑师重新翻开了手中的书。","The Architect returns to his book.")
        });
        string monster = ModelDb.GetId<TowerKeeper>().Entry;
        var names = new Dictionary<string,string>
        {
            [monster+".name"] = Words.Architect,
            [monster+".collector"] = Words.Pick("你是我的了！","You're mine!"),
            [monster+".moves."+TowerKeeper.Open+".title"] = Words.Pick("重构空间","Reshape"),
            [monster+".moves."+TowerKeeper.Slam+".title"] = Words.Pick("重击","Slam"),
            [monster+".moves."+TowerKeeper.Volley+".title"] = Words.Pick("连击","Barrage"),
            [monster+".moves."+TowerKeeper.Build+".title"] = Words.Pick("强化","Fortify"),
            [monster+".moves.STUNNED.title"] = Words.Pick("击晕","Stunned")
        };
        __instance.GetTable("monsters").MergeWith(names);
        ReshapeIntent.Localize(__instance);
        GateTrial.Localize(__instance);
    }
}
