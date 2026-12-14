// FakeOrbitalTradeIntegration.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// An <see cref="OrbitalTradeIntegration"/> registered as the current one for as long as it's
/// not disposed, recording what the Trading job asks of it.
/// </summary>
internal sealed class FakeOrbitalTradeIntegration : OrbitalTradeIntegration, IDisposable
{
    private readonly OrbitalTradeIntegration _previous = Current;

    public FakeOrbitalTradeIntegration()
    {
        Current = this;
    }

    public HashSet<TradeShip> Unwilling { get; } = [];
    public bool DeliversLater { get; set; }
    public PendingOrbitalDeals Pending { get; set; } = PendingOrbitalDeals.None;

    /// <summary>What was called, in order, with what the trader held of <see cref="Watched"/> at the time.</summary>
    public List<(string Call, int WatchedHeld)> Calls { get; } = [];
    public ThingDef Watched { get; set; } = ThingDefOf.Steel;

    private TradeShip? _ship;

    /// <summary>How many times the job asked whether a trader will trade.</summary>
    public int WillTradeCalls { get; private set; }

    internal override bool WillTrade(TradeShip tradeShip)
    {
        WillTradeCalls++;
        return !Unwilling.Contains(tradeShip);
    }

    internal override bool DeliversGoodsLater => DeliversLater;

    internal override PendingOrbitalDeals PendingDeals(Map map) => Pending;

    internal override void BeginAutoTrade(TradeShip tradeShip, Pawn negotiator)
    {
        _ship = tradeShip;
        Calls.Add(("Begin", Held()));
    }

    internal override void EndAutoTrade() => Calls.Add(("End", Held()));

    private int Held() => _ship?.Goods.Where(t => t.def == Watched).Sum(t => t.stackCount) ?? 0;

    public void Dispose() => Current = _previous;
}
