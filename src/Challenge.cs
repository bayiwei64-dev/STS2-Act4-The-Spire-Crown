using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Map;

namespace HeartLab;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    public static void Initialize()
    {
        var harmony = new Harmony("local.heartlab");
        harmony.Patch(AccessTools.Method(typeof(NMainMenu), nameof(NMainMenu._Ready)),
            postfix: new HarmonyMethod(typeof(Entry), nameof(OnMenu)));
        PracticeTrials.Install(harmony);
        Summit.Install(harmony);
        Practice.Install(harmony);
        SummitMusic.Install(harmony);
        GD.Print("[HeartLab] Ready");
    }

    private static void OnMenu(NMainMenu __instance)
    {
        CrownTelemetry.Register();
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree()) return;
            try { new Picker(__instance).Attach(); }
            catch (Exception e) { GD.PushError($"[HeartLab] Menu: {e}"); }
        }).CallDeferred();
    }
}

internal sealed record Challenge(RunHistory History, RunHistoryPlayer Source,
    CharacterModel Character, int Hp, int MaxHp, int Gold)
{
    // Match by player ID, not party position: multiplayer histories can reorder the players.
    internal static PlayerMapPointHistoryEntry FinalStats(RunHistory history, RunHistoryPlayer player) =>
        history.MapPointHistory.SelectMany(act=>act).SelectMany(entry=>entry.PlayerStats)
            .LastOrDefault(stats=>stats.PlayerId==player.Id && stats.MaxHp>0)
            ?? throw new InvalidDataException(Words.Pick("这局没有可还原的终局状态。","This run has no final stats."));

    // Pick the ordinary boss explicitly: SpireHeart also registers a Dread encounter.
    internal static EncounterModel? FindHeart()
    {
        return ModelDb.All.OfType<EncounterModel>().FirstOrDefault(e =>
            e.GetType().FullName == "SpireHeart.CorruptHeartBossEncounter" &&
            e.RoomType == RoomType.Boss &&
            e.AllPossibleMonsters.Any(m => m.GetType().FullName == "SpireHeart.TheCorruptHeart"));
    }

    internal static Challenge Read(Win win)
    {
        var history = win.Load();
        var source = history.Players[win.PlayerIndex];
        var hero = Require<CharacterModel>(source.Character);
        foreach (var c in source.Deck)
        {
            Require<CardModel>(c.Id);
            if (c.Enchantment != null) Require<EnchantmentModel>(c.Enchantment.Id);
        }
        foreach (var r in source.Relics) Require<RelicModel>(r.Id);
        foreach (var p in source.Potions) Require<PotionModel>(p.Id);
        var final = FinalStats(history,source);
        return new(history,source,hero,Math.Clamp(final.CurrentHp,1,final.MaxHp),final.MaxHp,final.CurrentGold);
    }

    private static T Require<T>(ModelId? id) where T : AbstractModel =>
        id == null || ModelDb.GetByIdOrNull<T>(id) is not { } model ||
            id.Entry.StartsWith("DEPRECATED", StringComparison.Ordinal)
        ? throw new InvalidDataException(Words.Pick($"缺少内容：{id}。请检查版本或启用对应模组。",$"Missing: {id}. Check the game version or enable the required mod.")) : model;

    internal async Task Start(EncounterModel target, bool fullHealth)
    {
        var manager = RunManager.Instance;
        var game = NGame.Instance;
        if (game?.MainMenu == null || manager.IsInProgress || Practice.SessionActive)
            throw new InvalidOperationException(Words.Pick("请先返回主菜单。","Return to the main menu first."));
        try
        {
            var unlocks=SaveManager.Instance.GenerateUnlockStateFromProgress();
            Practice.Begin(this,target,fullHealth);
            NAudioManager.Instance?.StopMusic();
            var player = Player.CreateForNewRun(Character,
                unlocks, 1UL);
            // SpireHeart injects a hidden map controller. It has no relic bar node
            // for RelicCmd.Remove to remove, and no role in a standalone fight.
            var controller = player.Relics.FirstOrDefault(r =>
                r.GetType().FullName == "SpireHeart.SpireHeartControllerRelic");
            if (controller != null) player.RemoveRelicInternal(controller, silent: true);
            var mode=History.GameMode==GameMode.Dread ? GameMode.Dread : GameMode.Standard;
            // Optional chapters need not define a default for every slot.
            var state = await game.StartNewSingleplayerRun(player, false,
                [ModelDb.Act<Overgrowth>(),ModelDb.Act<Hive>(),ModelDb.Act<Glory>()],
                [], History.Seed, mode, false, History.Ascension);
            if (!Practice.RunActive || manager.ShouldSave || state.AscensionLevel != History.Ascension)
                throw new InvalidOperationException(Words.Pick("未能建立同进阶的无存档训练场。","Could not start a rematch at this Ascension level."));
            manager.CombatReplayWriter.IsEnabled = false;
            await Restore(player, fullHealth);
            if (mode==GameMode.Dread)
            {
                // Use the tower's dominion, not the bootstrap act's. Dread removes
                // it on entering the matching boss, exactly as in a full run.
                state.Act.GetRoomsDebug().Boss=ModelDb.Encounter<TowerTrial>();
                state.SetDominion(state.Act.BossEncounter.GetDominion());
            }
            await manager.EnterMapCoordDebug(state.Map.BossMapPoint.coord,target.RoomType,
                target.RoomType==RoomType.Elite ? MapPointType.Elite : MapPointType.Boss,target.ToMutable());
            if (state.CurrentRoom is not CombatRoom room || room.Encounter.Id != target.Id)
                throw new InvalidOperationException(Words.Pick($"训练场未能进入 {target.Id.Entry}，请检查模组版本。",$"Could not enter {target.Id.Entry}. Check the mod version."));
            GD.Print($"[HeartLab] {target.Id.Entry}, A{state.AscensionLevel}, {Character.Id.Entry}, " +
                $"deck={player.Deck.Cards.Count}, relics={player.Relics.Count}, save={manager.ShouldSave}");
        }
        catch (Exception ex)
        {
            GD.PushError($"[HeartLab] {ex}");
            if (game.MainMenu == null) await game.ReturnToMainMenu();
            else if (manager.IsInProgress) manager.CleanUp();
            Practice.Clear();
            throw;
        }
    }

    private async Task Restore(Player player, bool fullHealth)
    {
        // Remove the starter and ascension inventory before adding history items.
        foreach (var r in player.Relics.ToList()) await RelicCmd.Remove(r);
        foreach (var p in player.Potions.ToList()) player.DiscardPotionInternal(p);
        await CardPileCmd.RemoveFromDeck(player.Deck.Cards.ToList());
        foreach (var c in Source.Deck)
            player.Deck.AddInternal(player.RunState.LoadCard(c,player));
        // Don't reacquire relics: a pickup may open reward screens and reset charges.
        foreach (var saved in Source.Relics)
        {
            var relic = RelicModel.FromSerializable(saved);
            player.AddRelicInternal(relic);
            var bar = NRun.Instance!.GlobalUi.RelicInventory;
            if (bar.RelicNodes.Any(node => node.Relic.Model == relic))
                bar.AnimateRelic(relic);
        }
        var slots = Math.Max(Source.MaxPotionSlotCount, Source.Potions.Select(p=>p.SlotIndex+1).DefaultIfEmpty().Max());
        int delta = slots - player.MaxPotionCount;
        if (delta > 0) player.AddToMaxPotionCount(delta);
        if (delta < 0) player.SubtractFromMaxPotionCount(-delta);
        foreach (var p in Source.Potions) player.AddPotionInternal(PotionModel.FromSerializable(p), p.SlotIndex);

        player.Gold = Gold;
        player.Creature.SetMaxHpInternal(MaxHp);
        player.Creature.SetCurrentHpInternal(fullHealth ? MaxHp : Hp);
        if (player.Creature.IsAlive && !player.IsActiveForHooks) player.ActivateHooks();
        if (!player.Deck.Cards.Select(c => (c.Id,c.CurrentUpgradeLevel,c.Enchantment?.Id))
                     .SequenceEqual(Source.Deck.Select(c => (c.Id!,c.CurrentUpgradeLevel,c.Enchantment?.Id))) ||
            !player.Relics.Select(r=>r.Id).SequenceEqual(Source.Relics.Select(r=>r.Id)) ||
            player.Potions.Count()!=Source.Potions.Count() ||
            Source.Potions.Any(p=>player.GetPotionAtSlotIndex(p.SlotIndex)?.Id!=p.Id))
            throw new InvalidDataException(Words.Pick("牌组、遗物或药水与战绩不符。","Deck, relics or potions do not match the run."));
    }
}
