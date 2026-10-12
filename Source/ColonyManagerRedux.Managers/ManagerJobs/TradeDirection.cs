// TradeDirection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>Whether a <see cref="TradeEntry"/> sells or buys its items.</summary>
public enum TradeDirection
{
    /// <summary>Sells the colony's stock above the entry's count.</summary>
    Sell,

    /// <summary>Buys the colony's stock up to the entry's count.</summary>
    Buy,
}
