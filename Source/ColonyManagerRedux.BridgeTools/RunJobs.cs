// RunJobs.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Runs a manager job, or the manager loop, now and to completion.</summary>
    [Tool(
        "cmr/run_jobs",
        Description = "Run a manager job, or the manager loop, now and to completion, without a colonist and without advancing game time. "
            + "Goes through the manager's real path: errors suspend the job, runs are logged and the job is marked updated. "
            + "A job that does no work or throws chains into the next due job, as in a manager's run. "
            + "Refused while a colonist or AI manager is running the map's jobs. "
            + "The job's work (designations, bills, slaughter marks, ...) stays in the game.",
        ResultDescription = "Returns success, message, map, logs (entries added, as in cmr/describe_jobs), "
            + "exception (one that escaped the run; a job's own errors suspend it and show as its error), "
            + "steps (coroutine steps pumped), designations ({ defName: { before, after } } for the defs whose count changed) "
            + "and jobs (the cmr/describe_jobs summary of every job that ran or was suspended)."
    )]
    public static object RunJobs(
        [ToolParameter(
            Description = "Run this job first, due or not: its unique load id (any map) or bare load id (this map). "
                + "Empty runs the loop from the next due job, as a manager would."
        )]
            string jobId = "",
        [ToolParameter(
            Description = "Mark the job (or, with no jobId, every managed job) as due before running."
        )]
            bool force = true,
        [ToolParameter(Description = "Refresh resource counts and threshold counts first.")]
            bool recount = true,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1
    )
    {
        var map = ResolveMap(mapId);
        ManagerJob? startJob = null;
        if (!string.IsNullOrEmpty(jobId))
        {
            startJob = FindJob(jobId, map);
            if (startJob == null)
            {
                return Failure($"No job has the id '{jobId}'.");
            }
            map = startJob.Manager;
        }
        return map == null
            ? Failure(mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.")
            : JobRun.Run(map, startJob, force, recount);
    }
}
