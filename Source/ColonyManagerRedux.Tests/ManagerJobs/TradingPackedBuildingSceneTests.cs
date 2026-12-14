// TradingPackedBuildingSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Trading packed (minified) buildings, whose own def is a wrapper shared by all packed buildings,
/// through entries that target the building or its category.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingPackedBuildingSceneTests
{
    private static ThingDef Chair => ThingDef.Named("DiningChair");
    private static ThingDef Stool => ThingDef.Named("Stool");

    private static JobDriver_Trading DriverFor(TradeScene scene)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, scene.Console);
        return (JobDriver_Trading)job.MakeDriver(scene.Negotiator);
    }

    private static int Held(TradeShip ship, ThingDef def) =>
        ship.Goods.Count(t => t.GetInnerIfMinified().def == def);

    private static void ExpectLogMentions(TradeScene scene, ThingDef def) =>
        Expect.IsTrue(
            scene
                .Scene.NewLogs.Single()
                .Details.Any(d => d.Text.Contains(def.LabelCap, StringComparison.Ordinal)),
            "The log does not name the building traded."
        );

    [Test]
    public static void OnlyPackedBuildingsOfTheDefCountAsColonyStock()
    {
        using var scene = new TradeScene();
        _ = scene.StockColonyPacked(Chair);
        _ = scene.StockColonyPacked(Chair);
        _ = scene.StockColonyPacked(Stool);
        _ = scene.Scene.SpawnBuilding(Chair, scene.Scene.Cells(1, 1, 24, 30).First());

        Expect.AreEqual(2, scene.Job.ComputeColonyStock(Chair));
        Expect.AreEqual(1, scene.Job.ComputeColonyStock(Stool));
    }

    [Test]
    public static void ABuildingThatCannotBePackedIsNeverColonyStock()
    {
        using var scene = new TradeScene();
        _ = scene.Scene.SpawnBuilding(ThingDefOf.Wall, scene.Scene.Cells(1, 1, 24, 30).First());

        Expect.AreEqual(0, scene.Job.ComputeColonyStock(ThingDefOf.Wall));
    }

    [Test]
    public static void AutoTradeSellsPackedBuildingsOverTheThreshold()
    {
        using var scene = new TradeScene();
        _ = scene.StockColonyPacked(Chair);
        _ = scene.StockColonyPacked(Chair);
        _ = scene.StockColonyPacked(Chair);
        var stool = scene.StockColonyPacked(Stool);
        var installed = scene.Scene.SpawnBuilding(Chair, scene.Scene.Cells(1, 1, 24, 30).First());
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(Chair, 1);

        DriverFor(scene).DoTrade();

        Expect.AreEqual(2, Held(ship, Chair));
        Expect.AreEqual(1, scene.Job.ComputeColonyStock(Chair));
        Expect.IsTrue(stool.Spawned, "A packed building of another def was sold.");
        Expect.IsTrue(installed.Spawned, "The installed chair was sold.");
        ExpectLogMentions(scene, Chair);
    }

    [Test]
    public static void AutoTradeSellsPackedBuildingsThroughACategoryEntry()
    {
        using var scene = new TradeScene();
        _ = scene.StockColonyPacked(Chair);
        _ = scene.StockColonyPacked(Stool);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        scene.Job.SellEntries.Add(
            new TradeEntry(
                DefDatabase<ThingCategoryDef>.GetNamed("BuildingsFurniture"),
                TradeDirection.Sell
            )
            {
                Count = 0,
            }
        );

        DriverFor(scene).DoTrade();

        Expect.AreEqual(1, Held(ship, Chair));
        Expect.AreEqual(1, Held(ship, Stool));
    }

    [Test]
    public static void AutoTradeBuysPackedBuildingsUpToTheTarget()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 5000);
        _ = scene.StockColonyPacked(Chair);
        // An installed chair does not count toward the target.
        _ = scene.Scene.SpawnBuilding(Chair, scene.Scene.Cells(1, 1, 24, 30).First());
        var ship = scene.AddTradeShip(
            TradeScene.MakeItem(Chair).MakeMinified(),
            TradeScene.MakeItem(Chair).MakeMinified(),
            TradeScene.MakeItem(Chair).MakeMinified(),
            TradeScene.MakeItem(Stool).MakeMinified()
        );
        _ = scene.WantToBuy(Chair, 3);

        DriverFor(scene).DoTrade();

        Expect.AreEqual(1, Held(ship, Chair));
        Expect.AreEqual(1, Held(ship, Stool));
        ExpectLogMentions(scene, Chair);
    }
}
