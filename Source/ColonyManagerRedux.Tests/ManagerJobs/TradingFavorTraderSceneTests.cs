// TradingFavorTraderSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The trading job against the Empire's tribute collector, which pays in royal favor. The job only
/// trades with traders that use silver.
/// </summary>
[TestFixture(TestType.Playing)]
[LoadIfModsActive("Ludeon.RimWorld.Royalty")]
internal sealed class TradingFavorTraderSceneTests
{
    private static readonly WorkGiver_Trading Giver = new();

    private static TradeScene SceneSellingGold(
        out Thing gold,
        out Pawn collector,
        TradeMode mode = TradeMode.AutoTrade
    )
    {
        var scene = new TradeScene();
        gold = scene.StockColony(ThingDefOf.Gold, 100);
        _ = scene.WantToSell(ThingDefOf.Gold, 0);
        scene.Job.Mode = mode;

        // The silver keeps the sale from being dropped because the trader can't pay.
        collector = scene.AddTributeCollector((ThingDefOf.Silver, 2000));
        Expect.AreEqual(TradeCurrency.Favor, collector.TradeCurrency);
        Expect.IsNotEmpty(scene.Job.ComputeDesiredTrade(collector, scene.Negotiator));
        return scene;
    }

    [Test]
    public static void FavorTraderGivesNoWork()
    {
        using var scene = SceneSellingGold(out _, out var collector);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, collector));
        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, collector, forced: true));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    [Test]
    public static void FavorTraderIsNotTradedWith()
    {
        foreach (var mode in new[] { TradeMode.AutoTrade, TradeMode.PreTrade })
        {
            using var scene = SceneSellingGold(out var gold, out var collector, mode);

            var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, collector);
            ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();

            Expect.IsTrue(gold.Spawned);
            Expect.AreEqual(100, gold.stackCount);
            Expect.IsFalse(TradeSession.Active);
            Expect.IsNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
            Expect.IsEmpty(scene.Scene.NewLogs);
            Expect.IsFalse(scene.Job.IsSuppressed(collector));
        }
    }

    [Test]
    public static void FavorTraderIsNoOpportunity()
    {
        using var scene = SceneSellingGold(out _, out _);

        Expect.IsFalse(scene.Job.HasAnyCurrentTradeOpportunity());
    }
}
