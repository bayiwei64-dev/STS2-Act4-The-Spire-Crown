using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace HeartLab;

// Let the host order competing claims, like the vanilla treasure votes.
// The sender and map location are carried by the game's action envelope.
public struct NetClaimTowerKey : INetAction
{
    public bool Blue;
    public bool Personal;
    public void Serialize(PacketWriter writer){writer.WriteBool(Blue);if(Blue)writer.WriteBool(Personal);}
    public void Deserialize(PacketReader reader){Blue=reader.ReadBool();Personal=Blue && reader.ReadBool();}
    public GameAction ToGameAction(Player player)=>new ClaimTowerKey(player,Blue,Personal);
}

internal sealed class ClaimTowerKey(Player player,bool blue,bool personal=false) : GameAction
{
    public override ulong OwnerId=>player.NetId;
    public override GameActionType ActionType=>GameActionType.NonCombat;
    public override INetAction ToNetAction()=>new NetClaimTowerKey{Blue=blue,Personal=personal};

    private static readonly Func<RestSiteSynchronizer,Player,int,Task<bool>> choose=
        AccessTools.Method(typeof(RestSiteSynchronizer),"ChooseOption")
            .CreateDelegate<Func<RestSiteSynchronizer,Player,int,Task<bool>>>();

    internal static bool Recall(RestSiteSynchronizer __instance,int index,ref Task<bool> __result)
    {
        if(Summit.Current is not {Party:true} keys ||
            __instance.GetLocalOptions().ElementAtOrDefault(index) is not RecallKey)return true;
        if(keys.Has(KeyJourney.Red) || keys.RecallRequest!=null)
        {
            __result=Task.FromResult(false);
            return false;
        }
        keys.RecallRequest=new(TaskCreationOptions.RunContinuationsAsynchronously);
        __result=keys.RecallRequest.Task;
        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new ClaimTowerKey(LocalContext.GetMe(Summit.State!)!,false));
        return false;
    }

    protected override async Task ExecuteAction()
    {
        if(Summit.Current is not {Party:true,InSummit:false} keys || player.RunState!=Summit.State)return;
        if(blue)
        {
            if(player.RunState.CurrentRoom is not TreasureRoom)return;
            if(personal)SapphireChoice.Resolve(keys,player);
            else TakeBlue(keys);
            return;
        }
        bool success=false;
        try
        {
            if(player.RunState.CurrentRoom is not RestSiteRoom || keys.Has(KeyJourney.Red))return;
            var sync=RunManager.Instance.RestSiteSynchronizer;
            int slot=sync.GetOptionsForPlayer(player).ToList().FindIndex(o=>o is RecallKey);
            // ChooseOption records exactly one RestSiteChoice and pays the normal rest cost.
            if(slot<0 || !(success=await choose(sync,player,slot)))return;
            SummitUi.Refresh(keys,KeyJourney.Red);
            // Never remove remote options from the synchronized index list.
            if(!LocalContext.IsMe(player) && NRestSiteRoom.Instance is {} site &&
                site.Options.FirstOrDefault(x=>x is RecallKey) is {} recall)
                site.GetButtonForOption(recall)?.Hide();
        }
        finally
        {
            if(LocalContext.IsMe(player))
            {
                keys.RecallRequest?.TrySetResult(success);
                keys.RecallRequest=null;
            }
        }
    }

    private void TakeBlue(KeyJourney keys)
    {
        var sync=RunManager.Instance.TreasureRoomRelicSynchronizer;
        bool local=LocalContext.IsMe(player);
        if(local)keys.TakingBlue=false;
        if(sync.CurrentRelics is not {Count:>0})return;
        var collection=NRun.Instance?.FindChildren("*","",true,false)
            .OfType<NTreasureRoomRelicCollection>().FirstOrDefault();
        if(keys.Has(KeyJourney.Blue))
        {
            // Another player claimed first. This player still gets to pick a relic.
            if(local && keys.BluePayer!=player.NetId)collection?.SetSelectionEnabled(true);
            return;
        }
        keys.BluePayer=player.NetId;
        keys.Grant(KeyJourney.Blue,player);
        if(collection!=null)SummitUi.Chest(collection,false);
        // Standard treasure rooms have exactly one round. Only this player's
        // vote is a skip, so native ties and consolation prizes still work.
        sync.OnPicked(player,null,0);
    }

    internal static bool CanVoteLocally()=>Summit.Current is not {Party:true} keys ||
        (!keys.TakingBlue && keys.BluePayer!=LocalContext.NetId);
}
