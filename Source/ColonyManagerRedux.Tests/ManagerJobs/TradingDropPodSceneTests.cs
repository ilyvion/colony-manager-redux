// TradingDropPodSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How goods in drop pods that haven't opened yet, such as orbital purchases, affect what
/// <see cref="ManagerJob_Trading"/> trades.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TradingDropPodSceneTests
{
    private static Thing Steel(int count)
    {
        var steel = ThingMaker.MakeThing(ThingDefOf.Steel);
        steel.stackCount = count;
        return steel;
    }

    private static int _nextPodSlot;

    /// <summary>
    /// Puts <paramref name="contents"/> in a drop pod on <paramref name="scene"/>'s map that is
    /// still falling, or that has landed but not opened if <paramref name="landed"/>.
    /// </summary>
    private static void DropPod(TradeScene scene, bool landed, params Thing[] contents)
    {
        var info = new ActiveTransporterInfo();
        foreach (var thing in contents)
        {
            _ = info.innerContainer.TryAdd(thing);
        }
        var cell = scene.Scene.Cells(1, 1, 40 + (_nextPodSlot++ % 4 * 2), 14).First();
        if (!landed)
        {
            DropPodUtility.MakeDropPodAt(cell, scene.Map, info);
            return;
        }
        var pod = (ActiveTransporter)ThingMaker.MakeThing(ThingDefOf.ActiveDropPod);
        pod.Contents = info;
        _ = GenSpawn.Spawn(pod, cell, scene.Map);
    }

    private static int DesiredCount(TradeScene scene, TradeShip ship) =>
        scene.Job.ComputeDesiredTrade(ship, scene.Negotiator).Sum(t => t.SignedCount);

    private static int StockFor(TradeScene scene, TradeEntry entry) =>
        scene.Job.ComputeStockFor(entry, entry.Thing!, scene.Job.PendingDeals);

    [Test]
    public static void PurchasesInFallingDropPodsReduceTheShortfall()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.StockColony(ThingDefOf.Steel, 10);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        DropPod(scene, landed: false, Steel(60));

        Expect.AreEqual(-30, DesiredCount(scene, ship));
    }

    [Test]
    public static void PurchasesInLandedUnopenedDropPodsReduceTheShortfall()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.StockColony(ThingDefOf.Steel, 10);
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);

        DropPod(scene, landed: true, Steel(60), Steel(30));

        Expect.AreEqual(0, DesiredCount(scene, ship));
    }

    [Test]
    public static void GoodsInDropPodsAreNotSurplusToSell()
    {
        using var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Steel, 70);
        var ship = scene.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.WantToSell(ThingDefOf.Steel, 70);

        DropPod(scene, landed: false, Steel(60));
        DropPod(scene, landed: true, Steel(60));

        Expect.AreEqual(0, DesiredCount(scene, ship));
    }

    [Test]
    public static void OnlyTheColonysOwnPawnsInDropPodsCount()
    {
        using var scene = new TradeScene();
        var entry = scene.WantToBuy(PawnKindDefOf.Muffalo.race, 5);

        DropPod(
            scene,
            landed: false,
            PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, Faction.OfPlayer),
            PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo)
        );
        DropPod(
            scene,
            landed: true,
            PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo, Faction.OfPlayer),
            PawnGenerator.GeneratePawn(PawnKindDefOf.Muffalo)
        );

        Expect.AreEqual(2, StockFor(scene, entry));
    }
}
