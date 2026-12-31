using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace HeartLab;

internal enum Blessing
{
    Ritual, Kin, Ink, Matriarch, Fish, Giant, Crab, Knowledge, Sand, Subject, Queen, Glass
}

// Scoped to a single run. The game records localized option IDs in
// each node's choice list and persists them in both the checkpoint and history.
// No extra relics, shared global flags or parallel save files.
public sealed partial class KeyJourney : RunModel
{
    internal const string Red="HEARTLAB_RECALL", Green="HEARTLAB_EMERALD", Blue="HEARTLAB_SAPPHIRE";
    internal MapPoint? Marked { get; private set; }
    internal Blessing? Active { get; private set; }
    private CombatRoom? emeraldFight;
    private Blessing selected;
    private Dictionary<ulong,bool>? prices;
    private bool ritualStarted;
    internal bool TakingBlue {get;set;}
    internal ulong? BluePayer {get;set;}
    internal SapphireChoice? PersonalChest {get;set;}
    internal TaskCompletionSource<bool>? RecallRequest {get;set;}
    internal bool Ending {get;set;}
    internal Task<SummitDoor?>? Door {get;set;}
    internal bool InSummit => RunState.CurrentActIndex==3 && Summit.IsFourth(RunState.Act);
    internal bool Party => RunState.Players.Count>1;
    internal bool StartsWithKeys {get;set;}
    internal bool Has(string key) => (StartsWithKeys && key is Red or Green or Blue) ||
        RunState.MapPointHistory.SelectMany(a=>a)
        .Any(n=>n.PlayerStats.Any(s=>s.RestSiteChoices.Contains(key)));
    internal bool Complete => Has(Red) && Has(Green) && Has(Blue);
    internal void Grant(string key,Player? taker=null)
    {
        if (Has(key)) return;
        // Green is a team reward. Use the same slot on all clients when there is no payer.
        RunState.CurrentMapPointHistoryEntry!.GetEntry((taker??RunState.Players[0]).NetId).RestSiteChoices.Add(key);
        if (key==Green)
        {
            TraceEmerald($"granted at {RunState.CurrentMapCoord}");
            Marked=null;
            MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.FindChild("HeartLabEmeraldFire",true,false)?.QueueFree();
        }
        SummitUi.Refresh(this,key);
    }

    internal static (MapPoint?,Blessing) Roll(ActMap map,ActModel act,ulong seed,int index,HashSet<MapCoord>? reachable=null)
    {
        if(index is <0 or >=3) return default;
        // A replacement chapter still needs a reachable Emerald Key. Use
        // the same tier's pool when there is no matching vanilla boss.
        int start=act switch {Overgrowth=>0,Underdocks=>3,Hive=>6,Glory=>9,_=>index switch {0=>0,1=>6,_=>9}};
        reachable??=Reachable(map,map.StartingMapPoint);
        var points=map.GetAllMapPoints().Where(p=>p.PointType==MapPointType.Elite && reachable.Contains(p.coord))
            .OrderBy(p=>p.coord.row).ThenBy(p=>p.coord.col).ToArray();
        if(points.Length==0) return default;
        var rng=new Rng(seed,"HeartLab.emerald."+index);
        return (points[rng.NextInt(points.Length)],(Blessing)(start+rng.NextInt(3)));
    }

    public override Task AfterMapGenerated(ActMap map,int actIndex)
    {
        // RunManager has not assigned the map yet. Other mods can still swap rooms.
        pendingMap=map;
        Marked=null;
        if (actIndex>=3)
        {
            if(!InSummit)SummitUi.Refresh(this);
        }
        return Task.CompletedTask;
    }

    public override bool TryModifyRestSiteOptions(Player player,ICollection<RestSiteOption> options)
    {
        if (RunState.CurrentActIndex>=3 || Has(Red)) return false;
        options.Add(new RecallKey(player));
        return true;
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        SummitUi.Refresh(this);
        TakingBlue=false;
        BluePayer=null;
        PersonalChest=null;
        RecallRequest?.TrySetResult(false);
        RecallRequest=null;
        prices=null;
        ritualStarted=false;
        Active=null;
        emeraldFight=null;
        RefreshEmerald();
        if(Marked!=null && RunState.CurrentMapCoord==Marked.coord)
            TraceEmerald($"entered {Marked.coord}: {room.RoomType}");
        if (Marked==null || RunState.CurrentMapCoord!=Marked.coord || Has(Green) ||
            room is not CombatRoom {RoomType:RoomType.Elite, IsPreFinished:false} battle) return;
        emeraldFight=battle;
        // Dread already applies the act boss's dominion to this elite.
        if (RunState.GameMode==GameMode.Dread) return;
        Active=selected;
        var enemies=battle.CombatState.Enemies.ToList();
        var ctx=new ThrowingPlayerChoiceContext();
        var heroes=RunState.Players.Select(p=>p.Creature).Where(c=>c.IsAlive).ToArray();
        switch(selected)
        {
            case Blessing.Kin:
                await PowerCmd.Apply<WeakPower>(ctx,heroes,2,null,null);
                await PowerCmd.Apply<FrailPower>(ctx,heroes,2,null,null);
                break;
            case Blessing.Ink: await PowerCmd.Apply<SlipperyPower>(ctx,enemies,2,null,null); break;
            case Blessing.Matriarch: await PowerCmd.Apply<LagavulinMatriarchDominionPower>(ctx,heroes,1,null,null); break;
            case Blessing.Giant: await PowerCmd.Apply<ExplosivePower>(ctx,enemies,enemies.Count>1?3:7,null,null); break;
            case Blessing.Crab: await PowerCmd.Apply<PlatingPower>(ctx,enemies,4,null,null); break;
            case Blessing.Subject: await PowerCmd.Apply<StrengthPower>(ctx,enemies,2,null,null); break;
            case Blessing.Queen: await PowerCmd.Apply<YouAreMinePower>(ctx,heroes,2,null,null); break;
        }
    }

    public override async Task BeforeCombatStart()
    {
        if(Active is not (Blessing.Fish or Blessing.Sand))return;
        foreach(var player in RunState.Players.Where(p=>p.Creature.IsAlive))
        {
            if(Active==Blessing.Fish)
                await CardPileCmd.AddToCombatAndPreview<Beckon>(player.Creature,PileType.Draw,1,null,CardPilePosition.Random);
            else
                await CardPileCmd.AddToCombatAndPreview<FranticEscape>(player.Creature,PileType.Draw,1,null,CardPilePosition.Random);
        }
    }

    // Like a cultist, skip the first strength tick. Applied on the player's
    // second turn so the first bonus is earned at the end of enemy turn two.
    public override async Task BeforeHandDraw(Player player,PlayerChoiceContext choiceContext,ICombatState combatState)
    {
        if (Active==null || !player.Creature.IsAlive) return;
        int turn=player.PlayerCombatState!.TurnNumber;
        if(Active==Blessing.Ritual && !ritualStarted && turn==1)
            foreach(var enemy in combatState.Enemies) CombatSigns.Show(enemy,Sign.Ritual);
        if (Active==Blessing.Ritual && !ritualStarted && turn==2)
        {
            ritualStarted=true;
            foreach(var enemy in combatState.Enemies) CombatSigns.Remove(enemy,Sign.Ritual);
            await PowerCmd.Apply<RitualPower>(choiceContext,combatState.Enemies.ToArray(),1,null,null);
        }
        if (Active==Blessing.Glass)
        {
            if(turn==1) CombatSigns.Show(player.Creature,Sign.Glass);
            if(turn%2==1)
            {
                CombatSigns.Trigger(player.Creature,Sign.Glass);
                var add=await CardPileCmd.AddGeneratedCardToCombat(combatState.CreateCard<Wither>(player),PileType.Draw,null,CardPilePosition.Top);
                CardCmd.PreviewCardPileAdd(add,.7f);
            }
        }
        if (Active!=Blessing.Knowledge) return;
        if (turn==1)
        {
            if(await EliteSigns.ChoosePrice(choiceContext,combatState,player) is not bool damage)return;
            (prices??=[])[player.NetId]=damage;
            CombatSigns.Show(player.Creature,damage?Sign.Pain:Sign.Memory,2);
        }
        if (prices?.GetValueOrDefault(player.NetId)==true)
        {
            CombatSigns.Trigger(player.Creature,Sign.Pain);
            VfxCmd.PlayOnCreatureCenter(player.Creature,"vfx/vfx_attack_blunt");
            await CreatureCmd.Damage(choiceContext,player.Creature,2,ValueProp.Unpowered,null,null,null);
        }
    }

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext,Player player)
    {
        if (prices!=null && prices.TryGetValue(player.NetId,out var damage) && !damage)
        {
            prices.Remove(player.NetId);
            CombatSigns.Remove(player.Creature,Sign.Memory);
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyHandDraw(Player player,decimal count) =>
        prices!=null && prices.TryGetValue(player.NetId,out var damage) && !damage &&
        player.PlayerCombatState?.TurnNumber==1 ? Math.Max(0,count-2) : count;

    public override Task AfterCreatureAddedToCombat(Creature creature)
    {
        if(Active==Blessing.Ritual && creature.IsEnemy)
        {
            if(ritualStarted)
                return PowerCmd.Apply<RitualPower>(new ThrowingPlayerChoiceContext(),creature,1,null,null);
            CombatSigns.Show(creature,Sign.Ritual);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (room==emeraldFight && Marked!=null && Marked.coord==RunState.CurrentMapCoord && !Has(Green))
            Grant(Green);
        emeraldFight=null;
        Active=null;
        prices=null;
        return Task.CompletedTask;
    }
}

internal sealed class RecallKey(Player player) : RestSiteOption(player)
{
    internal const string IconResource="res://images/ui/rest_site/option_kindle.png";
    public override string OptionId => KeyJourney.Red;
    public override bool IsEnabled => Summit.Current?.Has(KeyJourney.Red)!=true;
    public override IEnumerable<string> AssetPaths => [IconResource];
    public override Task<bool> OnSelect() => Task.FromResult(Summit.Current is {InSummit:false} keys && !keys.Has(KeyJourney.Red));
    public override Task DoLocalPostSelectVfx(CancellationToken ct=default)
    {
        if(Summit.Current is {Party:false} keys) SummitUi.Refresh(keys,KeyJourney.Red);
        return Task.CompletedTask;
    }
}
