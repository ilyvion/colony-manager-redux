// JobRun.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>The work behind <c>cmr/run_jobs</c>.</summary>
internal static class JobRun
{
    /// <summary>
    /// Runs <paramref name="startJob"/>, or the manager loop when it's null, to completion, and
    /// reports what the run changed.
    /// </summary>
    public static object Run(Map map, ManagerJob? startJob, bool force, bool recount)
    {
        var manager = Manager.For(map);
        var tracker = manager.JobTracker;
        if (RunRefusal(map, tracker, startJob) is { } refusal)
        {
            return refusal;
        }

        List<ManagerJob> forced =
            startJob != null ? [startJob] : [.. tracker.Jobs.Where(j => j.IsManaged)];
        PrepareJobs(map, forced, force, recount);

        var before = tracker.Jobs.ToDictionary(j => j, RunState.Of);
        var logsBefore = AllLogs(manager).ToHashSet();
        var designationsBefore = CountDesignations(map);

        var coroutine = startJob != null ? manager.TryDoJobWork(startJob) : manager.TryDoWork();
        var (completed, steps, exception) =
            coroutine == null ? (true, 0, null) : RunCoroutineNow(coroutine, "cmr/run_jobs");

        var newLogs = AllLogs(manager).Where(l => !logsBefore.Contains(l)).ToList();
        var designationsAfter = CountDesignations(map);
        var designations = DesignationChanges(designationsBefore, designationsAfter);

        var ran = tracker
            .Jobs.Where(j =>
                j == startJob
                || newLogs.Any(l => l.IsForJob(j))
                || (before.TryGetValue(j, out var b) && b.ChangedTo(RunState.Of(j)))
            )
            .ToList();

        var message =
            !completed ? $"The run didn't finish after {steps} coroutine steps and was cancelled."
            : coroutine == null ? "No job was due; nothing ran."
            : startJob != null ? $"Ran {startJob.GetUniqueLoadID()}; {ran.Count} job(s) ran in all."
            : $"Ran the manager loop; {ran.Count} job(s) ran.";
        return new
        {
            success = completed,
            message,
            map = MapSummary(map),
            logs = newLogs
                .Select(l => new
                {
                    job = l.JobLabelCap,
                    date = l.LogDate,
                    workDone = l.WorkDone,
                    details = l.Details.Select(d => d.Text).ToList(),
                })
                .ToList(),
            exception = FirstLine(exception?.Message),
            steps,
            designations,
            jobs = ran.Select(j => JobSummary(j, recount: false)).ToList(),
        };
    }

    /// <summary>Why the map's jobs can't be run now, or null if they can.</summary>
    private static object? RunRefusal(Map map, JobTracker tracker, ManagerJob? startJob)
    {
        if (tracker.IsRunningJobs)
        {
            var colonists = map
                .mapPawns.AllPawnsSpawned.Where(p =>
                    p.CurJobDef == ManagerJobDefOf.ManagingAtManagingStation
                )
                .Select(p => p.LabelShortCap)
                .ToList();
            var aiManagers = map
                .listerBuildings.AllBuildingsColonistOfClass<Building_AIManager>()
                .Where(b => b.IsRunningWork)
                .Select(b => b.ThingID)
                .ToList();
            return new
            {
                success = false,
                message = "The map's jobs are already being run; a second run would break the one-at-a-time rule.",
                managing = new { colonists, aiManagers },
            };
        }
        if (startJob != null)
        {
            if (!startJob.IsManaged)
            {
                return new
                {
                    success = false,
                    message = $"Job {startJob.GetUniqueLoadID()} isn't managed.",
                };
            }
            if (startJob.IsSuspended)
            {
                return new
                {
                    success = false,
                    message = $"Job {startJob.GetUniqueLoadID()} is suspended"
                        + (
                            startJob.CausedException != null
                                ? $" ({FirstLine(startJob.CausedException.Message)})"
                                : ""
                        )
                        + ".",
                };
            }
        }
        return null;
    }

    private static void PrepareJobs(Map map, List<ManagerJob> jobs, bool force, bool recount)
    {
        if (force)
        {
            foreach (var job in jobs)
            {
                job.Untouch();
            }
        }
        if (!recount)
        {
            return;
        }
        map.resourceCounter.UpdateResourceCounts();
        foreach (var job in jobs)
        {
            if (job.Trigger is Trigger_Threshold threshold)
            {
                _ = threshold.GetCurrentCount(cached: false);
            }
        }
    }

    private static Dictionary<string, object> DesignationChanges(
        Dictionary<string, int> before,
        Dictionary<string, int> after
    ) =>
        before
            .Keys.Union(after.Keys)
            .Select(d =>
                (
                    def: d,
                    before: before.TryGetValue(d, out var n) ? n : 0,
                    after: after.TryGetValue(d, out var m) ? m : 0
                )
            )
            .Where(d => d.before != d.after)
            .OrderBy(d => d.def)
            .ToDictionary(d => d.def, d => (object)new { d.before, d.after });

    private static IEnumerable<ManagerLog> AllLogs(Manager manager) =>
        manager.CompsOfType<IJobLogger>().SelectMany(l => l.Logs);

    private static Dictionary<string, int> CountDesignations(Map map) =>
        map
            .designationManager.AllDesignations.GroupBy(d => d.def.defName)
            .ToDictionary(g => g.Key, g => g.Count());

    /// <summary>What shows that a job ran: it was marked updated this tick, or was suspended.</summary>
    private readonly struct RunState(bool touchedNow, bool suspended)
    {
        private bool TouchedNow { get; } = touchedNow;
        private bool Suspended { get; } = suspended;

        public static RunState Of(ManagerJob job) =>
            new(
                job.HasBeenUpdated && job.TicksSinceLastUpdate == 0 && !job.IsForceUpdatePending,
                job.IsSuspended
            );

        public bool ChangedTo(RunState after) =>
            (!TouchedNow && after.TouchedNow) || (!Suspended && after.Suspended);
    }
}
