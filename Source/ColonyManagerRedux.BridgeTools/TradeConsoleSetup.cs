// TradeConsoleSetup.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>The comms console and orbital trade beacon <c>cmr/add_trader</c> spawns.</summary>
internal static class TradeConsoleSetup
{
    /// <summary>
    /// Spawns a powered comms console and orbital trade beacon near the first colonist, with a
    /// stockpile over the beacon's free trade cells, and steps ticks until both are on.
    /// </summary>
    public static async Task<(
        object? Console,
        bool Powered,
        RimBridgeTickResult? Tick,
        string? Error
    )> SpawnConsoleAsync(IRimBridgeContext ctx, Map map, CancellationToken cancellationToken)
    {
        var near = map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? map.Center;
        List<string> powerSources = [];
        var console = SpawnPoweredBuilding(map, near, ThingDefOf.CommsConsole, powerSources);
        if (console == null)
        {
            return (null, false, null, $"there was no free site for a comms console near {near}.");
        }
        var beacon = SpawnPoweredBuilding(
            map,
            near,
            DefDatabase<ThingDef>.GetNamed("OrbitalTradeBeacon"),
            powerSources
        );
        if (beacon == null)
        {
            return (
                null,
                false,
                null,
                $"there was no free site for an orbital trade beacon near {near}."
            );
        }
        var stockpile = AddBeaconStockpile((Building_OrbitalTradeBeacon)beacon);

        var consolePower = console.TryGetComp<CompPowerTrader>();
        var beaconPower = beacon.TryGetComp<CompPowerTrader>();
        var tick = await StepUntilPoweredAsync(ctx, [consolePower, beaconPower], cancellationToken);
        return (
            new
            {
                consoleThingId = console.ThingID,
                consoleCell = new { console.Position.x, console.Position.z },
                consolePowered = consolePower.PowerOn,
                beaconThingId = beacon.ThingID,
                beaconCell = new { beacon.Position.x, beacon.Position.z },
                beaconPowered = beaconPower.PowerOn,
                powerSourceThingIds = powerSources,
                stockpile,
            },
            consolePower.PowerOn && beaconPower.PowerOn,
            tick,
            null
        );
    }

    /// <summary>
    /// Steps one tick, then more until every one of <paramref name="consumers"/> is on. A power
    /// net turns on one waiting consumer every 200 ticks, and the console and beacon can share
    /// a net.
    /// </summary>
    private static async Task<RimBridgeTickResult> StepUntilPoweredAsync(
        IRimBridgeContext ctx,
        CompPowerTrader[] consumers,
        CancellationToken cancellationToken
    )
    {
        var tick = await ctx.Game.StepTicksAsync(1, cancellationToken: cancellationToken);
        for (
            var stepped = 1;
            tick.Success && consumers.Any(c => !c.PowerOn) && stepped < 450;
            stepped += 10
        )
        {
            tick = await ctx.Game.StepTicksAsync(10, cancellationToken: cancellationToken);
        }
        return tick;
    }

    /// <summary>
    /// Spawns <paramref name="def"/> for the player near <paramref name="near"/>, with a
    /// vanometric power cell next to it, and returns it, or null without a free site.
    /// </summary>
    private static Thing? SpawnPoweredBuilding(
        Map map,
        IntVec3 near,
        ThingDef def,
        List<string> powerSources
    )
    {
        var powerDef = DefDatabase<ThingDef>.GetNamed("VanometricPowerCell");
        if (
            !ColonyManagerReduxBridgeTools.TryFindStationSite(
                map,
                near,
                def,
                powerDef,
                out var cell,
                out var powerCell
            )
        )
        {
            return null;
        }
        powerSources.Add(
            ColonyManagerReduxBridgeTools.SpawnPlayerBuilding(powerDef, powerCell, map).ThingID
        );
        return ColonyManagerReduxBridgeTools.SpawnPlayerBuilding(def, cell, map);
    }

    /// <summary>
    /// Creates a stockpile over the free, unzoned cells of <paramref name="beacon"/>'s trade
    /// range and returns its label, or null when no cell is free.
    /// </summary>
    private static string? AddBeaconStockpile(Building_OrbitalTradeBeacon beacon)
    {
        var map = beacon.Map;
        List<IntVec3> cells =
        [
            .. beacon.TradeableCells.Where(c =>
                ColonyManagerReduxBridgeTools.AllFree(map, null, [c])
                && map.zoneManager.ZoneAt(c) == null
            ),
        ];
        if (cells.Count == 0)
        {
            return null;
        }
        var stockpile = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(stockpile);
        foreach (var cell in cells)
        {
            stockpile.AddCell(cell);
        }
        return stockpile.label;
    }
}
