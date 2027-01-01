using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace HeartLab;

// Local, transient observations only. Never append to the shared run history,
// synchronize an identifier, consume gameplay RNG or submit another player's deck.
public sealed partial class KeyJourney
{
    private CrownReport? report;

    public override Task BeforeCombatStartLate()
    {
        report=null;
        try
        {
            if(RunState.CurrentRoom is CombatRoom { Encounter: GateTrial or TowerTrial } room &&
               InSummit && !Practice.SessionActive && RunManager.Instance.ShouldSave &&
               RunManager.Instance.NetService.Type!=NetGameType.Replay && CrownTelemetry.Allowed &&
               LocalContext.GetMe(RunState) is {} me)
                report=new CrownReport(room,me,StartsWithKeys);
        }
        catch(Exception e){ CrownTelemetry.Disable(e); }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnStart(CombatSide side,IReadOnlyList<Creature> participants,ICombatState combatState)
    {
        if(side==CombatSide.Player) report?.PlayerTurn();
        return Task.CompletedTask;
    }

    public override Task AfterCurrentHpChanged(Creature creature,decimal delta)
    {
        if(delta<0) report?.LostHp(creature,-delta);
        return Task.CompletedTask;
    }

    public override Task BeforeDeath(Creature creature)
    {
        report?.Lethal(creature);
        return Task.CompletedTask;
    }

    public override Task AfterDiedToDoom(PlayerChoiceContext choiceContext,IReadOnlyList<Creature> creatures)
    {
        report?.DoomExecuted(creatures);
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictoryEarly(CombatRoom room)
    {
        FinishReport(room,true);
        return Task.CompletedTask;
    }

    internal void FinishReport(CombatRoom room,bool won)
    {
        if(report is not {} fight || fight.Room!=room)return;
        report=null;
        try
        {
            if(!RunManager.Instance.IsAbandoned && RunManager.Instance.ShouldSave && CrownTelemetry.Allowed)
                CrownTelemetry.Send(fight.Result(won));
        }
        catch(Exception e){ CrownTelemetry.Disable(e); }
    }
}

internal sealed class CrownReport
{
    internal CombatRoom Room { get; }
    private readonly Creature hero;
    private readonly Creature? enemy;
    private readonly TowerKeeper? tower;
    private readonly Dictionary<string,object?> fields;
    private int turns;
    private decimal lost;
    private readonly Bar[] bars=[new(),new(),new(),new()];
    private Bar? current => tower==null ? null : bars[tower.Progress.Bar-1];
    private Bar? lastLethal;

    private sealed class Bar
    {
        public int Turns, Doom, Poison;
        public decimal Lost;
        public bool Active;
        public string? Finish;
    }

    internal CrownReport(CombatRoom room,Player player,bool autoKeys)
    {
        Room=room;
        hero=player.Creature;
        if(room.Encounter is TowerTrial)
        {
            enemy=room.CombatState.Enemies.Single(c=>c.Monster is TowerKeeper);
            tower=(TowerKeeper)enemy.Monster!;
        }
        var run=player.RunState;
        fields=new()
        {
            ["$process_person_profile"]=false, ["$geoip_disable"]=true, ["$ip"]=null,
            ["mod_version"]=typeof(Entry).Assembly.GetName().Version!.ToString(3),
            ["encounter"]=tower==null ? "gate" : "architect",
            ["character"]=player.Character.Id.Entry, ["party_size"]=run.Players.Count,
            ["ascension"]=run.AscensionLevel, ["mode"]=run.GameMode.ToString(),
            ["starting_keys"]=autoKeys, ["hp_in"]=hero.CurrentHp, ["max_hp"]=hero.MaxHp,
            ["deck"]=player.Deck.Cards.Select(c=>c.Id.Entry).ToArray(),
            ["upgrades"]=player.Deck.Cards.Select(c=>c.CurrentUpgradeLevel).ToArray(),
            ["relics"]=player.Relics.Select(r=>r.Id.Entry).ToArray(),
            ["potions"]=player.Potions.Select(p=>p.Id.Entry).ToArray()
        };
    }

    internal void PlayerTurn()
    {
        turns++;
        if(current is not {} b)return;
        b.Turns++;
        b.Active|=tower!.Progress.Room!=Chamber.Summit;
    }

    internal void LostHp(Creature target,decimal amount)
    {
        if(target!=hero)return;
        lost+=amount;
        if(current is {} b)b.Lost+=amount;
    }

    // BeforeDeath still sees the powers on the final bar. DoomKill confirms
    // the cause *after* Kill; retrying Doom against an already locked bar must
    // not reclassify the hit that broke it.
    internal void Lethal(Creature target)
    {
        if(target!=enemy)return;
        lastLethal=null;
        if(current is not {Finish:null} b || tower!.Progress.Broken)return;
        Snapshot(b,"other");
        lastLethal=b;
    }

    internal void DoomExecuted(IReadOnlyList<Creature> targets)
    {
        if(lastLethal!=null && targets.Contains(enemy!))
        {
            lastLethal.Finish="doom";
            lastLethal=null;
        }
    }

    private void Snapshot(Bar b,string reason)
    {
        b.Finish=reason;
        b.Doom=enemy!.GetPowerAmount<DoomPower>();
        b.Poison=enemy.GetPowerAmount<PoisonPower>();
    }

    internal Dictionary<string,object?> Result(bool won)
    {
        fields["won"]=won;
        fields["turns"]=turns;
        fields["hp_lost"]=lost;
        fields["hp_out"]=hero.CurrentHp;
        if(tower==null)return fields;
        var p=tower.Progress;
        fields["last_bar"]=p.Bar;
        if(!won && current is {Finish:null} last)Snapshot(last,"defeat");
        for(int n=1;n<=p.Bar;n++)
        {
            var b=bars[n-1];
            string key=$"bar{n}_";
            fields[key+"room"]=p.Route[n].ToString();
            fields[key+"active"]=b.Active;
            fields[key+"turns"]=b.Turns;
            fields[key+"hp_lost"]=b.Lost;
            fields[key+"doom"]=b.Doom;
            fields[key+"poison"]=b.Poison;
            fields[key+"finish"]=b.Finish ?? "unknown";
        }
        return fields;
    }
}
