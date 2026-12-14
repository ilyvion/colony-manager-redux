// WorkGiverTradingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="WorkGiver_Trading"/> against a real comms console, orbital trader and colonists.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WorkGiverTradingSceneTests
{
    private static readonly WorkGiver_Trading Giver = new();

    // The colony has silver to spend and the trader stocks steel the job wants more of.
    private static TradeShip ShipWithSomethingToBuy(TradeScene scene)
    {
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 200));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        return ship;
    }

    [Test]
    public static void EligiblePawnAndOpenTradeOpportunityGivesWorkAtTheConsole()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, scene.Console));

        var job = Giver.JobOnThing(scene.Negotiator, scene.Console);
        Expect.AreEqual(TradingJobDefOf.CMR_TradeWithVisitor, job.def);
        Expect.ReferencesAreEqual(scene.Console, job.targetA.Thing);
    }

    [Test]
    public static void PotentialWorkThingsIncludeTheConsoleWhenThereIsAnOpportunity()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(scene.Console));
    }

    [Test]
    public static void NothingToTradeGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void NoTraderInOrbitGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void DepartedTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        var ship = ShipWithSomethingToBuy(scene);

        ship.Depart();

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void SuppressedTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        var ship = ShipWithSomethingToBuy(scene);

        scene.Job.MarkSuppressed(ship);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void UnpoweredConsoleGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        scene.Console.GetComp<CompPowerTrader>().PowerOn = false;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void NoTradingJobGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);

        scene.Scene.Manager.JobTracker.Delete(scene.Job);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void ImpairedPawnIsExcludedWhenTheSettingIsOn()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        TradeScene.Impair(scene.Negotiator);
        scene.Job.ExcludeImpairedPawns = true;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void ImpairedPawnIsAllowedWhenTheSettingIsOff()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        TradeScene.Impair(scene.Negotiator);
        scene.Job.ExcludeImpairedPawns = false;

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(scene.Console));
    }

    [Test]
    public static void DownedPawnGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        scene.Job.ExcludeImpairedPawns = false;
        _ = scene.Negotiator.health.AddHediff(HediffDefOf.Anesthetic);
        Expect.IsTrue(scene.Negotiator.Downed, "The anesthetic did not down the pawn.");

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
    }

    [Test]
    public static void OnlyConsolesAndTradersAreValidTargets()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        var colonist = scene.Scene.SpawnColonist(scene.Scene.Cells(1, 1, 33, 4).First());

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Beacon));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, colonist));
    }

    // Visiting traders

    private static Pawn VisitingTrader(TradeScene scene) =>
        scene.AddCaravanTrader(travelling: false, (ThingDefOf.Steel, 200));

    [Test]
    public static void ArrivedVisitingTraderWithAnOpportunityGivesWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        var trader = VisitingTrader(scene);

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(trader));
    }

    [Test]
    public static void SuppressedOrDismissedVisitingTraderGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        var suppressed = VisitingTrader(scene);
        var dismissed = VisitingTrader(scene);
        scene.Job.MarkSuppressed(suppressed);
        dismissed.mindState.traderDismissed = true;

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, suppressed));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, dismissed));
    }

    [Test]
    public static void VisitingTraderWithNothingWantedGivesNoWork()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var trader = VisitingTrader(scene);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, trader));
    }

    // Caching of the planned trades

    private static bool GivesWork(TradeScene scene, Thing target)
    {
        var givesWork = Giver.HasJobOnThing(scene.Negotiator, target);
        Expect.AreEqual(
            givesWork,
            Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(target)
        );
        return givesWork;
    }

    private static void ExpectWorkIsOnlyReplannedOnceTheCacheExpires(TradeScene scene, Thing target)
    {
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        Expect.IsFalse(GivesWork(scene, target));

        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        Expect.IsFalse(GivesWork(scene, target));

        scene.SkipTicks(ManagerJob_Trading.TradeOpportunityCacheTicks + 1);
        Expect.IsTrue(GivesWork(scene, target));
    }

    [Test]
    public static void OrbitalTradeIsOnlyReplannedOnceTheCacheExpires()
    {
        using var scene = new TradeScene();
        _ = scene.AddTradeShip((ThingDefOf.Steel, 200));

        ExpectWorkIsOnlyReplannedOnceTheCacheExpires(scene, scene.Console);
    }

    [Test]
    public static void VisitingTradeIsOnlyReplannedOnceTheCacheExpires()
    {
        using var scene = new TradeScene();

        ExpectWorkIsOnlyReplannedOnceTheCacheExpires(scene, VisitingTrader(scene));
    }

    [Test]
    public static void PlannedTradesAreCachedPerColonistAndTrader()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var trader = VisitingTrader(scene);
        var otherTrader = VisitingTrader(scene);
        var otherColonist = scene.SpawnCapableColonist(scene.Scene.Cells(1, 1, 33, 4).First());
        Expect.IsFalse(scene.Job.CachedHasTradeFor(scene.Negotiator, trader));

        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        Expect.IsFalse(scene.Job.CachedHasTradeFor(scene.Negotiator, trader));
        Expect.IsTrue(scene.Job.CachedHasTradeFor(scene.Negotiator, otherTrader));
        Expect.IsTrue(scene.Job.CachedHasTradeFor(otherColonist, trader));
    }

    [Test]
    public static void InvalidatingReplansTheTrade()
    {
        using var scene = new TradeScene();
        _ = ShipWithSomethingToBuy(scene);
        Expect.IsTrue(GivesWork(scene, scene.Console));

        scene.Job.BuyEntries.Clear();
        scene.Job.InvalidateTradeOpportunity();

        Expect.IsFalse(GivesWork(scene, scene.Console));
    }

    [Test]
    public static void ScanEvaluatesShipsOnceHoweverManyConsolesThereAre()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = ShipWithSomethingToBuy(scene);
        var otherConsole = (Building_CommsConsole)
            scene.Scene.SpawnBuilding(
                ThingDefOf.CommsConsole,
                scene.Scene.Cells(1, 1, 36, 10).First()
            );
        otherConsole.GetComp<CompPowerTrader>().PowerOn = true;

        var targets = Giver.PotentialWorkThingsGlobal(scene.Negotiator).ToList();

        Expect.IsTrue(targets.Contains(scene.Console));
        Expect.IsTrue(targets.Contains(otherConsole));
        Expect.AreEqual(1, integration.WillTradeCalls);
    }

    [Test]
    public static void TradingIgnoresTheCachedAnswer()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 1000);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 200));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        var job = Giver.JobOnThing(scene.Negotiator, scene.Console);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

        Expect.IsTrue(scene.Job.IsSuppressed(ship));
    }

    // Not inlined, so no local of the test keeps the ship alive.
    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static WeakReference CacheTradeWithAShipThatLeaves(TradeScene scene)
    {
        var ship = new TradeShip(DefDatabase<TraderKindDef>.GetNamed("Orbital_BulkGoods"));
        scene.Map.passingShipManager.AddShip(ship);
        _ = scene.Job.CachedHasTradeFor(scene.Negotiator, ship);
        scene.Map.passingShipManager.RemoveShip(ship);
        return new WeakReference(ship);
    }

    [Test]
    public static void CacheDoesNotKeepDepartedTradersAlive()
    {
        using var scene = new TradeScene();
        var ship = CacheTradeWithAShipThatLeaves(scene);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Expect.IsFalse(ship.IsAlive);
    }
}
