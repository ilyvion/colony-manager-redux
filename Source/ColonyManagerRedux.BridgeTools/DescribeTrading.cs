// DescribeTrading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

public sealed partial class ColonyManagerReduxBridgeTools
{
    /// <summary>Reports the Trading job's view of the map's traders, and optionally trades.</summary>
    [Tool(
        "cmr/describe_trading",
        Description = "Report the Trading job's view of every trader on the map. "
            + "Says whether a colonist would approach each trader, and why not. "
            + "Shows the trade the job would make with it now. "
            + "Shows what the trading work giver would give each colonist a job on. "
            + "Read-only unless trade is set. "
            + "With trade, the negotiator is ordered to trade with one trader, and the game is ticked until that job ends. "
            + "The trade then happens as a colonist would make it, and the trader is suppressed for its visit.",
        ResultDescription = "Returns success, message, map, job { id, suspended, active, mode, reserveSilver, "
            + "excludeImpaired, colonySilver, availableSilverForBuying, pendingOwedSilver, entries }, traders "
            + "(per trader: id, name, kind, orbital, candidate, suppressed, refusingComms, mayTradeWith, "
            + "dealsInWantedGoods, shouldApproach, negotiator, desired [{ def, filter, signedCount }] with "
            + "positive selling), workGiver (per colonist: the things it would give a job on), cachedOpportunity, "
            + "freshOpportunity, and with trade: trade { trader, negotiator, target, jobEnded, condition, ticks, "
            + "messages, letters, logs, stockDelta, tradeDialogOpen, suppressedAfter }."
    )]
    public static Task<object> DescribeTrading(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken,
        [ToolParameter(
            Description = "Report only this trader: a trade ship's unique load id or a trader pawn's ThingID, "
                + "as cmr/add_trader returns them. Empty: every trader on the map."
        )]
            string traderId = "",
        [ToolParameter(
            Description = "Colonist name (short or full) to plan and trade as. "
                + "Empty: per trader, the first free colonist who may trade with it."
        )]
            string negotiator = "",
        [ToolParameter(
            Description = "Order the negotiator to trade with the trader and tick until the job ends. "
                + "With no traderId: the first trader the job would approach."
        )]
            bool trade = false,
        [ToolParameter(Description = "With trade: the most ticks to wait for the job to end.")]
            int timeoutTicks = 5000,
        [ToolParameter(Description = "Map uniqueID. -1 is the current map.")] int mapId = -1
    )
    {
        var map = ResolveMap(mapId);
        var error =
            map == null ? (mapId == -1 ? "No map is loaded." : $"No map has the id {mapId}.")
            : timeoutTicks <= 0 ? "timeoutTicks must be above 0."
            : null;
        return error != null
            ? Task.FromResult(Failure(error))
            : TradingReport.RunAsync(
                ctx,
                map!,
                new TradingReport.Request(traderId, negotiator, trade, timeoutTicks),
                cancellationToken
            );
    }
}
