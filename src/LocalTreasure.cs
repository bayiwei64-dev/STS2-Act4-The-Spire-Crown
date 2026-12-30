using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Runs;

namespace HeartLab;

// DualRoleAdventure awards relics directly. A native skip vote here would
// wait forever for votes that the other local characters never send.
internal static class LocalTreasure
{
    internal static bool Bind(NTreasureRoomRelicCollection chest,Button button,KeyJourney keys)
    {
        var service=RunManager.Instance.NetService.GetType();
        if(service.FullName!="LocalMultiControl.Scripts.Runtime.LocalLoopbackHostGameService")return false;

        try
        {
            var assembly=service.Assembly;
            var context=assembly.GetType("LocalMultiControl.Scripts.Runtime.LocalSelfCoopContext",true)!;
            if(context.GetProperty("IsEnabled")?.GetValue(null) is not true)return false;
            var patch=assembly.GetType("LocalMultiControl.Scripts.Patch.NTreasureRoomRelicCollectionPatch",true)!;
            var table=AccessTools.Field(patch,"Claims").GetValue(null)!;
            var state=table.GetType().GetMethod("GetOrCreateValue")!.Invoke(table,[chest])!;
            var busy=AccessTools.Field(state.GetType(),"Busy");
            var owners=(Dictionary<ulong,int>)AccessTools.Field(state.GetType(),"Owners").GetValue(state)!;
            var done=(TaskCompletionSource)AccessTools.Field(typeof(NTreasureRoomRelicCollection),
                "_relicPickingCompleteTaskCompletionSource").GetValue(chest)!;
            var sync=RunManager.Instance.TreasureRoomRelicSynchronizer;
            var finish=AccessTools.Method(typeof(TreasureRoomRelicSynchronizer),"EndRelicVoting")
                .CreateDelegate<Action>(sync);
            var run=Summit.State!;
            bool Eligible(Player p)=>p.Creature.IsAlive && owners.GetValueOrDefault(p.NetId)==0;
            // Switching characters does not reopen the chest or emit a vote.
            void Refresh()
            {
                if(button.Disabled)return;
                bool show=LocalContext.GetMe(run) is {} me && Eligible(me);
                if(button.Visible!=show)button.Visible=show;
            }
            void Take()
            {
                if(button.Disabled || !button.IsVisibleInTree() || busy.GetValue(state) is not false ||
                    sync.CurrentRelics is not {Count:>0} || keys.Has(KeyJourney.Blue) ||
                    LocalContext.GetMe(run) is not {} me || !Eligible(me))return;

                // Spend the character's slot, not a specific relic. If a relic
                // is picked last, the other mod finishes the chest itself.
                owners[me.NetId]=1;
                keys.BluePayer=me.NetId;
                keys.Grant(KeyJourney.Blue,me);
                SummitUi.Chest(chest,false);
                if(run.Players.Any(Eligible))return;

                chest.SetSelectionEnabled(false);
                foreach(var holder in chest.HoldersInUse)
                    foreach(var player in run.Players)
                        player.RelicGrabBag.MoveToFallback(holder.Relic.Model);
                finish();
                done.TrySetResult();
            }
            Refresh();
            var tree=button.GetTree();
            tree.ProcessFrame+=Refresh;
            button.TreeExiting+=()=>tree.ProcessFrame-=Refresh;
            button.Pressed+=Take;
        }
        catch(Exception e)
        {
            // Keep ordinary local relics playable if the optional API changes.
            GD.PushWarning("[HeartLab] Local treasure integration unavailable: "+e.Message);
            button.QueueFree();
        }
        return true;
    }
}
