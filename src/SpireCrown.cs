using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace HeartLab;

// An independent act in the registry and in saves. Only the environment
// assets are shared with Glory; this is not a vanilla roll candidate.
public sealed class SpireCrown : ActModel
{
    private static Glory Art => ModelDb.Act<Glory>();
    public override int Index => 3;
    public override bool IsDefault => false;
    public override bool IsUnlocked(UnlockState state) => true;
    protected override int BaseNumberOfRooms => 4;
    public override Color MapTraveledColor => Art.MapTraveledColor;
    public override Color MapUntraveledColor => Art.MapUntraveledColor;
    public override Color MapBgColor => Art.MapBgColor;
    public override string[] BgMusicOptions => Art.BgMusicOptions;
    public override string[] MusicBankPaths => Art.MusicBankPaths;
    public override string AmbientSfx => Art.AmbientSfx;
    public override string ChestOpenSfx => Art.ChestOpenSfx;
    public override string ChestSpineResourcePath => Art.ChestSpineResourcePath;
    public override string ChestSpineSkinNameNormal => Art.ChestSpineSkinNameNormal;
    public override string ChestSpineSkinNameStroke => Art.ChestSpineSkinNameStroke;
    public override IEnumerable<EncounterModel> BossDiscoveryOrder => [ModelDb.Encounter<TowerTrial>()];
    public override IEnumerable<AncientEventModel> AllAncients => [];
    public override IEnumerable<EventModel> AllEvents => [];
    public override IEnumerable<AncientEventModel> GetUnlockedAncients(UnlockState state) => [];
    public override IEnumerable<EncounterModel> GenerateAllEncounters() =>
        [ModelDb.Encounter<GateTrial>(),ModelDb.Encounter<TowerTrial>()];
    protected override void ApplyActDiscoveryOrderModifications(UnlockState state) { }
    public override MapPointTypeCounts GetMapPointTypes(Rng mapRng) => Art.GetMapPointTypes(mapRng);
}

internal static class ActFork
{
    private static Func<Task>? showArchitect;
    private static Action<bool>? skipNext;
    internal static bool Registered => showArchitect!=null;

    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.PropertyGetter(typeof(ActModel),"FilePathIdentifier"),
            postfix:new HarmonyMethod(typeof(ActFork),nameof(Background)));
        h.Patch(AccessTools.Method(typeof(ActModel),"GenerateRooms",
            [typeof(Rng),typeof(UnlockState),typeof(bool),typeof(bool)]),
            prefix:new HarmonyMethod(typeof(ActFork),nameof(Rooms)));
        // Wait until all mods have initialized, regardless of manifest order.
        h.Patch(AccessTools.Method(typeof(ModelDb),nameof(ModelDb.InitIds)),
            postfix:new HarmonyMethod(typeof(ActFork),nameof(Register)));
        h.Patch(AccessTools.Method(typeof(RunManager),nameof(RunManager.EnterAct)),
            prefix:new HarmonyMethod(typeof(ActFork),nameof(Rematch)){before=["ActLikeIt2"]});
        h.Patch(AccessTools.Method(typeof(RunManager),nameof(RunManager.EnterAct)),
            prefix:new HarmonyMethod(typeof(ActFork),nameof(EnterChosen)){after=["ActLikeIt2"]});
    }

    private static void Background(ActModel __instance,ref string __result)
    {
        if(__instance is SpireCrown)__result="glory";
    }

    private static bool Rooms(ActModel __instance)
    {
        if(__instance is not SpireCrown)return true;
        Summit.SetRooms(__instance,Summit.State!.Act);
        return false;
    }

    private static void Register()
    {
        var api=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="ActLikeIt2");
        if(api==null || !Harmony.HasAnyPatches("ActLikeIt2"))return;
        var registration=api.GetType("ActLikeIt2.ActRegistration");
        var registry=api.GetType("ActLikeIt2.ActRegistry");
        var gate=api.GetType("ActLikeIt2.Runtime.ActSelectionGate");
        var fork=api.GetType("ActLikeIt2.Patches.EnterActForkPatch");
        if(registration==null || registry==null || gate==null || fork==null)return;
        var enter=AccessTools.Method(fork,"EnterArchitectVictory")?.CreateDelegate<Func<Task>>();
        var skip=AccessTools.PropertySetter(gate,"SkipNextFork")?.CreateDelegate<Action<bool>>();
        var register=registry.GetMethod("Register",[registration]);
        if(enter==null || skip==null || register==null)return;
        var option=Activator.CreateInstance(registration)!;
        void Set(string name,object value)=>registration.GetProperty(name)!.SetValue(option,value);
        Set("CanonicalAct",ModelDb.Act<SpireCrown>());
        Set("ActNumber",4);
        Set("IsAvailable",(Func<IRunState,bool>)(run=>run is RunState state &&
            state.RunModels.OfType<KeyJourney>().Any(keys=>keys.Complete)));
        Set("OptionDescription",new LocString("acts","HEARTLAB_SUMMIT.description"));
        register.Invoke(null,[option]);
        skipNext=skip;
        showArchitect=enter;
    }

    private static void Rematch(int currentActIndex)
    {
        if(currentActIndex==0 && Practice.RunActive)skipNext?.Invoke(true);
    }

    // The framework first opens its normal shared vote, then calls EnterAct
    // again with the selected model installed. Only that call gets the story.
    private static bool EnterChosen(int currentActIndex,ref Task __result)
    {
        if(showArchitect==null || currentActIndex!=3 ||
            Summit.State is not {CurrentActIndex:2,Acts.Count:4} state ||
            state.Acts[3] is not SpireCrown || state.CurrentRoom?.IsVictoryRoom==true)return true;
        __result=showArchitect();
        return false;
    }

    internal static Task EnterMap()
    {
        // Already voted. The framework consumes the flag synchronously in
        // EnterAct's prefix. Never leave it set for another chapter or run.
        skipNext?.Invoke(true);
        try { return RunManager.Instance.EnterAct(3); }
        finally { skipNext?.Invoke(false); }
    }
}
