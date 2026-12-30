using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Test;

namespace HeartLab;

// Standalone training has its own memory store. Even a victory hook that
// unconditionally saves progress cannot write to the current profile.
internal static class Practice
{
    private sealed record Session(Challenge Kit, EncounterModel Fight,bool Full,SaveManager Previous,SaveManager Memory);
    private static Session? current;
    private static bool leaving;
    internal static bool RunActive => current!=null && RunManager.Instance.IsInProgress;
    internal static EncounterModel? Fight => current?.Fight;
    // If a separately installed training mod starts its own run, leave its map alone.
    private static readonly Lazy<System.Reflection.PropertyInfo?> external=new(()=>
        AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x=>x.GetName().Name=="TrainingGround")
            ?.GetType("TrainingGround.TrainingConfig")?.GetProperty("SessionActive"));
    internal static bool SessionActive=>current!=null || external.Value?.GetValue(null) is true;

    internal static void Begin(Challenge kit,EncounterModel fight,bool full)
    {
        var previous=SaveManager.Instance;
        var memory=new SaveManager(new MockGodotFileIo("user://heartlab-practice"),true);
        current=new(kit,fight,full,previous,memory);
        SaveManager.MockInstanceForTesting(memory);
        memory.InitProfileId(1);
        memory.InitSettingsDataForTest();
        memory.InitPrefsDataForTest();
        memory.InitProgressData();
        memory.Progress.EnableFtues=false;
        // Keep the player's display, speed and accessibility choices but never
        // share progress or a save destination between the two runs.
        CopyOptions(previous.SettingsSave,memory.SettingsSave);
        CopyOptions(previous.PrefsSave,memory.PrefsSave);
    }

    private static void CopyOptions<T>(T from,T to)
    {
        foreach(var p in typeof(T).GetProperties())
            if(p.CanRead && p.SetMethod is {IsPublic:true,IsStatic:false} &&
                (p.PropertyType.IsValueType || p.PropertyType==typeof(string)))
                p.SetValue(to,p.GetValue(from));
    }

    internal static void Clear()
    {
        if(current is not {} session)return;
        current=null;
        if(SaveManager.Instance!=session.Memory)return;
        SaveManager.ClearInstanceForTesting();
        if(SaveManager.Instance!=session.Previous) SaveManager.MockInstanceForTesting(session.Previous);
    }

    internal static void Install(Harmony h)
    {
        void Patch(Type type,string name,string method,bool after=false)
        {
            var action=new HarmonyMethod(typeof(Practice),method);
            h.Patch(AccessTools.Method(type,name),prefix:after?null:action,postfix:after?action:null);
        }
        Patch(typeof(RunManager),nameof(RunManager.CleanUp),nameof(Clear),true);
        Patch(typeof(NCombatUi),"OnCombatWon",nameof(Finish));
        Patch(typeof(NRun),nameof(NRun.ShowGameOverScreen),nameof(Finish));
        Patch(typeof(NPauseMenu),"RefreshLabels",nameof(Labels),true);
        Patch(typeof(NPauseMenu),"OnGiveUpButtonPressed",nameof(Retry));
        Patch(typeof(NPauseMenu),"OnSaveAndQuitButtonPressed",nameof(Exit));
    }

    private static void Labels(NPauseMenu __instance)
    {
        if(!RunActive)return;
        var group=__instance.GetNode<Control>("%ButtonContainer");
        group.GetNode<MegaLabel>("GiveUp/Label").SetTextAutoSize(Words.Pick("重新挑战","Retry"));
        group.GetNode<MegaLabel>("SaveAndQuit/Label").SetTextAutoSize(Words.Pick("退出训练","Exit Rematch"));
    }

    private static bool Exit()=>Leave(false);
    private static bool Retry()=>Leave(true);
    private static bool Leave(bool retry)
    {
        if(!RunActive)return true;
        NCapstoneContainer.Instance?.Close();
        RunManager.Instance.IsPaused=false;
        if(retry)Restart();
        else if(!leaving)TaskHelper.RunSafely(NGame.Instance!.ReturnToMainMenu());
        return false;
    }

    private static bool Finish()
    {
        if(!RunActive)return true;
        Restart();
        return false;
    }

    internal static void Restart()
    {
        if(current is not {} session || leaving)return;
        leaving=true;
        Callable.From(()=>{_=TaskHelper.RunSafely(Replay(session));}).CallDeferred();
    }

    private static async Task Replay(Session session)
    {
        try
        {
            var game=NGame.Instance!;
            await game.ToSignal(game.GetTree().CreateTimer(.8),SceneTreeTimer.SignalName.Timeout);
            if(!ReferenceEquals(current,session))return;
            await game.ReturnToMainMenu();
            await session.Kit.Start(session.Fight,session.Full);
        }
        finally { leaving=false; }
    }
}
