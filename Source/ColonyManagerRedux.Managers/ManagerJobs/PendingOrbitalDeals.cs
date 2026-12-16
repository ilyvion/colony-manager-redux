// PendingOrbitalDeals.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// What agreed orbital trades have yet to move: <paramref name="owed"/> is how many units of each
/// colony thing are promised to traders but not yet collected, and <paramref name="incoming"/> is
/// what is on its way to the colony but hasn't arrived.
/// </summary>
internal sealed class PendingOrbitalDeals(
    IReadOnlyDictionary<Thing, int> owed,
    IReadOnlyList<Thing> incoming
)
{
    internal static PendingOrbitalDeals None { get; } = new(new Dictionary<Thing, int>(), []);

    /// <summary>
    /// These deals with <paramref name="more"/> also counted as on their way to the colony.
    /// </summary>
    internal PendingOrbitalDeals WithIncoming(IEnumerable<Thing> more) =>
        new(owed, [.. incoming.Concat(more).Distinct()]);

    /// <summary>How many units of <paramref name="thing"/> are promised to traders.</summary>
    internal int OwedOf(Thing thing) =>
        owed.TryGetValue(thing, out var count) ? Math.Min(count, thing.stackCount) : 0;

    /// <summary>
    /// How much of the silver that <paramref name="counted"/> accepts is promised to traders.
    /// </summary>
    internal int OwedSilver(Func<Thing, bool> counted) =>
        owed.Keys.Where(t => t.def == ThingDefOf.Silver && counted(t)).Sum(OwedOf);

    /// <summary>
    /// How many units of <paramref name="def"/> that <paramref name="filter"/> allows are on
    /// their way to the colony.
    /// </summary>
    internal int IncomingOf(ThingDef def, TradeItemFilter filter) =>
        incoming
            .Where(t => ManagerJob_Trading.TradedDefOf(t) == def && filter.Allows(t))
            .Sum(t => t.stackCount);
}
