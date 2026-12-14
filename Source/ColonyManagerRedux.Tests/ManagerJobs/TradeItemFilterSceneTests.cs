// TradeItemFilterSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How a <see cref="TradeEntry"/>'s sell and buy quality/hit points ranges restrict what
/// <see cref="ManagerJob_Trading"/> counts, sells and buys, against real items and an orbital
/// trader.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradeItemFilterSceneTests
{
    private static ThingDef Duster => ThingDef.Named("Apparel_Duster");

    private static readonly TradeItemFilter NormalOrWorse = new(
        new QualityRange(QualityCategory.Awful, QualityCategory.Normal),
        FloatRange.ZeroToOne
    );
    private static readonly TradeItemFilter GoodOrBetter = new(
        new QualityRange(QualityCategory.Good, QualityCategory.Legendary),
        FloatRange.ZeroToOne
    );

    private static JobDriver_Trading DriverFor(TradeScene scene)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        return (JobDriver_Trading)job.MakeDriver(scene.Negotiator);
    }

    private static bool Quality(Thing thing, Func<QualityCategory, bool> predicate) =>
        thing.TryGetQuality(out var quality) && predicate(quality);

    private static List<Thing> HeldDusters(TradeShip ship) =>
        [.. ship.Goods.Where(t => t.def == Duster)];

    private static void ExpectTraderBuysDusters(TradeScene scene, TradeShip ship) =>
        Expect.IsTrue(
            ManagerJob_Trading.TraderBuysKind(ship.TraderKind, Duster)
                && ship.ColonyThingsWillingToBuy(scene.Negotiator).Any(t => t.def == Duster),
            "The trader does not buy dusters from the colony."
        );

    [Test]
    public static void ColonyStockCountsOnlyItemsTheFilterAllows()
    {
        using var scene = new TradeScene();
        _ = scene.StockColonyItem(Duster, QualityCategory.Poor);
        _ = scene.StockColonyItem(Duster, QualityCategory.Good);
        _ = scene.StockColonyItem(Duster, QualityCategory.Normal, 0.5f);
        var damaged = new TradeItemFilter(QualityRange.All, new FloatRange(0f, 0.6f));

        Expect.AreEqual(3, scene.Job.ComputeColonyStock(Duster));
        Expect.AreEqual(2, scene.Job.ComputeColonyStock(Duster, NormalOrWorse));
        Expect.AreEqual(1, scene.Job.ComputeColonyStock(Duster, damaged));
    }

    [Test]
    public static void AutoTradeSellsOnlyItemsInsideTheSellRanges()
    {
        using var scene = new TradeScene();
        _ = scene.StockColonyItem(Duster, QualityCategory.Poor);
        _ = scene.StockColonyItem(Duster, QualityCategory.Normal);
        var good = scene.StockColonyItem(Duster, QualityCategory.Good);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        ExpectTraderBuysDusters(scene, ship);
        var entry = scene.WantToSell(Duster, 0);
        entry.Filter = NormalOrWorse;

        var desired = scene.Job.ComputeDesiredTrade(ship, scene.Negotiator);
        scene.Job.Mode = TradeMode.AutoTrade;
        DriverFor(scene).DoTrade();

        Expect.AreEqual(1, desired.Count);
        Expect.AreEqual(2, desired[0].SignedCount);
        Expect.AreEqual(NormalOrWorse, desired[0].Good.Filter);
        var sold = HeldDusters(ship);
        Expect.AreEqual(2, sold.Count);
        Expect.IsTrue(
            sold.All(t => Quality(t, q => q <= QualityCategory.Normal)),
            "A duster outside the sell range was sold."
        );
        Expect.IsTrue(good.Spawned, "The good duster was sold.");
    }

    [Test]
    public static void AutoTradeSellsOnlyTheItemsInsideTheSellRangeFromAMixedTradeable()
    {
        using var scene = new TradeScene();
        // Hit points this close together put both dusters in the same tradeable.
        var worn = scene.StockColonyItem(Duster, QualityCategory.Normal, 0.58f);
        var intact = scene.StockColonyItem(Duster, QualityCategory.Normal, 0.61f);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        ExpectTraderBuysDusters(scene, ship);
        var entry = scene.WantToSell(Duster, 0);
        entry.Filter = new TradeItemFilter(QualityRange.All, new FloatRange(0f, 0.6f));
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsFalse(worn.Spawned, "The worn duster was not sold.");
        Expect.IsTrue(intact.Spawned, "The duster above the hit points range was sold.");
    }

    [Test]
    public static void AutoTradeBuysOnlyItemsInsideTheBuyRanges()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        // Outside the buy range, so it does not count toward the stock to buy up to.
        _ = scene.StockColonyItem(Duster, QualityCategory.Poor);
        var ship = scene.AddTradeShip(
            TradeScene.MakeItem(Duster, QualityCategory.Poor),
            TradeScene.MakeItem(Duster, QualityCategory.Good),
            TradeScene.MakeItem(Duster, QualityCategory.Poor)
        );
        var entry = scene.WantToBuy(Duster, 1);
        entry.Filter = GoodOrBetter;
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        var left = HeldDusters(ship);
        Expect.AreEqual(2, left.Count);
        Expect.IsTrue(
            left.All(t => Quality(t, q => q == QualityCategory.Poor)),
            "A duster outside the buy range was bought."
        );
    }

    [Test]
    public static void SellAndBuyEntriesForTheSameTargetTradeAtOnceWhenTheirRangesDoNotOverlap()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        _ = scene.StockColonyItem(Duster, QualityCategory.Poor);
        _ = scene.StockColonyItem(Duster, QualityCategory.Poor);
        var ship = scene.AddTradeShip(TradeScene.MakeItem(Duster, QualityCategory.Good));
        ExpectTraderBuysDusters(scene, ship);
        scene.WantToSell(Duster, 0).Filter = NormalOrWorse;
        scene.WantToBuy(Duster, 1).Filter = GoodOrBetter;

        var desired = scene.Job.ComputeDesiredTrade(ship, scene.Negotiator);

        Expect.AreEqual(2, desired.Count);
        Expect.AreEqual((new ManagerJob_Trading.TradeGood(Duster, NormalOrWorse), 2), desired[0]);
        Expect.AreEqual((new ManagerJob_Trading.TradeGood(Duster, GoodOrBetter), -1), desired[1]);
    }

    [Test]
    public static void AutoTradeSellsEveryItemThatAnyOfTheSameTargetsEntriesSells()
    {
        using var scene = new TradeScene();
        var poor = scene.StockColonyItem(Duster, QualityCategory.Poor);
        var wornGood = scene.StockColonyItem(Duster, QualityCategory.Good, 0.4f);
        var intactGood = scene.StockColonyItem(Duster, QualityCategory.Good, 0.9f);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        ExpectTraderBuysDusters(scene, ship);
        scene.WantToSell(Duster, 0).Filter = NormalOrWorse;
        scene.WantToSell(Duster, 0).Filter = GoodOrBetter with
        {
            HitPointsPercents = new FloatRange(0f, 0.5f),
        };
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsFalse(poor.Spawned, "The poor duster was not sold.");
        Expect.IsFalse(wornGood.Spawned, "The worn good duster was not sold.");
        Expect.IsTrue(intactGood.Spawned, "The intact good duster was sold.");
    }

    [Test]
    public static void AutoTradeSellsWhatEachSameTargetEntryWantsFromASharedTradeable()
    {
        using var scene = new TradeScene();
        // Hit points this close together put both dusters in the same tradeable.
        var worn = scene.StockColonyItem(Duster, QualityCategory.Normal, 0.58f);
        var intact = scene.StockColonyItem(Duster, QualityCategory.Normal, 0.61f);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        ExpectTraderBuysDusters(scene, ship);
        scene.WantToSell(Duster, 0).Filter = new TradeItemFilter(
            QualityRange.All,
            new FloatRange(0f, 0.59f)
        );
        scene.WantToSell(Duster, 0).Filter = new TradeItemFilter(
            QualityRange.All,
            new FloatRange(0.6f, 1f)
        );
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsFalse(worn.Spawned, "The worn duster was not sold.");
        Expect.IsFalse(intact.Spawned, "The intact duster was not sold.");
    }

    [Test]
    public static void AnItemBothSameTargetEntriesAllowIsOnlySoldOnce()
    {
        using var scene = new TradeScene();
        var poor = scene.StockColonyItem(Duster, QualityCategory.Poor);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        ExpectTraderBuysDusters(scene, ship);
        scene.WantToSell(Duster, 0).Filter = NormalOrWorse;
        _ = scene.WantToSell(Duster, 0);
        scene.Job.Mode = TradeMode.AutoTrade;

        var desired = scene.Job.ComputeDesiredTrade(ship, scene.Negotiator);
        DriverFor(scene).DoTrade();

        Expect.AreEqual(1, desired.Sum(d => d.SignedCount));
        Expect.IsFalse(poor.Spawned, "The poor duster was not sold.");
        Expect.AreEqual(1, HeldDusters(ship).Count);
    }

    [Test]
    public static void ALaterSellEntryOnlyDeductsTheSoldItemsItsOwnRangesAllow()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        // The first entry sells the oldest two: one duster inside the second entry's range and one
        // outside it. The good dusters share a tradeable, with the poor one between them.
        var soldGood = scene.StockColonyItem(Duster, QualityCategory.Good);
        var soldPoor = scene.StockColonyItem(Duster, QualityCategory.Poor);
        var keptGood = scene.StockColonyItem(Duster, QualityCategory.Good);
        var otherPoor = scene.StockColonyItem(Duster, QualityCategory.Poor);
        ExpectTraderBuysDusters(scene, ship);
        _ = scene.WantToSell(Duster, 2);
        scene.WantToSell(Duster, 1).Filter = NormalOrWorse;
        scene.Job.Mode = TradeMode.AutoTrade;

        DriverFor(scene).DoTrade();

        Expect.IsFalse(soldGood.Spawned, "The first good duster was not sold.");
        Expect.IsFalse(soldPoor.Spawned, "The first poor duster was not sold.");
        Expect.IsTrue(keptGood.Spawned, "The second good duster was sold.");
        Expect.IsTrue(otherPoor.Spawned, "The second poor duster was sold past its threshold.");
    }

    [Test]
    public static void MoveToFrontKeepsTheOrderWithinEachGroup()
    {
        var good = TradeScene.MakeItem(Duster, QualityCategory.Good);
        var poor = TradeScene.MakeItem(Duster, QualityCategory.Poor);
        var excellent = TradeScene.MakeItem(Duster, QualityCategory.Excellent);
        var normal = TradeScene.MakeItem(Duster, QualityCategory.Normal);
        List<Thing> things = [good, poor, excellent, normal];

        JobDriver_Trading.MoveToFront(things, NormalOrWorse.Allows);

        Expect.IsTrue(things.SequenceEqual([poor, normal, good, excellent]));
    }
}
