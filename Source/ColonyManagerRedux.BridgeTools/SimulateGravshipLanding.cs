// SimulateGravshipLanding.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_5
using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>
    /// Runs the gravship job transfer between two maps' managers without flying a gravship.
    /// </summary>
    [Tool(
        "cmr/simulate_gravship_landing",
        Description = "Run the gravship job transfer between two maps without a gravship. "
            + "Exports the source map's transferable jobs as takeoff does. "
            + "Loads them and decides the landing action as landing does on the target map. "
            + "Applies it unless dryRun; for Ask it opens the real conflict dialog. "
            + "Source and target may be the same map, which duplicates its jobs. "
            + "Imported jobs stay on the target map.",
        ResultDescription = "Returns success, message, source and target maps, resolution, "
            + "exportedBytes, loadedJobs [{ def, label }], localConflicting, gravshipConflicting, "
            + "action, replacedAutoCreated (local job ids an Import deletes), dialogOpen (window type "
            + "or null), targetJobsAfter [{ id, def, label, managed }] and launchWarning "
            + "{ wouldWarn, leftBehind } (null unless checkLaunchWarning)."
    )]
    public static Task<object> SimulateGravshipLanding(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(
            Description = "Map uniqueID the gravship takes off from. -1 is the current map."
        )]
            int sourceMapId = -1,
        [ToolParameter(Description = "Map uniqueID the gravship lands on. -1 is the current map.")]
            int targetMapId = -1,
        [ToolParameter(
            Description = "AlwaysAsk, KeepLocalJobs, KeepGravshipJobs or MergeJobs, for this call only. "
                + "Empty uses the mod setting."
        )]
            string resolution = "",
        [ToolParameter(Description = "Report the decision without importing or deleting any job.")]
            bool dryRun = false,
        [ToolParameter(
            Description = "Report whether launching from the source map without a manager database would warn."
        )]
            bool checkLaunchWarning = true
    ) =>
        GravshipLanding.RunAsync(
            ctx,
            sourceMapId,
            targetMapId,
            resolution,
            dryRun,
            checkLaunchWarning,
            cancellationToken
        );
}

/// <summary>The body of <c>cmr/simulate_gravship_landing</c>.</summary>
internal static class GravshipLanding
{
    public static async Task<object> RunAsync(
        IRimBridgeContext ctx,
        int sourceMapId,
        int targetMapId,
        string resolution,
        bool dryRun,
        bool checkLaunchWarning,
        CancellationToken cancellationToken
    )
    {
        var source = ResolveMap(sourceMapId);
        if (source == null)
        {
            return new { success = false, message = $"No source map has the id {sourceMapId}." };
        }
        var target = ResolveMap(targetMapId);
        if (target == null)
        {
            return new { success = false, message = $"No target map has the id {targetMapId}." };
        }

        GravshipJobConflictResolution conflictResolution;
        if (string.IsNullOrEmpty(resolution))
        {
            conflictResolution = ColonyManagerReduxMod.Settings.GravshipJobConflictResolution;
        }
        else if (!Enum.TryParse(resolution, ignoreCase: true, out conflictResolution))
        {
            return new
            {
                success = false,
                message = $"Unknown resolution '{resolution}'. Use one of: "
                    + string.Join(", ", Enum.GetNames<GravshipJobConflictResolution>())
                    + ".",
            };
        }

        var sourceManager = Manager.For(source);
        var targetManager = Manager.For(target);

        object? launchWarning = null;
        if (checkLaunchWarning)
        {
            var leftBehind = RimWorld_GravshipUtility_PreLaunchConfirmation.LeftBehindJobCount(
                sourceManager.JobTracker.JobList
            );
            launchWarning = new
            {
                wouldWarn = RimWorld_GravshipUtility_PreLaunchConfirmation.ShouldWarn(
                    hasManagerDatabase: false,
                    leftBehind
                ),
                leftBehind,
            };
        }

        var bytes = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(
            sourceManager
        );
        var comp = new CompManagerDatabase { JobTransferData = bytes };
        var gravshipJobs = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(
            comp,
            targetManager
        );
        var loadedJobs = gravshipJobs
            .Select(j => new { def = j.Def.defName, label = Safely(() => j.Tab.GetMainLabel(j)) })
            .ToList();

        var localJobs = targetManager.JobTracker.JobList.ToList();
        var action = Verse_WorldComponent_GravshipController_LandingEnded.DetermineLandingAction(
            localJobs,
            gravshipJobs,
            conflictResolution
        );
        var localConflicting =
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount(localJobs);
        var gravshipConflicting =
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount(gravshipJobs);
        var replacedAutoCreated =
            action == GravshipLandingAction.Import
                ? Verse_WorldComponent_GravshipController_LandingEnded
                    .AutoCreatedJobsReplacedBy(localJobs, gravshipJobs)
                    .Select(j => j.GetUniqueLoadID())
                    .ToList()
                : [];

        string? dialogOpen = null;
        if (!dryRun)
        {
            Verse_WorldComponent_GravshipController_LandingEnded.ApplyLandingAction(
                action,
                targetManager,
                localJobs,
                gravshipJobs,
                askPlayer: () =>
                    Verse_WorldComponent_GravshipController_LandingEnded.AskPlayer(
                        targetManager,
                        localJobs,
                        gravshipJobs
                    )
            );
            if (action == GravshipLandingAction.Ask)
            {
                await ctx.Game.NextFrameAsync(cancellationToken);
                dialogOpen = Find
                    .WindowStack.Windows.FirstOrDefault(w => w is Dialog_GravshipJobConflict)
                    ?.GetType()
                    .Name;
            }
        }

        var targetJobsAfter = targetManager
            .JobTracker.Jobs.Select(j => new
            {
                id = j.GetUniqueLoadID(),
                def = j.Def.defName,
                label = Safely(() => j.Tab.GetMainLabel(j)),
                managed = j.IsManaged,
            })
            .ToList();

        var failed = bytes.Length == 0;
        return new
        {
            success = !failed,
            message = failed ? "Exporting the source map's jobs wrote nothing; see Player.log."
            : dryRun
                ? $"Dry run: {action} with {gravshipJobs.Count} gravship job(s); nothing changed."
            : action == GravshipLandingAction.Ask
                ? $"Ask: {(dialogOpen != null ? "the conflict dialog is open" : "no conflict dialog opened")}."
            : $"Applied {action} with {gravshipJobs.Count} gravship job(s).",
            source = MapSummary(source),
            target = MapSummary(target),
            resolution = conflictResolution.ToString(),
            exportedBytes = bytes.Length,
            loadedJobs,
            localConflicting,
            gravshipConflicting,
            action = action.ToString(),
            replacedAutoCreated,
            dialogOpen,
            targetJobsAfter,
            launchWarning,
        };
    }
}
#endif
