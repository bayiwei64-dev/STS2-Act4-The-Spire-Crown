using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;

namespace HeartLab;

// File numbers in the four supplied PNGs. Only rebuilding a gate advances
// the phase; the monster's turns and any additional stuns do not.
internal enum GateForm { Door=1, Eye=2, Mouth=3, Hand=4 }

public sealed class GateTrial : EncounterModel
{
    public override RoomType RoomType => RoomType.Elite;
    public override bool ShouldGiveRewards =>
        MegaCrit.Sts2.Core.Runs.RunManager.Instance.DebugOnlyGetState() is {CurrentActIndex:3,Act.BossEncounter:TowerTrial};
    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<SealedGate>(), ModelDb.Monster<TrialDoormaker>()];
    public override IEnumerable<string> ExtraAssetPaths => ModelDb.Monster<TrialDoormaker>().AssetPaths;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        AccessTools.Field(typeof(EncounterModel), "_backgroundAssets")
            .SetValue(this, new BackgroundAssets("glory", Rng));
        return [(ModelDb.Monster<SealedGate>().ToMutable(), null)];
    }

    internal static void Localize(LocManager loc)
    {
        string key=ModelDb.GetId<GateTrial>().Entry;
        string gate=ModelDb.GetId<SealedGate>().Entry;
        string body=ModelDb.GetId<TrialDoormaker>().Entry;
        string draw=ModelDb.GetId<GateDrawReductionPower>().Entry;
        loc.GetTable("powers").MergeWith(new()
        {
            [draw+".title"]=Words.Pick("抽牌减少","Draw Reduction"),
            [draw+".description"]=Words.Pick("接下来[blue]{Amount}[/blue]回合，回合开始时少抽[blue]1[/blue]张牌。",
                "At the start of your next {Amount:plural:turn|[blue]{}[/blue] turns}, draw [blue]1[/blue] fewer card.")
        });
        loc.GetTable("encounters").MergeWith(new()
        {
            [key+".title"]=Words.Doormaker, [key+".loss"]=Words.Pick("门扉在你面前重新合拢。","The door slams shut before you.")
        });
        loc.GetTable("monsters").MergeWith(new()
        {
            [gate+".name"]=Words.Pick("门扉","The Door"), [body+".name"]=Words.Doormaker,
            [gate+".moves."+SealedGate.Slam+".title"]=Words.Pick("轰然开启","Burst Open"),
            [gate+".moves."+SealedGate.Double+".title"]=Words.Pick("砰然关门","Slam Shut"),
            [gate+".moves."+SealedGate.Forge+".title"]=Words.Pick("加固","Reinforce"),
            [body+".moves."+TrialDoormaker.Beam+".title"]=Words.Pick("射线","Void Beam"),
            [body+".moves."+TrialDoormaker.Retreat+".title"]=Words.Pick("退回门后","Retreat"),
            [gate+".moves.STUNNED.title"]=Words.Pick("晕眩","Stunned"),
            [body+".moves.STUNNED.title"]=Words.Pick("晕眩","Stunned")
        });
    }
}

// The counter is a duration on the player, independent of which gate is alive.
public sealed class GateDrawReductionPower : PowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player==Owner.Player ? Math.Max(0,count-1) : count;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player!=Owner.Player) return;
        Flash();
        await PowerCmd.Decrement(this);
    }
}

// Only one target participates at a time. HP and strength belong to each
// creature; debuffs follow the exposed target, never the hidden one.
public abstract class GateUnit : MonsterModel
{
    public override bool HasDeathSfx => false;
    public override bool ShouldShowInCompendium => false;
    public override bool ShouldFadeAfterDeath => false;
    public override float DeathAnimLengthOverride => .28f;
    public override IEnumerable<string> AssetPaths => base.AssetPaths.Where(p => p != VisualsPath);
    internal int Rebuilds { get; set; }
    internal abstract GateForm Form { get; }
    internal Vector2? SpawnAt { get; set; }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if (Creature.GetCreatureNode() is { } actor)
        {
            if (SpawnAt is { } at) actor.Position = at;
            GateArt.Arrive(this, actor);
        }
    }

    protected async Task Strike(int amount, int hits=1, bool beam=false)
    {
        if (Creature.GetCreatureNode() is { } actor) GateArt.Lunge(actor, hits);
        await DamageCmd.Attack(amount).FromMonster(this).WithHitCount(hits)
            .OnlyPlayAnimOnce().WithAttackerAnim("Attack", .28f)
            .WithAttackerFx(sfx:"event:/sfx/enemy/enemy_attacks/punch_construct/punch_construct_attack_"+
                (hits==2 ? "double" : "single"))
            .WithHitFx(beam ? "vfx/vfx_attack_lightning" : "vfx/vfx_attack_blunt").Execute(null);
    }

    protected Task Grow(int strength) => PowerCmd.Apply<StrengthPower>(
        new ThrowingPlayerChoiceContext(), Creature, strength, Creature, null);

    protected void TransferDebuffs(Creature next, bool poisonTick=false)
    {
        // Power owners are immutable. Cloning retains the applier, turn-start
        // amount and duration flags, but clears the old owner and UI listeners.
        // Transfer before spawning: no new application, artifact or relic proc.
        foreach (var power in Creature.Powers.ToArray())
        {
            // Temporary strength is paired with an adjustment on this creature.
            if (power.Type!=PowerType.Debuff || power is TemporaryStrengthPower) continue;
            int amount=power.Amount;
            if (poisonTick && power is PoisonPower) amount--;
            power.RemoveInternal();
            if (amount>0)
                ((PowerModel)power.MutableClone()).ApplyInternal(next,amount,silent:true);
        }
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature==Creature && delta<0 && creature.IsAlive && creature.GetCreatureNode() is { } actor)
            GateArt.Hit(actor);
        return Task.CompletedTask;
    }

    public override Task BeforeDeath(Creature creature)
    {
        if (creature==Creature && creature.GetCreatureNode() is { } actor)
        {
            SpawnAt = actor.Position;
            GateArt.Break(actor, this is SealedGate);
        }
        return Task.CompletedTask;
    }
}

public sealed class SealedGate : GateUnit
{
    internal const string Slam="GATE_SLAM", Double="DOUBLE_KNOCK", Forge="FORGE_LOCK";
    internal const int Life=120, ExtraLife=20, ExtraStrength=4;
    private const int Heavy=21, Knock=20, Temper=24, Growth=4;
    internal Creature? Behind { get; set; }
    internal override GateForm Form => GateForm.Door;
    private bool opened;
    private bool poisonTick;
    public override int MinInitialHp => Life + Rebuilds*ExtraLife;
    public override int MaxInitialHp => MinInitialHp;

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(PoisonPower),nameof(PoisonPower.Trigger)),
            prefix:new HarmonyMethod(typeof(SealedGate),nameof(BeginPoison)),
            postfix:new HarmonyMethod(typeof(SealedGate),nameof(EndPoison)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand),"GetPossibleTargets"),
            postfix:new HarmonyMethod(typeof(SealedGate),nameof(FollowThrough)));
    }

    // The game asks for targets before each hit. Only replace a broken
    // door's fixed target; area and random hits already query the live side.
    private static void FollowThrough(AttackCommand __instance, ref IReadOnlyList<Creature> __result)
    {
        if (__instance.SingleTarget is not { IsDead:true, Monster:SealedGate door } target ||
            !door.opened || __result.Count!=1 || __result[0]!=target ||
            door.Behind is not { Monster:TrialDoormaker maker } body || maker.Rebuilds!=door.Rebuilds ||
            __instance.Attacker?.CombatState is not {} state || !state.Enemies.Contains(body) || !body.IsHittable)
            return;
        __result=[body];
    }

    // Poison.Trigger normally decrements after damage, but skips that step
    // on a kill. Account for precisely that tick, not other lethal hits.
    private static void BeginPoison(PoisonPower __instance)
    {
        if (__instance.Owner.Monster is SealedGate gate) gate.poisonTick=true;
    }

    private static void EndPoison(PoisonPower __instance, ref Task __result)
    {
        if (__instance.Owner.Monster is SealedGate gate) __result=gate.FinishPoison(__result);
    }

    private async Task FinishPoison(Task tick)
    {
        try { await tick; }
        finally { poisonTick=false; }
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        if(Rebuilds==0 && NCombatRoom.Instance is {} room)ClassicRooms.GuardPost(room);
        if (Rebuilds>0) await Grow(Rebuilds*ExtraStrength);
    }

    // Doom removes the gate's node before BeforeDeath can read its position.
    public override void OnDieToDoom()
    {
        if (Creature.GetCreatureNode() is { } actor) SpawnAt=actor.Position;
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState slam=new(Slam, async targets =>
        {
            await Strike(Heavy);
            if (!CombatManager.Instance.IsEnding)
                await PowerCmd.Apply<GateDrawReductionPower>(new ThrowingPlayerChoiceContext(), targets, 2, Creature, null);
        }, new SingleAttackIntent(Heavy), new DebuffIntent());
        MoveState pair=new(Double, _ => Strike(Knock,2), new MultiAttackIntent(Knock,2));
        MoveState forge=new(Forge, async _ =>
        {
            await Strike(Temper);
            if (Creature.IsAlive) await Grow(Growth);
        }, new SingleAttackIntent(Temper), new BuffIntent());
        slam.FollowUpState=pair;
        pair.FollowUpState=forge;
        forge.FollowUpState=slam;
        return new([slam,pair,forge],slam);
    }

    // The gap between a lethal hit (including Doom) and the death hook is
    // not a victory. The hit that broke a gate never spills onto the body.
    public override bool ShouldStopCombatFromEnding() => !opened && Creature.IsDead;
    public override async Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature,
        CardModel? source, bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature!=Creature || wasRemovalPrevented || opened || !CombatState.Players.Any(p=>p.Creature.IsAlive))
            return;
        var body=Behind ?? CombatState.CreateCreature(ModelDb.Monster<TrialDoormaker>().ToMutable(),CombatSide.Enemy,null);
        ((TrialDoormaker)body.Monster!).SpawnAt=SpawnAt;
        TransferDebuffs(body,poisonTick);
        await CreatureCmd.Add(body);
        Behind=body;
        opened=true;
        if (CombatState is CombatState {Dominion:TowerDominion})
            foreach (var player in CombatState.Players.Where(p=>p.Creature.IsAlive))
                await CardPileCmd.AddToCombatAndPreview<Dazed>(player.Creature,PileType.Discard,1,null,CardPilePosition.Bottom);
    }
}

public sealed class TrialDoormaker : GateUnit
{
    internal const string Beam="VOID_BEAM", Retreat="BAR_THE_GATE";
    internal override GateForm Form => GateForm.Eye + Rebuilds%3;
    internal const int Life=280, Growth=8;
    private const int StrikeDamage=36, RetreatDamage=48;
    public override int MinInitialHp => Life;
    public override int MaxInitialHp => Life;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        MoveState stun=new(stunnedMoveId, _ => Task.CompletedTask, new StunIntent())
            { MustPerformOnceBeforeTransitioning=true };
        MoveState beam=new(Beam, _ => Strike(StrikeDamage,beam:true), new SingleAttackIntent(StrikeDamage));
        MoveState retreat=new(Retreat, _ => CloseGate(), new SingleAttackIntent(RetreatDamage),
            new BuffIntent(), new EscapeIntent());
        stun.FollowUpState=beam;
        beam.FollowUpState=retreat;
        retreat.FollowUpState=stun;
        return new([stun,beam,retreat],stun);
    }

    private async Task CloseGate()
    {
        await Strike(RetreatDamage);
        if (Creature.IsDead || CombatManager.Instance.IsEnding) return;
        // Withdrawal is not a death. Settle per-owner arrows and the body's
        // paired Strength changes while their owners are still in combat.
        var context=new ThrowingPlayerChoiceContext();
        foreach(var arrows in Creature.Powers.OfType<ImpaledPower>().ToArray())
        {
            await arrows.DislodgeAllArrows(context,null);
            if (Creature.IsDead || CombatManager.Instance.IsEnding) return;
            await arrows.RemoveIfNoArrows();
        }
        foreach(var effect in Creature.Powers.OfType<TemporaryStrengthPower>().ToArray())
            await effect.AfterSideTurnEnd(context,CombatSide.Enemy,[Creature]);
        if (Creature.IsDead || CombatManager.Instance.IsEnding) return;
        await Grow(Growth);
        if (Creature.IsDead || CombatManager.Instance.IsEnding) return;
        var gate=(SealedGate)ModelDb.Monster<SealedGate>().ToMutable();
        gate.Rebuilds=++Rebuilds;
        gate.Behind=Creature;
        var actor=Creature.GetCreatureNode();
        gate.SpawnAt=actor?.Position;
        if (actor!=null)
        {
            GateArt.Withdraw(actor);
            await Cmd.CustomScaledWait(.14f,.26f);
        }
        var door=CombatState.CreateCreature(gate,CombatSide.Enemy,null);
        TransferDebuffs(door);
        await CreatureCmd.Add(door);
        // Escape would erase the body's powers. Detach from the active list
        // only, so AoE, targeting and hooks cannot reach it through the gate.
        if (actor!=null)
        {
            NCombatRoom.Instance!.RemoveCreatureNode(actor);
            actor.QueueFree();
        }
        CombatManager.Instance.RemoveCreature(Creature);
        CombatState.RemoveCreature(Creature, unattach:false);
    }
}
