using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using static HeartLab.TowerProgress;

namespace HeartLab;

public sealed class TowerKeeper : MonsterModel
{
    internal const string Open="RECONSTRUCT", Slam="HAMMER", Volley="VOLLEY", Build="REBUILD";

    public override int MinInitialHp => LifeForBar(1);
    public override int MaxInitialHp => MinInitialHp;
    public override bool HasDeathSfx => false;
    public override bool ShouldShowInCompendium => false;
    protected override string VisualsPath => SceneHelper.GetScenePath("creature_visuals/architect");
    public override CreatureAnimator GenerateAnimator(MegaSprite controller) =>
        ModelDb.Monster<Architect>().GenerateAnimator(controller);

    internal TowerProgress Progress { get; private set; } = null!;
    private MegaCrit.Sts2.Core.Random.Rng rooms=null!;
    internal void Prepare(TowerRoute route,ulong seed=0)
    {
        Progress=new TowerProgress(route);
        rooms=new(seed,"HeartLab.roomPairs");
    }
    private MoveState[] attacks=[];
    private void UpdateRotationIntent()
    {
        foreach(var move in attacks)
        {
            if((move.Intents.Count>1)==Progress.Rotates)continue;
            AbstractIntent[] intents=Progress.Rotates?[move.Intents[0],new ReshapeIntent()]:[move.Intents[0]];
            HarmonyLib.AccessTools.PropertySetter(typeof(MoveState),nameof(MoveState.Intents)).Invoke(move,[intents]);
        }
    }
    private TowerDisplay? display;
    private HashSet<CardPlay>? reflected;
    private HashSet<CardPlay>? lastTicks;

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        await PowerCmd.Apply<ArtifactPower>(new ThrowingPlayerChoiceContext(), Creature, 1, Creature, null);
        if (NCombatRoom.Instance is { } room && CombatState.Encounter is TowerTrial encounter)
        {
            SummitMusic.EnterBoss();
            display = new TowerDisplay(this, room, encounter.Rooms);
        }
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        // The opening gesture and reconstruction are one animation at turn change.
        MoveState hammer = new(Slam, _ => Strike(true), new SingleAttackIntent(() => Progress?.SlamDamage ?? Hammer));
        MoveState multi = new(Volley, _ => Strike(false), new MultiAttackIntent(Bolt, Hits));
        MoveState? grow = null;
        grow = new(Build, BeginPair, new BuffIntent());
        MoveState open = new(Open, BeginPair, new ReshapeIntent(true));
        attacks=[hammer,multi];
        UpdateRotationIntent();

        // The game seeds each monster identically on all clients. Roll once
        // per pair, never on an intent preview, room change or stun recovery.
        async Task BeginPair(IReadOnlyList<Creature> targets)
        {
            var lead=NextMove;
            if(lead==grow) await Strengthen(targets);
            var (first,second)=Rng.NextInt(2)==0 ? (hammer,multi) : (multi,hammer);
            lead.FollowUpState=first;
            first.FollowUpState=second;
            second.FollowUpState=grow;
        }
        return new MonsterMoveStateMachine([open, hammer, multi, grow], open);
    }

    private async Task Strengthen(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        bool casting=display?.BeginStrengthen()==true;
        async Task Grant<T>(int amount) where T:PowerModel
        {
            int before=Creature.GetPowerAmount<T>();
            var power=await PowerCmd.Apply<T>(ctx,Creature,amount,Creature,null,silent:casting);
            if(casting && power!=null && Creature.IsAlive)
                ArchitectSurge.ShowGain(power,Creature.GetPowerAmount<T>()-before);
        }
        if(casting)await Cmd.CustomScaledWait(.16f,.24f);
        await Grant<StrengthPower>(TowerProgress.Growth);
        if(casting)await Cmd.CustomScaledWait(.30f,.32f);
        await Grant<ArtifactPower>(1);
        if(casting)await Cmd.CustomScaledWait(.40f,.54f);
    }

    private async Task Strike(bool hammer)
    {
        var p=Progress;
        bool copper=hammer && p.Charged;
        var attack = DamageCmd.Attack(hammer ? p.SlamDamage : Bolt).FromMonster(this)
            .WithHitCount(hammer ? 1 : Hits)
            .OnlyPlayAnimOnce().WithAttackerAnim("Attack", .5f);
        if(copper && display!=null && FocusTarget() is {} target)
        {
            display.Beat();
            attack.BeforeDamage(async ()=>{
                await display.Hyperbeam(target);
                display.Impact(true);
            });
        }
        else
            attack.WithAttackerFx(sfx: "event:/sfx/enemy/enemy_attacks/architect/architect_ending_attack")
                .WithHitFx("vfx/vfx_attack_lightning")
                .BeforeDamage(()=>{
                    display?.Impact(hammer);
                    return Task.CompletedTask;
                });
        await attack.Execute(null);
        if (!Creature.IsAlive) return;
        // A beam already fired is still parried if Thorns shattered its room.
        if (copper && attack.Results.SelectMany(r=>r).Any(hit=>hit.WasFullyBlocked && hit.Receiver.IsPlayer))
            await CreatureCmd.Stun(Creature, NextMove.FollowUpState!.Id);

        // Only an intact room can generate new statuses. Count attack actions, not hits.
        if (p.Broken) return;
        p.Attacked(hammer);
        if(p.Room==Chamber.Slime) await Scatter<Slimed>(SlimesPerWave);
        if (p.Room==Chamber.Hexaghost) await Scatter<Burn>(BurnsPerAttack);
        if (p.Room==Chamber.Awakened) await Scatter<MegaCrit.Sts2.Core.Models.Cards.Void>(1, PileType.Draw);
        if (p.Room==Chamber.Twins)
        {
            if(p.TwinsAttack())await Scatter<Dazed>(DazedPerAttack);
            display?.Refresh();
        }
    }

    private Creature? FocusTarget() =>
        CombatState.PlayerCreatures.FirstOrDefault(c=>c.IsAlive && LocalContext.IsMe(c.Player))
        ?? CombatState.PlayerCreatures.FirstOrDefault(c=>c.IsAlive);

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        // Remember the play even if it breaks this room, including nested plays.
        if (!Progress.Broken && Progress.Room==Chamber.Guardian && cardPlay.Card.Type==CardType.Attack)
            (reflected ??= []).Add(cardPlay);
        if (Progress.HasClock(cardPlay.Player.NetId))
        {
            bool expires=Progress.CountCard(cardPlay.Player.NetId);
            if(expires)(lastTicks??=[]).Add(cardPlay);
            if(LocalContext.IsMe(cardPlay.Player))
            {
                display?.Refresh();
                if(expires)display?.Beat();
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int damage = reflected?.Remove(cardPlay)==true ? ShellDamage : Progress.Pulse;
        if (damage==0 || !Creature.IsAlive || !cardPlay.Player.Creature.IsAlive) return;
        display?.Beat();
        await CreatureCmd.Damage(choiceContext, cardPlay.Player.Creature, damage, ValueProp.Unpowered,
            null, null, null);
    }

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        !Progress.Expired(card.Owner.NetId);

    public override Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (lastTicks?.Remove(cardPlay)==true)
        {
            var player=cardPlay.Player;
            if (player.Creature.IsAlive && CombatManager.Instance.IsPartOfPlayerTurn(player))
            {
                if(LocalContext.IsMe(player))display?.TimeWarp();
                PlayerCmd.EndTurn(player, canBackOut:false);
            }
        }
        return Task.CompletedTask;
    }

    // Ordinary lethal damage and Doom executions use the same single-use lock.
    // Repeated attempts to execute a broken bar must not advance the route.
    public override bool ShouldDie(Creature creature) => creature!=Creature || Progress.Bar==Bars;
    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature!=Creature) return;
        bool first=Progress.Shatter();
        creature.SetCurrentHpInternal(1);
        if(!first)return;
        UpdateRotationIntent();
        if(display==null)return;
        display.Shatter();
        if (CombatState.CurrentSide==CombatSide.Player &&
            NCombatRoom.Instance?.GetCreatureNode(creature) is {} actor)
            await actor.UpdateIntent(CombatState.PlayerCreatures);
        await Cmd.CustomScaledWait(.12f,.20f);
    }

    public override decimal ModifyHpLostAfterOstyLate(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        if(target!=Creature)return amount;
        if(Progress.Broken)return 0;
        return Progress.Invincible is int left ? Math.Min(amount,left) : amount;
    }

    // Only charge actual HP loss. Intent previews, block and prevented damage
    // never spend the allowance. Doom executes via ShouldDie, not damage.
    public override Task AfterCurrentHpChanged(Creature creature,decimal delta)
    {
        if(creature==Creature && delta<0 && Progress.Invincible is >0)
        {
            Progress.SpendLimit((int)-delta);
            if(creature.IsAlive)display?.RefreshLimit();
        }
        return Task.CompletedTask;
    }

    // Damage previews also call ModifyHpLost. Trigger the ricochet only on
    // a real hit and leave the lockout and the combat queue untouched.
    public override Task BeforeDamageReceived(PlayerChoiceContext choiceContext,Creature target,decimal amount,
        ValueProp props,Creature? dealer,CardModel? cardSource)
    {
        if(target==Creature && amount>0 && (Progress.Broken || Progress.Invincible==0))display?.Deflect();
        return Task.CompletedTask;
    }

    // Room strength doesn't interact with Artifact or erase independent Strength debuffs.
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        dealer==Creature && props.IsPoweredAttack() ? Progress.RoomStrength : 0;

    public override async Task AfterSideTurnEndLate(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side!=CombatSide.Enemy || !Creature.IsAlive || !participants.Contains(Creature)) return;
        // Poison, retaliation and Doom may shatter the room on the Architect's
        // own turn. Finish the move and its end effects before opening a bar.
        if (Progress.Broken)
        {
            await RebuildRoom();
            return;
        }
        if(Progress.Rotate(rooms) && display!=null)await display.Rotate();
    }

    private int Scaled(int amount)=>(int)Creature.ScaleHpForMultiplayer(amount,CombatState.Encounter,
        CombatState.Players.Count,CombatState.RunState.CurrentActIndex);

    private void ResetHeartLimit()
    {
        Progress.ResetLimit(Scaled(HeartLimit));
        display?.RefreshLimit();
    }

    private void HalveDebuffs()
    {
        // Integer division truncates toward zero: 5 -> 3, -5 -> -3.
        static int Half(int amount) => amount - amount / 2;
        static int StrengthAfter(int amount) => amount < 0 ? Half(amount) : amount;

        // Wail and Shackles already reduced the displayed Strength. Their
        // counters are pending refunds, not a second Strength penalty. Adjust
        // each refund by the difference between the two rounded totals so
        // the original permanent Strength (also halved if negative) survives.
        int strength=Creature.GetPowerAmount<StrengthPower>();
        foreach (var power in Creature.Powers.ToArray())
        {
            if (power.StackType!=PowerStackType.Counter || power.TypeForCurrentAmount!=PowerType.Debuff)
                continue;
            int remaining=Half(power.Amount);
            if (power is TemporaryStrengthPower)
            {
                int restored=strength+power.Amount;
                remaining=StrengthAfter(restored)-StrengthAfter(strength);
                strength=restored;
            }
            // Update the existing power in place. Reapplying it would run
            // Artifact and temporary Strength hooks again.
            if (remaining==power.Amount) continue;
            if (remaining==0) power.RemoveInternal();
            else power.SetAmount(remaining,silent:true);
        }
    }

    private async Task RebuildRoom()
    {
        var p=Progress;
        if (p.Broken && display!=null) await display.WaitForDebris();
        if (!Creature.IsAlive) return;
        p.Rebuild();
        UpdateRotationIntent();
        bool final=p.Bar==Bars;
        var timing=display!=null ? RoomTiming.Arrival(final) : default;
        float land=final ? RoomTiming.Surge : RoomTiming.Floor;
        display?.Shift(timing);
        if (!timing.Skip) await Cmd.Wait(timing.Seconds(land));
        if (!Creature.IsAlive) return;
        // The opening changes scenery only. Pay for a broken bar exactly once,
        // before poison and the announced attack, never on room activation.
        if (p.Bar>1)
        {
            var life=Scaled(LifeForBar(p.Bar));
            if (Creature.MaxHp!=life) Creature.SetMaxHpInternal(life);
            Creature.SetCurrentHpInternal(life);
            HalveDebuffs();
            if(final)ResetHeartLimit();
            if (display!=null && NCombatRoom.Instance?.GetCreatureNode(Creature) is {} actor)
                await actor.UpdateIntent(CombatState.PlayerCreatures);
        }
        display?.Land();
        if (!timing.Skip) await Cmd.Wait(timing.Seconds(timing.Length-land));
    }

    public override async Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!Creature.IsAlive) return;
        var p=Progress;
        if (side==CombatSide.Enemy)
        {
            if (!participants.Contains(Creature)) return;
            if (p.NeedsRebuild) await RebuildRoom();
            else if (p.Bar==Bars) ResetHeartLimit();
            return;
        }
        if (side!=CombatSide.Player) return;
        bool activated=p.BeginPlayerTurn();
        display?.Refresh();
        if (!activated) return;
        display?.Activate();
        if(display!=null && NCombatRoom.Instance?.GetCreatureNode(Creature) is {} actor)
            await actor.UpdateIntent(CombatState.PlayerCreatures);
        if (p.Room==Chamber.Collector)
        {
            var targets=combatState.PlayerCreatures.Where(c=>c.IsAlive).ToArray();
            if (display!=null && FocusTarget() is {} player)
                await display.CollectorEntrance(player);
            display?.Beat();
            await PowerCmd.Apply<WeakPower>(choiceContext, targets, 1, Creature, null);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, targets, 1, Creature, null);
            await PowerCmd.Apply<FrailPower>(choiceContext, targets, 1, Creature, null);
        }
    }

    private async Task Scatter<T>(int count, PileType pile=PileType.Discard) where T:CardModel
    {
        display?.Beat();
        foreach (var player in CombatState.Players.Where(p=>p.Creature.IsAlive))
        {
            var cards=Enumerable.Range(0,count).Select(_=>CombatState.CreateCard<T>(player)).ToArray();
            var results=await CardPileCmd.AddGeneratedCardsToCombat(cards,pile,null,
                pile==PileType.Draw ? CardPilePosition.Random : CardPilePosition.Bottom);
            foreach (var result in results)
            {
                CardCmd.PreviewCardPileAdd(result, .7f);
                if(result.success && LocalContext.IsMine(result.cardAdded))
                    display?.TrackPreview(result.cardAdded);
            }
        }
    }
}
