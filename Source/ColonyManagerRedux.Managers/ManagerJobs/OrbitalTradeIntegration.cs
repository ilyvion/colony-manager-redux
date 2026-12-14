// OrbitalTradeIntegration.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// How <see cref="ManagerJob_Trading"/> trades with orbital traders. The base class is vanilla
/// behavior; an integration for a mod that changes how orbital trade works subclasses it and
/// registers itself as <see cref="Current"/>.
/// </summary>
internal class OrbitalTradeIntegration
{
    /// <summary>The orbital trade behavior in effect.</summary>
    internal static OrbitalTradeIntegration Current { get; set; } = new();

    /// <summary>Whether <paramref name="tradeShip"/> will currently answer a trade request.</summary>
    internal virtual bool WillTrade(TradeShip tradeShip) => true;

    /// <summary>
    /// Whether an Auto-trade deal only settles what will change hands, with the goods moving
    /// later rather than when the deal is executed.
    /// </summary>
    internal virtual bool DeliversGoodsLater => false;

    /// <summary>
    /// What orbital trades already agreed on <paramref name="map"/> have yet to move, whoever
    /// agreed to them.
    /// </summary>
    internal virtual PendingOrbitalDeals PendingDeals(Map map) => PendingOrbitalDeals.None;

    /// <summary>Called right before an Auto-trade deal with <paramref name="tradeShip"/> is set up.</summary>
    internal virtual void BeginAutoTrade(TradeShip tradeShip, Pawn negotiator) { }

    /// <summary>
    /// Called once an Auto-trade begun with <see cref="BeginAutoTrade"/> is over, whether or not
    /// the deal was executed.
    /// </summary>
    internal virtual void EndAutoTrade() { }
}
