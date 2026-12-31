using Godot;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

// A transport marker, never a gameplay modifier. The first save can precede
// map history, so there may not yet be a node on which to record key choices.
public sealed class CrownStartingKeys : ModifierModel { }

internal static class StartingKeys
{
    private const string FileName="user://HeartLab.cfg";
    private static readonly ConditionalWeakTable<StartRunLobby,object> GrantedLobbies=new();
    internal static bool Enabled
    {
        get
        {
            using var file=new ConfigFile();
            return Godot.FileAccess.FileExists(FileName) && file.Load(FileName)==Error.Ok &&
                file.GetValue("keys","start_with_keys",false).AsBool();
        }
    }

    internal static bool Set(bool value)
    {
        using var file=new ConfigFile();
        if(Godot.FileAccess.FileExists(FileName) && file.Load(FileName)!=Error.Ok)return false;
        file.SetValue("keys","start_with_keys",value);
        return file.Save(FileName)==Error.Ok;
    }

    internal static void Install(Harmony h)
    {
        HarmonyMethod Hook(string method)=>new(typeof(StartingKeys),method);
        h.Patch(AccessTools.Method(typeof(RunManager),"SetUpNewSingleplayer"),prefix:Hook(nameof(NewSolo)));
        h.Patch(AccessTools.Method(typeof(StartRunLobby),"BeginRunForAllPlayers"),prefix:Hook(nameof(HostStart)));
        h.Patch(AccessTools.Method(typeof(StartRunLobby),"BeginRunLocally"),prefix:Hook(nameof(ReceiveStart)));
        h.Patch(AccessTools.Method(typeof(RunManager),"SetUpNewMultiplayer"),prefix:Hook(nameof(NewParty)));
        h.Patch(AccessTools.Method(typeof(RunManager),"ToSave"),postfix:Hook(nameof(Checkpoint)));
        h.Patch(AccessTools.Method(typeof(RunManager),"CanonicalizeSave"),postfix:Hook(nameof(HostLoad)));
    }

    // Standard character select intentionally discards all modifiers. Consume
    // our marker before that callback, and bind it to this exact lobby only.
    private static void ReceiveStart(StartRunLobby __instance,ref List<ModifierModel> modifiers)
    {
        GrantedLobbies.Remove(__instance);
        if(!modifiers.Any(m=>m is CrownStartingKeys))return;
        GrantedLobbies.Add(__instance,new object());
        modifiers=modifiers.Where(m=>m is not CrownStartingKeys).ToList();
    }

    private static void NewParty(RunState state,StartRunLobby lobby)
    {
        if(GrantedLobbies.Remove(lobby) && state.RunModels.OfType<KeyJourney>().FirstOrDefault() is {} journey)
            journey.StartsWithKeys=true;
    }

    private static void NewSolo(RunState state)
    {
        if(state.RunModels.OfType<KeyJourney>().FirstOrDefault() is {} journey)
            journey.StartsWithKeys=Enabled;
    }

    // Vanilla broadcasts this list to every player, including the local host.
    // Never change the lobby's list, which can be reused after backing out.
    private static void HostStart(StartRunLobby __instance,ref List<ModifierModel> modifiers)
    {
        if(__instance.NetService.Type==NetGameType.Host &&
            __instance.GameMode is GameMode.Standard or GameMode.Dread && Enabled)
            modifiers=[..modifiers,ModelDb.Modifier<CrownStartingKeys>().ToMutable()];
    }

    private static void Checkpoint(RunManager __instance,SerializableRun __result)
    {
        if(!__instance.HasRunEnded && Summit.Current?.StartsWithKeys==true)
            __result.Modifiers.Add(new(){Id=ModelDb.Modifier<CrownStartingKeys>().Id});
    }

    // Multiplayer rebuilds the save through a temporary RunState before sending
    // it to peers. Restore the marker from that save, not the current preference.
    private static void HostLoad(SerializableRun save,SerializableRun __result)
    {
        var id=ModelDb.Modifier<CrownStartingKeys>().Id;
        if(save.Modifiers.Any(m=>m.Id==id) && !__result.Modifiers.Any(m=>m.Id==id))
            __result.Modifiers.Add(new(){Id=id});
    }
}

internal sealed partial class Picker
{
    private Button keySwitch=null!;
    private void AddKeySwitch()
    {
        keySwitch=ButtonAt(open,"",166,0,255,58,()=>
        {
            if(StartingKeys.Set(!StartingKeys.Enabled)) RefreshKeySwitch();
            else keySwitch.Text=Words.Pick("设置保存失败","Could not save");
        },Panel,21);
        keySwitch.Name="StartingKeys";
        foreach(string part in new[]{"slots","red","green","blue"})
            if(ClassicUi.Get("ui/topPanel/key_"+part) is {} texture)
                ClassicUi.Place(keySwitch,texture,new(31,29),48).Name=part;
        RefreshKeySwitch();
    }

    private void RefreshKeySwitch()
    {
        bool on=StartingKeys.Enabled;
        keySwitch.Text=on ? Words.Pick("开局三钥匙：开","Start with keys: On")
                          : Words.Pick("开局三钥匙：关","Start with keys: Off");
        keySwitch.TooltipText=Words.Pick("仅对新对局生效。联机以房主设置为准。",
            "Applies to new runs only. In co-op, the host decides.");
        keySwitch.AddThemeColorOverride("font_color",on?Gold:Muted);
        var normal=Box(Panel,on?Gold:Raised,7,1);
        foreach(var style in new[]{normal,keySwitch.GetThemeStylebox("hover"),keySwitch.GetThemeStylebox("pressed")})
        {
            style.ContentMarginLeft=61;
            style.ContentMarginRight=19;
        }
        keySwitch.AddThemeStyleboxOverride("normal",normal);
        foreach(var part in keySwitch.GetChildren().OfType<TextureRect>())
            if(part.Name!="slots")part.Visible=on;
        keySwitch.Size=new(keySwitch.GetThemeFont("font").GetStringSize(keySwitch.Text,fontSize:21).X+84,58);
    }
}
