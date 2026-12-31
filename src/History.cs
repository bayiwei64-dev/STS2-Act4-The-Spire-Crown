using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace HeartLab;

internal enum Outcome { Ordinary, Summit, Fallen }

// A name is only meaningful within the active profile. Keep the index small;
// reload just the selected run and reject a stale selection after a switch.
internal sealed record Win(string Name, int Profile, long Time, string Seed, string Hero, int Ascension,
                           int Cards, int Relics, int PlayerIndex, ulong PlayerId, int PartySize, Outcome Result, bool Dread=false)
{
    public RunHistory Load()
    {
        if (SaveManager.Instance.CurrentProfileId != Profile)
            throw new InvalidDataException(Words.Pick("存档已切换，请重新选择战绩。","Profile changed. Select a run again."));
        var run = ModHelper.LoadRunHistory(Name);
        if (run == null || History.Describe(run, Name, Profile, History.LocalPlayer) != this)
            throw new InvalidDataException(Words.Pick("战绩已变更，请重新打开「再战」。","Run history changed. Reopen Rematch."));
        return run;
    }
}

internal static class History
{
    internal static ulong LocalPlayer => PlatformUtil.GetLocalPlayerId(PlatformUtil.PrimaryPlatform);

    internal static Outcome? Classify(RunHistory run)
    {
        var last = run.MapPointHistory.Count == 4
            ? run.MapPointHistory[3].LastOrDefault()?.Rooms.LastOrDefault()?.ModelId : null;
        if (run.Win) return last?.Entry == "TOWER_TRIAL" ? Outcome.Summit : Outcome.Ordinary;
        return !run.WasAbandoned && last?.Entry is "GATE_TRIAL" or "TOWER_TRIAL" &&
            run.KilledByEncounter == last ? Outcome.Fallen : null;
    }

    internal static Win? Describe(RunHistory run, string name, int profile, ulong localPlayer)
    {
        if (Classify(run) is not {} result) return null;
        // Solo player IDs are not necessarily the account ID. Never fall back to
        // the host's deck for a multiplayer history missing the local player.
        int index = run.Players.Count == 1 ? 0 : run.Players.FindIndex(p => p.Id == localPlayer);
        if (index < 0) return null;
        var me = run.Players[index];
        _ = DateTimeOffset.FromUnixTimeSeconds(run.StartTime);
        return new(name, profile, run.StartTime, run.Seed, me.Character.Entry, run.Ascension,
            me.Deck.Count(), me.Relics.Count(), index, me.Id, run.Players.Count, result, run.GameMode==GameMode.Dread);
    }

    // ModHelper uses the game's current save manager. Yield between batches instead
    // of racing the game on a worker thread while the user changes profiles.
    internal static async Task<(Win[] Wins,int Skipped)> Scan(int profile, Func<int,int,Task> yieldFrame,
        CancellationToken cancellation)
    {
        var names = ModHelper.GetRunHistoryNames();
        var local = LocalPlayer;
        var found = new Dictionary<(long,string,string),Win>();
        int skipped = 0;
        var budget = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < names.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (SaveManager.Instance.CurrentProfileId != profile) throw new OperationCanceledException();
            try
            {
                var run = ModHelper.LoadRunHistory(names[i]);
                if (run == null) skipped++;
                else if (Describe(run,names[i],profile,local) is {} win)
                    found.TryAdd((win.Time,win.Seed,win.Hero),win);
            }
            catch (Exception e)
            {
                // Obsolete content in one run must not hide the other runs.
                skipped++;
                Godot.GD.Print($"[HeartLab] Skipping history entry: {e.GetType().Name}");
            }
            if (budget.ElapsedMilliseconds >= 8 && i+1 < names.Count)
            {
                await yieldFrame(i+1, names.Count);
                budget.Restart();
            }
        }
        return (found.Values.OrderByDescending(w => w.Time).ToArray(),skipped);
    }
}
