// SetupManagerColony.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    // Both mod assemblies declare internal DefOf classes with the same names, so the companion
    // looks these defs up by name.
    private static WorkTypeDef ManagingWorkType => DefDatabase<WorkTypeDef>.GetNamed("Managing");
    private static WorkTypeDef ManagedTradingWorkType =>
        DefDatabase<WorkTypeDef>.GetNamed("ManagedTrading");
    private static StatDef ManagingSpeedStat => DefDatabase<StatDef>.GetNamed("ManagingSpeed");
    private static ResearchTabDef ManagerResearchTab =>
        DefDatabase<ResearchTabDef>.GetNamed("CMR_ResearchTab");

    private static readonly Dictionary<string, string?> StationDefNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["spot"] = "CMR_ManagingSpot",
        ["basic"] = "CM_BasicManagerStation",
        ["desk"] = "CM_ManagerStation",
        ["ai"] = "CM_AIManager",
        ["none"] = null,
    };

    /// <summary>Makes a loaded colony ready for manager checks.</summary>
    [Tool(
        "cmr/setup_manager_colony",
        Description = "Make a loaded colony ready for manager checks. "
            + "Finishes the mod's research. Touches the Power tab's job, as opening the tab does, so the Power job is auto-created. "
            + "Spawns a manager station near the colonist, with a vanometric power cell if it needs power. "
            + "Sets the colonist's Managing (and Managed Trading) work priority to 1. "
            + "Steps ticks (up to about 250) until a powered station is on. "
            + "Everything it adds stays in the game; use a throwaway debug colony.",
        ResultDescription = "Returns success, message, map, researched (newly finished defNames), "
            + "alreadyResearched, autoCreatedJobs (job ids), station { thingId, def, cell, powered }, "
            + "powerSourceThingId and colonist { name, managingPriority, tradingPriority, "
            + "manualPriorities, canManage }. Without manual priorities the game reports any enabled "
            + "work type as priority 3."
    )]
    public static async Task<object> SetupManagerColony(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(Description = "Station to spawn: spot, basic, desk, ai or none.")]
            string station = "desk",
        [ToolParameter(Description = "Finish the mod's research projects.")] bool research = true,
        [ToolParameter(
            Description = "Name of the colonist to set up. Empty: the first free colonist able to manage."
        )]
            string colonist = "",
        [ToolParameter(Description = "Also set the Managed Trading work priority.")]
            bool trading = true,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1
    )
    {
        var map = ResolveMap(mapId);
        if (map == null)
        {
            return Failure(mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.");
        }
        if (!StationDefNames.TryGetValue(station, out var stationDefName))
        {
            return Failure($"Unknown station '{station}'. Use spot, basic, desk, ai or none.");
        }
        var stationDef =
            stationDefName == null ? null : DefDatabase<ThingDef>.GetNamed(stationDefName);

        var pawn = ResolveColonist(map, colonist, out var colonistError);
        if (pawn == null)
        {
            return Failure(colonistError!);
        }

        var powerDef =
            stationDef?.HasComp<CompPowerTrader>() == true
                ? DefDatabase<ThingDef>.GetNamed("VanometricPowerCell")
                : null;
        var stationCell = IntVec3.Invalid;
        var powerCell = IntVec3.Invalid;
        if (
            stationDef != null
            && !TryFindStationSite(
                map,
                pawn.Position,
                stationDef,
                powerDef,
                out stationCell,
                out powerCell
            )
        )
        {
            return Failure($"No free site for {stationDef.defName} near {pawn.LabelShortCap}.");
        }

        var alreadyResearched = ManagerResearch()
            .Where(r => r.IsFinished)
            .Select(r => r.defName)
            .ToList();
        var manager = Manager.For(map);
        var jobsBefore = manager.JobTracker.Jobs.ToHashSet();
        var researched = research ? FinishManagerResearch() : [];
        TouchPowerTabJob(manager);

        var powerThing = powerDef == null ? null : SpawnPlayerBuilding(powerDef, powerCell, map);
        var stationThing =
            stationDef == null ? null : SpawnPlayerBuilding(stationDef, stationCell, map);

        pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
        pawn.workSettings.SetPriority(ManagingWorkType, 1);
        if (trading && !pawn.WorkTypeIsDisabled(ManagedTradingWorkType))
        {
            pawn.workSettings.SetPriority(ManagedTradingWorkType, 1);
        }

        var powerTrader = stationThing?.TryGetComp<CompPowerTrader>();
        var tick = await StepUntilPoweredAsync(ctx, powerTrader, cancellationToken);
        var powered = powerTrader?.PowerOn;
        List<string> autoCreatedJobs =
        [
            .. manager
                .JobTracker.Jobs.Where(j => !jobsBefore.Contains(j))
                .Select(j => j.GetUniqueLoadID()),
        ];
        var message =
            !tick.Success ? $"Set up, but the tick after it failed: {tick.Status} {tick.Message}"
            : powered == false ? $"{stationThing!.LabelCap} was spawned but isn't powered."
            : $"{pawn.LabelShortCap} set up on {map}"
                + (stationThing != null ? $" with {stationThing.def.defName}." : ".");

        return new
        {
            success = tick.Success && powered != false,
            message,
            map = MapSummary(map),
            researched,
            alreadyResearched,
            autoCreatedJobs,
            station = stationThing == null
                ? null
                : new
                {
                    thingId = stationThing.ThingID,
                    def = stationThing.def.defName,
                    cell = new { stationThing.Position.x, stationThing.Position.z },
                    powered,
                },
            powerSourceThingId = powerThing?.ThingID,
            colonist = new
            {
                name = pawn.LabelShortCap.ToString(),
                managingPriority = pawn.workSettings.GetPriority(ManagingWorkType),
                tradingPriority = pawn.workSettings.GetPriority(ManagedTradingWorkType),
                manualPriorities = Find.PlaySettings.useWorkPriorities,
                canManage = CanManage(pawn),
            },
        };
    }

    /// <summary>
    /// Steps one tick, then more until <paramref name="powerTrader"/> is on: a power net turns on
    /// a waiting consumer only every 200 ticks.
    /// </summary>
    internal static async Task<RimBridgeTickResult> StepUntilPoweredAsync(
        IRimBridgeContext ctx,
        CompPowerTrader? powerTrader,
        CancellationToken cancellationToken
    )
    {
        var tick = await ctx.Game.StepTicksAsync(1, cancellationToken: cancellationToken);
        for (
            var stepped = 1;
            tick.Success && powerTrader?.PowerOn == false && stepped < 250;
            stepped += 10
        )
        {
            tick = await ctx.Game.StepTicksAsync(10, cancellationToken: cancellationToken);
        }
        return tick;
    }

    internal static object Failure(string message) => new { success = false, message };

    /// <summary>
    /// The spawned free colonist named <paramref name="name"/> (short or full name), or with an
    /// empty name the first one able to manage.
    /// </summary>
    private static Pawn? ResolveColonist(Map map, string name, out string? error)
    {
        var freeColonists = map.mapPawns.FreeColonistsSpawned;
        error = null;
        if (string.IsNullOrEmpty(name))
        {
            var able = freeColonists.FirstOrDefault(CanManage);
            if (able == null)
            {
                error = $"No spawned free colonist on {map} can manage.";
            }
            return able;
        }

        var pawn = freeColonists.FirstOrDefault(p =>
            string.Equals(p.LabelShort, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Name?.ToStringFull, name, StringComparison.OrdinalIgnoreCase)
        );
        if (pawn == null)
        {
            error = $"No spawned free colonist on {map} is named '{name}'.";
            return null;
        }
        if (!CanManage(pawn))
        {
            error = $"{pawn.LabelShortCap} can't manage: managing is disabled for them.";
            return null;
        }
        return pawn;
    }

    /// <summary>
    /// Whether <paramref name="pawn"/> can run the managing job; starting it on any other pawn
    /// logs an error.
    /// </summary>
    private static bool CanManage(Pawn pawn) =>
        pawn.workSettings != null
        && !pawn.WorkTypeIsDisabled(ManagingWorkType)
        && !ManagingSpeedStat.Worker.IsDisabledFor(pawn);

    /// <summary>The research projects on the mod's research tab.</summary>
    private static IEnumerable<ResearchProjectDef> ManagerResearch()
    {
        var tab = ManagerResearchTab;
        return DefDatabase<ResearchProjectDef>.AllDefs.Where(r => r.tab == tab);
    }

    /// <summary>
    /// Finishes every unfinished project on the mod's research tab, prerequisites first, and
    /// returns their defNames.
    /// </summary>
    private static List<string> FinishManagerResearch()
    {
        var pending = ManagerResearch().Where(r => !r.IsFinished).ToList();
        var finished = new List<string>();
        while (pending.Count > 0)
        {
            var ready = pending
                .Where(r =>
                    (r.prerequisites ?? [])
                        .Concat(r.hiddenPrerequisites ?? [])
                        .All(p => !pending.Contains(p))
                )
                .ToList();
            foreach (var project in ready.Count > 0 ? ready : [.. pending])
            {
                Find.ResearchManager.FinishProject(
                    project,
                    doCompletionDialog: false,
                    null,
                    doCompletionLetter: false
                );
                finished.Add(project.defName);
                _ = pending.Remove(project);
            }
        }
        return finished;
    }

    /// <summary>
    /// Reads each Power tab's selected job, which creates the map's Power job once Power
    /// Management is researched.
    /// </summary>
    private static void TouchPowerTabJob(Manager manager)
    {
        if (ManagerTab_Power.ResearchedFinished)
        {
            foreach (var powerTab in manager.Tabs.OfType<ManagerTab_Power>())
            {
                _ = powerTab.SelectedJob;
            }
        }
    }

    /// <summary>
    /// Finds a cell near <paramref name="near"/> where <paramref name="stationDef"/> (facing
    /// north) and its interaction cell fit, with room for <paramref name="powerDef"/> two cells
    /// east of it.
    /// </summary>
    internal static bool TryFindStationSite(
        Map map,
        IntVec3 near,
        ThingDef stationDef,
        ThingDef? powerDef,
        out IntVec3 stationCell,
        out IntVec3 powerCell
    )
    {
        foreach (var cell in GenRadial.RadialCellsAround(near, 30f, useCenter: false))
        {
            var stationRect = GenAdj.OccupiedRect(cell, Rot4.North, stationDef.size);
            var candidatePowerCell = new IntVec3(stationRect.maxX + 2, 0, stationRect.minZ);
            if (
                AllFree(map, stationDef, stationRect.Cells)
                && (
                    !stationDef.hasInteractionCell
                    || AllFree(
                        map,
                        null,
                        [ThingUtility.InteractionCellWhenAt(stationDef, cell, Rot4.North, map)]
                    )
                )
                && (
                    powerDef == null
                    || AllFree(
                        map,
                        powerDef,
                        GenAdj.OccupiedRect(candidatePowerCell, Rot4.North, powerDef.size).Cells
                    )
                )
            )
            {
                stationCell = cell;
                powerCell = candidatePowerCell;
                return true;
            }
        }
        stationCell = IntVec3.Invalid;
        powerCell = IntVec3.Invalid;
        return false;
    }

    /// <summary>
    /// Whether every cell is in bounds, unfogged, standable and free of buildings, items and
    /// pawns, and (given <paramref name="def"/>) has terrain <paramref name="def"/> can stand on.
    /// </summary>
    internal static bool AllFree(Map map, ThingDef? def, IEnumerable<IntVec3> cells) =>
        cells.All(c =>
            c.InBounds(map)
            && !c.Fogged(map)
            && c.Standable(map)
            && c.GetEdifice(map) == null
            && c.GetFirstItem(map) == null
            && c.GetFirstPawn(map) == null
            && (def == null || GenConstruct.CanBuildOnTerrain(def, c, map, Rot4.North))
        );

    internal static Thing SpawnPlayerBuilding(ThingDef def, IntVec3 cell, Map map)
    {
        var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        thing.SetFactionDirect(Faction.OfPlayer);
        return GenSpawn.Spawn(thing, cell, map, Rot4.North);
    }
}
