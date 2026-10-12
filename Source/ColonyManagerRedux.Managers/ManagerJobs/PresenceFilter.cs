// PresenceFilter.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Which of a <see cref="TradeEntry"/>'s items it covers, by whether they have a property such as
/// quality or hit points.
/// </summary>
public enum PresenceFilter
{
    /// <summary>Items with and without the property.</summary>
    Any,

    /// <summary>Only items with the property.</summary>
    OnlyWith,

    /// <summary>Only items without the property.</summary>
    OnlyWithout,
}
