// ColonyManagerReduxBridgeTools.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>GABS tools for checking Colony Manager Redux in a live game.</summary>
public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Reports the manager state of a map.</summary>
    [Tool(
        "cmr/describe_jobs",
        Description = "Report a map's manager state. Lists every job's status, trigger and counts. "
            + "Lists the colonists and AI managers managing. Includes the latest manager log entries. "
            + "Read-only.",
        ResultDescription = "Returns success, map, isRunningJobs, nextJob, managing { colonists, "
            + "aiManagers }, jobs (one summary per job) and logs."
    )]
    public static object DescribeJobs(
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1,
        [ToolParameter(
            Description = "Report only this job: its unique load id (any map) or bare load id (this map)."
        )]
            string jobId = "",
        [ToolParameter(Description = "Number of latest manager log entries to include.")]
            int logs = 5,
        [ToolParameter(
            Description = "Recount the triggers' counts instead of reading the cached counts."
        )]
            bool recount = false
    )
    {
        var map = ResolveMap(mapId);
        ManagerJob? onlyJob = null;
        if (!string.IsNullOrEmpty(jobId))
        {
            onlyJob = FindJob(jobId, map);
            if (onlyJob == null)
            {
                return new { success = false, message = $"No job has the id '{jobId}'." };
            }
            map = onlyJob.Manager;
        }
        if (map == null)
        {
            return new
            {
                success = false,
                message = mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.",
            };
        }

        var manager = Manager.For(map);
        var tracker = manager.JobTracker;
        if (recount)
        {
            map.resourceCounter.UpdateResourceCounts();
        }

        var colonists = map
            .mapPawns.AllPawnsSpawned.Where(p =>
                p.CurJobDef == ManagerJobDefOf.ManagingAtManagingStation
            )
            .Select(p => p.LabelShortCap)
            .ToList();
        var aiManagers = map
            .listerBuildings.AllBuildingsColonistOfClass<Building_AIManager>()
            .Select(b => new
            {
                thingId = b.ThingID,
                powered = b.Powered,
                isRunningWork = b.IsRunningWork,
            })
            .ToList();

        var jobs = (onlyJob != null ? [onlyJob] : tracker.Jobs)
            .Select(j => JobSummary(j, recount))
            .ToList();

        var logEntries = manager
            .CompsOfType<IJobLogger>()
            .SelectMany(l => l.Logs)
            .Where(l => onlyJob == null || l.IsForJob(onlyJob))
            .ToList();
        var latestLogs = logEntries
            .Skip(Math.Max(0, logEntries.Count - Math.Max(0, logs)))
            .Select(l => new
            {
                job = l.JobLabelCap,
                date = l.LogDate,
                workDone = l.WorkDone,
                details = l.Details.Select(d => d.Text).ToList(),
            })
            .ToList();

        return new
        {
            success = true,
            message = $"{jobs.Count} job(s) on {map}.",
            map = MapSummary(map),
            isRunningJobs = tracker.IsRunningJobs,
            nextJob = tracker.NextJob?.GetUniqueLoadID(),
            managing = new { colonists, aiManagers },
            jobs,
            logs = latestLogs,
        };
    }
}
