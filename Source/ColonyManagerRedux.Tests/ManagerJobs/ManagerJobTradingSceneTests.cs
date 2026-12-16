// ManagerJobTradingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Verse.AI.Group;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How <see cref="ManagerJob_Trading"/> finds traders, remembers the ones it has dealt with,
/// and counts the colony's stock, against real orbital traders, visiting traders and items.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobTradingSceneTests
{
    private static Pawn ArrivedTrader(TradeScene scene, params (ThingDef, int)[] goods) =>
        scene.AddCaravanTrader(travelling: false, goods);

    // Candidate selection

    [Test]
    public static void OrbitalTraderIsACandidate()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 10));

        Expect.IsTrue(scene.Job.CandidateTradeShips().Contains(ship));
    }

    [Test]
    public static void SuppressedAndDepartedOrbitalTradersAreNotCandidates()
    {
        using var scene = new TradeScene();
        var suppressed = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var departed = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var available = scene.AddTradeShip((ThingDefOf.Steel, 10));
        scene.Job.MarkSuppressed(suppressed);
        departed.Depart();

        var candidates = scene.Job.CandidateTradeShips().ToList();

        Expect.IsFalse(candidates.Contains(suppressed));
        Expect.IsFalse(candidates.Contains(departed));
        Expect.IsTrue(candidates.Contains(available));
    }

    [Test]
    public static void OrbitalTraderThatWontTradeIsNotACandidate()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        var unwilling = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var willing = scene.AddTradeShip((ThingDefOf.Steel, 10));
        _ = integration.Unwilling.Add(unwilling);

        var candidates = scene.Job.CandidateTradeShips().ToList();

        Expect.IsFalse(candidates.Contains(unwilling));
        Expect.IsTrue(candidates.Contains(willing));
    }

    [Test]
    public static void ArrivedVisitingTraderIsACandidate()
    {
        using var scene = new TradeScene();
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));

        Expect.IsTrue(scene.Job.CandidateCaravanTraders().Contains(trader));
    }

    [Test]
    public static void VisitingTraderStillTravellingIsNotACandidate()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTrader(travelling: true, (ThingDefOf.Steel, 10));

        Expect.IsFalse(scene.Job.CandidateCaravanTraders().Contains(trader));
    }

    [Test]
    public static void TravellingTraderThatHasArrivedIsACandidateEvenIfTheRestOfItsLordHasNot()
    {
        using var scene = new TradeScene();
        var trader = scene.AddCaravanTraderAtTravelDestination((ThingDefOf.Steel, 10));

        Expect.IsTrue(trader.GetLord().CurLordToil is LordToil_Travel);
        Expect.IsTrue(scene.Job.CandidateCaravanTraders().Contains(trader));
    }

    [Test]
    public static void DismissedSuppressedAndNonTradersAreNotCaravanCandidates()
    {
        using var scene = new TradeScene();
        var dismissed = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        var suppressed = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        dismissed.mindState.traderDismissed = true;
        scene.Job.MarkSuppressed(suppressed);

        var candidates = scene.Job.CandidateCaravanTraders().ToList();

        Expect.IsFalse(candidates.Contains(dismissed));
        Expect.IsFalse(candidates.Contains(suppressed));
        Expect.IsFalse(candidates.Contains(scene.Negotiator));
    }

    // HasAnyCurrentTradeOpportunity

    private static void GiveOpportunity(TradeScene scene)
    {
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
    }

    [Test]
    public static void OpportunityExistsWithAnOrbitalTraderThatHasWhatIsWanted()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));

        Expect.IsTrue(scene.Job.HasAnyCurrentTradeOpportunity());
    }

    [Test]
    public static void OpportunityExistsWithAVisitingTraderThatHasWhatIsWanted()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        _ = ArrivedTrader(scene, (ThingDefOf.Steel, 200));

        Expect.IsTrue(scene.Job.HasAnyCurrentTradeOpportunity());
    }

    [Test]
    public static void NoOpportunityWhenNoTraderHasWhatIsWanted()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        _ = scene.AddTradeShip((ThingDefOf.WoodLog, 200));

        Expect.IsFalse(scene.Job.HasAnyCurrentTradeOpportunity());
    }

    [Test]
    public static void NoOpportunityWithoutAnyTrader()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);

        Expect.IsFalse(scene.Job.HasAnyCurrentTradeOpportunity());
    }

    [Test]
    public static void NoOpportunityWhenNoColonistIsFreeToNegotiate()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));
        scene.Negotiator.Destroy();

        Expect.IsFalse(scene.Job.HasAnyCurrentTradeOpportunity());
    }

    // Overview label

    private static string OverviewLabel(TradeScene scene) =>
        TradingTab(scene).GetSubLabel(scene.Job);

    private static ManagerTab_Trading TradingTab(TradeScene scene) =>
        scene.Scene.Manager.Tabs.OfType<ManagerTab_Trading>().Single();

    private static string PendingLabel =>
        "ColonyManagerRedux.Trading.SubLabel.TradePending".Translate();

    // The Overview tab asks for the label on every draw, and planning a trade scans the map.
    [Test]
    public static void OverviewLabelIsOnlyRecomputedOnceTheCacheExpires()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        Expect.AreNotEqual(PendingLabel, OverviewLabel(scene));

        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));
        Expect.AreNotEqual(PendingLabel, OverviewLabel(scene));

        scene.SkipTicks(ManagerJob_Trading.TradeOpportunityCacheTicks + 1);
        Expect.AreEqual(PendingLabel, OverviewLabel(scene));
    }

    [Test]
    public static void OverviewLabelReflectsEditsOnceTheTradingTabCloses()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));
        Expect.AreEqual(PendingLabel, OverviewLabel(scene));

        scene.Job.BuyEntries.Clear();
        TradingTab(scene).PostClose();

        Expect.AreNotEqual(PendingLabel, OverviewLabel(scene));
    }

    [Test]
    public static void OverviewLabelStopsShowingATradeOnceItsTraderIsSuppressed()
    {
        using var scene = new TradeScene();
        GiveOpportunity(scene);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 200));
        Expect.AreEqual(PendingLabel, OverviewLabel(scene));
        scene.Job.MarkSuppressed(ship);
        Expect.AreNotEqual(PendingLabel, OverviewLabel(scene));

        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 200));
        scene.Job.InvalidateTradeOpportunity();
        Expect.AreEqual(PendingLabel, OverviewLabel(scene));
        scene.Job.MarkSuppressed(trader);
        Expect.AreNotEqual(PendingLabel, OverviewLabel(scene));
    }

    // Suppression

    [Test]
    public static void SuppressionIsTrackedPerTrader()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var other = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));

        scene.Job.MarkSuppressed(ship);
        scene.Job.MarkSuppressed(trader);

        Expect.IsTrue(scene.Job.IsSuppressed(ship));
        Expect.IsFalse(scene.Job.IsSuppressed(other));
        Expect.IsTrue(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void PruningDropsTradersThatHaveLeft()
    {
        using var scene = new TradeScene();
        var leaving = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var staying = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        var gone = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        foreach (var suppressed in new[] { leaving, staying })
        {
            scene.Job.MarkSuppressed(suppressed);
        }
        scene.Job.MarkSuppressed(trader);
        scene.Job.MarkSuppressed(gone);
        leaving.Depart();
        var lord = gone.GetLord();
        scene.Map.lordManager.RemoveLord(lord);

        scene.Job.PruneSuppression();

        Expect.IsTrue(scene.Job.IsSuppressed(staying));
        Expect.IsTrue(scene.Job.IsSuppressed(trader));
        Expect.IsFalse(scene.Job.IsSuppressed(leaving));
        Expect.IsFalse(scene.Job.IsSuppressed(gone));
    }

    [Test]
    public static void PruningDropsANullSuppressedTraderWithoutThrowing()
    {
        using var scene = new TradeScene();
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        scene.Job.MarkSuppressed(trader);
        scene.Job.MarkSuppressed((Pawn)null!);

        scene.Job.PruneSuppression();

        Expect.IsTrue(scene.Job.IsSuppressed(trader));
        Expect.IsFalse(scene.Job.IsSuppressed((Pawn)null!));
    }

    private static void RunningTheJobDropsTradersThatHaveLeft(bool recordHistoricalData)
    {
        using var scene = new TradeScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Scene.Set(
            () => settings.RecordHistoricalData,
            value => settings.RecordHistoricalData = value,
            recordHistoricalData
        );
        var leaving = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var staying = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var gone = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        scene.Job.MarkSuppressed(leaving);
        scene.Job.MarkSuppressed(staying);
        scene.Job.MarkSuppressed(gone);
        scene.Job.MarkSuppressed(trader);
        leaving.Depart();
        scene.Map.lordManager.RemoveLord(gone.GetLord());

        scene.Job.Untouch();
        ManagerScene.RunToCompletion(scene.Scene.Manager.TryDoWork());

        Expect.IsFalse(scene.Job.IsSuppressed(leaving));
        Expect.IsFalse(scene.Job.IsSuppressed(gone));
        Expect.IsTrue(scene.Job.IsSuppressed(staying));
        Expect.IsTrue(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void RunningTheJobDropsDepartedTradersWithHistoryRecordingOn() =>
        RunningTheJobDropsTradersThatHaveLeft(recordHistoricalData: true);

    [Test]
    public static void RunningTheJobDropsDepartedTradersWithHistoryRecordingOff() =>
        RunningTheJobDropsTradersThatHaveLeft(recordHistoricalData: false);

    private sealed class ReferencesHarness(
        Manager manager,
        ILoadReferenceable[] things,
        IExposable inner
    ) : IExposable
    {
        public void ExposeData()
        {
            foreach (var thing in things)
            {
                if (Scribe.mode == LoadSaveMode.Saving)
                {
                    Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(thing, "thing");
                }
                else if (Scribe.mode == LoadSaveMode.LoadingVars)
                {
                    Scribe.loader.crossRefs.loadedObjectDirectory.RegisterLoaded(thing);
                }
            }
            new ScribeRoundTrip.ManagerHarness(manager, inner).ExposeData();
        }
    }

    [Test]
    public static void SuppressedVisitingTraderStaysSuppressedAcrossASaveAndLoad()
    {
        using var scene = new TradeScene();
        var trader = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        var other = ArrivedTrader(scene, (ThingDefOf.Steel, 10));
        scene.Job.MarkSuppressed(trader);
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Scene.Manager);
        Thing[] references = [trader, other];

        ScribeRoundTrip.Run(
            new ReferencesHarness(
                scene.Scene.Manager,
                references,
                new ScribeRoundTrip.JobListHarness(scene.Scene.Manager, [scene.Job])
            ),
            new ReferencesHarness(scene.Scene.Manager, references, loaded)
        );

        var loadedJob = (ManagerJob_Trading)loaded.Jobs.Single();
        Expect.IsTrue(loadedJob.IsSuppressed(trader));
        Expect.IsFalse(loadedJob.IsSuppressed(other));
    }

    // Orbital traders refusing comms

    [Test]
    public static void ATraderThatRefusedCommsIsPassedOverForTheRetryTimeAcrossASaveAndLoad()
    {
        using var scene = new TradeScene();
        var refusing = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var other = scene.AddTradeShip((ThingDefOf.Steel, 10));
        scene.SetRefusedCommsRetryHours(5);
        scene.Job.MarkRefusedComms(refusing);
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Scene.Manager);
        ILoadReferenceable[] references = [refusing, other];

        ScribeRoundTrip.Run(
            new ReferencesHarness(
                scene.Scene.Manager,
                references,
                new ScribeRoundTrip.JobListHarness(scene.Scene.Manager, [scene.Job])
            ),
            new ReferencesHarness(scene.Scene.Manager, references, loaded)
        );

        var loadedJob = (ManagerJob_Trading)loaded.Jobs.Single();
        Expect.IsTrue(loadedJob.IsRefusingComms(refusing));
        Expect.IsFalse(loadedJob.IsRefusingComms(other));
        scene.SkipTicks((5 * GenDate.TicksPerHour) - 1);
        Expect.IsTrue(loadedJob.IsRefusingComms(refusing));
        scene.SkipTicks(1);
        Expect.IsFalse(loadedJob.IsRefusingComms(refusing));
    }

    [Test]
    public static void PruningDropsARefusingTraderThatHasLeft()
    {
        using var scene = new TradeScene();
        var leaving = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var staying = scene.AddTradeShip((ThingDefOf.Steel, 10));
        scene.SetRefusedCommsRetryHours(1);
        scene.Job.MarkRefusedComms(leaving);
        scene.Job.MarkRefusedComms(staying);
        leaving.Depart();

        scene.Job.PruneSuppression();

        Expect.IsFalse(scene.Job.IsRefusingComms(leaving));
        Expect.IsTrue(scene.Job.IsRefusingComms(staying));
    }

    // ComputeColonyStock

    private static Thing Spawn(TradeScene scene, int x, int count, ThingDef? def = null) =>
        scene.Scene.SpawnThing(
            def ?? ThingDefOf.Steel,
            scene.Scene.Cells(1, 1, -50 + (x * 2), 30).First(),
            count
        );

    [Test]
    public static void ColonyStockSumsEveryStackOfTheDef()
    {
        using var scene = new TradeScene();
        _ = Spawn(scene, 0, 30);
        _ = Spawn(scene, 1, 45);
        _ = Spawn(scene, 2, 10, ThingDefOf.WoodLog);

        Expect.AreEqual(75, scene.Job.ComputeColonyStock(ThingDefOf.Steel));
        Expect.AreEqual(10, scene.Job.ComputeColonyStock(ThingDefOf.WoodLog));
    }

    [Test]
    public static void ColonyStockLeavesOutForbiddenAndFoggedStacks()
    {
        using var scene = new TradeScene();
        _ = Spawn(scene, 0, 30);
        var forbidden = Spawn(scene, 1, 45);
        var fogged = Spawn(scene, 2, 10);
        forbidden.SetForbidden(true, warnOnFail: false);
        var fogIndex = scene.Map.cellIndices.CellToIndex(fogged.Position);
        var fogGrid = scene.Map.fogGrid.fogGrid;
        var wasFogged = fogGrid.IsSet(fogIndex);
        fogGrid.Set(fogIndex, true);
        try
        {
            Expect.AreEqual(30, scene.Job.ComputeColonyStock(ThingDefOf.Steel));
        }
        finally
        {
            fogGrid.Set(fogIndex, wasFogged);
        }
    }

    [Test]
    public static void ColonyStockIsRestrictedToTheStockAreaWhenThereIsOne()
    {
        using var scene = new TradeScene();
        var inside = Spawn(scene, 0, 30);
        _ = Spawn(scene, 1, 45);
        Expect.AreEqual(
            75,
            scene.Job.ComputeColonyStock(ThingDefOf.Steel),
            "No area means everywhere."
        );

        scene.Job.StockArea = scene.Scene.AddArea("CMRTest-stock", [inside.Position]);

        Expect.AreEqual(30, scene.Job.ComputeColonyStock(ThingDefOf.Steel));
    }

    // Entries

    [Test]
    public static void ANewEntryStartsAtTheColonysCurrentStock()
    {
        using var scene = new TradeScene();
        _ = Spawn(scene, 0, 30);
        _ = Spawn(scene, 1, 45);

        var seller = scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Sell);
        var buyer = scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Buy);

        Expect.AreEqual(TradeDirection.Sell, seller.Direction);
        Expect.AreEqual(75, seller.Count);
        Expect.AreEqual(TradeDirection.Buy, buyer.Direction);
        Expect.AreEqual(75, buyer.Count);
    }

    [Test]
    public static void ANewEntryTradesNothingUntilTheStockChanges()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.StockColony(ThingDefOf.Steel, 75);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 200), (ThingDefOf.Silver, 5000));
        scene.Job.SellEntries.Add(scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Sell));
        scene.Job.BuyEntries.Add(scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Buy));

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));
    }

    [Test]
    public static void SellAndBuyEntriesSurviveASaveAndLoad()
    {
        using var scene = new TradeScene();
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 10);
        _ = scene.WantToBuy(ThingDefOf.WoodLog, 200);
        var loadedJob = (ManagerJob_Trading)
            ScribeRoundTrip.RoundTripJobs(scene.Scene.Manager, [scene.Job]).Single();
        Expect.AreEqual(1, loadedJob.SellEntries.Count);
        Expect.ReferencesAreEqual(ThingDefOf.Steel, loadedJob.SellEntries[0].Thing);
        Expect.AreEqual(TradeDirection.Sell, loadedJob.SellEntries[0].Direction);
        Expect.AreEqual(50, loadedJob.SellEntries[0].Count);
        Expect.IsTrue(
            loadedJob
                .BuyEntries.Select(e => (e.Thing, e.Direction, e.Count))
                .SequenceEqual([
                    (ThingDefOf.ComponentIndustrial, TradeDirection.Buy, 10),
                    (ThingDefOf.WoodLog, TradeDirection.Buy, 200),
                ])
        );
    }

    [Test]
    public static void StockHistoryHasNoLegendBeforeOrAfterASaveAndLoad()
    {
        using var scene = new TradeScene();
        _ = scene.WantToSell(ThingDefOf.Steel, 50);
        var loadedJob = (ManagerJob_Trading)
            ScribeRoundTrip.RoundTripJobs(scene.Scene.Manager, [scene.Job]).Single();
        foreach (
            var history in new[] { scene.Job.tradeVolumeHistory, loadedJob.tradeVolumeHistory }
        )
        {
            Expect.IsFalse(history.DrawInlineLegend);
            Expect.IsFalse(history.AllowTogglingLegend);
        }
    }

    [Test]
    public static void OpportunityExistsWhenSalesCanPayForPurchasesWithoutAnySilver()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 500);
        _ = scene.AddTradeShip((ThingDefOf.ComponentIndustrial, 30));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        _ = scene.WantToBuy(ThingDefOf.ComponentIndustrial, 5);

        Expect.IsTrue(scene.Job.HasAnyCurrentTradeOpportunity());
    }
}
