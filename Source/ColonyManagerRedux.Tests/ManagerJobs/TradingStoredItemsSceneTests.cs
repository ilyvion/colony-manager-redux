// TradingStoredItemsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How <see cref="ManagerJob_Trading"/> counts items stored inside bookcases, gene banks and
/// outfit stands, which the map's thing lister doesn't have.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingStoredItemsSceneTests
{
    private static Building SpawnStorage(TradeScene scene, string defName) =>
        scene.Scene.SpawnBuilding(ThingDef.Named(defName), scene.StockCells[^1]);

    private static Thing Store(ThingOwner container, Thing thing)
    {
        Expect.IsTrue(
            container.TryAdd(thing, canMergeWithExistingStacks: false),
            $"{thing} could not be stored."
        );
        Expect.IsFalse(thing.Spawned);
        return thing;
    }

    private static Thing MakeBook() =>
        TradeScene.MakeItem(ThingDefOf.TextBook, QualityCategory.Normal);

    private static int StockFor(TradeScene scene, TradeEntry entry) =>
        scene.Job.ComputeStockFor(entry, entry.Thing!, scene.Job.PendingDeals);

    private static void ExpectStock(TradeScene scene, ThingDef def, int expected)
    {
        Expect.AreEqual(expected, scene.Job.ComputeColonyStock(def));
        Expect.AreEqual(expected, StockFor(scene, scene.WantToBuy(def, 0)));
        Expect.AreEqual(expected, StockFor(scene, scene.WantToSell(def, 0)));
    }

    [Test]
    public static void BooksInBookcasesAreCounted()
    {
        using var scene = new TradeScene();
        var bookcase = (Building_Bookcase)SpawnStorage(scene, "BookcaseSmall");
        _ = Store(bookcase.GetDirectlyHeldThings(), MakeBook());
        _ = Store(bookcase.GetDirectlyHeldThings(), MakeBook());
        _ = scene.StockColonyItem(ThingDefOf.TextBook, QualityCategory.Normal);

        ExpectStock(scene, ThingDefOf.TextBook, 3);
    }

    /// <summary>
    /// Guards against bought items dropping out of the stock once stored, which bought them again
    /// from every trader.
    /// </summary>
    [Test]
    public static void StoredItemsAreNotBoughtAgain()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        var bookcase = (Building_Bookcase)SpawnStorage(scene, "BookcaseSmall");
        _ = Store(bookcase.GetDirectlyHeldThings(), MakeBook());
        var ship = scene.AddTradeShip(MakeBook(), MakeBook());
        var entry = scene.WantToBuy(ThingDefOf.TextBook, 1);

        Expect.IsEmpty(scene.Job.ComputeDesiredTrade(ship, scene.Negotiator));

        entry.Count = 2;
        Expect.AreEqual(
            -1,
            scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount)
        );
    }

    [Test]
    public static void StoredItemsFollowTheStockAreaAndForbiddenState()
    {
        using var scene = new TradeScene();
        var bookcase = (Building_Bookcase)SpawnStorage(scene, "BookcaseSmall");
        var book = Store(bookcase.GetDirectlyHeldThings(), MakeBook());

        scene.Job.StockArea = scene.Scene.AddArea("CMRTest-outside", [scene.StockCells[0]]);
        Expect.AreEqual(0, scene.Job.ComputeColonyStock(ThingDefOf.TextBook));
        scene.Job.StockArea = scene.Scene.AddArea("CMRTest-inside", [bookcase.Position]);
        Expect.AreEqual(1, scene.Job.ComputeColonyStock(ThingDefOf.TextBook));

        book.SetForbidden(true, warnOnFail: false);
        Expect.AreEqual(0, scene.Job.ComputeColonyStock(ThingDefOf.TextBook));
    }

    [Test]
    public static void ThingsCanOnlyBeSoldFromHoldersTheGameTradesFrom()
    {
        using var scene = new TradeScene();
        var bookcase = (Building_Bookcase)SpawnStorage(scene, "BookcaseSmall");
        var stored = Store(bookcase.GetDirectlyHeldThings(), MakeBook());
        var spawned = scene.StockColonyItem(ThingDefOf.TextBook, QualityCategory.Normal);
        var carried = Store(scene.Negotiator.inventory.innerContainer, MakeBook());

        Expect.IsTrue(ManagerJob_Trading.CanBeSoldFromHolder(stored));
        Expect.IsTrue(ManagerJob_Trading.CanBeSoldFromHolder(spawned));
        Expect.IsFalse(ManagerJob_Trading.CanBeSoldFromHolder(carried));
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Biotech")]
    public static void GenepacksInGeneBanksAreCounted()
    {
        using var scene = new TradeScene();
        var bank = SpawnStorage(scene, "GeneBank").GetComp<CompGenepackContainer>();
        _ = Store(bank.innerContainer, ThingMaker.MakeThing(ThingDefOf.Genepack));
        _ = Store(bank.innerContainer, ThingMaker.MakeThing(ThingDefOf.Genepack));

        ExpectStock(scene, ThingDefOf.Genepack, 2);
    }

#if !v1_5
    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void ApparelOnOutfitStandsIsCountedAndSoldDownToTheThreshold()
    {
        using var scene = new TradeScene();
        var duster = ThingDef.Named("Apparel_Duster");
        var stand = (Building_OutfitStand)SpawnStorage(scene, "Building_OutfitStand");
        var container = ((IThingHolder)stand).GetDirectlyHeldThings();
        _ = Store(container, TradeScene.MakeItem(duster, QualityCategory.Normal));
        var loose = scene.StockColonyItem(duster, QualityCategory.Normal);
        _ = scene.AddTradeShip((ThingDefOf.Silver, 5000));

        ExpectStock(scene, duster, 2);

        scene.Job.BuyEntries.Clear();
        scene.Job.SellEntries.Clear();
        _ = scene.WantToSell(duster, 1);
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

        Expect.AreEqual(1, container.Count + (loose.Spawned ? 1 : 0));
        Expect.AreEqual(1, scene.Job.ComputeColonyStock(duster));
    }
#endif
}
