// OpenManager.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Opens the Manager window on a tab, with a job selected and a search set.</summary>
    [Tool(
        "cmr/open_manager",
        Description = "Open the Manager window on a tab, as the manager station's gizmo does. "
            + "Optionally selects a job and sets the job list's search, and takes a screenshot. "
            + "Switches to the job's or the given map first. The window stays open.",
        ResultDescription = "Returns success, message, map, tab (ManagerDef defName), tabLabel, available, "
            + "disabledReason (when the tab can't be opened), selectedJob (unique load id), "
            + "search { text, applied } and screenshotPath (with screenshot)."
    )]
    public static async Task<object> OpenManager(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(
            Description = "ManagerDef defName (CM_HuntingManager) or its short name (hunting, overview, logs, importexport). "
                + "Empty: the selected job's tab, else the window's current tab."
        )]
            string tab = "",
        [ToolParameter(
            Description = "Select this job: its unique load id (any map) or bare load id (the map). "
                + "The tab must list it; Overview and Logs list every job."
        )]
            string jobId = "",
        [ToolParameter(
            Description = "Text for the search box above the tab's job list (the Overview's search on Overview). "
                + "Empty clears it. Power, Trading and Import/Export have no job-list search."
        )]
            string search = "",
        [ToolParameter(Description = "Take a screenshot once the window has drawn.")]
            bool screenshot = false,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map, or the job's map.")]
            int mapId = -1
    )
    {
        var (map, def, job, error) = ResolveOpenManagerInputs(tab, jobId, mapId);
        if (error != null)
        {
            return Failure(error);
        }

        var shown = await ManagerWindow.ShowAsync(ctx, map!, def, job, search, cancellationToken);
        var shownTab = shown.Tab;
        if (shownTab == null)
        {
            return new
            {
                success = false,
                message = $"The {shown.DefName} tab can't be opened: {shown.DisabledReason}",
                map = MapSummary(map!),
                tab = shown.DefName,
                available = false,
                disabledReason = shown.DisabledReason,
            };
        }
        if (job != null && !shownTab.ListsJob(job))
        {
            // The window's current tab, chosen with no tab named, doesn't list the job.
            return Failure(NotListedMessage(shown.DefName, job));
        }

        var (screenshotPath, screenshotError) = screenshot
            ? await TakeScreenshotAsync(ctx, $"cmr-{shown.DefName}", cancellationToken)
            : (null, null);

        var searchNotApplied = shown.SearchApplied == false && search.Length > 0;
        var message =
            searchNotApplied ? $"Opened {shown.DefName}, but it has no job-list search to set."
            : screenshotError != null
                ? $"Opened {shown.DefName}, but the screenshot failed: {screenshotError}"
            : $"Opened {shown.DefName} on {map}.";
        return new
        {
            success = !searchNotApplied && screenshotError == null,
            message,
            map = MapSummary(map!),
            tab = shown.DefName,
            tabLabel = shownTab.Label,
            available = true,
            disabledReason = (string?)null,
            selectedJob = shownTab.Selected?.GetUniqueLoadID(),
            search = new { text = search, applied = shown.SearchApplied ?? false },
            screenshotPath,
        };
    }

    /// <summary>
    /// The map, tab and job <c>cmr/open_manager</c>'s arguments name, or why they don't fit
    /// together. The map is the job's when a job is named; the tab, the job's tab when no tab is.
    /// </summary>
    private static (
        Map? map,
        ManagerDef? def,
        ManagerJob? job,
        string? error
    ) ResolveOpenManagerInputs(string tab, string jobId, int mapId)
    {
        var map = ResolveMap(mapId);
        if (mapId != -1 && map == null)
        {
            return (null, null, null, $"No map has the id {mapId}.");
        }

        ManagerJob? job = null;
        if (!string.IsNullOrEmpty(jobId))
        {
            job = FindJob(jobId, map);
            if (job == null)
            {
                return (null, null, null, $"No job has the id '{jobId}'.");
            }
            if (mapId != -1 && job.Manager.map != map)
            {
                return (
                    null,
                    null,
                    null,
                    $"Job {jobId} is on {job.Manager.map}, not on map {mapId}."
                );
            }
            map = job.Manager.map;
        }
        if (map == null)
        {
            return (null, null, null, "No map is loaded.");
        }

        if (string.IsNullOrEmpty(tab))
        {
            return (map, job?.Tab.Def, job, null);
        }
        var def = JobSetup.ResolveManagerDef(tab);
        if (def == null)
        {
            return (
                null,
                null,
                null,
                $"No ManagerDef is named '{tab}'. Known: "
                    + string.Join(", ", DefDatabase<ManagerDef>.AllDefs.Select(d => d.defName))
                    + "."
            );
        }
        var targetTab = Manager.For(map).Tabs.FirstOrDefault(t => t.Def == def);
        if (job != null && targetTab != null && !targetTab.ListsJob(job))
        {
            return (null, null, null, NotListedMessage(def.defName, job));
        }
        return (map, def, job, null);
    }

    private static string NotListedMessage(string tabDefName, ManagerJob job) =>
        $"The {tabDefName} tab doesn't list job {job.GetUniqueLoadID()} ({job.Def.defName}).";

    /// <summary>Takes a screenshot through <c>rimworld/take_screenshot</c>.</summary>
    private static async Task<(string? path, string? error)> TakeScreenshotAsync(
        IRimBridgeContext ctx,
        string fileName,
        CancellationToken cancellationToken
    )
    {
        var shot = await ctx.Tools.CallAsync(
            "rimworld/take_screenshot",
            new { fileName, includeTargets = false },
            cancellationToken: cancellationToken
        );
        return shot.Succeeded() && shot.TryReadResult<string>(out var path, "path")
            ? (path, null)
            : (null, shot.Error?.ToString() ?? "The screenshot returned no path.");
    }
}
