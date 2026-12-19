// BridgeHelpers.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using ColonyManagerRedux.Managers;

namespace ColonyManagerRedux.BridgeTools;

internal static class BridgeHelpers
{
    /// <summary>The map with <paramref name="mapId"/> as its <c>uniqueID</c>; -1 is the current map.</summary>
    public static Map? ResolveMap(int mapId) =>
        mapId == -1 ? Find.CurrentMap : Find.Maps.FirstOrDefault(m => m.uniqueID == mapId);

    /// <summary>
    /// The job whose <see cref="ManagerJob.GetUniqueLoadID"/> is <paramref name="jobId"/> on any
    /// map, or whose bare load id it is on <paramref name="map"/>.
    /// </summary>
    public static ManagerJob? FindJob(string jobId, Map? map)
    {
        var byUniqueId = Find
            .Maps.SelectMany(m => Manager.For(m).JobTracker.Jobs)
            .FirstOrDefault(j => j.GetUniqueLoadID() == jobId);
        return byUniqueId
            ?? (
                map != null && int.TryParse(jobId, out var loadId)
                    ? Manager.For(map).JobTracker.Jobs.FirstOrDefault(j => j.LoadID == loadId)
                    : null
            );
    }

    public static object MapSummary(Map map) =>
        new { id = map.uniqueID, label = map.Parent?.Label ?? map.ToString() };

    /// <summary>Every log entry of <paramref name="manager"/>'s job loggers, oldest first.</summary>
    public static IEnumerable<ManagerLog> AllLogs(Manager manager) =>
        manager.CompsOfType<IJobLogger>().SelectMany(l => l.Logs);

    /// <summary>A log entry, as <c>cmr/describe_jobs</c> reports it.</summary>
    public static object LogSummary(ManagerLog log) =>
        new
        {
            job = log.JobLabelCap,
            date = log.LogDate,
            workDone = log.WorkDone,
            details = log.Details.Select(d => d.Text).ToList(),
        };

    /// <summary>The spawned free colonist on <paramref name="map"/> with this short or full name.</summary>
    public static Pawn? FindFreeColonist(Map map, string name) =>
        map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
            string.Equals(p.LabelShort, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Name?.ToStringFull, name, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>A job's state, as <c>cmr/describe_jobs</c> reports it.</summary>
    public static object JobSummary(ManagerJob job, bool recount) =>
        new
        {
            id = job.GetUniqueLoadID(),
            def = job.Def.defName,
            label = Safely(() => job.Tab.GetMainLabel(job)),
            subLabel = Safely(() => job.Tab.GetSubLabel(job)),
            managed = job.IsManaged,
            suspended = job.IsSuspended,
            error = FirstLine(job.CausedException?.Message),
            state = job.JobState.ToString(),
            priority = job.Priority,
            updateIntervalTicks = job.UpdateInterval.Ticks,
            ticksSinceLastUpdate = job.TicksSinceLastUpdate,
            ticksSinceShouldUpdate = job.TicksSinceShouldUpdate,
            shouldDoNow = job.ShouldDoNow,
            forceUpdatePending = job.IsForceUpdatePending,
            hasBeenUpdated = job.HasBeenUpdated,
            expectedAdditional = job.ExpectedAdditionalCount,
            expectedAdditionalFailed = job.ExpectedAdditionalCountFailed,
            trigger = TriggerSummary(job.Trigger, recount),
        };

    private static object? TriggerSummary(Trigger? trigger, bool recount)
    {
        switch (trigger)
        {
            case Trigger_Threshold threshold:
                var current = threshold.GetCurrentCountForDisplay(cached: !recount);
                return new
                {
                    type = nameof(Trigger_Threshold),
                    op = threshold.OpString,
                    target = threshold.TargetCount,
                    current,
                    countFailed = threshold.CountFailed,
                    stockpile = threshold.Stockpile?.label,
                };
            case Trigger_PawnKind pawnKind:
                return new
                {
                    type = nameof(Trigger_PawnKind),
                    pawnKind = pawnKind.pawnKind?.defName,
                    counts = Enumerable
                        .Range(0, pawnKind.CountTargets.Length)
                        .Select(i => (AgeAndSex)i)
                        .ToDictionary(
                            a => a.ToString(),
                            a => new
                            {
                                target = pawnKind.GetTargetFor(a),
                                current = pawnKind.GetCountFor(a, cached: !recount),
                            }
                        ),
                };
            case null:
                return null;
            default:
                return new { type = trigger.GetType().Name, state = trigger.State };
        }
    }

    private const int MaxSteps = 100_000;
    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Runs <paramref name="coroutine"/> on the game's coroutine list, stepping that whole list
    /// until it completes or the step or time limit is reached (then it's cancelled), without
    /// advancing game time. Stepping the whole list also completes
    /// the coroutines the run waits on that were started outside it, such as a cache update a
    /// paused game left pending.
    /// </summary>
    public static (bool completed, int steps, Exception? exception) RunCoroutineNow(
        Coroutine coroutine,
        string debugHandle
    )
    {
        var handle = MultiTickCoroutineManager.StartCoroutine(coroutine, debugHandle: debugHandle);
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        var stopwatch = Stopwatch.StartNew();
        var steps = 0;
        while (!handle.IsCompleted && steps < MaxSteps && stopwatch.Elapsed < MaxDuration)
        {
            coroutines.GameComponentTick();
            steps++;
        }
        var completed = handle.IsCompleted;
        if (!completed)
        {
            handle.Cancel();
        }
        return (completed, steps, handle.Exception);
    }

    /// <summary>The text <paramref name="get"/> returns, or the exception it throws.</summary>
    public static string Safely(Func<string> get)
    {
        try
        {
            return get();
        }
        catch (Exception ex)
        {
            return $"<{ex.GetType().Name}: {ex.Message}>";
        }
    }

    public static string? FirstLine(string? text) => text?.Split(['\n'], 2)[0].TrimEnd('\r');

    /// <summary>
    /// Each error message's repeat count in the log now, for <see cref="NewLogErrors"/>.
    /// </summary>
    public static Dictionary<LogMessage, int> SnapshotLogErrors() =>
        Log
            .Messages.Where(m => m.type == LogMessageType.Error)
            .ToDictionary(m => m, m => m.repeats);

    /// <summary>
    /// The first line of each error logged since <paramref name="snapshot"/>, a repeat of an
    /// earlier error included.
    /// </summary>
    public static List<string?> NewLogErrors(Dictionary<LogMessage, int> snapshot) =>
        [
            .. Log
                .Messages.Where(m =>
                    m.type == LogMessageType.Error
                    && (!snapshot.TryGetValue(m, out var repeats) || m.repeats > repeats)
                )
                .Select(m => FirstLine(m.text)),
        ];
}
