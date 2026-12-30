using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace HeartLab;

internal enum Sign
{
    Ward, Guardian, Hexaghost, Slime, Automaton, Collector, Champ, Resolve,
    Awakened, Twins, Rest, Clock, Heart, Ritual, Glass, Pain, Memory, Invincible
}

// A presentation model for the built-in power row. The room, not the
// creature, owns these rules. They must not be rolled, stolen, cleansed,
// copied to a new gate, or counted as buffs by cards and relics.
public sealed class CombatSignPower : PowerModel
{
    internal Sign Kind;
    private int count;
    public override bool ShouldReceiveCombatHooks=>false;
    public override PowerType Type=>Kind is Sign.Pain or Sign.Memory or Sign.Glass?PowerType.Debuff:PowerType.Buff;
    public override int DisplayAmount=>count;
    public override PowerStackType StackType=>Kind is Sign.Guardian or Sign.Hexaghost or Sign.Slime or Sign.Automaton
        or Sign.Champ or Sign.Resolve or Sign.Clock or Sign.Heart or Sign.Pain or Sign.Memory or Sign.Invincible
        ?PowerStackType.Counter:PowerStackType.Single;
    public override LocString Title=>new("powers",CombatSigns.Key(Kind)+".title");
    public override LocString Description
    {
        get
        {
            var text=new LocString("powers",CombatSigns.Key(Kind)+".description");
            text.Add("Count",count);
            return text;
        }
    }
    internal void Set(int value)
    {
        if(count==value)return;
        count=value;
        InvokeDisplayAmountChanged();
    }
    internal void Trigger()=>Flash();
}

internal static class CombatSigns
{
    internal static string Key(Sign kind)=>"HEARTLAB_SIGN_"+kind.ToString().ToUpperInvariant();
    private static (string Title,string Text) Entry(Sign sign)=>Words.Chinese ? Chinese(sign) : English(sign);

    private static (string Title,string Text) English(Sign sign)=>sign switch
    {
        Sign.Ward=>("Force Field","Immune to damage."),
        Sign.Invincible=>("Invincible","Can take [blue]{Count}[/blue] more damage. Resets at the start of its turn."),
        Sign.Guardian=>("Sharp Hide",$"Whenever you play an [gold]Attack[/gold], take [blue]{TowerProgress.ShellDamage}[/blue] damage."),
        Sign.Hexaghost=>("Embers",$"After this enemy attacks, add [blue]{TowerProgress.BurnsPerAttack}[/blue] [gold]Burns[/gold] to your discard pile."),
        Sign.Slime=>("Slime Spray",$"In [blue]{{Count}}[/blue] {{Count:plural:turn|turns}}, this enemy adds [blue]{TowerProgress.SlimesPerWave}[/blue] [gold]Slimed[/gold] to your discard pile at the end of its turn."),
        Sign.Automaton=>("Charged Slam","[gold]Slam[/gold] deals [blue]{Count}[/blue] additional damage."),
        Sign.Collector=>("Curse","On your first turn here, gain [blue]1[/blue] [gold]Weak[/gold], [gold]Vulnerable[/gold], and [gold]Frail[/gold]."),
        Sign.Champ=>("Enrage",$"At the end of its turn, this enemy gains [blue]{TowerProgress.RoomGain}[/blue] [gold]Strength[/gold] until the room shatters."),
        Sign.Resolve=>("Momentum","Gain [blue]{Count}[/blue] extra [gold]Strength[/gold] this turn."),
        Sign.Awakened=>("Void","After each attack, shuffle [blue]1[/blue] [gold]Void[/gold] into your draw pile."),
        Sign.Twins or Sign.Rest=>("Alternation",$"Every other attack adds [blue]{TowerProgress.DazedPerAttack}[/blue] [gold]Dazed[/gold] to your discard pile."),
        Sign.Clock=>("Time Warp",$"Your turn ends every [blue]{TowerProgress.ClockLimit}[/blue] cards you play."),
        Sign.Heart=>("Beat of Death","Whenever you play a card, take [blue]2[/blue] damage."),
        Sign.Ritual=>("Ceremonial Beast Dominion","At the start of turn [blue]2[/blue], gain [blue]1[/blue] [gold]Ritual[/gold]."),
        Sign.Glass=>("Aeonglass Dominion","On odd turns, put [blue]1[/blue] [gold]Wither[/gold] on top of your draw pile before drawing."),
        Sign.Pain=>("Disintegration","Take [blue]2[/blue] damage before drawing each turn."),
        Sign.Memory=>("Amnesia","Draw [blue]2[/blue] fewer cards this turn."),
        _=>throw new ArgumentOutOfRangeException(nameof(sign))
    };

    private static (string Title,string Text) Chinese(Sign sign)=>sign switch
    {
        Sign.Ward=>("力场","免疫伤害。"),
        Sign.Invincible=>("坚不可摧","还能受到[blue]{Count}[/blue]点伤害。\n在其回合开始时重置。"),
        Sign.Guardian=>("尖锐外壳",$"每打出一张[gold]攻击牌[/gold]，\n受到[blue]{TowerProgress.ShellDamage}[/blue]点伤害。"),
        Sign.Hexaghost=>("余烬",$"每次攻击后，将[blue]{TowerProgress.BurnsPerAttack}[/blue]张[gold]灼伤[/gold]\n放入你的弃牌堆。"),
        Sign.Slime=>("黏液喷溅",$"再过[blue]{{Count}}[/blue]回合，在其回合结束时，将[blue]{TowerProgress.SlimesPerWave}[/blue]张[gold]黏液[/gold]放入你的弃牌堆。"),
        Sign.Automaton=>("蓄力重击","重击额外造成[blue]{Count}[/blue]点伤害。"),
        Sign.Collector=>("诅咒","首次在此房间开始回合时，你获得[gold]虚弱[/gold]、[gold]易伤[/gold]和[gold]脆弱[/gold]各[blue]1[/blue]层。"),
        Sign.Champ=>("激怒",$"回合结束时，获得[blue]{TowerProgress.RoomGain}[/blue]点[gold]力量[/gold]。房间破碎时失去。"),
        Sign.Resolve=>("余威","本回合额外获得[blue]{Count}[/blue]点[gold]力量[/gold]。"),
        Sign.Awakened=>("虚无","每次攻击后，将[blue]1[/blue]张[gold]虚空[/gold]\n洗入你的抽牌堆。"),
        Sign.Twins or Sign.Rest=>("交替",$"每隔一次攻击，将[blue]{TowerProgress.DazedPerAttack}[/blue]张[gold]晕眩[/gold]放入你的弃牌堆。"),
        Sign.Clock=>("时间扭曲","每打出[blue]12[/blue]张牌，立即结束你的回合。"),
        Sign.Heart=>("死亡律动","每打出一张牌，\n受到[blue]2[/blue]点伤害。"),
        Sign.Ritual=>("仪式兽的支配","第[blue]2[/blue]回合开始时，获得[blue]1[/blue]层[gold]仪式[/gold]。"),
        Sign.Glass=>("永世沙漏的支配","奇数回合抽牌前，将[blue]1[/blue]张[gold]凋萎[/gold]放在抽牌堆顶。"),
        Sign.Pain=>("瓦解","每回合抽牌前，受到[blue]2[/blue]点伤害。"),
        Sign.Memory=>("失忆","本回合少抽[blue]2[/blue]张牌。"),
        _=>throw new ArgumentOutOfRangeException(nameof(sign))
    };

    internal static string Rule(Sign sign)=>Entry(sign).Text;
    internal static void Localize(LocManager loc)
    {
        var names=new Dictionary<string,string>();
        foreach(var sign in Enum.GetValues<Sign>())
        {
            var (title,text)=Entry(sign);
            names[Key(sign)+".title"]=title;
            names[Key(sign)+".description"]=text;
        }
        loc.GetTable("powers").MergeWith(names);
    }

    private static readonly Action<PowerModel,Creature> bind=
        AccessTools.PropertySetter(typeof(PowerModel),nameof(PowerModel.Owner)).CreateDelegate<Action<PowerModel,Creature>>();
    private static readonly Action<NPowerContainer,PowerModel> add=
        AccessTools.Method(typeof(NPowerContainer),"Add").CreateDelegate<Action<NPowerContainer,PowerModel>>();
    private static readonly Action<NPowerContainer,PowerModel> remove=
        AccessTools.Method(typeof(NPowerContainer),"Remove").CreateDelegate<Action<NPowerContainer,PowerModel>>();

    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.PropertyGetter(typeof(Creature),nameof(Creature.HoverTips)),
            postfix:new HarmonyMethod(typeof(CombatSigns),nameof(IncludeTips)));
        h.Patch(AccessTools.Method(typeof(NHoverTipSet),nameof(NHoverTipSet.SetAlignment),
                [typeof(Control),typeof(HoverTipAlignment)]),
            prefix:new HarmonyMethod(typeof(CombatSigns),nameof(AlignArchitectTips)));
    }

    // The story model's bounds include empty space above the seated Architect.
    // Align native power and creature tips to the mask, not the top of that space.
    private static bool AlignArchitectTips(NHoverTipSet __instance,Control node,HoverTipAlignment alignment)
    {
        if(alignment==HoverTipAlignment.None || node.Owner is not NCreature actor ||
           node!=actor.Hitbox || actor.Entity.Monster is not TowerKeeper) return true;

        var bounds=node.GetGlobalRect();
        __instance.SetAlignment(bounds.GrowIndividual(0,-bounds.Size.Y*.36f,0,0),alignment);
        return false;
    }

    private static NPowerContainer? Row(Creature creature)=>
        NCombatRoom.Instance?.GetCreatureNode(creature)?.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar")
            ?.GetNodeOrNull<NPowerContainer>("%PowerContainer");

    private static IEnumerable<NPower> Items(NPowerContainer row)=>row.GetChildren().OfType<NPower>()
        .Where(n=>!n.IsQueuedForDeletion() && n.Model is CombatSignPower);

    internal static NPower? Find(Creature who,Sign sign)=>Row(who) is {} row ?
        Items(row).FirstOrDefault(n=>((CombatSignPower)n.Model).Kind==sign):null;

    private static void IncludeTips(Creature __instance,ref IEnumerable<IHoverTip> __result)
    {
        if(Row(__instance) is not {} row)return;
        var extra=Items(row).SelectMany(n=>n.Model.HoverTips).ToArray();
        if(extra.Length>0)__result=__result.Concat(extra);
    }

    internal static bool Art(PowerModel __instance,ref Texture2D __result)
    {
        if(__instance is GateDrawReductionPower)
        {
            __result=ModelDb.Power<MindRotPower>().BigIcon;
            return false;
        }
        if(__instance is not CombatSignPower sign)return true;
        __result=SignArt.Icon(sign.Kind);
        return false;
    }

    internal static void Show(Creature who,Sign sign,int count=0)
    {
        if(Row(who) is not {} row)return;
        if(Find(who,sign)?.Model is CombatSignPower current)
        {
            current.Set(count);
            return;
        }
        var power=(CombatSignPower)ModelDb.Power<CombatSignPower>().ToMutable();
        power.Kind=sign;
        bind(power,who);
        power.Set(count);
        add(row,power);
        if(sign==Sign.Ritual && Find(who,sign) is {} pending)pending.GetNode<TextureRect>("%Icon").SelfModulate=new Color(1,1,1,.55f);
        power.Trigger();
    }

    internal static void Trigger(Creature who,Sign sign)=>(Find(who,sign)?.Model as CombatSignPower)?.Trigger();

    internal static void Remove(Creature who,Sign sign)
    {
        if(Row(who) is not {} row || Find(who,sign) is not {} badge)return;
        badge.Hide();
        remove(row,badge.Model);
    }
}
