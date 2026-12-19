// AddJob.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Creates a manager job with its targets and trigger set, and adds it to the map.</summary>
    [Tool(
        "cmr/add_job",
        Description = "Create a manager job of any type and add it to the map's manager, as the Manage button does. "
            + "Sets its targets, trigger and type-specific options. "
            + "Power and Trading have one job per map: their existing job is reused and changed. "
            + "With managed=false the job isn't added; it only exists selected in its tab (use with show). "
            + "The job stays in the game.",
        ResultDescription = "Returns success, message, map, created (false when a Power/Trading job was reused), "
            + "job (the cmr/describe_jobs summary), skipped ([{ name, reason }] for unknown, unsuitable or "
            + "unused inputs) and shown { tab, available, disabledReason } with show."
    )]
    public static async Task<object> AddJob(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(
            Description = "Required. ManagerDef defName (CM_HuntingManager) or its short name (hunting), case-insensitive. "
                + "Built in: hunting, foraging, forestry, mining, livestock, production, power, trading."
        )]
            string manager = "",
        [ToolParameter(
            Description = "Def names whose meaning depends on the job. Hunting: PawnKindDefs. Livestock: one PawnKindDef (required). "
                + "Foraging/Forestry: plant ThingDefs. Mining: mineral ThingDefs, or buildings as 'building:Wall'. "
                + "Production: one RecipeDef (required). Replaces the job's default targets when given."
        )]
            string[]? targets = null,
        [ToolParameter(Description = "Threshold trigger target count. -1 keeps the default.")]
            int targetCount = -1,
        [ToolParameter(
            Description = "Threshold trigger operator: LowerThan, Equals, HigherThan or NotEquals. Empty keeps the default."
        )]
            string op = "",
        [ToolParameter(
            Description = "Production: MaintainStock or ConsumeSurplus. Trading: AutoTrade or PreTrade. Empty keeps the default."
        )]
            string mode = "",
        [ToolParameter(Description = "Hunting: Meat or Leather. Empty keeps the default.")]
            string resource = "",
        [ToolParameter(
            Description = "Trading: sell entries, 'Steel:200' (sell over 200) or 'category:Medicine:5'."
        )]
            string[]? sell = null,
        [ToolParameter(
            Description = "Trading: buy entries, 'Steel:200' (buy up to 200) or 'category:Medicine:5'."
        )]
            string[]? buy = null,
        [ToolParameter(Description = "Trading: silver to keep. -1 keeps the current value.")]
            int reserveSilver = -1,
        [ToolParameter(Description = "Update interval in ticks. -1 keeps the default.")]
            int updateIntervalTicks = -1,
        [ToolParameter(
            Description = "Add the job to the manager as managed. False leaves it unmanaged and unadded, as a new job in its tab is."
        )]
            bool managed = true,
        [ToolParameter(
            Description = "Open the Manager window on the job's tab with the job selected."
        )]
            bool show = false,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1
    )
    {
        var map = ResolveMap(mapId);
        if (map == null)
        {
            return Failure(mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.");
        }
        var def = JobSetup.ResolveManagerDef(manager);
        if (def == null)
        {
            return Failure(
                $"No ManagerDef is named '{manager}'. Known: "
                    + string.Join(", ", DefDatabase<ManagerDef>.AllDefs.Select(d => d.defName))
                    + "."
            );
        }

        var request = new JobSetup.Request(
            [.. (targets ?? []).Where(t => !string.IsNullOrWhiteSpace(t))],
            targetCount,
            op,
            mode,
            resource,
            sell ?? [],
            buy ?? [],
            reserveSilver,
            updateIntervalTicks,
            managed
        );
        var mgr = Manager.For(map);
        var result = JobSetup.Run(mgr, def, request);
        if (result.Error != null)
        {
            return Failure(result.Error);
        }
        var job = result.Job!;

        var shown = show ? await ShowJobAsync(ctx, mgr, def, job, cancellationToken) : null;

        var verb =
            !result.Created ? "Updated existing"
            : job.IsManaged ? "Added"
            : "Made unmanaged";
        return new
        {
            success = true,
            message = $"{verb} {def.defName} job {job.GetUniqueLoadID()} on {map}.",
            map = MapSummary(map),
            created = result.Created,
            job = JobSummary(job, recount: false),
            skipped = result.Skipped,
            shown,
        };
    }

    /// <summary>
    /// Opens the Manager window on <paramref name="def"/>'s tab with <paramref name="job"/>
    /// selected, switching to the job's map first.
    /// </summary>
    private static async Task<object> ShowJobAsync(
        IRimBridgeContext ctx,
        Manager manager,
        ManagerDef def,
        ManagerJob job,
        CancellationToken cancellationToken
    )
    {
        var tab = manager.Tabs.FirstOrDefault(t => t.Def == def);
        if (tab == null)
        {
            return new
            {
                tab = def.defName,
                available = false,
                disabledReason = "The manager has no tab for it.",
            };
        }
        if (Find.CurrentMap != manager.map)
        {
            Current.Game.CurrentMap = manager.map;
        }
        Find.MainTabsRoot.SetCurrentTab(
            DefDatabase<MainButtonDef>.GetNamed("ColonyManagerRedux_Manager")
        );
        // PreOpen resets the window to its default tab, so the tab is chosen once it's open.
        await ctx.Game.NextFrameAsync(cancellationToken);
        if (!MainTabWindow_Manager.IsAvailable(tab))
        {
            return new
            {
                tab = def.defName,
                available = false,
                disabledReason = tab.Show ? tab.DisabledReason : "Turned off in the mod settings.",
            };
        }
        MainTabWindow_Manager.GoTo(tab, job);
        await ctx.Game.FramesAsync(2, cancellationToken);
        return new
        {
            tab = def.defName,
            available = true,
            disabledReason = (string?)null,
        };
    }
}
