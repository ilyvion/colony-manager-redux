// ManagerAlertMaps.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Map helpers for alerts about manager jobs. Like vanilla's alerts, they check every player home
/// map, whichever map is being viewed.
/// </summary>
public static class ManagerAlertMaps
{
    /// <summary>
    /// The player's home maps, the maps manager alerts check.
    /// </summary>
    public static IEnumerable<Map> HomeMaps => Find.Maps.Where(map => map.IsPlayerHome);

    /// <summary>
    /// Whether alert explanations name the maps a problem is on: only when the player has more
    /// than one home map.
    /// </summary>
    public static bool ShouldNameMaps => HomeMaps.Skip(1).Any();

    /// <summary>
    /// The map's label, as shown in alert explanations.
    /// </summary>
    public static string MapLabel(Map map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return map.Parent?.LabelCap ?? map.ToString();
    }

    /// <summary>
    /// A paragraph listing <paramref name="maps"/> as the affected maps, to append to an alert's
    /// explanation, or an empty string when <see cref="ShouldNameMaps"/> is false.
    /// </summary>
    public static string AffectedMapsText(IEnumerable<Map> maps) =>
        ShouldNameMaps
            ? "\n\n"
                + "ColonyManagerRedux.Alerts.AffectedMaps".Translate(
                    maps.Select(MapLabel).ToCommaList()
                )
            : "";

    /// <summary>
    /// <paramref name="text"/> followed by the map it is on, or <paramref name="text"/> alone
    /// when <see cref="ShouldNameMaps"/> is false.
    /// </summary>
    public static string OnMapText(string text, Map map) =>
        ShouldNameMaps ? "ColonyManagerRedux.Alerts.OnMap".Translate(text, MapLabel(map)) : text;

    /// <summary>
    /// The item at <paramref name="index"/> (wrapped around), advancing <paramref name="index"/>,
    /// so repeated clicks on an alert cycle through its items. Returns <see langword="default"/>
    /// when <paramref name="items"/> is empty.
    /// </summary>
    public static T? Next<T>(IReadOnlyList<T> items, ref int index)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0)
        {
            return default;
        }
        var item = items[GenMath.PositiveMod(index, items.Count)];
        index = GenMath.PositiveMod(index + 1, items.Count);
        return item;
    }

    /// <summary>
    /// Leaves the world view and switches to <paramref name="map"/>, if it isn't already shown.
    /// </summary>
    public static void ShowMap(Map map)
    {
        ArgumentNullException.ThrowIfNull(map);
        _ = CameraJumper.TryHideWorld();
        if (Find.CurrentMap != map)
        {
            Current.Game.CurrentMap = map;
        }
    }

    /// <summary>
    /// Switches to <paramref name="job"/>'s map and opens its tab in the manager window, with the
    /// job selected.
    /// </summary>
    public static void ShowJob(ManagerJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        ShowMap(job.Manager.map);
        Find.MainTabsRoot.SetCurrentTab(ManagerMainButtonDefOf.ColonyManagerRedux_Manager);
        MainTabWindow_Manager.GoTo(job.Tab, job);
    }
}
