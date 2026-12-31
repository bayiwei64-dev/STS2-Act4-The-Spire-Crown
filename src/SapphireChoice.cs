using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace HeartLab;

// RelicRewardChoices replaces the shared chest with one loot screen per player.
// The key is a UI alternative, not another network reward: leave the original
// reward indices (including gold) and the other mod's candidate pools intact.
internal sealed class SapphireChoice(NRewardsScreen owner,NRewardButton group,NRewardButton sapphire)
{
    private const string ChoiceType="RelicRewardChoices.Rewards.RelicRewardChoiceReward";
    private readonly NRewardsScreen screen=owner;
    private readonly NRewardButton relic=group,key=sapphire;
    private bool pending,paid;

    private sealed class KeyOption(Player player) : Reward(player)
    {
        protected override RewardType RewardType=>RewardType.None;
        public override int RewardsSetIndex=>int.MaxValue;
        public override bool IsPopulated=>true;
        public override Vector2 IconPosition=>new(-20,-20);
        public override LocString Description=>new("rest_site_ui","OPTION_"+KeyJourney.Blue+".name");
        public override void Populate(){}
        public override void MarkContentAsSeen(){}
        protected override Task<bool> OnSelect()=>Task.FromResult(false);
        public override Control CreateIcon()
        {
            var icon=new TextureRect{Texture=ClassicUi.Get("largeRelics/sapphire_key"),
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered};
            icon.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            icon.OffsetRight=40;
            icon.OffsetBottom=40;
            return icon;
        }
    }

    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(NRewardsScreen),"_Ready"),
            postfix:new HarmonyMethod(typeof(SapphireChoice),nameof(Offer)));
        h.Patch(AccessTools.Method(typeof(NRewardButton),"GetReward"),
            prefix:new HarmonyMethod(typeof(SapphireChoice),nameof(Choose)));
        h.Patch(AccessTools.Method(typeof(NRewardsScreen),"OnProceedButtonPressed"),
            prefix:new HarmonyMethod(typeof(SapphireChoice),nameof(CanProceed)));
        h.Patch(AccessTools.Method(typeof(NRewardsScreen),"RewardCollectedFrom"),
            prefix:new HarmonyMethod(typeof(SapphireChoice),nameof(Collect)));
    }

    private static void Offer(NRewardsScreen __instance,RewardsSet ____rewardsSet,List<Control> ____rewardButtons,
        Control ____rewardsContainer)
    {
        if(____rewardsSet.Player.RunState.CurrentRoom is not TreasureRoom ||
            Summit.Current is not {InSummit:false} keys || keys.Has(KeyJourney.Blue))return;
        var choice=____rewardButtons.OfType<NRewardButton>().FirstOrDefault(b=>
            b.Reward?.GetType().FullName==ChoiceType && !b.Reward.SuccessfullySelected &&
            AccessTools.Property(b.Reward.GetType(),"TreasureLifetime")?.GetValue(b.Reward)!=null);
        if(choice==null)return;
        var button=NRewardButton.Create(new KeyOption(____rewardsSet.Player),__instance);
        var offer=keys.PersonalChest=new SapphireChoice(__instance,choice,button);
        __instance.TreeExiting+=()=>{if(keys.PersonalChest==offer)keys.PersonalChest=null;};
        ____rewardButtons.Add(button);
        ____rewardsContainer.AddChild(button);
    }

    private static bool Choose(NRewardButton __instance,ref Task __result)
    {
        var keys=Summit.Current;
        var offer=keys?.PersonalChest;
        if(__instance.Reward is not KeyOption option)
        {
            if(offer is not {pending:true} || __instance!=offer.relic)return true;
            __result=Task.CompletedTask;
            return false;
        }
        __result=Task.CompletedTask;
        if(offer==null || __instance!=offer.key || offer.pending || !offer.relic.IsEnabled ||
            keys!.Has(KeyJourney.Blue))return false;
        offer.pending=true;
        if(keys.Party)
            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new ClaimTowerKey(option.Player,true,true));
        else Resolve(keys,option.Player);
        return false;
    }

    private static bool CanProceed(NRewardsScreen __instance)=>
        Summit.Current?.PersonalChest is not {pending:true} offer || offer.screen!=__instance;

    internal static void Resolve(KeyJourney keys,Player player)
    {
        if(keys.Has(KeyJourney.Blue))return;
        keys.BluePayer=player.NetId;
        keys.Grant(KeyJourney.Blue,player);
        // Teammates may still be opening the chest or browsing their choices.
        if(keys.PersonalChest is not {} offer)return;
        offer.pending=false;
        offer.paid=LocalContext.IsMe(player);
        if(!offer.paid)keys.PersonalChest=null;
        offer.screen.RewardCollectedFrom(offer.key);
        if(offer.paid)offer.screen.RewardCollectedFrom(offer.relic);
    }

    private static void Collect(NRewardsScreen __instance,Control button,List<Control> ____rewardButtons)
    {
        if(Summit.Current is not {PersonalChest:{} offer} keys || __instance!=offer.screen)return;
        if(!offer.paid && button==offer.relic)
        {
            keys.PersonalChest=null;
            __instance.RewardCollectedFrom(offer.key);
        }
        else if(offer.paid && ____rewardButtons.Count==1)
        {
            // Only the relic group remains unclaimed on the backend. Native skip
            // closes the set on all peers and lets RelicRewardChoices return it.
            RunManager.Instance.RewardsSetSynchronizer.SkipLocalRewardsSet();
            keys.PersonalChest=null;
        }
    }
}
