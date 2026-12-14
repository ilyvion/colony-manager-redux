// RealisticOrbitalTradeIntegration.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RealisticOrbitalTrade;
using RealisticOrbitalTrade.Patch;
using RealisticOrbitalTrade.Quests;
using RotUtils = RealisticOrbitalTrade.Utils;

namespace ColonyManagerRedux.RealisticOrbitalTrade.Core;

/// <summary>
/// Makes the Trading job's orbital trades go through Realistic Orbital Trade: a trade ship only
/// trades when ROT would answer its comms, and an Auto-trade deal becomes a ROT trade agreement,
/// with the goods changing hands by shuttle.
/// </summary>
[StaticConstructorOnStartup]
internal sealed class RealisticOrbitalTradeIntegration : OrbitalTradeIntegration
{
    static RealisticOrbitalTradeIntegration()
    {
        Current = new RealisticOrbitalTradeIntegration();
    }

    internal override bool WillTrade(TradeShip tradeShip)
    {
        var tradeShipData = tradeShip.GetData();
        // Opening comms during a renegotiation reopens that renegotiation instead of a new trade.
        return RotUtils.RenegotiatingAgreement == null
            && Rimworld_TradeShip_TryOpenComms.DecideComms(
                tradeShipData.ticksUntilCommsClosed,
                RotUtils.IsMakingAmends,
                RealisticOrbitalTradeGameComponent.Current.Standing,
                tradeShipData.HasActiveTradeAgreement
            ) == Rimworld_TradeShip_TryOpenComms.CommsOutcome.StartAgreement;
    }

    internal override bool DeliversGoodsLater => true;

    internal override PendingOrbitalDeals PendingDeals(Map map)
    {
        var agreements = RealisticOrbitalTradeGameComponent
            .Current.ActiveTradeAgreements.Where(a => a.tradeShip?.Map == map)
            .ToList();
        if (agreements.Count == 0)
        {
            return PendingOrbitalDeals.None;
        }

        // Covers sold items until they're aboard a shuttle. Sold pawns aren't in it.
        var owed = Tradeable_Withheld.StacksClaimedByTrades(agreements);
        foreach (var pawn in agreements.SelectMany(a => a.pawnsSoldToTrader).OfType<Pawn>())
        {
            owed[pawn] = 1;
        }

        return new(
            owed,
            [
                .. agreements
                    .SelectMany(BoughtThings)
                    .Concat(ThingsBeingDelivered(agreements))
                    .Distinct(),
            ]
        );
    }

    private static IEnumerable<Thing> BoughtThings(TradeAgreement agreement) =>
        agreement.thingsSoldToPlayer.Concat(
            (IEnumerable<Thing>?)agreement.tradeDeliveryMethod?.Things ?? []
        );

    // A delivery shuttle's cargo leaves the agreement when the shuttle is sent.
    private static IEnumerable<Thing> ThingsBeingDelivered(List<TradeAgreement> agreements) =>
        Find
            .QuestManager.QuestsListForReading.Where(q => q.State == QuestState.Ongoing)
            .SelectMany(q => q.PartsListForReading)
            .OfType<QuestPart_DeliverBoughtItemsByShuttles>()
            .Where(p => p.tradeAgreement is { } agreement && agreements.Contains(agreement))
            .SelectMany(p =>
                (IEnumerable<Thing>?)p.currentTransportShip?.TransporterComp?.innerContainer ?? []
            );

    // Mirrors what ROT does when comms are opened, which the Auto-trade's headless trade session
    // bypasses; ROT's own TradeDeal.TryExecute patch turns the agreement into a trade quest.
    internal override void BeginAutoTrade(TradeShip tradeShip, Pawn negotiator) =>
        tradeShip.GetData().activeTradeAgreement = TradeShipData.tradeAgreementForQuest =
            RealisticOrbitalTradeGameComponent.Current.StartTradeAgreement(tradeShip, negotiator);

    // A deal that was never executed, or that ROT rejected, leaves the agreement behind.
    internal override void EndAutoTrade() => TradeShipData.EndTradeAgreementIfExists();
}
