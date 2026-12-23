// ColonyPopulation.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// The number of people a map's colony looks after, as counted by a per-colonist threshold target
/// (see <see cref="Trigger_Threshold.TargetModes.PerColonist"/>). Each count is cached for
/// <see cref="UpdateInterval"/> ticks, since counting walks every pawn on the map, including
/// those inside containers.
/// </summary>
public sealed class ColonyPopulation
{
    /// <summary>
    /// How many ticks a count stays cached.
    /// </summary>
    public const int UpdateInterval = GenTicks.TicksPerRealSecond;

    private readonly CachedValue<int> _colonists;
    private readonly CachedValue<int> _prisoners;
    private readonly CachedValue<int> _guests;

    internal ColonyPopulation(Map map)
    {
        ArgumentNullException.ThrowIfNull(map);
        _colonists = new(() => map.mapPawns.FreeColonistsCount, UpdateInterval);
        _prisoners = new(() => map.mapPawns.PrisonersOfColonyCount, UpdateInterval);
        _guests = new(() => CountGuests(map), UpdateInterval);
    }

    /// <summary>
    /// Gets the number of free colonists on the map, slaves included, as vanilla counts them.
    /// </summary>
    public int Colonists => _colonists.Value;

    /// <summary>
    /// Gets the number of the colony's prisoners on the map.
    /// </summary>
    public int Prisoners => _prisoners.Value;

    /// <summary>
    /// Gets the number of humanlike guests the colony hosts on the map, such as quest lodgers.
    /// Visitors and traders aren't hosted, so they don't count.
    /// </summary>
    public int Guests => _guests.Value;

    /// <summary>
    /// Gets <see cref="Colonists"/>, plus <see cref="Prisoners"/> and <see cref="Guests"/> if
    /// asked for.
    /// </summary>
    public int Count(bool includePrisoners, bool includeGuests) =>
        Colonists + (includePrisoners ? Prisoners : 0) + (includeGuests ? Guests : 0);

    /// <summary>
    /// Makes the next read of each count count again.
    /// </summary>
    public void Invalidate()
    {
        _colonists.Invalidate();
        _prisoners.Invalidate();
        _guests.Invalidate();
    }

    internal static bool IsGuestOfColony(Pawn pawn) =>
        pawn.RaceProps.Humanlike
        && pawn.HostFaction == Faction.OfPlayer
        && pawn.GuestStatus == GuestStatus.Guest
#if !v1_5
        && (!ModsConfig.AnomalyActive || !pawn.IsSubhuman)
#endif
    ;

    private static int CountGuests(Map map)
    {
        var count = 0;
        foreach (var pawn in map.mapPawns.AllPawns)
        {
            if (IsGuestOfColony(pawn))
            {
                count++;
            }
        }
        return count;
    }
}
