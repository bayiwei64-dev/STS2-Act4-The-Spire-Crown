namespace HeartLab;

internal enum Chamber
{
    Summit, Guardian, Hexaghost, Slime, Automaton, Collector, Champ, Awakened, Twins, Clock, Heart
}

// One independent choice per act. Keep this roll separate from the player's draw RNG.
internal readonly record struct TowerRoute(Chamber First, Chamber Second, Chamber Third)
{
    public static TowerRoute FromIndex(int i)
    {
        if (i is < 0 or >= 27) throw new ArgumentOutOfRangeException(nameof(i));
        return new(Chamber.Guardian + i/9, Chamber.Automaton + i/3%3, Chamber.Awakened + i%3);
    }

    public Chamber this[int bar] => bar switch
    {
        1 => First, 2 => Second, 3 => Third, 4 => Chamber.Heart,
        _ => throw new ArgumentOutOfRangeException(nameof(bar))
    };
}

// The physical backdrop and the room's combat rules have separate start times.
// Shattering a room can change damage, but never rerolls the announced move.
internal sealed class TowerProgress(TowerRoute route)
{
    internal const int Bars=4, Growth=4, RoomGain=3, ClockLimit=12;
    internal const int Hammer=40, CopperBonus=30, Bolt=4, Hits=8;
    internal const int DazedPerAttack=3, HeartLimit=200;
    internal const int ShellDamage=4, BurnsPerAttack=2, SlimesPerWave=5, SlimeInterval=3;
    internal static int LifeForBar(int bar) => bar switch
    {
        1 => 100,
        2 or 3 => 200,
        4 => 400,
        _ => throw new ArgumentOutOfRangeException(nameof(bar))
    };

    public TowerRoute Route { get; } = route;
    public int Bar { get; private set; } = 1;
    private enum Phase { Opening, Broken, Rebuilt, Active }
    private Phase phase;
    public Chamber Room => phase==Phase.Active ? Route[Bar] : Chamber.Summit;
    public bool Broken => phase==Phase.Broken;
    public bool NeedsRebuild => phase is Phase.Opening or Phase.Broken;
    public int RoomStrength { get; private set; }
    // This belongs to the last life bar, including damage during the
    // rebuilding turn. The room's Beat still waits for player activation.
    public int? Invincible { get; private set; }
    public void ResetLimit(int limit) => Invincible=limit;
    public void SpendLimit(int lost) => Invincible=Math.Max(0,Invincible!.Value-lost);
    private readonly Dictionary<ulong,int> clocks=new();
    public int ClockFor(ulong id)=>clocks.GetValueOrDefault(id);
    public bool Expired(ulong id)=>ClockFor(id)==ClockLimit;
    // The icon is local. Combat rules always use the actual card owner's ID.
    public int Clock => MegaCrit.Sts2.Core.Context.LocalContext.NetId is {} id ? ClockFor(id) : 0;
    public bool DazeNext { get; private set; }
    public int SlamDamage => Hammer + (Room==Chamber.Automaton ? CopperBonus : 0);
    public int Pulse => Room==Chamber.Heart ? 2 : 0;
    public int SlimeCountdown { get; private set; }

    public bool Shatter()
    {
        if (Bar==Bars || Broken) return false;
        phase=Phase.Broken;
        RoomStrength=SlimeCountdown=0;
        DazeNext=false;
        return true;
    }

    // Only completed enemy turns in an already active room advance its timer.
    public bool EnemyTurnEnded()
    {
        if (Room==Chamber.Champ) RoomStrength+=RoomGain;
        if (Room!=Chamber.Slime || --SlimeCountdown>0) return false;
        SlimeCountdown=SlimeInterval;
        return true;
    }

    public void Rebuild()
    {
        if (!NeedsRebuild) throw new InvalidOperationException("Room already rebuilt");
        if (Broken) Bar++;
        phase=Phase.Rebuilt;
        clocks.Clear();
    }

    public bool BeginPlayerTurn()
    {
        foreach(var (id,count) in clocks)
            if(count==ClockLimit) clocks.Remove(id);
        if (phase!=Phase.Rebuilt) return false;
        phase=Phase.Active;
        SlimeCountdown=Room==Chamber.Slime ? 1 : 0;
        DazeNext=Room==Chamber.Twins;
        return true;
    }

    public bool CountCard(ulong id)
    {
        if (Broken || Room!=Chamber.Clock || Expired(id)) return false;
        return (clocks[id]=ClockFor(id)+1)==ClockLimit;
    }

    public bool TwinsAttack()
    {
        if (Room!=Chamber.Twins || Broken) return false;
        DazeNext=!DazeNext;
        return !DazeNext;
    }
}
