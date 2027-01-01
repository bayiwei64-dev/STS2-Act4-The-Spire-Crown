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
    internal const int ShellDamage=4, BurnsPerAttack=2, SlimesPerWave=5;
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
    private Chamber current, spare;
    private bool attacked;
    public Chamber Room => phase==Phase.Active ? current : Chamber.Summit;
    public Chamber Backdrop=>current;
    public bool LocalClock=>MegaCrit.Sts2.Core.Context.LocalContext.NetId is {} id && HasClock(id);
    public bool Rotates => Bar<Bars && !Broken;
    public bool Charged {get;private set;}
    private readonly HashSet<ulong> spent=[];
    private bool clockArmed;
    public bool HasClock(ulong id)=>clockArmed && !spent.Contains(id) && !Expired(id);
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
    public int SlamDamage => Hammer + (Charged ? CopperBonus : 0);
    public int Pulse => Room==Chamber.Heart ? 2 : 0;

    public bool Shatter()
    {
        if (Bar==Bars || Broken) return false;
        phase=Phase.Broken;
        attacked=Charged=clockArmed=false;
        spare=default;
        RoomStrength=0;
        DazeNext=false;
        return true;
    }

    public void Attacked(bool hammer)
    {
        if(hammer) Charged=false;
        attacked=Rotates && phase==Phase.Active;
    }

    // Draw a pair without replacement from the two rooms other than the current one.
    public bool Rotate(MegaCrit.Sts2.Core.Random.Rng random)
    {
        if(!attacked || Broken)return false;
        attacked=false;
        if(spare!=default) { current=spare; spare=default; }
        else
        {
            var first=Chamber.Guardian+3*(Bar-1);
            var a=first+(current-first+1)%3;
            var b=first+(current-first+2)%3;
            (current,spare)=random.NextInt(2)==0?(a,b):(b,a);
        }
        phase=Phase.Rebuilt;
        return true;
    }

    public void Rebuild()
    {
        if (!NeedsRebuild) throw new InvalidOperationException("Room already rebuilt");
        if (Broken) Bar++;
        current=Route[Bar];
        phase=Phase.Rebuilt;
        clocks.Clear();
        spent.Clear();
    }

    public bool BeginPlayerTurn()
    {
        foreach(var (id,count) in clocks)
            if(count==ClockLimit){clocks.Remove(id);spent.Add(id);}
        if (phase!=Phase.Rebuilt) return false;
        phase=Phase.Active;
        if(current==Chamber.Automaton)Charged=true;
        if(current==Chamber.Champ)RoomStrength+=RoomGain;
        if(current==Chamber.Clock){clockArmed=true;spent.Clear();}
        DazeNext=Room==Chamber.Twins;
        return true;
    }

    public bool CountCard(ulong id)
    {
        if (!HasClock(id)) return false;
        return (clocks[id]=ClockFor(id)+1)==ClockLimit;
    }

    public bool TwinsAttack()
    {
        if (Room!=Chamber.Twins || Broken) return false;
        DazeNext=!DazeNext;
        return !DazeNext;
    }
}
