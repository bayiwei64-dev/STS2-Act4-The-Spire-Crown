using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

public sealed partial class KeyJourney
{
    private ActMap? pendingMap;
    private int markedAct=-1;
    private MapCoord? lastOrigin;
    private bool missed;
    private (MapCoord? coord,Blessing blessing)? restored;

    internal static void InstallEmerald(Harmony h)
    {
        var type=typeof(KeyJourney);
        h.Patch(AccessTools.PropertySetter(typeof(RunState),nameof(RunState.Map)),
            postfix:new HarmonyMethod(type,nameof(MapAssigned)){priority=Priority.Last});
        // Validate before movement, not just when a local player opens the map.
        foreach(string name in new[]{nameof(RunManager.InvokeMapChanged),nameof(RunManager.EnterMapCoord)})
            h.Patch(AccessTools.Method(typeof(RunManager),name),prefix:new HarmonyMethod(type,nameof(BeforeTravel)));
        h.Patch(AccessTools.Method(typeof(RunManager),nameof(RunManager.ToSave)),
            postfix:new HarmonyMethod(type,nameof(SaveTarget)));
    }

    private static void MapAssigned(RunState __instance)
    {
        if(__instance.Map is NullActMap || __instance.RunModels==null)return;
        var keys=__instance.RunModels.OfType<KeyJourney>().FirstOrDefault();
        if(keys?.RunState==__instance)keys.RefreshEmerald(assigned:true);
    }

    private static void BeforeTravel()=>Summit.Current?.RefreshEmerald();

    private void TraceEmerald(string message)=>
        Godot.GD.Print($"[HeartLab] Emerald act={RunState.CurrentActIndex+1} {message}");

    private static HashSet<MapCoord> Reachable(ActMap map,MapPoint origin)
    {
        var seen=new HashSet<MapCoord>();
        var todo=new Stack<MapPoint>();
        todo.Push(origin);
        if(origin==map.StartingMapPoint)
            foreach(var point in map.startMapPoints)todo.Push(point);
        while(todo.TryPop(out var point))
            if(seen.Add(point.coord))
                foreach(var child in point.Children)todo.Push(child);
        return seen;
    }

    internal void RefreshEmerald(bool assigned=false)
    {
        var state=RunState;
        int act=state.CurrentActIndex;
        var map=state.Map;
        if(act is <0 or >=3 || map is null or NullActMap || Has(Green) || emeraldFight!=null)return;
        // A setter prefix can replace the entire map, not just its point types.
        if(!assigned && pendingMap!=null && map!=pendingMap)return;
        var origin=state.CurrentMapCoord is {} at ? map.GetPoint(at) : map.StartingMapPoint;
        if(origin==null)return;
        if(markedAct!=act || pendingMap!=null)
        {
            pendingMap=null;
            markedAct=act;
            lastOrigin=null;
            missed=false;
            if(restored is {} saved)
            {
                restored=null;
                Marked=saved.coord is {} coord ? map.GetPoint(coord) : null;
                selected=saved.blessing;
                missed=saved.coord==null;
            }
            else (Marked,selected)=Roll(map,state.Act,state.Rng.Seed,act);
            TraceEmerald($"map ready: {Marked?.coord.ToString() ?? "no reachable elite"}");
        }

        var previous=Marked?.coord;
        var live=previous is {} old ? map.GetPoint(old) : null;
        var path=Reachable(map,origin);
        // If the player chose a different branch, the original target stays
        // where it was. Losing that point later must not give a second chance.
        if(lastOrigin!=origin.coord && previous is {} target && !path.Contains(target))
            missed=true;
        lastOrigin=origin.coord;
        if(live?.PointType==MapPointType.Elite && (missed || path.Contains(live.coord)))
        {
            Marked=live;
            return;
        }
        Marked=null;
        if(!missed)
        {
            path.Remove(origin.coord);
            path.ExceptWith(state.VisitedMapCoords);
            var replacement=Roll(map,state.Act,state.Rng.Seed,act,path);
            Marked=replacement.Item1;
            if(previous==null)selected=replacement.Item2;
        }
        if(previous!=Marked?.coord)
            TraceEmerald($"target {previous} became {live?.PointType.ToString() ?? "absent"}; new target={Marked?.coord.ToString() ?? "none"}");
    }

    // An event can also remove an unrelated elite, changing the result of a
    // fresh roll on load. Store only deviations, in the synchronized checkpoint
    // copy of the same choice list used by the keys, never in live statistics.
    private const string TargetTag="HEARTLAB_EMERALD_TARGET:";
    private static readonly Func<object,object> CopyEntry=AccessTools.Method(typeof(object),"MemberwiseClone")
        .CreateDelegate<Func<object,object>>();

    private static MapPointHistoryEntry WithChoices(MapPointHistoryEntry node,List<string> choices)
    {
        var copy=(MapPointHistoryEntry)CopyEntry(node);
        var stats=(PlayerMapPointHistoryEntry)CopyEntry(node.PlayerStats[0]);
        stats.RestSiteChoices=choices;
        copy.PlayerStats=[..node.PlayerStats];
        copy.PlayerStats[0]=stats;
        return copy;
    }

    private static void SaveTarget(SerializableRun __result)
    {
        if(RunManager.Instance.HasRunEnded || Summit.Current is not {} keys ||
            keys.markedAct!=__result.CurrentActIndex || keys.markedAct<0 ||
            keys.Has(Green) || keys.pendingMap!=null)return;
        var history=__result.MapPointHistory.ElementAtOrDefault(keys.markedAct);
        if(history?.FirstOrDefault() is not {PlayerStats.Count:>0} node)return;
        keys.RefreshEmerald();
        var state=keys.RunState;
        var (normal,buff)=Roll(state.Map,state.Act,state.Rng.Seed,keys.markedAct);
        var coord=keys.Marked?.coord;
        if(coord==normal?.coord && (coord==null || keys.selected==buff))return;
        string tag=FormattableString.Invariant($"{TargetTag}{coord?.col??-1}:{coord?.row??-1}:{(int)keys.selected}");
        history[0]=WithChoices(node,[..node.PlayerStats[0].RestSiteChoices,tag]);
    }

    public override void AfterRunLoaded()
    {
        var state=RunState;
        var act=state.CurrentActIndex;
        if(act>=3 || state.MapPointHistory.ElementAtOrDefault(act)?.FirstOrDefault() is not {PlayerStats.Count:>0} node)return;
        var list=node.PlayerStats[0].RestSiteChoices;
        var tag=list.FirstOrDefault(s=>s.StartsWith(TargetTag,StringComparison.Ordinal));
        if(tag==null)return;
        // FromSerializable shares the inner history lists with the input save.
        // Detach this act so the same save can be loaded again by another peer.
        var history=(List<List<MapPointHistoryEntry>>)state.MapPointHistory;
        history[act]=[..history[act]];
        history[act][0]=WithChoices(node,list.Where(s=>s!=tag).ToList());
        if(tag[TargetTag.Length..].Split(':') is [var x,var y,var b] &&
            int.TryParse(x,out int col) && int.TryParse(y,out int row) &&
            int.TryParse(b,out int buff) && Enum.IsDefined((Blessing)buff))
            restored=(col<0 ? null : new MapCoord(col,row),(Blessing)buff);
    }
}
