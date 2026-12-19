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
        var log = scene.Trade.Scene.NewLogs.Single();
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Logs.TradeFailedWith".Translate(ship.TraderName).ToString(),
            log.LogLabel
        );
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.Logs.TradeFailed.Refused".Translate().ToString(),
            log.Details.Single().Text
        );
        Expect.IsTrue(scene.Job.IsSuppressed(ship), "The rejected trade would be retried.");
    }

    [Test]
    public static void PurchasesAgreedOnAreNotBoughtAgainBeforeTheyArrive()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 4000);
        _ = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        var entry = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);
        scene.DoTrade(TradeMode.AutoTrade);
        Expect.IsNotNull(RotTradeScene.FindTradeQuest(), "No trade quest was started.");

        var secondShip = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));

        Expect.AreEqual(0, scene.DesiredCount(secondShip));
        entry.Count = 130;
        Expect.AreEqual(-30, scene.DesiredCount(secondShip));
    }

    [Test]
    public static void PurchasesAboardTheDeliveryShuttleAreNotBoughtAgain()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 4000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);
        scene.DoTrade(TradeMode.AutoTrade);
        var agreement = RotTradeScene.DataOf(ship).activeTradeAgreement;

        RotTradeScene.SendDeliveryShuttle();

        Expect.IsFalse(
            agreement?.thingsSoldToPlayer.Any ?? true,
            "The steel was not loaded onto the delivery shuttle."
        );
        Expect.AreEqual(0, scene.OnMap(ThingDefOf.Steel));
        var secondShip = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        Expect.AreEqual(0, scene.DesiredCount(secondShip));
    }

    [Test]
    public static void GoodsAgreedToBeSoldAreNotSurplusForTheNextTrader()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Steel, 200);
        _ = scene.Trade.AddTradeShip((ThingDefOf.Silver, 5000));
        var entry = scene.Trade.WantToSell(ThingDefOf.Steel, 120);
        scene.DoTrade(TradeMode.AutoTrade);
        Expect.AreEqual(200, scene.OnMap(ThingDefOf.Steel));

        var secondShip = scene.Trade.AddTradeShip((ThingDefOf.Silver, 5000));

        Expect.AreEqual(0, scene.DesiredCount(secondShip));
        entry.Count = 100;
        Expect.AreEqual(20, scene.DesiredCount(secondShip));
    }

    [Test]
    public static void AnimalsAgreedToBeSoldAreNotSurplusForTheNextTrader()
    {
        using var scene = new RotTradeScene();
        var muffalo = PawnKindDefOf.Muffalo;
        for (var i = 0; i < 3; i++)
        {
            _ = scene.Trade.Scene.SpawnAnimal(
                muffalo,
                scene.Trade.Scene.Cells(1, 1, 40 + (i * 2), 14).First(),
                Faction.OfPlayer
            );
        }
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Silver, 5000));
        _ = scene.Trade.WantToSell(muffalo.race, 2);
        scene.DoTrade(TradeMode.AutoTrade);
        Expect.AreEqual(
            1,
            RotTradeScene.DataOf(ship).activeTradeAgreement?.pawnsSoldToTrader.Count ?? 0
        );

        var secondShip = scene.Trade.AddTradeShip((ThingDefOf.Silver, 5000));

        Expect.AreEqual(0, scene.DesiredCount(secondShip));
    }

    [Test]
    public static void SilverAgreedToBePaidIsNotSpentAgain()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 2000);
        var before = scene.Job.AvailableSilverForBuying;
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);

        scene.DoTrade(TradeMode.AutoTrade);

        var owed =
            RotTradeScene
                .DataOf(ship)
                .activeTradeAgreement?.thingsSoldToTrader.Where(t =>
                    t.thing.def == ThingDefOf.Silver
                )
                .Sum(t => t.Count)
            ?? 0;
        Expect.IsTrue(owed > 0, "No silver was agreed to be paid.");
        Expect.AreEqual(before - owed, scene.Job.AvailableSilverForBuying);
    }

    [Test]
    public static void EndedAgreementsNoLongerAffectWhatIsTraded()
    {
        using var scene = new RotTradeScene();
        _ = scene.Trade.StockColony(ThingDefOf.Silver, 4000);
        var ship = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        _ = scene.Trade.WantToBuy(ThingDefOf.Steel, 100);
        scene.DoTrade(TradeMode.AutoTrade);

        RotTradeScene.EndAgreement(ship);

        var secondShip = scene.Trade.AddTradeShip((ThingDefOf.Steel, 300));
        Expect.AreEqual(-100, scene.DesiredCount(secondShip));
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
