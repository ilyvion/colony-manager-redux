// AreaFilters.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Lists the areas the manager's area selectors offer, applying every registered
/// <see cref="AreaFilter"/> (via <see cref="AreaFilterDef"/>).
/// </summary>
public static class AreaFilters
{
    /// <summary>
    /// The areas of <paramref name="map"/> that are <see cref="Area.AssignableAsAllowed"/> and
    /// that every registered <see cref="AreaFilter"/> allows for <paramref name="purpose"/>, in
    /// the map's area order. An area <paramref name="isSelected"/> returns true for is listed
    /// even when a filter hides it, so a selector still shows the current choice.
    /// </summary>
    public static List<Area> AssignableAreas(
        Map map,
        AreaPurpose purpose,
        Predicate<Area>? isSelected = null
    )
    {
        ArgumentNullException.ThrowIfNull(map);

        return AssignableAreas(
            map.areaManager.AllAreas,
            purpose,
            [.. DefDatabase<AreaFilterDef>.AllDefsListForReading.Select(d => d.Filter)],
            isSelected
        );
    }

    internal static List<Area> AssignableAreas(
        IEnumerable<Area> areas,
        AreaPurpose purpose,
        IReadOnlyList<AreaFilter> filters,
        Predicate<Area>? isSelected
    ) =>
        [
            .. areas.Where(a =>
                a.AssignableAsAllowed()
                && (isSelected?.Invoke(a) == true || filters.All(f => f.Allows(a, purpose)))
            ),
        ];
}
