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
/// The trade is planned and made synchronously in a single toil, once the pawn has finished
/// negotiating. If there turns out to be nothing to trade, or the trade falls through, the player
/// is told so, and the trader counts as dealt with for the rest of their visit.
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
        _ = this.FailOn(() => pawn.Map is not { } map || WorkGiver_Trading.ActiveJob(map) is null);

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
        if (WorkGiver_Trading.ActiveJob(pawn.Map) is not { } tradingJob)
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
                    && tradingJob.ShouldApproach(pawn, traderPawn):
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
            .FirstOrDefault(ts => tradingJob.ShouldApproach(pawn, ts));
        if (tradeShip == null)
        {
            return;
        }

        var desired = tradingJob.ComputeDesiredTrade(tradeShip, pawn);
        if (desired.Count == 0)
        {
            SendNothingToTradeMessage(pawn, tradeShip.TraderName);
            tradingJob.MarkSuppressed(tradeShip);
            return;
        }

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
                // The ship declined (e.g. through another mod's patch). The refusal may be
                // temporary, so it's passed over for a while rather than for its whole visit.
                tradingJob.MarkRefusedComms(tradeShip);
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
        if (desired.Count == 0)
        {
            SendNothingToTradeMessage(pawn, traderPawn.TraderName);
            tradingJob.MarkSuppressed(traderPawn);
            return;
        }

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
            try
            {
                TradeSession.SetupWith(traderPawn, pawn, false);
                ApplyDesiredQuantities(tradingJob, TradeSession.deal, desired);
                TryCommitTrade(tradingJob, traderPawn.TraderName, pawn, deliversGoodsLater: false);
            }
            finally
            {
                TradeSession.Close();
            }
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
        var pending = tradingJob.PendingDeals;
        var claims = new Dictionary<Thing, int>();
        var touched = new List<Tradeable>();
        // ForceTo doesn't clamp, and the deal can hold less of a def than desired (e.g. colony
        // stock outside trade beacon range) or split it across several tradeables.
        foreach (var ((def, filter), signedCount) in desired)
        {
            var selling = signedCount > 0;
            var tradeables = deal
                .AllTradeables.Where(t => ManagerJob_Trading.TradedDefOf(t) == def)
                .ToList();
            ManagerJob_Trading.ClaimUnits(
                tradeables
                    .SelectMany(t => HeldThings(t, selling))
                    .Where(t => filter.Allows(t) && (!selling || tradingJob.IsAvailableStock(t))),
                claims,
                Math.Abs(signedCount),
                pending
            );
            touched.AddRange(
                tradeables.Where(t =>
                    !touched.Contains(t) && HeldThings(t, selling).Any(claims.ContainsKey)
                )
            );
        }

        var buys = new List<Tradeable>();
        var sells = new List<Tradeable>();
        foreach (var tradeable in touched)
        {
            var count =
                tradeable.thingsTrader.Sum(t => claims.GetValueOrDefault(t))
                - tradeable.thingsColony.Sum(t => claims.GetValueOrDefault(t));
            if (count == 0)
            {
                continue;
            }
            var selling = count < 0;
            MoveToFront(HeldThings(tradeable, selling), claims.ContainsKey);
            tradeable.ForceTo(count);
            (selling ? sells : buys).Add(tradeable);
        }

        if (TradeSession.giftMode || deal.CurrencyTradeable is not { } currency)
        {
            return;
        }

        // The deal holds all the colony's silver the trader can reach, forbidden and promised
        // included. Only the silver the job counts and nobody is owed may be spent.
        var spendableSilver = OrderSpendableSilver(
            currency.thingsColony,
            tradingJob.IsAvailableStock,
            pending
        );

        // Everything below uses the deal's own prices, which is what the trade will be
        // executed with. Sells and buys are settled together, so what one side earns pays for
        // the other.
        var (buyCounts, sellCounts) = ManagerJob_Trading.CapTradeByFunds(
            [.. buys.Select(t => (t.CountToTransfer, t.GetPriceFor(TradeAction.PlayerBuys)))],
            [.. sells.Select(t => (-t.CountToTransfer, t.GetPriceFor(TradeAction.PlayerSells)))],
            Math.Min(tradingJob.AvailableSilverForBuying, spendableSilver),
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
            var shortColony =
                !shortTrader && spendableSilver + currency.CountToTransferToSource < 0;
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
    /// Reorders the colony's silver <paramref name="stacks"/> for vanilla, which pays with whole
    /// stacks in list order, and returns how much it can pay before reaching a unit that
    /// <paramref name="counted"/> rejects or <paramref name="pending"/> deals are owed: first the
    /// counted stacks nobody is owed, then the partly owed one with the most free units.
    /// </summary>
    internal static int OrderSpendableSilver(
        List<Thing> stacks,
        Func<Thing, bool> counted,
        PendingOrbitalDeals pending
    )
    {
        int Free(Thing t)
        {
            return counted(t) ? t.stackCount - pending.OwedOf(t) : 0;
        }
        int Group(Thing t)
        {
            return Free(t) == 0 ? 2
                : pending.OwedOf(t) > 0 ? 1
                : 0;
        }

        var reordered = stacks.OrderBy(Group).ThenByDescending(Free).ToList();
        stacks.Clear();
        stacks.AddRange(reordered);

        return reordered.TakeWhile(t => Group(t) == 0).Sum(t => t.stackCount)
            + reordered.Where(t => Group(t) == 1).Select(Free).FirstOrDefault();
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

        // A planned trade can still come to nothing, e.g. when neither side can pay for any of it.
        if (sold.Count == 0 && bought.Count == 0)
        {
            TradeSession.Close();
            SendNothingToTradeMessage(tradingPawn, traderName);
            return;
        }

        TradeFailure? failure =
            deal.CurrencyTradeable is not { } currencyTradeable
            || currencyTradeable.CountPostDealFor(Transactor.Colony) < 0
                ? TradeFailure.ColonyCannotPay
            : !deal.DoesTraderHaveEnoughSilver() ? TradeFailure.TraderCannotPay
            : !ExecuteTradeDeal(deal) ? TradeFailure.Refused
            : null;
        if (failure is { } reason)
        {
            TradeSession.Close();
            ReportFailedTrade(tradingJob, traderName, tradingPawn, reason);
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

    /// <summary>Why a planned Auto-trade fell through.</summary>
    internal enum TradeFailure
    {
        ColonyCannotPay,
        TraderCannotPay,

        /// <summary>
        /// <see cref="TradeDeal.TryExecute"/> refused the deal, e.g. because the negotiator's
        /// ideoligion forbids trading organs.
        /// </summary>
        Refused,
    }

    private static void ReportFailedTrade(
        ManagerJob_Trading tradingJob,
        string traderName,
        Pawn tradingPawn,
        TradeFailure reason
    )
    {
        Messages.Message(
            LanguageData.Trading.Messages.TradeFailed(
                reason,
                tradingPawn.LabelShortCap,
                traderName
            ),
            tradingPawn,
            MessageTypeDefOf.NeutralEvent,
            false
        );

        var log = new ManagerLog(tradingJob)
        {
            LogLabel = LanguageData.Trading.Logs.TradeFailedWith(traderName),
        };
        log.AddDetail(LanguageData.Trading.Logs.TradeFailed(reason));
        foreach (var jobLogger in tradingJob.Manager.CompsOfType<IJobLogger>())
        {
            jobLogger.AddLog(log);
        }
    }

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
                LanguageData.Keys.Trading.Messages.AutoTradeSold,
                LanguageData.Keys.Trading.Messages.AutoTradeBought,
                LanguageData.Keys.Trading.Messages.AutoTradeSoldAndBought,
                LanguageData.Keys.Trading.Letters.AutoTradeCompleted.Text,
                LanguageData.Keys.Trading.Letters.AutoTradeCompleted.Sold,
                LanguageData.Keys.Trading.Letters.AutoTradeCompleted.Bought,
                LanguageData.Keys.Trading.Letters.AutoTradeCompleted.TotalReceived,
                LanguageData.Keys.Trading.Letters.AutoTradeCompleted.TotalPaid,
                LanguageData.Keys.Trading.Logs.TradeCompletedWith,
                LanguageData.Keys.Trading.Logs.Sold,
                LanguageData.Keys.Trading.Logs.Bought,
                LanguageData.Keys.Trading.Logs.TotalEarned,
                LanguageData.Keys.Trading.Logs.TotalSpent
            );

        internal static TradeWording Agreed { get; } =
            new(
                LanguageData.Keys.Trading.Messages.AutoTradeAgreedSold,
                LanguageData.Keys.Trading.Messages.AutoTradeAgreedBought,
                LanguageData.Keys.Trading.Messages.AutoTradeAgreedSoldAndBought,
                LanguageData.Keys.Trading.Letters.AutoTradeAgreed.Text,
                LanguageData.Keys.Trading.Letters.AutoTradeAgreed.Sold,
                LanguageData.Keys.Trading.Letters.AutoTradeAgreed.Bought,
                LanguageData.Keys.Trading.Letters.AutoTradeAgreed.TotalReceived,
                LanguageData.Keys.Trading.Letters.AutoTradeAgreed.TotalPaid,
                LanguageData.Keys.Trading.Logs.TradeAgreedWith,
                LanguageData.Keys.Trading.Logs.AgreedToSell,
                LanguageData.Keys.Trading.Logs.AgreedToBuy,
                LanguageData.Keys.Trading.Logs.AgreedTotalEarned,
                LanguageData.Keys.Trading.Logs.AgreedTotalSpent
            );
    }

    private static void SendNothingToTradeMessage(Pawn tradingPawn, string traderName) =>
        Messages.Message(
            LanguageData.Trading.Messages.NothingToTrade(tradingPawn.LabelShortCap, traderName),
            tradingPawn,
            MessageTypeDefOf.NeutralEvent,
            false
        );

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
            LanguageData.Trading.Letters.AutoTradeCompleted.Label(traderName),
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
                    LanguageData.Trading.Letters.AutoTradeCompleted.Item(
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
