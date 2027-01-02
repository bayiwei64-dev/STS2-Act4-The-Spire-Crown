using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Entities.Save;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace HeartLab;

// The camp occupies the starting slot; there is no fourth Ancient or second boss.
internal sealed class SummitMap : ActMap
{
    internal static readonly MapCoord BossCoord=new(3,3);
    protected override MapPoint?[,] Grid { get; }=new MapPoint[7,3];
    public override MapPoint StartingMapPoint { get; }=new(3,0) {PointType=MapPointType.RestSite};
    public override MapPoint BossMapPoint { get; }=new(BossCoord.col,BossCoord.row) {PointType=MapPointType.Boss};
    public SummitMap()
    {
        var shop=new MapPoint(3,1) {PointType=MapPointType.Shop};
        var elite=new MapPoint(3,2) {PointType=MapPointType.Elite};
        Grid[3,1]=shop;
        Grid[3,2]=elite;
        startMapPoints.Add(shop);
        StartingMapPoint.AddChildPoint(shop);
        shop.AddChildPoint(elite);
        elite.AddChildPoint(BossMapPoint);
        foreach(var p in new[]{StartingMapPoint,shop,elite,BossMapPoint}) p.CanBeModified=false;
    }
}

internal static class Summit
{
    internal static RunState? State => RunManager.Instance.DebugOnlyGetState();
    internal static KeyJourney? Current => State is {} state &&
        (state.CurrentActIndex<3 || IsFourth(state.Act)) ? state.RunModels.OfType<KeyJourney>().FirstOrDefault() : null;

    internal static void Install(Harmony h)
    {
        ActFork.Install(h);
        KeyJourney.InstallEmerald(h);
        SapphireChoice.Install(h);
        void Patch(Type type,string method,string? before=null,string? after=null)
        {
            var original=method.StartsWith("get_") ? AccessTools.PropertyGetter(type,method[4..]) : AccessTools.Method(type,method);
            h.Patch(original,before==null?null:new HarmonyMethod(typeof(Summit),before),
                after==null?null:new HarmonyMethod(typeof(Summit),after));
        }
        StartingKeys.Install(h);
        h.Patch(AccessTools.Method(typeof(RunState),"CreateShared"),
            prefix:new HarmonyMethod(typeof(Summit),nameof(ReadStartingKeys)),
            postfix:new HarmonyMethod(typeof(Summit),nameof(Attach)){priority=Priority.Last});
        Patch(typeof(LocManager),"SetLanguageInternal",after:nameof(Translate));
        Patch(typeof(RestSiteOption),"get_Icon",nameof(RecallIcon));
        h.Patch(AccessTools.Method(typeof(RestSiteSynchronizer),"ChooseLocalOption"),
            prefix:new HarmonyMethod(typeof(ClaimTowerKey),nameof(ClaimTowerKey.Recall)));
        h.Patch(AccessTools.Method(typeof(TreasureRoomRelicSynchronizer),"PickRelicLocally"),
            prefix:new HarmonyMethod(typeof(ClaimTowerKey),nameof(ClaimTowerKey.CanVoteLocally)));
        Patch(typeof(MultiplayerScalingModel),"GetMultiplayerScaling",nameof(ScaleSummit));
        EliteSigns.Install(h);
        Patch(typeof(NTreasureRoomRelicCollection),"SetSelectionEnabled",after:nameof(ChestChoice));
        Patch(typeof(NTreasureRoomRelicCollection),"AnimIn",after:nameof(ChestOpen));
        Patch(typeof(NTreasureRoomRelicCollection),"AnimOut",nameof(ChestClose));
        Patch(typeof(TreasureRoomRelicSynchronizer),"OnPicked",nameof(ConfirmBlue));
        Patch(typeof(ActModel),"CreateMap",nameof(CreateMap));
        Patch(typeof(ActModel),"get_Title",after:nameof(ActTitle));
        Patch(typeof(ImageHelper),"GetRoomIconPath",after:nameof(Icon));
        Patch(typeof(ImageHelper),"GetRoomIconOutlinePath",after:nameof(Outline));
        Patch(typeof(NTopBarBossIcon),"RefreshBossIcon",after:nameof(TopBoss));
        Patch(typeof(NTopBarRoomIcon),"UpdateIcon",after:nameof(TopRoom));
        Patch(typeof(NMapPointHistoryEntry),"_Ready",after:nameof(HistoryIcon));
        h.Patch(AccessTools.Method(typeof(NRestSiteCharacter),"_Ready"),
            transpiler:new HarmonyMethod(typeof(Summit),nameof(CampAnimation)));
        Patch(typeof(NMapScreen),"SetMap",after:nameof(MapReady));
        Patch(typeof(NMapScreen),"Open",nameof(RefreshFire));
        Patch(typeof(NActBanner),"_Ready",after:nameof(SummitBanner));
        Patch(typeof(NMapScreen),"DrawPaths",nameof(Compact));
        Patch(typeof(NMapScreen),"GetRowScrollPos",after:nameof(CenterMap));
        Patch(typeof(RunManager),"WinRun",nameof(StandUp));
        Patch(typeof(RunManager),nameof(RunManager.OnEnded),nameof(FinishReport));
        Patch(typeof(RunManager),"ProceedFromTerminalRewardsScreenAsync",nameof(EndTower));
        Patch(typeof(RunManager),"EnterNextAct",nameof(EndTower));
        Patch(typeof(ProgressSaveManager),"UpdateWithRunData",after:nameof(Unlock));
        Patch(typeof(ProgressSaveManager),"ObtainCharUnlockEpoch",nameof(ExistingEpoch));
        Patch(typeof(NGameOverScreen),"InitializeBannerAndQuote",after:nameof(Banner));
        Patch(typeof(NGameOverScreen),"AnimateIn",nameof(Victory));
        Patch(typeof(NGameOverScreen),"AnimateScoreLines",after:nameof(Total));
        Patch(typeof(NRunHistory),"GetGameOverType",after:nameof(HistoryType));
        Patch(typeof(NRunHistory),"GetDeathQuote",nameof(HistoryQuote));
        Patch(typeof(NRunHistory),"LoadDeathQuote",after:nameof(HistoryCaption));
        Patch(typeof(NActHistoryEntry),"Create",nameof(ActHistory));
        if (LocManager.Instance!=null) Translate(LocManager.Instance);
    }

    // Consume the host/checkpoint marker before vanilla builds the live modifier list.
    private static void ReadStartingKeys(ref IReadOnlyList<ModifierModel> modifiers,out bool __state)
    {
        __state=modifiers.Any(m=>m is CrownStartingKeys);
        if(__state) modifiers=modifiers.Where(m=>m is not CrownStartingKeys).ToList();
    }

    private static void Attach(RunState __result,bool __state)
    {
        if (__result.GameMode is not (GameMode.Standard or GameMode.Dread) ||
            Practice.SessionActive || __result.Acts.Count is not (3 or 4)) return;
        if (__result.Acts.Count==4 && !IsFourth(__result.Acts[3])) return;
        if (__result.Acts.Count==3 && __result.Players.Any(p=>p.Relics.Any(r=>r.GetType().FullName=="SpireHeart.SpireHeartControllerRelic"))) return;
        var models=__result.RunModels;
        if(models.Any(m=>m is KeyJourney))return;
        var journey=(KeyJourney)ModelDb.RunModel<KeyJourney>().MutableClone();
        journey.StartsWithKeys=__state;
        // Some model registries publish an array instead of the vanilla list.
        if(models is List<RunModel> list)list.Add(journey);
        else AccessTools.PropertySetter(typeof(RunState),nameof(RunState.RunModels))
            .Invoke(__result,[models.Append(journey).ToArray()]);
    }

    // Vanilla only defines indices 0..2. Use its last-act elite/boss curves
    // without changing the actual act index in the save or on the map.
    private static void ScaleSummit(EncounterModel? encounter,ref int actIndex)
    {
        if(actIndex==3 && encounter is GateTrial or TowerTrial)actIndex=2;
    }

    private static void Translate(LocManager __instance)
    {
        __instance.GetTable("rest_site_ui").MergeWith(new(){
            ["OPTION_"+KeyJourney.Red+".name"]=Words.Pick("回忆","Recall"),
            ["OPTION_"+KeyJourney.Red+".description"]=Words.Pick("消耗一次休息处行动，取回[red]红钥匙[/red]。","Obtain the [red]Ruby Key[/red]."),
            ["OPTION_"+KeyJourney.Red+".descriptionDisabled"]=Words.Pick("队友已取回[red]红钥匙[/red]。","A teammate has taken the [red]Ruby Key[/red]."),
            ["OPTION_"+KeyJourney.Green+".name"]=Words.Pick("取得绿钥匙","Obtain the Emerald Key"),
            ["OPTION_"+KeyJourney.Blue+".name"]=Words.Sapphire
        });
        __instance.GetTable("acts").MergeWith(new(){
            ["HEARTLAB_SUMMIT.title"]=Words.Act,
            ["SPIRE_CROWN.title"]=Words.Act,
            ["HEARTLAB_SUMMIT.description"]=Words.Pick("挑战门扉缔造者与建筑师。","Face the Doormaker and the Architect.")
        });
        CombatSigns.Localize(__instance);
        __instance.GetTable("cards").MergeWith(new(){
            ["HEARTLAB_PAIN.description"]=CombatSigns.Rule(Sign.Pain).Replace("，","，\n"),
            ["HEARTLAB_MEMORY.description"]=CombatSigns.Rule(Sign.Memory)
        });
    }
    private static bool RecallIcon(RestSiteOption __instance,ref Texture2D __result)
    {
        if(__instance is not RecallKey) return true;
        // The original option has a square transparent margin; its printed
        // area, not the whole square, fills the sequel's horizontal button.
        __result=ClassicUi.Get("ui/campfire/recall") is {} art ?
            new AtlasTexture{Atlas=art,Region=new Rect2(16,59,222,141),FilterClip=true}
            : GD.Load<Texture2D>(RecallKey.IconResource);
        return false;
    }
    private static void ChestOpen(NTreasureRoomRelicCollection __instance)=>SummitUi.Chest(__instance,true);
    private static void ChestClose(NTreasureRoomRelicCollection __instance)=>SummitUi.Chest(__instance,false);
    private static void ChestChoice(NTreasureRoomRelicCollection __instance,bool isEnabled)=>SummitUi.Chest(__instance,isEnabled);

    private static bool ConfirmBlue(TreasureRoomRelicSynchronizer __instance,Player player,int? index,int roundIndex,int ____currentRound)
    {
        if(Current is {Party:true} party)return party.BluePayer!=player.NetId || index==null;
        if (Current is not {TakingBlue:true} journey || roundIndex!=____currentRound) return true;
        journey.TakingBlue=false;
        if (index==null && __instance.CurrentRelics?.Count>0 && State?.CurrentRoom is TreasureRoom)
            journey.Grant(KeyJourney.Blue,player);
        return true;
    }

    // Keep recognizing the Glory-based fourth act in pre-1.0.6 saves.
    internal static bool IsFourth(ActModel act) => act is SpireCrown || act is Glory && act.IsMutable && act.GetRoomsDebug() is { } set &&
        set.eliteEncounters.FirstOrDefault() is GateTrial && set.Boss is TowerTrial;
    internal static ActModel NewAct(ActModel previous)
    {
        var act=ModelDb.Act<SpireCrown>().ToMutable();
        SetRooms(act,previous);
        return act;
    }
    internal static void SetRooms(ActModel act, ActModel previous)
    {
        var rooms=new RoomSet {Boss=ModelDb.Encounter<TowerTrial>()};
        // Empty lists are omitted by the game serializer but required on read.
        // Keep Glory's reserve pools; there are no events or hallway nodes here.
        var original=previous.GetRoomsDebug();
        rooms.events.AddRange(original.events);
        rooms.normalEncounters.AddRange(original.normalEncounters);
        rooms.eliteEncounters.Add(ModelDb.Encounter<GateTrial>());
        act.SetRooms(rooms);
    }
    private static void ActTitle(ActModel __instance,ref LocString __result)
    {
        if (IsFourth(__instance)) __result=new LocString("acts","HEARTLAB_SUMMIT.title");
    }
    // The rest scene alone has a hard-coded three-way animation switch.
    // Remap its lookup, never the run's act index (used by saves and rewards).
    private static IEnumerable<CodeInstruction> CampAnimation(IEnumerable<CodeInstruction> instructions)
    {
        foreach(var op in instructions)
        {
            yield return op;
            if(op.operand is System.Reflection.MethodInfo {Name:"get_CurrentActIndex"})
                yield return CodeInstruction.Call(typeof(Summit),nameof(CampIndex));
        }
    }
    private static int CampIndex(int index)=>index==3 && Current?.InSummit==true?2:index;
    // Native readers request a compressed resource before binding the node.
    // Bind the embedded crest only once the native TextureRects are ready.
    private static void TopBoss(NTopBarBossIcon __instance)
    {
        if(Current?.InSummit==true) ArchitectCrest.Bind(__instance,"Icon","Icon/Outline");
    }
    private static void TopRoom(NTopBarRoomIcon __instance)
    {
        if(State?.CurrentRoom is CombatRoom {Encounter:TowerTrial})
            ArchitectCrest.Bind(__instance,"Icon","Icon/Outline");
    }
    private static void HistoryIcon(NMapPointHistoryEntry __instance,MapPointHistoryEntry ____entry)
    {
        if(____entry.Rooms.FirstOrDefault()?.ModelId==ModelDb.GetId<TowerTrial>())
            ArchitectCrest.Bind(__instance,"%Icon","%Outline");
    }
    private static void Icon(ModelId? modelId,ref string? __result)
    {
        if(modelId==null) return;
        if(modelId==ModelDb.GetId<TowerTrial>()) __result="res://images/ui/run_history/ancient.png";
        if(modelId==ModelDb.GetId<GateTrial>()) __result="res://images/ui/run_history/elite.png";
    }
    private static void Outline(ModelId? modelId,ref string? __result)
    {
        if(modelId==null) return;
        if(modelId==ModelDb.GetId<TowerTrial>()) __result="res://images/ui/run_history/ancient_outline.png";
        if(modelId==ModelDb.GetId<GateTrial>()) __result="res://images/ui/run_history/elite_outline.png";
    }
    private static void CenterMap(ref float __result)
    {
        if(Current?.InSummit==true) __result=-600;
    }
    private static bool CreateMap(ActModel __instance,ref ActMap __result)
    {
        if (!IsFourth(__instance)) return true;
        __result=new SummitMap();
        return false;
    }
    private static void Compact(MapPoint mapPoint,Dictionary<MapCoord,NMapPoint> ____mapPointDictionary)
    {
        if(Current?.InSummit!=true || mapPoint.coord.row!=1) return;
        foreach(var (c,node) in ____mapPointDictionary)
        {
            // Map positions use the centre of the scroll canvas as their origin.
            float y=1430-180*c.row-(c.row==3?37:0);
            node.Position=new Vector2(900,y)-node.PivotOffset;
        }
    }
    private static void MapReady(NMapScreen __instance,Dictionary<MapCoord,NMapPoint> ____mapPointDictionary)
    {
        if (Current is not {} keys) return;
        SummitUi.Refresh(keys);
        RefreshFire(____mapPointDictionary);
        if (!keys.InSummit)return;
        foreach(var old in __instance.GetChildren().OfType<NActBanner>()) old.Hide();
        if(____mapPointDictionary.Values.FirstOrDefault(n=>n.Point.PointType==MapPointType.Boss) is {} boss)
        {
            ArchitectCrest.Bind(boss,"%PlaceholderImage","%PlaceholderOutline");
            boss.Scale=new Vector2(.68f,.68f);
        }
    }

    private static void RefreshFire(Dictionary<MapCoord,NMapPoint> ____mapPointDictionary)
    {
        if(Current is not {InSummit:false} keys)return;
        keys.RefreshEmerald();
        var target=keys.Marked?.coord;
        foreach(var (coord,node) in ____mapPointDictionary)
        {
            if(coord==target && node.Point.PointType==MapPointType.Elite)
                ClassicUi.Ignite(node);
            else if(node.GetNodeOrNull<Node2D>("HeartLabEmeraldFire") is {} fire)
            {
                node.RemoveChild(fire);
                fire.QueueFree();
            }
        }
    }

    // NMapScreen.Open and NMapRoom._Ready each create a banner. The map
    // survives across acts; hidden banners finish their own native tweens.
    private static void SummitBanner(NActBanner __instance,int ____actIndex)
    {
        if(Current?.InSummit!=true || __instance.GetParent() is not NMapScreen map)return;
        if(____actIndex!=3){__instance.Hide();return;}
        foreach(var other in map.GetChildren().OfType<NActBanner>())
            if(other!=__instance)other.Hide();
    }

    private static bool ChoseCrown(RunState state) => ActFork.Registered
        ? state.Acts.Count==4 && state.Acts[3] is SpireCrown
        : state.Acts.Count==3;

    private static bool StandUp(ref Task __result)
    {
        if (State is not {CurrentActIndex:2,CurrentRoom.IsVictoryRoom:true} state || !ChoseCrown(state) ||
            Current is not {Complete:true} keys) return true;
        // EventRoom.Exit awaits the option task that called WinRun. Let that
        // option finish before EnterAct leaves the room, or it waits on itself.
        _=MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(Ascend(state,keys));
        __result=Task.CompletedTask;
        return false;
    }

    private static async Task Ascend(RunState state,KeyJourney keys)
    {
        if(keys.Ending) return;
        keys.Ending=true;
        try
        {
            keys.Door=SummitDoor.Prepare(state);
            if(!await SummitUi.Rise() || State!=state) return;
            if(keys.Party)RunManager.Instance.ActChangeSynchronizer.SetLocalPlayerReady();
            else await EnterSummit(state,keys);
        }
        finally {keys.Ending=false;}
    }

    private static async Task EnterSummit(RunState state,KeyJourney keys)
    {
        var door=await (keys.Door ?? SummitDoor.Prepare(state));
        keys.Door=null;
        if(State!=state)return;
        if(door==null)await LoadSummit(state);
        else await door.Cross(state,()=>LoadSummit(state));
    }

    private static async Task LoadSummit(RunState state)
    {
        if(state.Acts.Count==3)
            AccessTools.PropertySetter(typeof(RunState),nameof(RunState.Acts)).Invoke(state,[state.Acts.Append(NewAct(state.Act)).ToList()]);
        RunManager.Instance.WinTime=0;
        foreach(var player in state.Players)
        {
            var hero=player.Creature;
            int missing=hero.MaxHp-hero.CurrentHp;
            if(missing>0)await CreatureCmd.Heal(hero,state.AscensionLevel<5?missing:(missing*3+2)/4);
        }
        await ActFork.EnterMap();
    }

    private static bool EndTower(ref Task __result)
    {
        if(Current is {Party:true,Complete:true} team && State is
            {CurrentActIndex:2,CurrentRoom.IsVictoryRoom:true} state && ChoseCrown(state))
        {
            __result=EnterSummit(state,team);
            return false;
        }
        if (Current is not {InSummit:true} keys || State?.CurrentRoom is not CombatRoom
            {Encounter:TowerTrial,IsPreFinished:true}) return true;
        if(keys.Ending) { __result=Task.CompletedTask; return false; }
        keys.Ending=true;
        // WinRun is the scripted loss to the Architect and unconditionally
        // kills the party after OnEnded. Here the survivor gets to stand.
        var result=RunManager.Instance.OnEnded(isVictory:true);
        NRun.Instance?.GlobalUi.TopBar.LeftContainer.GetNodeOrNull<Control>("HeartLabKeys")?.Hide();
        __result=FinishSummit(result);
        return false;
    }

    // A wipe can end the run before CombatEnded; victories use AfterCombatVictory.
    private static void FinishReport(bool isVictory)
    {
        if (!isVictory && Current is { } keys && State?.CurrentRoom is CombatRoom room)
            keys.FinishReport(room,false);
    }

    // Record the win at lethal damage. Only the presentation waits for input.
    private static async Task FinishSummit(PostRunProgressUpdateResult result)
    {
        var run=NRun.Instance;
        if(run==null)return;
        if(NCombatRoom.Instance is {} room && State is {} state && !await SummitUi.LeaveWorkshop(room,state))return;
        if(GodotObject.IsInstanceValid(run) && run==NRun.Instance)
            SummitUi.RevealVictory(run,()=>run.ShowGameOverScreen(result));
    }

    // The base game has three character-unlock epochs, already awarded by
    // the original three bosses. Preserve encounter stats and other unlocks.
    private static bool ExistingEpoch(int act) => act!=3 || Current?.InSummit!=true;

    private static void Unlock(ProgressSaveManager __instance,SerializableRun serializableRun,bool victory,
        ref PostRunProgressUpdateResult __result)
    {
        var run=serializableRun;
        if(victory || !__result.success || run.CurrentActIndex!=3 || run.Acts.Count!=4 || run.IsCustomGame ||
            run.GameMode!=GameMode.Standard ||
            run.Acts[3].SerializableRooms.BossId!=ModelDb.GetId<TowerTrial>()) return;
        if(run.Players.Count>1)
        {
            __result.oldMaxAscension=__instance.Progress.MaxMultiplayerAscension;
            AccessTools.Method(typeof(ProgressSaveManager),"IncrementMultiplayerAscension").Invoke(__instance,[run]);
            __result.newMaxAscension=__instance.Progress.MaxMultiplayerAscension;
            if(__result.newMaxAscension!=__result.oldMaxAscension)__instance.SaveProgress();
            return;
        }
        if(run.Players[0].CharacterId is not {} id) return;
        var stats=__instance.Progress.GetOrCreateCharacterStats(id);
        __result.oldMaxAscension=stats.MaxAscension;
        AccessTools.Method(typeof(ProgressSaveManager),"IncrementSingleplayerAscension").Invoke(null,[run,stats]);
        __result.newMaxAscension=stats.MaxAscension;
        if(__result.newMaxAscension!=__result.oldMaxAscension) __instance.SaveProgress();
    }
    internal static bool Won(RunHistory history) => history.Win && history.MapPointHistory.Count==4 &&
        history.MapPointHistory[3].LastOrDefault()?.Rooms.LastOrDefault()?.ModelId==ModelDb.GetId<TowerTrial>();

    private static void Banner(NGameOverScreen __instance,RunHistory ____history)
    {
        if(!Won(____history)) return;
        var shade=__instance.GetNode<ColorRect>("%Backstop");
        shade.Material=null;
        shade.Color=new Color("06111e");
        __instance.GetNode<ColorRect>("%SummaryBackstop").Color=new Color("03111e1a");
        if(LocalContext.GetMe(State) is {} hero)
            VictoryArt.Mount(__instance,hero.Character.Id.Entry);
        __instance.GetNode<NCommonBanner>("%Banner").label.SetTextAutoSize(new LocString("game_over_screen","BANNER.trueWin").GetRawText());
        var desc=__instance.GetNode<RichTextLabel>("%VictoryDamageLabel");
        // Keep an earned ascension notice, not the scripted-loss story.
        string plain=desc.GetParsedText();
        int found=plain.IndexOf("\n\n",StringComparison.Ordinal);
        desc.Text=found<0?"":plain[(found+2)..];
        desc.Hide();
        __instance.GetNode<Control>("%DeathQuoteLabel").Hide();
        __instance.GetNode<Control>("%ContinueButton").Hide();
    }
    private static bool Victory(NGameOverScreen __instance,RunHistory ____history,ref Task __result)
    {
        if(!Won(____history)) return true;
        __result=SummitUi.ShowScore(__instance);
        return false;
    }
    private static void Total(NGameOverScreen __instance,RunHistory ____history,int ____score,ref Task __result)
    {
        if(Won(____history)) __result=SummitUi.Total(__instance,____score,__result);
    }
    private static void HistoryType(RunHistory history,ref GameOverType __result)
    {
        if(Won(history)) __result=GameOverType.TrueVictory;
    }
    private static bool HistoryQuote(RunHistory history,ref string __result)
    {
        if(!Won(history)) return true;
        __result=Words.Victory;
        return false;
    }
    private static void HistoryCaption(NRunHistory __instance,RunHistory history)
    {
        if(Won(history))
            __instance.GetNode<RichTextLabel>("%DeathQuoteLabel").Text=$"[color=#ffda83]{Words.Victory}[/color]";
    }
    private static void ActHistory(ref LocString actName,RunHistory runHistory,IReadOnlyList<MapPointHistoryEntry> logs)
    {
        if(runHistory.MapPointHistory.Count==4 && logs==runHistory.MapPointHistory[3] &&
            logs.SelectMany(n=>n.Rooms).Any(r=>r.ModelId==ModelDb.GetId<GateTrial>() || r.ModelId==ModelDb.GetId<TowerTrial>()))
            actName=new LocString("acts","HEARTLAB_SUMMIT.title");
    }
}
