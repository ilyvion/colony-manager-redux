// TradingPendingDealsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How goods that agreed orbital trades have yet to move, reported by an
/// <see cref="OrbitalTradeIntegration"/>, affect what <see cref="ManagerJob_Trading"/> trades.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingPendingDealsSceneTests
{
    private static ThingDef Duster => ThingDef.Named("Apparel_Duster");

    private static PendingOrbitalDeals Owed(params (Thing Thing, int Count)[] owed) =>
        new(owed.ToDictionary(o => o.Thing, o => o.Count), []);

    private static PendingOrbitalDeals Incoming(params Thing[] incoming) =>
        new(new Dictionary<Thing, int>(), incoming);

    private static Thing Steel(int count)
    {
        var steel = ThingMaker.MakeThing(ThingDefOf.Steel);
        steel.stackCount = count;
        return steel;
    }

    private static int DesiredCount(TradeScene scene, TradeShip ship) =>
        scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount);

    [Test]
    public static void PurchasesOnTheirWayReduceTheShortfall()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.StockColony(ThingDefOf.Steel, 10);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        integration.Pending = Incoming(Steel(60));
        Expect.AreEqual(-30, DesiredCount(scene, ship));

        integration.Pending = Incoming(Steel(60), Steel(30));
        Expect.AreEqual(0, DesiredCount(scene, ship));
    }

    [Test]
    public static void OnlyPurchasesOnTheirWayThatTheFilterAllowsReduceTheShortfall()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.AddTradeShip(
            TradeScene.MakeItem(Duster, QualityCategory.Good),
            TradeScene.MakeItem(Duster, QualityCategory.Good)
        );
        scene.WantToBuy(Duster, 2).Filter = new TradeItemFilter(
            new QualityRange(QualityCategory.Good, QualityCategory.Legendary),
            FloatRange.ZeroToOne
        );
        integration.Pending = Incoming(
            TradeScene.MakeItem(Duster, QualityCategory.Poor),
            TradeScene.MakeItem(Duster, QualityCategory.Good)
        );

        Expect.AreEqual(-1, DesiredCount(scene, ship));
    }

    [Test]
    public static void PurchasesOnTheirWayAreNotSurplusToSell()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Steel, 70);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 70);
        integration.Pending = Incoming(Steel(60));

        Expect.AreEqual(0, DesiredCount(scene, ship));
    }

    [Test]
    public static void GoodsOwedToTradersAreNotSurplusToSell()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        var owed = scene.StockColony(ThingDefOf.Steel, 75);
        _ = scene.StockColony(ThingDefOf.Steel, 75);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 100);

        integration.Pending = Owed((owed, 20));
        Expect.AreEqual(30, DesiredCount(scene, ship));

        integration.Pending = Owed((owed, 50));
        Expect.AreEqual(0, DesiredCount(scene, ship));
    }

    [Test]
    public static void GoodsOwedToTradersDoNotCountTowardWhatToBuy()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var owed = scene.StockColony(ThingDefOf.Steel, 75);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 75);
        integration.Pending = Owed((owed, 50));

        Expect.AreEqual(-50, DesiredCount(scene, ship));
    }

    [Test]
    public static void SilverOwedToTradersIsNotAvailableForBuying()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        var silver = scene.StockColony(ThingDefOf.Silver, 1000);
        var outsideStorage = scene.Scene.SpawnThing(
            ThingDefOf.Silver,
            scene.Scene.Cells(1, 1, 45, 20).First(),
            200
        );
        var forbidden = scene.StockColony(ThingDefOf.Silver, 300);
        forbidden.SetForbidden(true, warnOnFail: false);
        var before = scene.Job.AvailableSilverForBuying;

        integration.Pending = Owed((silver, 400), (outsideStorage, 200), (forbidden, 300));

        Expect.AreEqual(
            before - 600,
            scene.Job.AvailableSilverForBuying,
            "Exactly the owed silver that the job's silver count includes should be left out."
        );

        scene.Job.ReserveSilver = before - 600;
        Expect.AreEqual(0, scene.Job.AvailableSilverForBuying);
    }

    [Test]
    public static void AutoTradeNeverSellsTheUnitsOwedToTraders()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        var owed = scene.StockColony(ThingDefOf.Steel, 75);
        // Counted as surplus, but too far from the trade beacon to be sold.
        _ = scene.Scene.SpawnThing(ThingDefOf.Steel, scene.Scene.Cells(1, 1, 45, 20).First(), 75);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 0);
        integration.Pending = Owed((owed, 50));
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);

        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

        Messages.Clear();
        Expect.AreEqual(
            25,
            ship.Goods.Where(t => t.def == ThingDefOf.Steel).Sum(t => t.stackCount)
        );
        Expect.AreEqual(50, owed.stackCount);
    }

    [Test]
    public static void AutoTradeNeverSpendsSilverOwedToTraders()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        var owed = scene.StockColony(ThingDefOf.Silver, 500);
        var partlyOwed = scene.StockColony(ThingDefOf.Silver, 500);
        _ = scene.StockColony(ThingDefOf.Silver, 100);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 1000));
        _ = scene.WantToBuy(ThingDefOf.Steel, 1000);
        scene.Job.Mode = TradeMode.AutoTrade;
        integration.Pending = Owed((owed, 500), (partlyOwed, 450));
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);

        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

        Messages.Clear();
        Expect.IsTrue(
            ship.Goods.Where(t => t.def == ThingDefOf.Steel).Sum(t => t.stackCount) < 1000,
            "Nothing was bought."
        );
        Expect.IsTrue(owed.Spawned && owed.stackCount == 500, "Owed silver was spent.");
        Expect.IsTrue(
            partlyOwed.Spawned && partlyOwed.stackCount >= 450,
            "The owed part of a partly owed stack was spent."
        );
    }

    [Test]
    public static void NewEntriesTradeNothingWhileDealsArePending()
    {
        using var scene = new TradeScene();
        using var integration = new FakeOrbitalTradeIntegration();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        var owed = scene.StockColony(ThingDefOf.Steel, 75);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300), (ThingDefOf.Silver, 5000));
        integration.Pending = new(new Dictionary<Thing, int> { [owed] = 50 }, [Steel(10)]);

        var buy = scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Buy);
        var sell = scene.Job.NewEntry(ThingDefOf.Steel, null, TradeDirection.Sell);
        scene.Job.BuyEntries.Add(buy);
        scene.Job.SellEntries.Add(sell);

        Expect.AreEqual(35, buy.Count);
        Expect.AreEqual(25, sell.Count);
        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));
    }
}
