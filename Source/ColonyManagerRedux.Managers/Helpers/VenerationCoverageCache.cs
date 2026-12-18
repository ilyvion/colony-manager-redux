// VenerationCoverageCache.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Works out how many colonists venerate an animal, from a snapshot of the colonists' distinct
/// ideos taken at most once per frame.
/// </summary>
[HotSwappable]
internal sealed class VenerationCoverageCache(
    Func<IEnumerable<Ideo?>> colonistIdeos,
    Func<Ideo, ThingDef, bool> venerates
)
{
    private readonly List<Ideo> _ideos = [];
    private bool _anyColonistWithoutIdeo;
    private int _frame = -1;

    /// <summary>
    /// A cache over the ideos of <paramref name="map"/>'s spawned free colonists.
    /// </summary>
    public static VenerationCoverageCache ForFreeColonistsOf(Map map) =>
        new(
            () => map.mapPawns.FreeColonistsSpawned.Select(p => p.Ideo),
            static (ideo, race) => ideo.IsVeneratedAnimal(race)
        );

    public void GetCoverage(ThingDef race, out bool atLeastOneVenerated, out bool allVenerated) =>
        GetCoverage(race, Time.frameCount, out atLeastOneVenerated, out allVenerated);

    internal void GetCoverage(
        ThingDef race,
        int frame,
        out bool atLeastOneVenerated,
        out bool allVenerated
    )
    {
        if (_frame != frame)
        {
            _frame = frame;
            _anyColonistWithoutIdeo = CollectDistinctIdeos(colonistIdeos(), _ideos);
        }

        GetVenerationCoverage(
            _ideos,
            _anyColonistWithoutIdeo,
            race,
            venerates,
            out atLeastOneVenerated,
            out allVenerated
        );
    }

    /// <summary>
    /// Clears <paramref name="distinctIdeos"/> and fills it with the distinct non-null ideos in
    /// <paramref name="colonistIdeos"/>; returns whether any of them is <see langword="null"/>.
    /// </summary>
    internal static bool CollectDistinctIdeos(
        IEnumerable<Ideo?> colonistIdeos,
        List<Ideo> distinctIdeos
    )
    {
        distinctIdeos.Clear();
        var anyWithoutIdeo = false;
        foreach (var ideo in colonistIdeos)
        {
            if (ideo == null)
            {
                anyWithoutIdeo = true;
            }
            else if (!distinctIdeos.Contains(ideo))
            {
                distinctIdeos.Add(ideo);
            }
        }
        return anyWithoutIdeo;
    }

    /// <summary>
    /// Works out whether at least one and whether every colonist venerates
    /// <paramref name="race"/>, from the colonists' distinct ideos as collected by
    /// <see cref="CollectDistinctIdeos"/>.
    /// </summary>
    internal static void GetVenerationCoverage(
        List<Ideo> colonistIdeos,
        bool anyColonistWithoutIdeo,
        ThingDef race,
        Func<Ideo, ThingDef, bool> venerates,
        out bool atLeastOneVenerated,
        out bool allVenerated
    )
    {
        atLeastOneVenerated = false;
        allVenerated = !anyColonistWithoutIdeo;
        foreach (var ideo in colonistIdeos)
        {
            var isVenerated = venerates(ideo, race);
            atLeastOneVenerated |= isVenerated;
            allVenerated &= isVenerated;
        }
    }
}
