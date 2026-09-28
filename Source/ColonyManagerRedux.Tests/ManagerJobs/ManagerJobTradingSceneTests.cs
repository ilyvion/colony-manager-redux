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

    private sealed class ReferencesHarness(Manager manager, Thing[] things, IExposable inner)
        : IExposable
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
}
