// JobDriver_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using Verse.AI;
using Verse.AI.Group;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Walks a pawn to a comms console or a visiting caravan's trader pawn, negotiates for
/// <see cref="NegotiationTicks"/>, and executes (or sets up) a trade on the colony's behalf, per <see cref="ManagerJob_Trading"/>'s entries.
/// </summary>
/// <remarks>
/// Deliberately much simpler than <c>JobDriver_ManagingAtManagingStation</c>'s coroutine-driven
/// phase state machine: unlike Power's periodic all-map scan (throttled across many ticks
/// because it's a large passive background scan), this job's trade computation only ever runs
/// once a pawn is already standing at a live trader, is fast (iterating this job's own small
/// entry list), and so runs synchronously in a single toil.
/// </remarks>
[HotSwappable]
internal sealed class JobDriver_Trading : JobDriver
{
    /// <summary>How long the pawn negotiates at the trader before the trade is made.</summary>
    internal const int NegotiationTicks = 300;

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        _ = this.FailOnDespawnedNullOrForbidden(TargetIndex.A);

        if (TargetThingA is Building_CommsConsole)
        {
            _ = this.FailOn(() =>
                TargetThingA is not Building_CommsConsole console || !console.CanUseCommsNow
            );
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        }
        else
        {
            _ = this.FailOn(() =>
                TargetThingA is not Pawn traderPawn
                || !traderPawn.CanTradeNow
                || traderPawn.mindState.traderDismissed
                || traderPawn.GetLord() is not { } lord
                || !ManagerJob_Trading.IsAvailableToTrade(traderPawn, lord)
            );
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
        }

        Toil negotiate;
        if (TargetThingA is Pawn)
        {
            // Holds the trader still while negotiating, as vanilla does with a tended patient.
            negotiate = Toils_General.WaitWith(
                TargetIndex.A,
                NegotiationTicks,
                maintainPosture: true,
                face: TargetIndex.A
            );
            negotiate.AddFinishAction(ReleaseTrader);
        }
        else
        {
            negotiate = Toils_General.Wait(NegotiationTicks, TargetIndex.A);
        }
        yield return negotiate.WithProgressBarToilDelay(TargetIndex.A);

        var trade = new Toil
        {
            defaultCompleteMode = ToilCompleteMode.Instant,
            initAction = DoTrade,
        };
        yield return trade;
    }

    /// <summary>
    /// Ends the wait the negotiation forced on the trader, so a negotiation that stops early
    /// doesn't leave them standing around for the rest of it.
    /// </summary>
    private void ReleaseTrader()
    {
        if (
            TargetThingA is Pawn trader
            && trader != pawn
            && trader.CurJob?.def is { } jobDef
            && (jobDef == JobDefOf.Wait || jobDef == JobDefOf.Wait_MaintainPosture)
        )
        {
            trader.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
    }

    private void DoTrade()
    {
        if (
            Manager.For(pawn.Map).JobTracker.JobsOfType<ManagerJob_Trading>().FirstOrDefault()
            is not { } tradingJob
        )
        {
            return;
        }

        switch (TargetThingA)
        {
            case Building_CommsConsole commsConsole when commsConsole.CanUseCommsNow:
                TradeWithOrbital(tradingJob);
                break;
            case Pawn { CanTradeNow: true, mindState.traderDismissed: false } traderPawn
                when traderPawn.GetLord() is { } lord
                    && ManagerJob_Trading.IsAvailableToTrade(traderPawn, lord)
                    && ManagerJob_Trading.MayTradeWith(pawn, traderPawn):
                TradeWithCaravan(tradingJob, traderPawn);
                break;
            default:
                break;
        }
    }

    private void TradeWithOrbital(ManagerJob_Trading tradingJob)
    {
        var tradeShip = tradingJob
            .CandidateTradeShips()
            .FirstOrDefault(ts => tradingJob.HasTradeFor(pawn, ts));
        if (tradeShip == null)
        {
            return;
        }

        var desired = tradingJob.ComputeDesiredTrade(tradeShip, pawn);

        if (tradingJob.Mode == TradeMode.PreTrade)
        {
            // Matches vanilla's own comms-console flow exactly (JobDriver_UseCommsConsole), so
            // any third-party Harmony patch on TryOpenComms engages normally.
            tradeShip.TryOpenComms(pawn);
            if (
                !ReferenceEquals(TradeSession.trader, tradeShip)
                || TradeSession.deal is not { } deal
            )
            {
                // The ship departed (or otherwise declined) between our check and this call;
                // nothing was actually engaged, so don't suppress it.
                return;
            }
            ApplyDesiredQuantities(tradingJob, deal, desired);
        }
        else
        {
            var integration = OrbitalTradeIntegration.Current;
            integration.BeginAutoTrade(tradeShip, pawn);
            try
            {
                TradeSession.SetupWith(tradeShip, pawn, false);
                ApplyDesiredQuantities(tradingJob, TradeSession.deal, desired);
                TryCommitTrade(
                    tradingJob,
                    tradeShip.TraderName,
                    pawn,
                    integration.DeliversGoodsLater
                );
            }
            finally
            {
                integration.EndAutoTrade();
            }
        }

        tradingJob.MarkSuppressed(tradeShip);
    }

    private void TradeWithCaravan(ManagerJob_Trading tradingJob, Pawn traderPawn)
    {
        var desired = tradingJob.ComputeDesiredTrade(traderPawn, pawn);

        if (tradingJob.Mode == TradeMode.PreTrade)
        {
            // Matches vanilla's own face-to-face flow exactly (JobDriver_TradeWithPawn).
            Find.WindowStack.Add(new Dialog_Trade(pawn, traderPawn));
            if (
                !ReferenceEquals(TradeSession.trader, traderPawn)
                || TradeSession.deal is not { } deal
            )
            {
                return;
            }
            ApplyDesiredQuantities(tradingJob, deal, desired);
        }
        else
        {
            TradeSession.SetupWith(traderPawn, pawn, false);
            ApplyDesiredQuantities(tradingJob, TradeSession.deal, desired);
            TryCommitTrade(tradingJob, traderPawn.TraderName, pawn, deliversGoodsLater: false);
        }

        tradingJob.MarkSuppressed(traderPawn);
    }

    private static void ApplyDesiredQuantities(
        ManagerJob_Trading tradingJob,
        TradeDeal deal,
        List<(ManagerJob_Trading.TradeGood Good, int SignedCount)> desired
    )
    {
        // ComputeDesiredTrade's own sign convention (positive = sell) is the opposite of
        // vanilla Tradeable.CountToTransfer's (negative = sell, positive = buy, in non-gift
        // mode - see Tradeable.ActionToDo/PositiveCountDirection) - negate when applying.
        // Several rows (entries sharing a target, or a thing entry and a category entry covering
        // it) can land on the same tradeable, so each row claims units of specific held things,
        // and every tradeable is set once to the sum of its claims.
        var claims = new Dictionary<(Tradeable Tradeable, bool Selling), Dictionary<Thing, int>>();
        var touched = new List<Tradeable>();
        // ForceTo doesn't clamp, and the deal can hold less of a def than desired (e.g. colony
        // stock outside trade beacon range) or split it across several tradeables.
        foreach (var ((def, filter), signedCount) in desired)
        {
            var selling = signedCount > 0;
            var tradeables = deal
                .AllTradeables.Where(t => ManagerJob_Trading.TradedDefOf(t) == def)
                .ToList();
            var tradeableClaims = tradeables
                .Select(t =>
                {
                    if (!claims.TryGetValue((t, selling), out var claimed))
                    {
                        claimed = [];
                        claims[(t, selling)] = claimed;
                    }
                    return claimed;
                })
                .ToList();
            var counts = ManagerJob_Trading.DistributeAcrossTradeables(
                [
                    .. tradeables.Select(
                        (t, i) =>
                            HeldThings(t, selling)
                                .Where(filter.Allows)
                                .Sum(thing => Unclaimed(thing, tradeableClaims[i]))
                    ),
                ],
                Math.Abs(signedCount)
            );
            for (var i = 0; i < tradeables.Count; i++)
            {
                if (counts[i] <= 0)
                {
                    continue;
                }
                var remaining = counts[i];
                foreach (var thing in HeldThings(tradeables[i], selling).Where(filter.Allows))
                {
                    var take = Math.Min(remaining, Unclaimed(thing, tradeableClaims[i]));
                    if (take <= 0)
                    {
                        continue;
                    }
                    tradeableClaims[i][thing] = tradeableClaims[i].GetValueOrDefault(thing) + take;
                    remaining -= take;
                    if (remaining <= 0)
                    {
                        break;
                    }
                }
                if (!touched.Contains(tradeables[i]))
                {
                    touched.Add(tradeables[i]);
                }
            }
        }

        var buys = new List<Tradeable>();
        var sells = new List<Tradeable>();
        foreach (var tradeable in touched)
        {
            var sold = claims.GetValueOrDefault((tradeable, true));
            var bought = claims.GetValueOrDefault((tradeable, false));
            var count = (bought?.Values.Sum() ?? 0) - (sold?.Values.Sum() ?? 0);
            if (count == 0)
            {
                continue;
            }
            var selling = count < 0;
            var claimed = (selling ? sold : bought)!;
            MoveToFront(HeldThings(tradeable, selling), claimed.ContainsKey);
            tradeable.ForceTo(count);
            (selling ? sells : buys).Add(tradeable);
        }

        if (TradeSession.giftMode || deal.CurrencyTradeable is not { } currency)
        {
            return;
        }

        // Everything below uses the deal's own prices, which is what the trade will be
        // executed with. Sells and buys are settled together, so what one side earns pays for
        // the other.
        var (buyCounts, sellCounts) = ManagerJob_Trading.CapTradeByFunds(
            [.. buys.Select(t => (t.CountToTransfer, t.GetPriceFor(TradeAction.PlayerBuys)))],
            [.. sells.Select(t => (-t.CountToTransfer, t.GetPriceFor(TradeAction.PlayerSells)))],
            Math.Min(tradingJob.AvailableSilverForBuying, currency.CountHeldBy(Transactor.Colony)),
            currency.CountHeldBy(Transactor.Trader)
        );
        for (var i = 0; i < buys.Count; i++)
        {
            buys[i].ForceTo(buyCounts[i]);
        }
        for (var i = 0; i < sells.Count; i++)
        {
            sells[i].ForceTo(-sellCounts[i]);
        }

        // Rounding of per-unit prices can leave the deal a unit short of what either side holds.
        deal.UpdateCurrencyCount();
        while (true)
        {
            var shortTrader = !deal.DoesTraderHaveEnoughSilver();
            var shortColony = !shortTrader && currency.CountPostDealFor(Transactor.Colony) < 0;
            var tradeable =
                shortTrader ? sells.LastOrDefault(t => t.CountToTransfer < 0)
                : shortColony ? buys.LastOrDefault(t => t.CountToTransfer > 0)
                : null;
            if (tradeable == null)
            {
                break;
            }
            tradeable.ForceTo(tradeable.CountToTransfer + (shortTrader ? 1 : -1));
            deal.UpdateCurrencyCount();
        }
    }

    private static List<Thing> HeldThings(Tradeable tradeable, bool colony) =>
        colony ? tradeable.thingsColony : tradeable.thingsTrader;

    private static int Unclaimed(Thing thing, Dictionary<Thing, int> claimed) =>
        thing.stackCount - claimed.GetValueOrDefault(thing);

    /// <summary>
    /// Reorders <paramref name="things"/> so those <paramref name="predicate"/> accepts come
    /// first, keeping their relative order. A tradeable can group items of slightly different
    /// hit points, and vanilla hands over a tradeable's things in list order.
    /// </summary>
    internal static void MoveToFront(List<Thing> things, Func<Thing, bool> predicate)
    {
        var reordered = things.Where(predicate).Concat(things.Where(t => !predicate(t))).ToList();
        things.Clear();
        things.AddRange(reordered);
    }

    /// <summary>
    /// Commits the currently set-up <see cref="TradeSession"/> deal, guarding against the real
    /// NPE risk in vanilla's own <see cref="TradeDeal.TryExecute"/>: on its "can't afford"
    /// branch, it calls <c>Find.WindowStack.WindowOfType&lt;Dialog_Trade&gt;().FlashSilver()</c>,
    /// which throws when no dialog is open - exactly the headless Auto-trade case. When
    /// <paramref name="deliversGoodsLater"/>, the trade is reported as agreed rather than
    /// completed.
    /// </summary>
    private static void TryCommitTrade(
        ManagerJob_Trading tradingJob,
        string traderName,
        Pawn tradingPawn,
        bool deliversGoodsLater
    )
    {
        var deal = TradeSession.deal;
        if (
            deal.CurrencyTradeable is not { } currencyTradeable
            || currencyTradeable.CountPostDealFor(Transactor.Colony) < 0
            || !deal.DoesTraderHaveEnoughSilver()
        )
        {
            TradeSession.Close();
            return;
        }

        // The currency tradeable itself (silver changing hands to pay for the deal) is not a
        // bought/sold item in its own right, so it's excluded here the same way vanilla's own
        // Dialog_Trade rows exclude it.
        var sold = deal
            .AllTradeables.Where(t =>
                t.ActionToDo == TradeAction.PlayerSells
                && t.ThingDef != null
                && t != deal.CurrencyTradeable
            )
            .Select(t =>
                (
                    ManagerJob_Trading.TradedDefOf(t)!,
                    -t.CountToTransfer,
                    t.GetPriceFor(t.ActionToDo)
                )
            )
            .ToList();
        var bought = deal
            .AllTradeables.Where(t =>
                t.ActionToDo == TradeAction.PlayerBuys
                && t.ThingDef != null
                && t != deal.CurrencyTradeable
            )
            .Select(t =>
                (ManagerJob_Trading.TradedDefOf(t)!, t.CountToTransfer, t.GetPriceFor(t.ActionToDo))
            )
            .ToList();

        if (!ExecuteTradeDeal(deal))
        {
            TradeSession.Close();
            return;
        }

        var wording = deliversGoodsLater ? TradeWording.Agreed : TradeWording.Completed;
        LogCompletedTrade(tradingJob, traderName, sold, bought, wording);
        SendCompletedTradeMessage(tradingPawn, traderName, sold, bought, wording);
        if (tradingJob.SendAutoTradeLetter)
        {
            SendCompletedTradeLetter(tradingPawn, traderName, sold, bought, wording);
        }
        TradeSession.Close();
    }

    private static bool ExecuteTradeDeal(TradeDeal deal) => deal.TryExecute(out _);

    /// <summary>
    /// The translation keys a finished Auto-trade is reported with: <see cref="Completed"/> when
    /// the goods changed hands, <see cref="Agreed"/> when they only will once the trade is
    /// delivered.
    /// </summary>
    internal sealed record TradeWording(
        string MessageSold,
        string MessageBought,
        string MessageSoldAndBought,
        string LetterText,
        string LetterSold,
        string LetterBought,
        string LetterTotalReceived,
        string LetterTotalPaid,
        string LogLabel,
        string LogSold,
        string LogBought,
        string LogTotalEarned,
        string LogTotalSpent
    )
    {
        internal static TradeWording Completed { get; } =
            new(
                "ColonyManagerRedux.Trading.Messages.AutoTradeSold",
                "ColonyManagerRedux.Trading.Messages.AutoTradeBought",
                "ColonyManagerRedux.Trading.Messages.AutoTradeSoldAndBought",
                "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.Text",
                "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.Sold",
                "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.Bought",
                "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.TotalReceived",
                "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.TotalPaid",
                "ColonyManagerRedux.Trading.Logs.TradeCompletedWith",
                "ColonyManagerRedux.Trading.Logs.Sold",
                "ColonyManagerRedux.Trading.Logs.Bought",
                "ColonyManagerRedux.Trading.Logs.TotalEarned",
                "ColonyManagerRedux.Trading.Logs.TotalSpent"
            );

        internal static TradeWording Agreed { get; } =
            new(
                "ColonyManagerRedux.Trading.Messages.AutoTradeAgreedSold",
                "ColonyManagerRedux.Trading.Messages.AutoTradeAgreedBought",
                "ColonyManagerRedux.Trading.Messages.AutoTradeAgreedSoldAndBought",
                "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.Text",
                "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.Sold",
                "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.Bought",
                "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.TotalReceived",
                "ColonyManagerRedux.Trading.Letters.AutoTradeAgreed.TotalPaid",
                "ColonyManagerRedux.Trading.Logs.TradeAgreedWith",
                "ColonyManagerRedux.Trading.Logs.AgreedToSell",
                "ColonyManagerRedux.Trading.Logs.AgreedToBuy",
                "ColonyManagerRedux.Trading.Logs.AgreedTotalEarned",
                "ColonyManagerRedux.Trading.Logs.AgreedTotalSpent"
            );
    }

    private static void SendCompletedTradeMessage(
        Pawn tradingPawn,
        string traderName,
        List<(ThingDef Def, int Count, float Price)> sold,
        List<(ThingDef Def, int Count, float Price)> bought,
        TradeWording wording
    )
    {
        if (sold.Count == 0 && bought.Count == 0)
        {
            return;
        }

        var soldCount = sold.Sum(s => s.Count);
        var soldValue = sold.Sum(s => s.Price * s.Count).ToStringMoney();
        var boughtCount = bought.Sum(b => b.Count);
        var boughtValue = bought.Sum(b => b.Price * b.Count).ToStringMoney();
        var pawnLabel = tradingPawn.LabelShortCap;

        // Messages are drawn as fixed-height single-line rows, so this must stay on one line.
        var text =
            bought.Count == 0
                ? wording.MessageSold.Translate(pawnLabel, traderName, soldCount, soldValue)
            : sold.Count == 0
                ? wording.MessageBought.Translate(pawnLabel, traderName, boughtCount, boughtValue)
            : wording.MessageSoldAndBought.Translate(
                pawnLabel,
                traderName,
                soldCount,
                soldValue,
                boughtCount,
                boughtValue
            );

        Messages.Message(text, tradingPawn, MessageTypeDefOf.TaskCompletion, false);
    }

    private static void SendCompletedTradeLetter(
        Pawn tradingPawn,
        string traderName,
        List<(ThingDef Def, int Count, float Price)> sold,
        List<(ThingDef Def, int Count, float Price)> bought,
        TradeWording wording
    )
    {
        if (sold.Count == 0 && bought.Count == 0)
        {
            return;
        }

        var text = new StringBuilder(
            wording.LetterText.Translate(tradingPawn.LabelShortCap, traderName)
        );
        AppendItemizedSection(text, wording.LetterSold, wording.LetterTotalReceived, sold);
        AppendItemizedSection(text, wording.LetterBought, wording.LetterTotalPaid, bought);

        Find.LetterStack.ReceiveLetter(
            "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.Label".Translate(traderName),
            text.ToString(),
            LetterDefOf.NeutralEvent,
            tradingPawn
        );
    }

    private static void AppendItemizedSection(
        StringBuilder text,
        string headerKey,
        string totalKey,
        List<(ThingDef Def, int Count, float Price)> items
    )
    {
        if (items.Count == 0)
        {
            return;
        }

        _ = text.Append("\n\n")
            .Append(headerKey.Translate().Colorize(ColoredText.TipSectionTitleColor));
        foreach (var (def, count, price) in items)
        {
            _ = text.Append("\n  - ")
                .Append(
                    "ColonyManagerRedux.Trading.Letters.AutoTradeCompleted.Item".Translate(
                        count,
                        def.LabelCap,
                        (price * count).ToStringMoney()
                    )
                );
        }
        _ = text.Append('\n')
            .Append(totalKey.Translate(items.Sum(i => i.Price * i.Count).ToStringMoney()));
    }

    private static void LogCompletedTrade(
        ManagerJob_Trading tradingJob,
        string traderName,
        List<(ThingDef Def, int Count, float Price)> sold,
        List<(ThingDef Def, int Count, float Price)> bought,
        TradeWording wording
    )
    {
        if (sold.Count == 0 && bought.Count == 0)
        {
            return;
        }

        var log = new ManagerLog(tradingJob) { LogLabel = wording.LogLabel.Translate(traderName) };
        foreach (var (def, count, price) in sold)
        {
            log.AddDetail(
                wording.LogSold.Translate(count, def.LabelCap, (price * count).ToStringMoney())
            );
        }
        foreach (var (def, count, price) in bought)
        {
            log.AddDetail(
                wording.LogBought.Translate(count, def.LabelCap, (price * count).ToStringMoney())
            );
        }
        var net = sold.Sum(s => s.Price * s.Count) - bought.Sum(b => b.Price * b.Count);
        log.AddDetail(
            net >= 0
                ? wording.LogTotalEarned.Translate(net.ToStringMoney())
                : wording.LogTotalSpent.Translate((-net).ToStringMoney())
        );

        foreach (var jobLogger in tradingJob.Manager.CompsOfType<IJobLogger>())
        {
            jobLogger.AddLog(log);
        }
    }
}
