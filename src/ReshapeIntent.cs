using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace HeartLab;

// Keep the game's animated Buff arrow and tooltip icon. Only the hover text differs.
internal sealed class ReshapeIntent(bool opening=false) : BuffIntent
{
    protected override string IntentPrefix=>opening?"CROWN_CREATE":"CROWN_SHIFT";
    public override string GetAnimation(IEnumerable<Creature> targets,Creature owner)=>"buff";
    internal static void Localize(LocManager loc)
    {
        var title=Words.Pick("空间重构","Reshape");
        loc.GetTable("intents").MergeWith(new(){
            ["CROWN_CREATE.title"]=title,["CROWN_SHIFT.title"]=title,
            ["CROWN_CREATE.description"]=Words.Pick("将要构筑房间。","This enemy intends to create a room."),
            ["CROWN_SHIFT.description"]=Words.Pick("攻击后，改变房间。","This enemy changes the room after attacking.")
        });
    }
}
