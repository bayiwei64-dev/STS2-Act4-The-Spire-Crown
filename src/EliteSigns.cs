using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HeartLab;

internal static class EliteSigns
{
    // Only the two instances created for this elite have different terms.
    // Do not call OnChosen: Amnesia also removes energy, and Disintegration
    // ticks at the end of a turn instead of before the draw.
    private static readonly ConditionalWeakTable<CardModel,LocString> prices=new();

    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.PropertyGetter(typeof(CardModel),nameof(CardModel.Description)),
            postfix:new HarmonyMethod(typeof(EliteSigns),nameof(PriceText)));
        h.Patch(AccessTools.PropertyGetter(typeof(PowerModel),nameof(PowerModel.Icon)),
            prefix:new HarmonyMethod(typeof(EliteSigns),nameof(PowerIcon)));
        h.Patch(AccessTools.PropertyGetter(typeof(PowerModel),nameof(PowerModel.BigIcon)),
            prefix:new HarmonyMethod(typeof(CombatSigns),nameof(CombatSigns.Art)));
        CombatSigns.Install(h);
    }

    internal static async Task<bool?> ChoosePrice(PlayerChoiceContext ctx,ICombatState state,Player hero)
    {
        var pain=state.CreateCard<Disintegration>(hero);
        var memory=state.CreateCard<Amnesia>(hero);
        pain.DynamicVars["DisintegrationPower"].BaseValue=2;
        prices.Add(pain,new LocString("cards","HEARTLAB_PAIN.description"));
        prices.Add(memory,new LocString("cards","HEARTLAB_MEMORY.description"));
        var choice=await CardSelectCmd.FromChooseACardScreen(ctx,[pain,memory],hero);
        return choice==null ? null : choice==pain;
    }

    private static void PriceText(CardModel __instance,ref LocString __result)
    {
        if (__instance is Disintegration or Amnesia && prices.TryGetValue(__instance,out var description))
            __result=description;
    }

    internal static bool PowerIcon(PowerModel __instance,ref Texture2D __result)
    {
        if(__instance is GateDrawReductionPower)
        {
            __result=ModelDb.Power<MindRotPower>().Icon;
            return false;
        }
        if(__instance is CombatSignPower)return CombatSigns.Art(__instance,ref __result);
        if(__instance is not (LagavulinMatriarchDominionPower or ExplosivePower or YouAreMinePower)
            || Summit.Current?.Active==null || ResourceLoader.Exists(__instance.PackedIconPath))return true;
        __result=GD.Load<Texture2D>(__instance.ResolvedBigIconPath);
        return false;
    }
}
