// TradingPermitSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The trading job against Empire traders, which only trade with holders of a royal trading permit.
/// </summary>
[TestFixture(TestType.Playing)]
[LoadIfModsActive("Ludeon.RimWorld.Royalty")]
internal sealed class TradingPermitSceneTests
{
    private static readonly WorkGiver_Trading Giver = new();

    private static TradeScene SceneWantingSteel(TradeMode mode = TradeMode.AutoTrade)
    {
        var scene = new TradeScene();
        _ = scene.StockColony(ThingDefOf.Silver, 2000);
        _ = scene.WantToBuy(ThingDefOf.Steel, 100);
        scene.Job.Mode = mode;
        return scene;
    }

    private static void Trade(TradeScene scene, Thing target)
    {
        var job = JobMaker.MakeJob(TradingJobDefOf.CMR_TradeWithVisitor, target);
        ((JobDriver_Trading)job.MakeDriver(scene.Negotiator)).DoTrade();
    }

    private static int SteelHeld(ITrader trader) =>
        trader.Goods.Where(t => t.def == ThingDefOf.Steel).Sum(t => t.stackCount);

    private static void ExpectNotTradedWith(TradeScene scene, ITrader trader)
    {
        Expect.AreEqual(200, SteelHeld(trader));
        Expect.IsFalse(TradeSession.Active);
        Expect.IsNull(Find.WindowStack.WindowOfType<Dialog_Trade>());
        Expect.IsEmpty(scene.Scene.NewLogs);
    }

    // Work giver

    [Test]
    public static void OrbitalTraderGivesWorkOnlyToAPermitHolder()
    {
        using var scene = SceneWantingSteel();
        _ = scene.AddEmpireTradeShip((ThingDefOf.Steel, 200));

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));

        TradeScene.GivePermit(scene.Negotiator, TradeScene.OrbitalPermit);

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, scene.Console));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(scene.Console));
    }

    [Test]
    public static void VisitingTraderGivesWorkOnlyToAPermitHolder()
    {
        using var scene = SceneWantingSteel();
        var trader = scene.AddEmpireCaravanTrader((ThingDefOf.Steel, 200));

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));

        TradeScene.GivePermit(scene.Negotiator, TradeScene.CaravanPermit);

        Expect.IsTrue(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsTrue(Giver.PotentialWorkThingsGlobal(scene.Negotiator).Contains(trader));
    }

    [Test]
    public static void PermitForAnotherKindOfTraderGivesNoWork()
    {
        using var scene = SceneWantingSteel();
        var trader = scene.AddEmpireCaravanTrader((ThingDefOf.Steel, 200));
        TradeScene.GivePermit(scene.Negotiator, TradeScene.OrbitalPermit);

        Expect.IsFalse(Giver.HasJobOnThing(scene.Negotiator, trader));
        Expect.IsEmpty(Giver.PotentialWorkThingsGlobal(scene.Negotiator));
    }

    // Trading

    [Test]
    public static void OrbitalTraderIsNotTradedWithWithoutAPermit()
    {
        foreach (var mode in new[] { TradeMode.AutoTrade, TradeMode.PreTrade })
        {
            using var scene = SceneWantingSteel(mode);
            var ship = scene.AddEmpireTradeShip((ThingDefOf.Steel, 200));

            Trade(scene, scene.Console);

            ExpectNotTradedWith(scene, ship);
            Expect.IsFalse(scene.Job.IsSuppressed(ship));
        }
    }

    [Test]
    public static void VisitingTraderIsNotTradedWithWithoutAPermit()
    {
        foreach (var mode in new[] { TradeMode.AutoTrade, TradeMode.PreTrade })
        {
            using var scene = SceneWantingSteel(mode);
            var trader = scene.AddEmpireCaravanTrader((ThingDefOf.Steel, 200));

            Trade(scene, trader);

            ExpectNotTradedWith(scene, trader);
            Expect.IsFalse(scene.Job.IsSuppressed(trader));
        }
    }

    [Test]
    public static void OrbitalTraderIsTradedWithByAPermitHolder()
    {
        using var scene = SceneWantingSteel();
        var ship = scene.AddEmpireTradeShip((ThingDefOf.Steel, 200));
        TradeScene.GivePermit(scene.Negotiator, TradeScene.OrbitalPermit);

        Trade(scene, scene.Console);

        Expect.AreEqual(100, SteelHeld(ship));
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
    }

    [Test]
    public static void VisitingTraderIsTradedWithByAPermitHolder()
    {
        using var scene = SceneWantingSteel();
        var trader = scene.AddEmpireCaravanTrader((ThingDefOf.Steel, 200));
        TradeScene.GivePermit(scene.Negotiator, TradeScene.CaravanPermit);

        Trade(scene, trader);

        Expect.AreEqual(100, SteelHeld(trader));
        Expect.IsTrue(scene.Job.IsSuppressed(trader));
    }

    [Test]
    public static void OrbitalTraderRequiringAPermitIsPassedOverForOneThatDoesNot()
    {
        using var scene = SceneWantingSteel();
        var restricted = scene.AddEmpireTradeShip((ThingDefOf.Steel, 200));
        var open = scene.AddTradeShip((ThingDefOf.Steel, 200));

        Trade(scene, scene.Console);

        Expect.AreEqual(200, SteelHeld(restricted));
        Expect.IsFalse(scene.Job.IsSuppressed(restricted));
        Expect.AreEqual(100, SteelHeld(open));
        Expect.IsTrue(scene.Job.IsSuppressed(open));
    }

    // Overview status

    [Test]
    public static void OpportunityExistsOnlyOnceSomeColonistHoldsThePermit()
    {
        foreach (var negotiatorHoldsPermit in new[] { true, false })
        {
            using var scene = SceneWantingSteel();
            _ = scene.AddEmpireTradeShip((ThingDefOf.Steel, 200));
            var other = scene.SpawnCapableColonist(scene.Scene.Cells(1, 1, 33, 4).First());

            Expect.IsFalse(scene.Job.HasAnyCurrentTradeOpportunity());

            TradeScene.GivePermit(
                negotiatorHoldsPermit ? scene.Negotiator : other,
                TradeScene.OrbitalPermit
            );

            Expect.IsTrue(scene.Job.HasAnyCurrentTradeOpportunity());
        }
    }
}
