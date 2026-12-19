// AddTrader.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Puts a trader with chosen stock on the map, able to trade.</summary>
    [Tool(
        "cmr/add_trader",
        Description = "Put a trader on the map: an orbital trade ship, or a visiting caravan trader pawn. "
            + "goods replaces its generated stock. silver sets the silver it holds. "
            + "A caravan trader is a single pawn with a vanilla trade-with-colony lord; with arrived it stands at its chill spot, "
            + "otherwise it enters at the map edge and walks there. "
            + "spawnConsole spawns a comms console and an orbital trade beacon, each with a vanometric power cell, "
            + "and a stockpile over the beacon's free trade cells. "
            + "The trader stays until it leaves; the buildings and stockpile stay.",
        ResultDescription = "Returns success, message, map, trader { id, name, kind, faction, orbital, cell, "
            + "silver, goods: [{ def, count }] }, skipped ([{ name, reason }] for unusable goods), console "
            + "{ consoleThingId, beaconThingId, powerSourceThingIds, stockpile } with spawnConsole, commsUsable "
            + "(any powered comms console on the map) and candidate (whether the map's Trading job would "
            + "consider this trader now; null without a Trading job)."
    )]
    public static Task<object> AddTrader(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(Description = "caravan or orbital.")] string kind = "caravan",
        [ToolParameter(
            Description = "TraderKindDef defName. Empty: Caravan_Outlander_BulkGoods or Orbital_BulkGoods."
        )]
            string traderKind = "",
        [ToolParameter(
            Description = "Stock as 'Steel:500' (ThingDef:count). Replaces the generated stock when given."
        )]
            string[]? goods = null,
        [ToolParameter(
            Description = "Silver the trader holds, replacing its generated silver. -1 keeps the generated silver."
        )]
            int silver = 1000,
        [ToolParameter(
            Description = "Caravan: FactionDef defName or faction name. Empty: a random non-hostile trading faction, "
                + "preferring one that sends this trader kind. Orbital: unused; the trader kind's own faction applies."
        )]
            string faction = "",
        [ToolParameter(
            Description = "Caravan: stand at the chill spot, able to trade. False: enter at the map edge."
        )]
            bool arrived = true,
        [ToolParameter(
            Description = "Spawn a powered comms console and orbital trade beacon with a stockpile around the beacon."
        )]
            bool spawnConsole = false,
        [ToolParameter(
            Description = "Orbital: ticks until the ship leaves. Caravan: ticks it stays after reaching its chill spot."
        )]
            int departureTicks = GenDate.TicksPerDay,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1
    )
    {
        var map = ResolveMap(mapId);
        var orbital = string.Equals(kind, "orbital", StringComparison.OrdinalIgnoreCase);
        var error =
            map == null ? (mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.")
            : !orbital && !string.Equals(kind, "caravan", StringComparison.OrdinalIgnoreCase)
                ? $"Unknown kind '{kind}'. Use caravan or orbital."
            : departureTicks < 0 ? "departureTicks must be 0 or more."
            : null;
        return error != null
            ? Task.FromResult(Failure(error))
            : TraderSetup.RunAsync(
                ctx,
                map!,
                new TraderSetup.Request(
                    orbital,
                    traderKind,
                    [.. (goods ?? []).Where(g => !string.IsNullOrWhiteSpace(g))],
                    silver,
                    faction,
                    arrived,
                    spawnConsole,
                    departureTicks
                ),
                cancellationToken
            );
    }
}
