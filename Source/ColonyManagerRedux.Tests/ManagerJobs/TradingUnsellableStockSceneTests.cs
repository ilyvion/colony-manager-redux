// TradingUnsellableStockSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How <see cref="ManagerJob_Trading"/> counts items the game doesn't let the colony sell: never
/// toward sell entries, and toward buy entries only with <see cref="TradeEntry.CountUnsellable"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingUnsellableStockSceneTests
{
    private static ThingDef Duster => ThingDef.Named("Apparel_Duster");
    private static ThingDef Rifle => ThingDef.Named("Gun_AssaultRifle");
    private static ThingDef Rice => ThingDef.Named("RawRice");

    private static Apparel StockTaintedDuster(TradeScene scene)
    {
        var duster = (Apparel)scene.StockColonyItem(Duster, QualityCategory.Normal);
        duster.WornByCorpse = true;
        return duster;
    }

    private static Thing StockBiocodedRifle(TradeScene scene)
    {
        var rifle = scene.StockColonyItem(Rifle, QualityCategory.Normal);
        rifle.TryGetComp<CompBiocodable>().CodeFor(scene.Negotiator);
        return rifle;
    }

    private static Thing StockRottenRice(TradeScene scene)
    {
        var rice = scene.StockColony(Rice, 10);
        var rot = rice.TryGetComp<CompRottable>();
        rot.RotProgress = rot.PropsRot.TicksToRotStart + 1;
        return rice;
    }

    private static int StockFor(TradeScene scene, TradeEntry entry) =>
        scene.Job.ComputeStockFor(entry, entry.Thing!, scene.Job.PendingDeals);

    [Test]
    public static void UnsellableItemsAreTheOnesTheGameRefusesToSell()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));

        foreach (
            var item in new[]
            {
                StockTaintedDuster(scene),
                StockBiocodedRifle(scene),
                StockRottenRice(scene),
            }
        )
        {
            Expect.IsFalse(TradeUtility.PlayerSellableNow(item, ship), $"{item} can be sold.");
            Expect.IsTrue(TradeEntry.IsUnsellableItem(item), $"{item} isn't seen as unsellable.");
            Expect.IsTrue(
                TradeEntry.CanBecomeUnsellable(item.def),
                $"{item.def} isn't seen as able to become unsellable."
            );
        }

        foreach (
            var item in new[]
            {
                scene.StockColonyItem(Duster, QualityCategory.Normal),
                scene.StockColonyItem(Rifle, QualityCategory.Normal),
                scene.StockColony(Rice, 10),
            }
        )
        {
            Expect.IsTrue(TradeUtility.PlayerSellableNow(item, ship), $"{item} can't be sold.");
            Expect.IsFalse(TradeEntry.IsUnsellableItem(item), $"{item} is seen as unsellable.");
        }
    }

    [Test]
    public static void SellEntriesNeverCountUnsellableItems()
    {
        using var scene = new TradeScene();
        _ = StockTaintedDuster(scene);
        _ = scene.StockColonyItem(Duster, QualityCategory.Normal);
        _ = StockBiocodedRifle(scene);
        _ = StockRottenRice(scene);

        Expect.AreEqual(1, StockFor(scene, scene.WantToSell(Duster, 0)));
        Expect.AreEqual(0, StockFor(scene, scene.WantToSell(Rifle, 0)));
        Expect.AreEqual(0, StockFor(scene, scene.WantToSell(Rice, 0)));
        var entry = scene.WantToSell(Duster, 0);
        entry.CountUnsellable = true;
        Expect.AreEqual(1, StockFor(scene, entry), "CountUnsellable changed a sell entry's stock.");
    }

    /// <summary>
    /// Guards against tainted items adding to the surplus, which sold clean ones past the
    /// threshold.
    /// </summary>
    [Test]
    public static void TaintedApparelDoesNotAddToTheSurplusSold()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        List<Thing> clean = [];
        for (var i = 0; i < 3; i++)
        {
            clean.Add(scene.StockColonyItem(Duster, QualityCategory.Normal));
            _ = StockTaintedDuster(scene);
        }
        var entry = scene.WantToSell(Duster, 3);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));

        entry.Count = 2;
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

        Expect.AreEqual(2, clean.Count(t => t.Spawned));
    }

    [Test]
    public static void ANewSellEntryStartsAtTheSellableStock()
    {
        using var scene = new TradeScene();
        _ = StockTaintedDuster(scene);
        _ = scene.StockColonyItem(Duster, QualityCategory.Normal);

        Expect.AreEqual(1, scene.Job.NewEntry(Duster, null, TradeDirection.Sell).Count);
        Expect.AreEqual(2, scene.Job.NewEntry(Duster, null, TradeDirection.Buy).Count);
    }

    [Test]
    public static void BuyEntriesCountUnsellableItemsOnlyWhenSetTo()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        _ = StockTaintedDuster(scene);
        _ = StockTaintedDuster(scene);
        var ship = scene.AddTradeShip(
            TradeScene.MakeItem(Duster, QualityCategory.Normal),
            TradeScene.MakeItem(Duster, QualityCategory.Normal)
        );
        var entry = scene.WantToBuy(Duster, 2);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));

        entry.CountUnsellable = false;
        Expect.AreEqual(
            -2,
            scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount)
        );
    }

    [Test]
    public static void AnimalsLeavingWithACaravanDoNotAddToTheSurplusSold()
    {
        using var scene = new TradeScene();
        var muffalo = PawnKindDefOf.Muffalo;
        var cells = scene.Scene.Cells(4, 1, 40, 14).ToList();
        _ = scene.Scene.SpawnAnimal(muffalo, cells[0], Faction.OfPlayer);
        var leaving = scene.Scene.SpawnAnimal(muffalo, cells[2], Faction.OfPlayer);
        scene.FormCaravan(leaving);

        Expect.AreEqual(1, StockFor(scene, scene.WantToSell(muffalo.race, 0)));
        var buyer = scene.WantToBuy(muffalo.race, 0);
        buyer.CountUnsellable = false;
        Expect.AreEqual(2, StockFor(scene, buyer), "A leaving animal no longer counts as owned.");
    }
}
