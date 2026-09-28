// RealisticOrbitalTradeIntegrationSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using RotStanding = RealisticOrbitalTrade.Standing;
using TradeShipData = RealisticOrbitalTrade.TradeShipData;

namespace ColonyManagerRedux.RealisticOrbitalTrade.Tests;

/// <summary>
/// The Trading job's orbital trades with Realistic Orbital Trade active, against real trade
/// ships, trade agreements and quests.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class RealisticOrbitalTradeIntegrationSceneTests
{
    [Test]
    public static void AutoTradeMakesATradeAgreementInsteadOfTransferringGoodsRightAway()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);

        scene.DoTrade(TradeMode.AutoTrade);

        Expect.AreEqual(0, scene.OnMap(ThingDefOf.Steel), "The steel arrived without a shuttle.");
        Expect.AreEqual(
            2000,
            scene.OnMap(ThingDefOf.Silver),
            "The silver left without being loaded onto a shuttle."
        );
        var agreement = RotTradeScene.DataOf(ship).activeTradeAgreement;
        Expect.IsNotNull(agreement, "No trade agreement was made.");
        Expect.ReferencesAreEqual(scene.Trade.Negotiator, agreement?.negotiator);
        Expect.IsNotNull(RotTradeScene.FindTradeQuest(), "No trade quest was started.");
        Expect.IsNull(TradeShipData.tradeAgreementForQuest);
        Expect.IsTrue(scene.Job.IsSuppressed(ship));
        Expect.IsFalse(TradeSession.Active);
    }

    [Test]
    public static void AutoTradeIsLoggedAsAgreed()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);

        scene.DoTrade(TradeMode.AutoTrade);

        var log = scene.Trade.Scene.NewLogs.Single();
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Logs.TradeAgreedWith".Translate(ship.TraderName).ToString(),
            log.LogLabel
        );
    }

    [Test]
    public static void AutoTradeRejectedByRealisticOrbitalTradeLeavesNoAgreementBehind()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);
        RotTradeScene.RequireMinimumTradeValue(ship, 1_000_000);

        scene.DoTrade(TradeMode.AutoTrade);

        Expect.IsNull(RotTradeScene.DataOf(ship).activeTradeAgreement);
        Expect.IsNull(TradeShipData.tradeAgreementForQuest);
        Expect.IsNull(RotTradeScene.FindTradeQuest());
        Expect.AreEqual(
            300,
            ship.Goods.Where(t => t.def == ThingDefOf.Steel).Sum(t => t.stackCount)
        );
        Expect.IsEmpty(scene.Trade.Scene.NewLogs);
        Expect.IsTrue(scene.Job.IsSuppressed(ship), "The rejected trade would be retried.");
    }

    [Test]
    public static void TradeShipAlreadyTradingIsNotACandidate()
    {
        using var scene = new RotTradeScene();
        var trading = scene.Trade.AddTradeShip((ThingDefOf.Steel, 10));
        var available = scene.Trade.AddTradeShip((ThingDefOf.Steel, 10));
        _ = RotTradeScene.StartAgreement(trading, scene.Trade.Negotiator);

        var candidates = scene.Job.CandidateTradeShips().ToList();

        Expect.IsFalse(candidates.Contains(trading));
        Expect.IsTrue(candidates.Contains(available));
    }

    [Test]
    public static void NoTradeShipIsACandidateWhileBlacklisted()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.AddTradeShip((ThingDefOf.Steel, 10));
        RotTradeScene.SetStanding(RotStanding.Blacklisted);

        Expect.IsEmpty(scene.Job.CandidateTradeShips());
    }

    [Test]
    public static void PreTradeOpensCommsWithATradeAgreementThatClosingTheDialogEnds()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 2000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);

        scene.DoTrade(TradeMode.PreTrade);

        var dialog = Find.WindowStack.WindowOfType<Dialog_Trade>();
        Expect.IsNotNull(dialog);
        Expect.IsNotNull(RotTradeScene.DataOf(ship).activeTradeAgreement);
        dialog?.Close(doCloseSound: false);
        Expect.IsNull(RotTradeScene.DataOf(ship).activeTradeAgreement);
    }
}
