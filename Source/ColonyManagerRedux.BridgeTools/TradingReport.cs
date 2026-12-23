// TradingReport.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimBridgeServer.Sdk;
using Verse.AI.Group;
using static ColonyManagerRedux.BridgeTools.BridgeHelpers;

namespace ColonyManagerRedux.BridgeTools;

/// <summary>The work of <c>cmr/describe_trading</c>.</summary>
internal static class TradingReport
{
    public sealed record Request(string TraderId, string Negotiator, bool Trade, int TimeoutTicks);

    public static async Task<object> RunAsync(
        IRimBridgeContext ctx,
        Map map,
        Request request,
        CancellationToken cancellationToken
    )
    {
        var job = Manager.For(map).JobTracker.JobsOfType<ManagerJob_Trading>().FirstOrDefault();
        if (job == null)
        {
            return ColonyManagerReduxBridgeTools.Failure(
                $"{map} has no Trading job. Make one with cmr/add_job manager=Trading."
            );
        }

        Pawn? namedNegotiator = null;
        if (request.Negotiator.Length > 0)
        {
            namedNegotiator = FindFreeColonist(map, request.Negotiator);
            if (namedNegotiator == null)
            {
                return ColonyManagerReduxBridgeTools.Failure(
                    $"No spawned free colonist on {map} is named '{request.Negotiator}'."
                );
            }
        }

        var traders = AllTraders(map);
        if (request.TraderId.Length > 0)
        {
            traders = [.. traders.Where(t => t.Id == request.TraderId)];
            if (traders.Count == 0)
            {
                return ColonyManagerReduxBridgeTools.Failure(
                    $"No trader on {map} has the id '{request.TraderId}'."
                );
            }
        }

        // Read before anything below can invalidate it.
        var cachedOpportunity = job.CachedHasAnyCurrentTradeOpportunity;
        var freshOpportunity = job.HasAnyCurrentTradeOpportunity();

        var negotiators = traders.ToDictionary(
            t => t,
            t => namedNegotiator ?? FirstNegotiatorFor(map, t.Trader)
        );
        var traderReports = traders
            .Select(t => DescribeTrader(job, t, negotiators[t], namedNegotiator != null))
            .ToList();
        var workGiver = DescribeWorkGiver(map, job);
        var jobReport = DescribeJob(map, job);

        object? tradeResult = null;
        string? tradeError = null;
        if (request.Trade)
        {
            var trader = PickTrader(job, traders, negotiators);
            if (trader == null)
            {
                tradeError =
                    "No trader on the map is one the job would approach; nothing to trade with.";
            }
            else if (negotiators[trader] is not { } pawn)
            {
                tradeError = $"No colonist may trade with {trader.Trader.TraderName}.";
            }
            else
            {
                (tradeResult, tradeError) = await TradeRun.RunAsync(
                    ctx,
                    job,
                    trader,
                    pawn,
                    request.TimeoutTicks,
                    cancellationToken
                );
            }
        }

        return new
        {
            success = tradeError == null,
            message = tradeError
                ?? (
                    request.Trade
                        ? "Traded; see trade."
                        : $"{traderReports.Count} trader(s) on {map}."
                ),
            map = MapSummary(map),
            job = jobReport,
            traders = traderReports,
            workGiver,
            cachedOpportunity,
            freshOpportunity,
            trade = tradeResult,
        };
    }

    private static List<TraderRef> AllTraders(Map map) =>
        [
            .. map
                .passingShipManager.passingShips.OfType<TradeShip>()
                .Select(s => new TraderRef(s.GetUniqueLoadID(), s, s, null)),
            .. map
                .mapPawns.AllPawnsSpawned.Where(p =>
                    p.trader?.traderKind != null && p.Faction != Faction.OfPlayer
                )
                .Select(p => new TraderRef(p.ThingID, p, null, p)),
        ];

    /// <summary>
    /// The only trader in <paramref name="traders"/>, or the first that is a candidate the job
    /// would send its negotiator to.
    /// </summary>
    private static TraderRef? PickTrader(
        ManagerJob_Trading job,
        List<TraderRef> traders,
        Dictionary<TraderRef, Pawn?> negotiators
    ) =>
        traders.Count == 1
            ? traders[0]
            : traders.FirstOrDefault(t =>
                negotiators[t] is { } n && job.ShouldApproach(n, t.Trader) && t.IsCandidate(job)
            );

    private static Pawn? FirstNegotiatorFor(Map map, ITrader trader) =>
        map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
            ManagerJob_Trading.MayTradeWith(p, trader)
        );

    private static object DescribeJob(Map map, ManagerJob_Trading job) =>
        new
        {
            id = job.GetUniqueLoadID(),
            managed = job.IsManaged,
            suspended = job.IsSuspended,
            error = FirstLine(job.CausedException?.Message),
            active = WorkGiver_Trading.ActiveJob(map) == job,
            mode = job.Mode.ToString(),
            reserveSilver = job.ReserveSilver,
            excludeImpaired = job.ExcludeImpairedPawns,
            colonySilver = job.ColonySilver,
            availableSilverForBuying = job.AvailableSilverForBuying,
            pendingOwedSilver = job.PendingDeals.OwedSilver(job.IsAvailableStock),
            entries = job
                .AllEntries.Select(e => new
                {
                    direction = e.Direction.ToString(),
                    target = e.Thing?.defName
                        ?? (e.Category != null ? $"category:{e.Category.defName}" : null),
                    missingTarget = e.MissingTargetName,
                    count = e.Count,
                    quality = e.QualityPresence.ToString(),
                    hitPoints = e.HitPointsPresence.ToString(),
                    traits = e.Traits.ToString(),
                    filter = FilterText(e.Filter),
                })
                .ToList(),
        };

    private static object DescribeTrader(
        ManagerJob_Trading job,
        TraderRef trader,
        Pawn? negotiator,
        bool negotiatorNamed
    )
    {
        var mayTradeWith =
            negotiator != null && ManagerJob_Trading.MayTradeWith(negotiator, trader.Trader);
        var ship = trader.Ship;
        var pawn = trader.Pawn;
        var lord = pawn?.GetLord();
        var candidate = trader.IsCandidate(job);
        var desired =
            negotiator != null && mayTradeWith
                ? job.ComputeDesiredTrade(trader.Trader, negotiator)
                    .Select(d => new
                    {
                        def = d.Good.Def.defName,
                        filter = FilterText(d.Good.Filter),
                        signedCount = d.SignedCount,
                    })
                    .ToList()
                : null;
        return new
        {
            id = trader.Id,
            name = trader.Trader.TraderName,
            kind = trader.Trader.TraderKind?.defName,
            faction = trader.Trader.Faction?.Name,
            orbital = ship != null,
            canTradeNow = trader.Trader.CanTradeNow,
            candidate,
            suppressed = trader.IsSuppressed(job),
            refusingComms = ship != null ? job.IsRefusingComms(ship) : (bool?)null,
            integrationWillTrade = ship != null
                ? OrbitalTradeIntegration.Current.WillTrade(ship)
                : (bool?)null,
            dismissed = pawn?.mindState.traderDismissed,
            lordToil = lord?.CurLordToil?.GetType().Name,
            availableToTrade = pawn == null
                ? (bool?)null
                : lord != null && ManagerJob_Trading.IsAvailableToTrade(pawn, lord),
            negotiator = negotiator?.LabelShort,
            mayTradeWith,
            mayTradeWithReason = negotiator == null
                ? (negotiatorNamed ? null : "No free colonist may trade with this trader.")
            : mayTradeWith ? null
            : trader.Trader.TradeCurrency != TradeCurrency.Silver
                ? $"Trades in {trader.Trader.TradeCurrency}, not silver."
            : negotiator.CanTradeWith(trader.Trader.Faction, trader.Trader.TraderKind).Reason,
            dealsInWantedGoods = trader.Trader.TraderKind is { } kind
                && job.DealsInWantedGoods(kind),
            shouldApproach = negotiator != null && job.ShouldApproach(negotiator, trader.Trader),
            traderSilver = trader
                .Trader.Goods.Where(t => t.def == ThingDefOf.Silver)
                .Sum(t => t.stackCount),
            desired,
        };
    }

    private static List<object> DescribeWorkGiver(Map map, ManagerJob_Trading job)
    {
        var def = DefDatabase<WorkGiverDef>.AllDefs.First(d =>
            d.giverClass == typeof(WorkGiver_Trading)
        );
        var worker = (WorkGiver_Trading)def.Worker;
        return
        [
            .. map.mapPawns.FreeColonistsSpawned.Select(p => new
            {
                name = p.LabelShort,
                workDisabled = p.WorkTypeIsDisabled(def.workType),
                workActive = p.workSettings?.WorkIsActive(def.workType) ?? false,
                impaired = ManagerJob_Trading.IsTradingAbilityImpaired(p),
                excluded = job.ExcludeImpairedPawns
                    && ManagerJob_Trading.IsTradingAbilityImpaired(p),
                things = worker
                    .PotentialWorkThingsGlobal(p)
                    .Select(t => new
                    {
                        id = t.ThingID,
                        label = t.LabelShort,
                        hasJob = worker.HasJobOnThing(p, t),
                    })
                    .ToList(),
            }),
        ];
    }

    /// <summary>A filter's ranges, or null when it lets everything through.</summary>
    internal static string? FilterText(TradeItemFilter filter)
    {
        var parts = new List<string>();
        if (
            filter.Qualities.min != QualityCategory.Awful
            || filter.Qualities.max != QualityCategory.Legendary
        )
        {
            parts.Add($"quality {filter.Qualities.min}-{filter.Qualities.max}");
        }
        if (filter.HitPointsPercents != FloatRange.ZeroToOne)
        {
            parts.Add($"hp {filter.HitPointsPercents.min:P0}-{filter.HitPointsPercents.max:P0}");
        }
        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }
}
