// Utilities.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Xml;
using ilyvion.Laboratory.Collections;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// Provides utility methods for the Colony Manager Redux mod.
/// </summary>
[HotSwappable]
[CoroutineSettingsType]
#pragma warning disable CA1724 // Name lookup finds this type before the UnityEngine.InputSystem.Utilities namespace.
public static class Utilities
#pragma warning restore CA1724
{
    /// <summary>
    /// Specifies the direction for synchronizing filters and allowed lists.
    /// </summary>
    public enum SyncDirection
    {
        /// <summary>
        /// Synchronize from the filter to the allowed list.
        /// </summary>
        FilterToAllowed,

        /// <summary>
        /// Synchronize from the allowed list to the filter.
        /// </summary>
        AllowedToFilter,
    }

    private static readonly List<UpdateInterval> _defaultUpdateIntervalOptions =
    [
        new UpdateInterval(GenDate.TicksPerHour, () => LanguageData.UpdateInterval.Hourly),
        new UpdateInterval(
            GenDate.TicksPerHour * 2,
            () => LanguageData.UpdateInterval.MultipleHourly(2)
        ),
        new UpdateInterval(
            GenDate.TicksPerHour * 4,
            () => LanguageData.UpdateInterval.MultipleHourly(4)
        ),
        new UpdateInterval(
            GenDate.TicksPerHour * 8,
            () => LanguageData.UpdateInterval.MultipleHourly(8)
        ),
        UpdateInterval.Daily,
        new UpdateInterval(GenDate.TicksPerTwelfth, () => LanguageData.UpdateInterval.Monthly),
        new UpdateInterval(GenDate.TicksPerYear, () => LanguageData.UpdateInterval.Yearly),
    ];

    private static IReadOnlyList<UpdateInterval>? _cachedUpdateIntervalOptions;

    // The custom interval ticks _cachedUpdateIntervalOptions was built from. The settings list is
    // changed in place, so the cache is checked against its contents rather than its identity.
    private static int[] _cachedCustomUpdateIntervalTicks = [];

    /// <summary>
    /// Gets a read-only list of available update interval options, including custom intervals if
    /// defined in the settings.
    /// </summary>
    public static IEnumerable<UpdateInterval> UpdateIntervalOptions
    {
        get
        {
            var customTicks = ColonyManagerReduxMod.Settings.CustomUpdateIntervalTickList;
            if (
                _cachedUpdateIntervalOptions == null
                || !HasSameTicks(customTicks, _cachedCustomUpdateIntervalTicks)
            )
            {
                var value = _defaultUpdateIntervalOptions.ToList();
                value.AddRange(customTicks.Select(CustomUpdateInterval));
                value.SortBy(i => i.Ticks);
                _cachedUpdateIntervalOptions = value.AsReadOnly();
                _cachedCustomUpdateIntervalTicks = [.. customTicks];
            }
            return _cachedUpdateIntervalOptions;
        }
    }

    private static bool HasSameTicks(List<int> ticks, int[] cachedTicks)
    {
        if (ticks.Count != cachedTicks.Length)
        {
            return false;
        }
        for (var i = 0; i < cachedTicks.Length; i++)
        {
            if (ticks[i] != cachedTicks[i])
            {
                return false;
            }
        }
        return true;
    }

    private static UpdateInterval CustomUpdateInterval(int ticks) =>
        new(
            ticks,
            () => LanguageData.UpdateInterval.Custom(ticks.ToStringTicksToPeriodVerboseFull())
        );

    /// <summary>
    /// Gets the update interval option with the given tick count, or a custom interval with that
    /// tick count if no option has it. Returns null for a tick count of zero or less.
    /// </summary>
    internal static UpdateInterval? UpdateIntervalFromTicks(int ticks) =>
        ticks <= 0
            ? null
            : UpdateIntervalOptions.FirstOrDefault(ui => ui.Ticks == ticks)
                ?? CustomUpdateInterval(ticks);

    /// <summary>
    /// Counts the number of products on the map that match the specified filter, optionally within a specific stockpile or across the entire map.
    /// Counts installed buildings when <paramref name="countAllOnMap"/> is set.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="stockpile">Optional stockpile to restrict the search to.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <returns>The total count of products matching the filter.</returns>
    /// <exception cref="AggregateException">
    /// Thrown, after logging an error, if counting failed. UI code should use
    /// <see cref="TryCountProducts(Map, ThingFilter, out int, out AggregateException?, Zone_Stockpile?, bool)"/>
    /// instead.
    /// </exception>
    public static int CountProducts(
        this Map map,
        ThingFilter filter,
        Zone_Stockpile? stockpile = null,
        bool countAllOnMap = false
    ) =>
        map.CountProducts(filter, stockpile, countAllOnMap, countInstalledBuildings: countAllOnMap);

    /// <summary>
    /// Counts the number of products on the map that match the specified filter, optionally within a specific stockpile or across the entire map.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="stockpile">Stockpile to restrict the search to, or <see langword="null"/>.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <param name="countInstalledBuildings">Whether to count installed buildings, not just packed ones: those in <paramref name="stockpile"/> if one is given, otherwise all on the map.</param>
    /// <returns>The total count of products matching the filter.</returns>
    /// <exception cref="AggregateException">
    /// Thrown, after logging an error, if counting failed. UI code should use
    /// <see cref="TryCountProducts(Map, ThingFilter, out int, out AggregateException?, Zone_Stockpile?, bool, bool)"/>
    /// instead.
    /// </exception>
    public static int CountProducts(
        this Map map,
        ThingFilter filter,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings
    ) =>
        CountProductsUsing(
            CountProductsCoroutine,
            map,
            filter,
            stockpile,
            countAllOnMap,
            countInstalledBuildings
        );

    internal static int CountProductsUsing(
        Func<Map, ThingFilter, Boxed<int>, Zone_Stockpile?, bool, bool, Coroutine> countCoroutine,
        Map map,
        ThingFilter filter,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings
    )
    {
        if (
            TryCountProductsUsing(
                countCoroutine,
                map,
                filter,
                stockpile,
                countAllOnMap,
                countInstalledBuildings,
                out var count,
                out var failure
            )
        )
        {
            return count;
        }
        ColonyManagerReduxMod.Instance.LogError(failure!.ToString());
        throw failure;
    }

    /// <summary>
    /// Counts the number of products on the map that match the specified filter, like
    /// <see cref="CountProducts(Map, ThingFilter, Zone_Stockpile?, bool)"/>, but returns the
    /// failure instead of logging and throwing it. Use this from UI code, which must not throw.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="count">The total count of products matching the filter, or 0 if counting failed.</param>
    /// <param name="failure">Why counting failed, or <see langword="null"/> if it succeeded.</param>
    /// <param name="stockpile">Optional stockpile to restrict the search to.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <returns><see langword="true"/> if counting succeeded.</returns>
    public static bool TryCountProducts(
        this Map map,
        ThingFilter filter,
        out int count,
        out AggregateException? failure,
        Zone_Stockpile? stockpile = null,
        bool countAllOnMap = false
    ) =>
        map.TryCountProducts(
            filter,
            out count,
            out failure,
            stockpile,
            countAllOnMap,
            countInstalledBuildings: countAllOnMap
        );

    /// <summary>
    /// Counts the number of products on the map that match the specified filter, like
    /// <see cref="CountProducts(Map, ThingFilter, Zone_Stockpile?, bool, bool)"/>, but returns the
    /// failure instead of logging and throwing it. Use this from UI code, which must not throw.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="count">The total count of products matching the filter, or 0 if counting failed.</param>
    /// <param name="failure">Why counting failed, or <see langword="null"/> if it succeeded.</param>
    /// <param name="stockpile">Stockpile to restrict the search to, or <see langword="null"/>.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <param name="countInstalledBuildings">Whether to count installed buildings, not just packed ones: those in <paramref name="stockpile"/> if one is given, otherwise all on the map.</param>
    /// <returns><see langword="true"/> if counting succeeded.</returns>
    public static bool TryCountProducts(
        this Map map,
        ThingFilter filter,
        out int count,
        out AggregateException? failure,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings
    ) =>
        TryCountProductsUsing(
            CountProductsCoroutine,
            map,
            filter,
            stockpile,
            countAllOnMap,
            countInstalledBuildings,
            out count,
            out failure
        );

    internal static bool TryCountProductsUsing(
        Func<Map, ThingFilter, Boxed<int>, Zone_Stockpile?, bool, bool, Coroutine> countCoroutine,
        Map map,
        ThingFilter filter,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings,
        out int count,
        out AggregateException? failure
    )
    {
        Boxed<int> boxedCount = new();
        countCoroutine(map, filter, boxedCount, stockpile, countAllOnMap, countInstalledBuildings)
            .RunImmediatelyToCompletion(out var exceptions);
        if (exceptions == null)
        {
            count = boxedCount.Value;
            failure = null;
            return true;
        }
        count = 0;
        failure = new AggregateException($"Counting products on map {map} failed", exceptions);
        return false;
    }

    /// <summary>
    /// Formats <paramref name="count"/> for display, marked with a red '?' when counting failed
    /// and it is the last count that worked.
    /// </summary>
    /// <param name="count">The count to display.</param>
    /// <param name="failed">Whether counting failed.</param>
    /// <returns>The formatted count.</returns>
    public static string CountLabel(int count, bool failed)
    {
        var label = count.ToStringCached();
        return failed ? (label + "?").Colorize(ColorLibrary.RedReadable) : label;
    }

    /// <summary>
    /// Formats the value of <paramref name="cached"/> for display, marked with a red '?' when its
    /// latest update failed.
    /// </summary>
    /// <param name="cached">The cached count to display.</param>
    /// <returns>The formatted count.</returns>
    public static string CountLabel(this MultiTickCachedValue<int> cached)
    {
        ArgumentNullException.ThrowIfNull(cached);
        return CountLabel(cached.Value, cached.IsFailed);
    }

    /// <summary>
    /// Appends a note explaining the counts marked by <see cref="CountLabel(int, bool)"/> to
    /// <paramref name="tooltip"/> when <paramref name="anyCountFailed"/> is set.
    /// </summary>
    /// <param name="tooltip">The tooltip to append the note to.</param>
    /// <param name="anyCountFailed">Whether any count the tooltip belongs to failed.</param>
    /// <returns>The tooltip, with the note if a count failed.</returns>
    public static string WithCountFailureNote(string tooltip, bool anyCountFailed) =>
        anyCountFailed ? tooltip + "\n\n" + LanguageData.Thresholds.CountFailed : tooltip;

    /// <summary>
    /// Runs a coroutine, and every coroutine started while it runs, to completion before returning.
    /// If any of them failed, logs one error naming <paramref name="description"/> and listing the
    /// exceptions.
    /// </summary>
    /// <param name="coroutine">The coroutine to run.</param>
    /// <param name="description">What the coroutine does, used in the error message.</param>
    /// <returns>The exceptions that were thrown, or <see langword="null"/> if none were.</returns>
    public static List<Exception>? RunImmediatelyToCompletionOrLogError(
        this Coroutine coroutine,
        string description
    )
    {
        coroutine.RunImmediatelyToCompletion(out var exceptions);
        if (exceptions != null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"{description} failed:\n{string.Join("\n", exceptions)}"
            );
        }
        return exceptions;
    }

    /// <summary>
    /// Coroutine that counts the number of products on the map that match the specified filter, optionally within a specific stockpile or across the entire map.
    /// A packed building is counted as the building in it. Counts installed buildings when
    /// <paramref name="countAllOnMap"/> is set.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="count">A boxed integer to store the total count of products matching the filter.</param>
    /// <param name="stockpile">Optional stockpile to restrict the search to.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <returns>A coroutine that performs the counting operation.</returns>
    public static Coroutine CountProductsCoroutine(
        this Map map,
        ThingFilter filter,
        Boxed<int> count,
        Zone_Stockpile? stockpile = null,
        bool countAllOnMap = false
    ) =>
        map.CountProductsCoroutine(
            filter,
            count,
            stockpile,
            countAllOnMap,
            countInstalledBuildings: countAllOnMap
        );

    /// <summary>
    /// Coroutine that counts the number of products on the map that match the specified filter, optionally within a specific stockpile or across the entire map.
    /// A packed building is counted as the building in it.
    /// </summary>
    /// <param name="map">The map to search for products.</param>
    /// <param name="filter">The filter to apply to products.</param>
    /// <param name="count">A boxed integer to store the total count of products matching the filter.</param>
    /// <param name="stockpile">Stockpile to restrict the search to, or <see langword="null"/>.</param>
    /// <param name="countAllOnMap">If true, counts all matching products on the map; otherwise, only those in storage.</param>
    /// <param name="countInstalledBuildings">Whether to count installed buildings, not just packed ones: those in <paramref name="stockpile"/> if one is given, otherwise all on the map.</param>
    /// <returns>A coroutine that performs the counting operation.</returns>
    [CoroutineSettingsMethod]
    public static Coroutine CountProductsCoroutine(
        this Map map,
        ThingFilter filter,
        Boxed<int> count,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings
    )
    {
        ArgumentNullException.ThrowIfNull(map);

        ArgumentNullException.ThrowIfNull(filter);

        ArgumentNullException.ThrowIfNull(count);

        Func<Map, ThingFilter, Boxed<int>, Zone_Stockpile?, bool, bool, Coroutine> self =
            CountProductsCoroutine;
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            self
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(self);

        var loopingIndex = 0;

        // Things are counted from a snapshot, since the map's own lists can change while the
        // coroutine is paused.
        List<Thing> thingList = [];

        // a stockpile already knows which cells it covers, so gather the allowed things in
        // them in one pass instead of scanning every thing of each def on the map.
        if (stockpile != null)
        {
            var areaSlotGroup = stockpile.slotGroup;
            // a building can cover several of the cells.
            HashSet<Thing> installedBuildings = [];
            foreach (var cell in areaSlotGroup.CellsList)
            {
                if (cell.GetSlotGroup(map) != areaSlotGroup)
                {
                    continue;
                }
                foreach (var t in map.thingGrid.ThingsListAtFast(cell))
                {
                    if (
                        t.GetInnerIfMinified() is { } inner
                        && filter.Allows(inner.def)
                        && (
                            !IsInstalledBuilding(t)
                            || (countInstalledBuildings && installedBuildings.Add(t))
                        )
                    )
                    {
                        thingList.Add(t);
                    }
                }
            }

            foreach (var t in thingList)
            {
                if (++loopingIndex > 0 && loopingIndex % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }

                if (ShouldCountThingOnMap(t, false))
                {
                    count.Value += t.stackCount;
                }
            }
            yield break;
        }

        foreach (var thingDef in filter.AllowedThingDefs)
        {
            // Shouldn't happen, but got a report where it did.
            // So if it does, just skip it.
            if (thingDef == null)
            {
                continue;
            }

            // packed buildings are counted as the building in them, below.
            if (typeof(MinifiedThing).IsAssignableFrom(thingDef.thingClass))
            {
                continue;
            }

            // if it counts as a resource, use the ingame counter for what's already in
            // storage (e.g. only steel in stockpiles.) When countAllOnMap is set, this only
            // accounts for the stored portion - matching things elsewhere on the map are
            // added below, so that enabling countAllOnMap can only ever add to this count,
            // never replace it.
            var usedResourceCounter = thingDef.CountAsResource;
            if (usedResourceCounter)
            {
                // we don't need to bother with quality / hitpoints as these are
                // non-existant/irrelevant for resources.
                count.Value += map.resourceCounter.GetCount(thingDef);
            }

            // every spawned thing of a building's def is an installed one.
            var needsMapScan =
                thingDef.category == ThingCategory.Building
                    ? countInstalledBuildings
                    : countAllOnMap || !usedResourceCounter;
            if (!needsMapScan)
            {
                if (++loopingIndex > 0 && loopingIndex % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
                continue;
            }

            // otherwise, go look for stuff that matches our filters - everything for
            // non-resource things, or the map-wide portion on top of the resource counter
            // above.
            thingList.Clear();
            thingList.AddRange(map.listerThings.ThingsOfDef(thingDef));

            foreach (var t in thingList)
            {
                if (++loopingIndex > 0 && loopingIndex % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }

                if (ShouldCountThingOnMap(t, usedResourceCounter))
                {
                    count.Value += t.stackCount;
                }
            }

            if (++loopingIndex > 0 && loopingIndex % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        // the resource counter includes stored packed buildings that count as a resource, so
        // of those, only the ones outside storage are left to count.
        thingList.Clear();
        foreach (var t in map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing))
        {
            if (
                t.GetInnerIfMinified() is { } inner
                && filter.Allows(inner.def)
                && (countAllOnMap || !inner.def.CountAsResource)
            )
            {
                thingList.Add(t);
            }
        }

        foreach (var t in thingList)
        {
            if (++loopingIndex > 0 && loopingIndex % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            if (ShouldCountThingOnMap(t, t.GetInnerIfMinified()?.def.CountAsResource ?? false))
            {
                count.Value += t.stackCount;
            }
        }

        static bool IsInstalledBuilding(Thing t)
        {
            return t.def.category == ThingCategory.Building;
        }

        bool ShouldCountThingOnMap(Thing t, bool usedResourceCounter)
        {
            // a packed building that was installed or destroyed while the coroutine was paused
            // has nothing in it anymore.
            if (t.GetInnerIfMinified() is not { } inner)
            {
                return false;
            }

            if (t.IsForbidden(Faction.OfPlayer) || t.Position.Fogged(map))
            {
                return false;
            }

            // where an installed building stands doesn't matter: the resource counter leaves it
            // out, and it isn't stored.
            if (
                !IsInstalledBuilding(t)
                && ShouldSkipDueToStorageState(
                    usedResourceCounter,
                    countAllOnMap,
                    t.IsInAnyStorage()
                )
            )
            {
                return false;
            }

            var hasQuality = inner.TryGetQuality(out var quality);
            var hitPointsPercent = (float)inner.HitPoints / inner.MaxHitPoints;
            return ShouldCountThing(
                hasQuality,
                quality,
                inner.def.useHitPoints,
                hitPointsPercent,
                filter
            );
        }
    }

    /// <summary>
    /// Determines whether a thing with the given quality/hit-points state passes
    /// <paramref name="filter"/>'s quality and hit-points-percent restrictions. Pure function
    /// extracted from
    /// <see cref="CountProductsCoroutine(Map, ThingFilter, Boxed{int}, Zone_Stockpile?, bool, bool)"/> so this filtering logic is
    /// unit-testable without a live <see cref="Thing"/>. Mirrors <see cref="ThingFilter.Allows(Thing)"/>'s
    /// own semantics: the hit-points check is skipped entirely when the thing doesn't use hit
    /// points, and the computed percent is clamped to 0-1 before being checked - a thing whose
    /// hit points weren't tracked at save time loads with <c>HitPoints == -1</c>, which must not
    /// fail the (unrestricted, by default) 0%-100% range just because the raw percent is negative.
    /// </summary>
    /// <param name="hasQuality">Whether the thing has a quality category (per <c>Thing.TryGetQuality</c>).</param>
    /// <param name="quality">The thing's quality category, if <paramref name="hasQuality"/> is true.</param>
    /// <param name="useHitPoints">Whether the thing's def tracks hit points (<c>ThingDef.useHitPoints</c>).</param>
    /// <param name="hitPointsPercent">The thing's current hit points as a fraction of its max hit points.</param>
    /// <param name="filter">The filter whose quality/hit-points restrictions to check against.</param>
    internal static bool ShouldCountThing(
        bool hasQuality,
        QualityCategory quality,
        bool useHitPoints,
        float hitPointsPercent,
        ThingFilter filter
    )
    {
        var qualityOk = !hasQuality || filter.AllowedQualityLevels.Includes(quality);
        var hitPointsOk =
            !useHitPoints
            || filter.AllowedHitPointsPercents.IncludesEpsilon(Mathf.Clamp01(hitPointsPercent));
        return qualityOk && hitPointsOk;
    }

    /// <summary>
    /// Determines whether a thing should be skipped from
    /// <see cref="CountProductsCoroutine(Map, ThingFilter, Boxed{int}, Zone_Stockpile?, bool, bool)"/>'s
    /// map-wide scan based on where it is relative to storage. Pure function extracted so this
    /// storage-membership logic - the subject of a past regression where enabling
    /// <c>countAllOnMap</c> could count fewer things than leaving it disabled - is
    /// unit-testable without a live <see cref="Thing"/>.
    /// </summary>
    /// <param name="usedResourceCounter">
    /// Whether the stored portion of this thing's count was already accounted for via
    /// <c>Map.resourceCounter</c> (i.e. it's a resource, and the count isn't restricted to a
    /// single stockpile) - in which case this scan must only add things outside storage, to
    /// avoid double-counting.
    /// </param>
    /// <param name="countAllOnMap">Whether things outside storage should be counted at all.</param>
    /// <param name="isInAnyStorage">Whether the thing is currently in storage.</param>
    internal static bool ShouldSkipDueToStorageState(
        bool usedResourceCounter,
        bool countAllOnMap,
        bool isInAnyStorage
    ) => usedResourceCounter ? isInAnyStorage : !countAllOnMap && !isInAnyStorage;

    /// <summary>
    /// Draws a toggle UI element for reachability, allowing the user to enable or disable reachability checks.
    /// </summary>
    /// <param name="pos">The position vector for the toggle UI element (will be updated).</param>
    /// <param name="width">The width of the toggle UI element.</param>
    /// <param name="reachability">A reference to the boolean value indicating whether reachability is enabled.</param>
    public static void DrawReachabilityToggle(
        ref Vector2 pos,
        float width,
        ref bool reachability
    ) =>
        DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.CheckReachability.Self,
            LanguageData.Threshold.CheckReachability.Tip,
            ref reachability,
            expensive: true
        );

    /// <summary>
    /// Draws a stamp button for the specified ManagerJob, displaying an appropriate icon based on the job's state.
    /// </summary>
    /// <param name="stampRect">The rectangle in which to draw the button.</param>
    /// <param name="job">The ManagerJob for which to draw the stamp button.</param>
    /// <returns>True if the button was clicked; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="job"/> is null.</exception>
    public static bool DrawStampButton(Rect stampRect, ManagerJob job) =>
        job == null
            ? throw new ArgumentNullException(nameof(job))
            : Widgets.ButtonImage(
                stampRect,
                job.CausedException != null ? Resources.StampException
                    : job.IsSuspended ? Resources.StampStart
                    : job.IsCompleted ? Resources.StampCompleted
                    : Resources.StampSuspended
            );

    /// <summary>
    /// Draws a stamp button representing the suspended state of a group of jobs, showing a
    /// "start" icon when every job in the group is suspended and a "suspend" icon otherwise.
    /// </summary>
    /// <param name="stampRect">The rectangle in which to draw the button.</param>
    /// <param name="allSuspended">Whether every job in the group is currently suspended.</param>
    /// <returns>True if the button was clicked; otherwise, false.</returns>
    public static bool DrawGroupStampButton(Rect stampRect, bool allSuspended) =>
        Widgets.ButtonImage(
            stampRect,
            allSuspended ? Resources.StampStart : Resources.StampSuspended
        );

    /// <summary>
    /// Draws a toggle UI element at the specified position, allowing the user to enable or disable a boolean value.
    /// </summary>
    /// <param name="pos">The position vector for the toggle UI element (will be updated).</param>
    /// <param name="width">The width of the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">A reference to the boolean value indicating whether the toggle is enabled.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="font">The font to use for the label.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    public static void DrawToggle(
        ref Vector2 pos,
        float width,
        string label,
        TipSignal tooltip,
        ref bool checkOn,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        GameFont font = GameFont.Small,
        bool wrap = true
    )
    {
        var labelHeight = Text.CalcHeight(label, width - SmallIconSize - (4 * Margin));
        var height = Mathf.Max(labelHeight, ListEntryHeight);
        var toggleRect = new Rect(pos.x, pos.y, width, height);
        pos.y += height;
        DrawToggle(toggleRect, label, tooltip, ref checkOn, expensive, size, margin, font, wrap);
    }

    /// <summary>
    /// Draws a toggle UI element at the specified rectangle, allowing the user to enable or disable a boolean value.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">A reference to the boolean value indicating whether the toggle is enabled.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="font">The font to use for the label.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    /// <param name="leaveRoomForAdditionalIcon">Whether to leave room for an additional icon.</param>
    public static void DrawToggle(
        Rect rect,
        string label,
        TipSignal tooltip,
        ref bool checkOn,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        GameFont font = GameFont.Small,
        bool wrap = true,
        bool leaveRoomForAdditionalIcon = false
    )
    {
        // set up rects
        var labelRect = rect;
        labelRect.xMax -=
            size + (margin * 2) + ((expensive || leaveRoomForAdditionalIcon) ? size + margin : 0f);
        var iconRect = new Rect(rect.xMax - size - margin, 0f, size, size).CenteredOnYIn(labelRect);

        // draw label
        IlyvionWidgets.Label(
            labelRect,
            label,
            TextAnchor.MiddleLeft,
            font,
            leftMargin: margin,
            wordWrap: wrap
        );

        // tooltip
        TooltipHandler.TipRegion(rect, tooltip);

        // draw check
        if (checkOn)
        {
            GUI.DrawTexture(iconRect, Widgets.CheckboxOnTex);
        }
        else
        {
            GUI.DrawTexture(iconRect, Widgets.CheckboxOffTex);
        }

        // draw expensive icon
        if (expensive)
        {
            iconRect.x -= size + margin;
            TooltipHandler.TipRegion(iconRect, LanguageData.Common.Expensive.Tip);
            GUI.color = checkOn ? Resources.Orange : Color.grey;
            GUI.DrawTexture(iconRect, Resources.Stopwatch);
            GUI.color = Color.white;
        }

        // interactivity
        Widgets.DrawHighlightIfMouseover(rect);
        if (Widgets.ButtonInvisible(rect))
        {
            checkOn = !checkOn;
        }
    }

    /// <summary>
    /// Draws a toggle UI element at the specified position, allowing the user to enable or disable a boolean value,
    /// and invokes the specified actions when toggled on or off.
    /// </summary>
    /// <param name="pos">The position vector for the toggle UI element (will be updated).</param>
    /// <param name="width">The width of the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">Indicates whether the toggle is enabled.</param>
    /// <param name="on">Action to invoke when toggled on.</param>
    /// <param name="off">Action to invoke when toggled off.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    public static void DrawToggle(
        ref Vector2 pos,
        float width,
        string label,
        TipSignal tooltip,
        bool checkOn,
        Action on,
        Action off,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        bool wrap = true
    )
    {
        var toggleRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        DrawToggle(toggleRect, label, tooltip, checkOn, on, off, expensive, size, margin, wrap);
    }

    /// <summary>
    /// Draws a toggle UI element at the specified position, allowing the user to enable or disable a boolean value,
    /// and invokes the specified actions when toggled on or off, with explicit on/off states.
    /// </summary>
    /// <param name="pos">The position vector for the toggle UI element (will be updated).</param>
    /// <param name="width">The width of the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">Indicates whether the toggle is enabled.</param>
    /// <param name="checkOff">Indicates whether the toggle is disabled.</param>
    /// <param name="on">Action to invoke when toggled on.</param>
    /// <param name="off">Action to invoke when toggled off.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    public static void DrawToggle(
        ref Vector2 pos,
        float width,
        string label,
        TipSignal tooltip,
        bool checkOn,
        bool checkOff,
        Action on,
        Action off,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        bool wrap = true
    )
    {
        var toggleRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        DrawToggle(
            toggleRect,
            label,
            tooltip,
            checkOn,
            checkOff,
            on,
            off,
            expensive,
            size,
            margin,
            wrap
        );
    }

    /// <summary>
    /// Draws a toggle UI element at the specified rectangle, allowing the user to enable or disable a boolean value,
    /// and invokes the specified actions when toggled on or off.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">Indicates whether the toggle is enabled.</param>
    /// <param name="on">Action to invoke when toggled on.</param>
    /// <param name="off">Action to invoke when toggled off.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    public static void DrawToggle(
        Rect rect,
        string label,
        TipSignal tooltip,
        bool checkOn,
        Action on,
        Action off,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        bool wrap = true
    ) =>
        DrawToggle(rect, label, tooltip, checkOn, !checkOn, on, off, expensive, size, margin, wrap);

    /// <summary>
    /// Works out the tri-state of a group toggle: <c>allOn</c> when the group is non-empty and
    /// every option is selected, <c>allOff</c> when no option is selected (always true for an
    /// empty group).
    /// </summary>
    internal static (bool allOn, bool allOff) ToggleState<T>(
        IReadOnlyCollection<T> options,
        ISet<T> selected
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(selected);

        var allOn = options.Count > 0 && options.All(selected.Contains);
        return (allOn, options.All(option => !selected.Contains(option)));
    }

    /// <summary>
    /// Draws a toggle UI element at the specified rectangle, allowing the user to enable or disable a boolean value,
    /// and invokes the specified actions when toggled on or off, supporting partial selection state.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle (nullable).</param>
    /// <param name="allOn">Indicates whether all items are enabled (checked state).</param>
    /// <param name="allOff">Indicates whether all items are disabled (unchecked state).</param>
    /// <param name="on">Action to invoke when toggled on.</param>
    /// <param name="off">Action to invoke when toggled off.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    /// <param name="wrap">Whether the label should wrap to multiple lines.</param>
    public static void DrawToggle(
        Rect rect,
        string label,
        TipSignal? tooltip,
        bool allOn,
        bool allOff,
        Action on,
        Action off,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin,
        bool wrap = true
    ) =>
        DrawToggleCore(
            rect,
            label,
            tooltip,
            allOn,
            allOff,
            on,
            off,
            expensive,
            size,
            margin,
            wrap,
            float.PositiveInfinity
        );

    /// <summary>
    /// The rect a toggle row's label is drawn into: the row's <paramref name="rect"/>, ending
    /// left of its checkbox, its expensive icon if <paramref name="expensive"/>, and
    /// <paramref name="labelXMax"/>.
    /// </summary>
    internal static Rect ToggleLabelRect(
        Rect rect,
        float size,
        float margin,
        bool expensive,
        float labelXMax
    )
    {
        var iconsXMin = rect.xMax - size - margin;
        if (expensive)
        {
            iconsXMin -= size + margin;
        }

        var labelRect = rect;
        labelRect.xMax = Mathf.Min(iconsXMin, labelXMax) - (Margin / 2f);
        return labelRect;
    }

    private static void DrawToggleCore(
        Rect rect,
        string label,
        TipSignal? tooltip,
        bool allOn,
        bool allOff,
        Action on,
        Action off,
        bool expensive,
        float size,
        float margin,
        bool wrap,
        float labelXMax
    )
    {
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(off);

        // set up rects
        var labelRect = ToggleLabelRect(rect, size, margin, expensive, labelXMax);
        var iconRect = new Rect(rect.xMax - size - margin, 0f, size, size).CenteredOnYIn(rect);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
        {
            Widgets.DrawRectFast(labelRect, ColorLibrary.NeonGreen.ToTransparent(.5f));
            Widgets.DrawRectFast(iconRect, ColorLibrary.PaleBlue.ToTransparent(.5f));
        });

        // draw label
        IlyvionWidgets.Label(
            labelRect,
            label,
            TextAnchor.MiddleLeft,
            GameFont.Small,
            leftMargin: margin,
            wordWrap: wrap
        );

        // tooltip
        if (tooltip.HasValue)
        {
            TooltipHandler.TipRegion(rect, tooltip.Value);
        }

        // draw check
        if (allOn)
        {
            GUI.DrawTexture(iconRect, Widgets.CheckboxOnTex);
        }
        else if (allOff)
        {
            GUI.DrawTexture(iconRect, Widgets.CheckboxOffTex);
        }
        else
        {
            GUI.DrawTexture(iconRect, Widgets.CheckboxPartialTex);
        }

        // draw expensive icon
        if (expensive)
        {
            iconRect.x -= size + margin;
            TooltipHandler.TipRegion(iconRect, LanguageData.Common.Expensive.Tip);
            GUI.color = allOn ? Resources.Orange : Color.grey;
            GUI.DrawTexture(iconRect, Resources.Stopwatch);
            GUI.color = Color.white;
        }

        // interactivity
        Widgets.DrawHighlightIfMouseover(rect);
        if (Widgets.ButtonInvisible(rect))
        {
            if (!allOn)
            {
                on();
            }
            else
            {
                off();
            }
        }
    }

    /// <summary>
    /// Draws a toggle UI element at the specified rectangle, allowing the user to enable or disable a boolean value,
    /// and invokes the specified action when toggled.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the toggle UI element.</param>
    /// <param name="label">The label to display next to the toggle.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the toggle.</param>
    /// <param name="checkOn">Indicates whether the toggle is enabled.</param>
    /// <param name="toggle">Action to invoke when toggled.</param>
    /// <param name="expensive">Whether to display an icon indicating the toggle is expensive.</param>
    /// <param name="size">The size of the toggle icon.</param>
    /// <param name="margin">The margin around the toggle.</param>
    public static void DrawToggle(
        Rect rect,
        string label,
        TipSignal tooltip,
        bool checkOn,
        Action toggle,
        bool expensive = false,
        float size = SmallIconSize,
        float margin = Margin
    ) => DrawToggle(rect, label, tooltip, checkOn, toggle, toggle, expensive, size, margin);

    /// <summary>
    /// Draws a culled, scrollable list of toggle rows for a set of defs, one row per item,
    /// each with an optional info card button, the def's icon and optional extra per-row icons. Shared by
    /// job tabs that let the user toggle a set of allowed defs (trees, plants, minerals,
    /// buildings, animals, etc.) on or off.
    /// </summary>
    /// <param name="pos">The position at which to start drawing the list.</param>
    /// <param name="width">The width of the list.</param>
    /// <param name="items">The defs to draw a toggle row for, in order.</param>
    /// <param name="isAllowed">Returns whether the given item is currently allowed.</param>
    /// <param name="setAllowed">Sets whether the given item is allowed.</param>
    /// <param name="label">Returns the row label for the given item.</param>
    /// <param name="tooltip">Returns the row tooltip for the given item.</param>
    /// <param name="drawInfoCardButton">
    /// Draws an info card button for the given item at the given rect, if info card buttons
    /// are enabled in settings. If <see langword="null"/>, no info card button is drawn.
    /// </param>
    /// <param name="drawExtraIcons">
    /// Draws any extra per-row icons (e.g. warning/status overlays) for the given item at the
    /// given toggle rect, given its current allowed state. The row's label isn't kept clear of
    /// these icons; use the overload whose <c>drawExtraIcons</c> returns the icons' left edge
    /// for that.
    /// </param>
    /// <param name="search">
    /// If not <see langword="null"/>, a search field is drawn above the list, and only items
    /// whose <paramref name="label"/> matches its filter are listed.
    /// </param>
    /// <returns>The total height of the drawn list.</returns>
    public static float DrawToggleDefList<T>(
        Vector2 pos,
        float width,
        IEnumerable<T> items,
        Func<T, bool> isAllowed,
        Action<T, bool> setAllowed,
        Func<T, string> label,
        Func<T, TipSignal> tooltip,
        Action<Rect, T>? drawInfoCardButton = null,
        Action<Rect, T, bool>? drawExtraIcons = null,
        QuickSearchWidget? search = null
    )
        where T : Def =>
        DrawToggleDefList(
            pos,
            width,
            items,
            isAllowed,
            setAllowed,
            label,
            tooltip,
            drawInfoCardButton,
            drawExtraIcons == null
                ? null
                : (rect, item, allowed) =>
                {
                    drawExtraIcons(rect, item, allowed);
                    return float.PositiveInfinity;
                },
            search
        );

    /// <summary>
    /// Draws a culled, scrollable list of toggle rows for a set of defs, one row per item,
    /// each with an optional info card button, the def's icon and optional extra per-row icons. Shared by
    /// job tabs that let the user toggle a set of allowed defs (trees, plants, minerals,
    /// buildings, animals, etc.) on or off. A label too long for its row is truncated, and the
    /// full label is added to the row's tooltip.
    /// </summary>
    /// <param name="pos">The position at which to start drawing the list.</param>
    /// <param name="width">The width of the list.</param>
    /// <param name="items">The defs to draw a toggle row for, in order.</param>
    /// <param name="isAllowed">Returns whether the given item is currently allowed.</param>
    /// <param name="setAllowed">Sets whether the given item is allowed.</param>
    /// <param name="label">Returns the row label for the given item.</param>
    /// <param name="tooltip">Returns the row tooltip for the given item.</param>
    /// <param name="drawInfoCardButton">
    /// Draws an info card button for the given item at the given rect, if info card buttons
    /// are enabled in settings. If <see langword="null"/>, no info card button is drawn.
    /// </param>
    /// <param name="drawExtraIcons">
    /// Draws any extra per-row icons (e.g. warning/status overlays) for the given item at the
    /// given toggle rect, given its current allowed state, left of the row's checkbox (whose
    /// slot is the rect's rightmost <see cref="SmallIconSize"/> + <see cref="Margin"/>).
    /// Returns the x of the leftmost icon's left edge, or the rect's <c>xMax</c> if it drew
    /// none; the row's label ends left of it.
    /// </param>
    /// <param name="search">
    /// If not <see langword="null"/>, a search field is drawn above the list, and only items
    /// whose <paramref name="label"/> matches its filter are listed.
    /// </param>
    /// <returns>The total height of the drawn list.</returns>
    public static float DrawToggleDefList<T>(
        Vector2 pos,
        float width,
        IEnumerable<T> items,
        Func<T, bool> isAllowed,
        Action<T, bool> setAllowed,
        Func<T, string> label,
        Func<T, TipSignal> tooltip,
        Action<Rect, T>? drawInfoCardButton,
        Func<Rect, T, bool, float>? drawExtraIcons,
        QuickSearchWidget? search = null
    )
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(isAllowed);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(tooltip);

        var start = pos;

        if (search != null)
        {
            search.OnGUI(new Rect(pos.x, pos.y, width, QuickSearchWidget.WidgetHeight));
            pos.y += QuickSearchWidget.WidgetHeight + Margin;
            items = FilterBySearch(items, search.filter, label);
        }

        var anyListed = false;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        foreach (var item in items)
        {
            anyListed = true;
            if (Widgets_Section.CanCull(rowRect.y, rowRect.height))
            {
                rowRect.y += ListEntryHeight;
                continue;
            }

            var toggleRect = rowRect;

            if (
                drawInfoCardButton != null
                && ColonyManagerReduxMod.Settings.ShowInfoCardButtonsWherePossible
            )
            {
                var infoRect = new Rect(
                    rowRect.xMin,
                    rowRect.yMin + ((ListEntryHeight - SmallIconSize) / 2) - 2,
                    SmallIconSize,
                    SmallIconSize
                );
                drawInfoCardButton(infoRect, item);

                toggleRect.xMin += SmallIconSize;
            }

            Widgets.DefIcon(
                new Rect(toggleRect.xMin, toggleRect.yMin, ListEntryHeight, ListEntryHeight),
                item
            );
            toggleRect.xMin += ListEntryHeight;

            var allowed = isAllowed(item);

            // Drawn (and hit-tested) before the toggle itself: DrawToggle's own ButtonInvisible
            // covers the full toggleRect, not just its checkbox icon, so an extra icon drawn
            // afterwards would visually sit on top but never actually receive clicks - the
            // toggle's invisible button already consumes the event first. Consuming the click
            // here first (only when actually over the extra icon's own, smaller rect) lets it
            // take priority without changing the toggle's clickable area for every other pixel
            // of the row.
            var labelXMax =
                drawExtraIcons?.Invoke(toggleRect, item, allowed) ?? float.PositiveInfinity;

            var fullLabel = label(item);
            var labelWidth =
                ToggleLabelRect(toggleRect, SmallIconSize, Margin, false, labelXMax).width - Margin;
            string shownLabel;
            using (GUIScope.Font(GameFont.Small))
            {
                shownLabel = fullLabel.Truncate(labelWidth);
            }

            var rowTooltip = tooltip(item);
            void Toggle()
            {
                setAllowed(item, !isAllowed(item));
            }
            DrawToggleCore(
                toggleRect,
                shownLabel,
                rowTooltip,
                allowed,
                !allowed,
                Toggle,
                Toggle,
                false,
                SmallIconSize,
                Margin,
                false,
                labelXMax
            );
            if (shownLabel != fullLabel && rowTooltip.text != fullLabel)
            {
                TooltipHandler.TipRegion(toggleRect, fullLabel);
            }

            rowRect.y += ListEntryHeight;
        }

        search?.noResultsMatched = !anyListed;

        return rowRect.yMin - start.y;
    }

    /// <summary>
    /// Returns the items whose <paramref name="label"/> matches <paramref name="filter"/>, or all
    /// of them when the filter is inactive.
    /// </summary>
    internal static IEnumerable<T> FilterBySearch<T>(
        IEnumerable<T> items,
        QuickSearchFilter filter,
        Func<T, string> label
    ) => filter.Active ? items.Where(item => filter.Matches(label(item))) : items;

    /// <summary>
    /// Builds a grid of <see cref="Rect"/>s laid out from <paramref name="pos"/>, with column
    /// widths and row heights taken from <paramref name="widths"/> and <paramref name="heights"/>
    /// respectively. Used to lay out small fixed-size tables (e.g. a gender/age-class grid of
    /// selectors or count fields) without repeating the same running-sum rect math at each call
    /// site.
    /// </summary>
    /// <param name="pos">The top-left position to start the grid at.</param>
    /// <param name="widths">The width of each column, in order.</param>
    /// <param name="heights">The height of each row, in order.</param>
    /// <param name="columnMargin">Subtracted from each column's width, to leave a gap between columns.</param>
    /// <returns>
    /// A <c>[row, column]</c>-indexed array of rects, <c>heights.Length</c> rows by
    /// <c>widths.Length</c> columns.
    /// </returns>
#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional
    public static Rect[,] BuildGridRects(
        Vector2 pos,
        float[] widths,
        float[] heights,
        float columnMargin = 0f
    )
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(heights);

        var rects = new Rect[heights.Length, widths.Length];
        var y = pos.y;
        for (var row = 0; row < heights.Length; row++)
        {
            var x = pos.x;
            for (var col = 0; col < widths.Length; col++)
            {
                rects[row, col] = new Rect(x, y, widths[col] - columnMargin, heights[row]);
                x += widths[col];
            }
            y += heights[row];
        }
        return rects;
    }
#pragma warning restore CA1814 // Prefer jagged arrays over multidimensional

    /// <summary>
    /// Draws a single boundary-gated reordering button (move up/down/top/bottom, etc.):
    /// nothing is drawn and <paramref name="onClick"/> is not invoked when
    /// <paramref name="atBoundary"/> is <see langword="true"/> (e.g. the item is already at the
    /// top of the list, so there's nothing to move it up to).
    /// </summary>
    /// <param name="rect">The rectangle in which to draw the button.</param>
    /// <param name="icon">The icon to draw on the button.</param>
    /// <param name="tooltip">The tooltip to display when hovering over the button.</param>
    /// <param name="atBoundary">Whether the item this button reorders is already at the
    /// boundary this button would move it towards.</param>
    /// <param name="onClick">Invoked when the button is clicked.</param>
    /// <returns><see langword="true"/> if the button was drawn and clicked.</returns>
    public static bool DrawReorderButton(
        Rect rect,
        Texture2D icon,
        TipSignal tooltip,
        bool atBoundary,
        Action onClick
    )
    {
        ArgumentNullException.ThrowIfNull(onClick);
        if (atBoundary)
        {
            return false;
        }

        TooltipHandler.TipRegion(rect, tooltip);
        if (!Widgets.ButtonImage(rect, icon))
        {
            return false;
        }

        onClick();
        return true;
    }

    private static readonly List<IntVec3> _tmpHomeCells = [];

    /// <summary>
    /// Gets the base center position for the specified map, using the manager station if available,
    /// otherwise the average of the home area or a sensible fallback position.
    /// </summary>
    /// <param name="map">The map to determine the base center for.</param>
    /// <returns>The calculated base center position as an IntVec3.</returns>
    public static IntVec3 GetBaseCenter(this Map map)
    {
        ArgumentNullException.ThrowIfNull(map);

        // we need to define a 'base' position to calculate distances.
        // Try to find a managerstation (in all non-debug cases this method will only fire if there
        // is such a station).
        var position = IntVec3.Zero;
        Building? managerStation = map
            .listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>()
            .FirstOrDefault();
        if (managerStation != null)
        {
            return managerStation.InteractionCell;
        }

        // otherwise, use the average of the home area. Not ideal, but it'll do.
        _tmpHomeCells.AddRange(map.areaManager.Get<Area_Home>().ActiveCells);
        using var _ = new DoOnDispose(_tmpHomeCells.Clear);
        if (_tmpHomeCells.Count > 0)
        {
            position = AverageCell(_tmpHomeCells);
            return FindNearestWalkableCell(position, cell => cell.Walkable(map));
        }
        else
        {
            // Just return the position of a pawn (or, if nobody is alive, the map center)
            return PawnPositionOrCenter(
                map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer),
                map.Center
            );
        }
    }

    /// <summary>
    /// The position of a random pawn in <paramref name="pawns"/>, or <paramref name="mapCenter"/>
    /// when the list is empty.
    /// </summary>
    internal static IntVec3 PawnPositionOrCenter(IReadOnlyList<Pawn> pawns, IntVec3 mapCenter) =>
        pawns.Count > 0 ? pawns[Rand.Range(0, pawns.Count)].Position : mapCenter;

    /// <summary>
    /// Finds the walkable cell closest to <paramref name="position"/> by scanning
    /// <see cref="GenRadial.RadialPattern"/>. Returns <paramref name="position"/> itself when it is
    /// walkable, and also when no cell in the pattern is.
    /// </summary>
    internal static IntVec3 FindNearestWalkableCell(IntVec3 position, Func<IntVec3, bool> walkable)
    {
        if (walkable(position))
        {
            return position;
        }

        for (var i = 0; i < GenRadial.RadialPattern.Length; i++)
        {
            var candidate = position + GenRadial.RadialPattern[i];
            if (walkable(candidate))
            {
                return candidate;
            }
        }

        return position;
    }

    /// <summary>
    /// Averages a set of cells by summing their coordinates and truncating-dividing by the
    /// count. Kept separate from <see cref="GetBaseCenter"/> so this arithmetic is
    /// unit-testable without a live <see cref="Map"/>.
    /// </summary>
    internal static IntVec3 AverageCell(IReadOnlyList<IntVec3> cells)
    {
        var position = IntVec3.Zero;
        for (var i = 0; i < cells.Count; i++)
        {
            position += cells[i];
        }

        position.x /= cells.Count;
        position.y /= cells.Count;
        position.z /= cells.Count;
        return position;
    }

    /// <summary>
    /// Returns the absolute value of the specified integer, safely handling <see cref="int.MinValue"/>.
    /// </summary>
    /// <param name="value">The integer value.</param>
    /// <returns>The absolute value of <paramref name="value"/>, or <see cref="int.MaxValue"/> if <paramref name="value"/> is <see cref="int.MinValue"/>.</returns>
    public static int SafeAbs(int value) =>
        value >= 0 ? value
        : value == int.MinValue ? int.MaxValue
        : -value;

    /// <summary>
    /// Multiplies <paramref name="value"/> by the sign <paramref name="sign"/> (1 or -1),
    /// saturating at <see cref="int.MaxValue"/> when negating <see cref="int.MinValue"/>.
    /// </summary>
    internal static int ApplySign(int value, int sign) =>
        sign >= 0 ? value
        : value == int.MinValue ? int.MaxValue
        : -value;

    /// <summary>
    /// Truncates <paramref name="value"/> to an integer, saturating at the limits of
    /// <see cref="int"/>. NaN becomes 0. A plain cast of an out-of-range value gives
    /// <see cref="int.MinValue"/> on RimWorld 1.6 and earlier, whatever the value's sign.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The truncated value, saturated to the range of <see cref="int"/>.</returns>
    public static int SaturatingToInt(double value) =>
        double.IsNaN(value) ? 0
        : value >= int.MaxValue ? int.MaxValue
        : value <= int.MinValue ? int.MinValue
        : (int)value;

    /// <summary>
    /// Sums a sequence of integers, saturating at <see cref="int.MaxValue"/> or <see cref="int.MinValue"/> if the sum exceeds the range of <see cref="int"/>.
    /// </summary>
    /// <param name="values">The sequence of integer values to sum.</param>
    /// <returns>The sum of the values, saturated to the range of <see cref="int"/>.</returns>
    public static int SaturatingIntSum(IEnumerable<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        long sum = 0;
        foreach (var v in values)
        {
            sum += v;
            if (sum > int.MaxValue)
            {
                return int.MaxValue;
            }
            if (sum < int.MinValue)
            {
                return int.MinValue;
            }
        }
        return (int)sum;
    }

    internal static string FormatInts(IEnumerable<int> values) =>
        string.Join(":", values.Select(i => i.ToString(CultureInfo.InvariantCulture)));

    internal static int[] ParseInts(string? text) =>
        text is null or ""
            ? []
            : [.. text.Split(':').Select(v => int.Parse(v, CultureInfo.InvariantCulture))];

    internal static string FormatIntTuples(IEnumerable<(int, int)> values) =>
        string.Join(
            ":",
            values.Select(v =>
                $"{v.Item1.ToString(CultureInfo.InvariantCulture)},{v.Item2.ToString(CultureInfo.InvariantCulture)}"
            )
        );

    internal static (int, int)[] ParseIntTuples(string? text) =>
        text is null or ""
            ? []
            :
            [
                .. text.Split(':')
                    .Select(v =>
                    {
                        var parts = v.Split(',');
                        return (
                            int.Parse(parts[0], CultureInfo.InvariantCulture),
                            int.Parse(parts[1], CultureInfo.InvariantCulture)
                        );
                    }),
            ];

    internal static void Scribe_IntArray(ref CircularBuffer<int> values, string label)
    {
        var capacity = 0;
        string? text = null;
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            capacity = values.Capacity;
            text = FormatInts(values);
        }

        Scribe_Values.Look(ref capacity, $"{label}Capacity", History.EntriesPerInterval);
        Scribe_Values.Look(ref text, label);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            values = new CircularBuffer<int>(capacity, ParseInts(text));
        }
    }

    internal static void Scribe_IntTupleArray(ref CircularBuffer<(int, int)> values, string label)
    {
        var capacity = 0;
        string? text = null;
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            capacity = values.Capacity;
            text = FormatIntTuples(values);
        }

        Scribe_Values.Look(ref capacity, $"{label}Capacity", History.EntriesPerInterval);
        Scribe_Values.Look(ref text, label);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            values = new CircularBuffer<(int, int)>(capacity, ParseIntTuples(text));
        }
    }

    /// <summary>
    /// Serializes and deserializes a list of <see cref="Designation"/> objects for the specified map,
    /// ensuring only valid designations are kept and updating references after loading.
    /// </summary>
    /// <param name="designations">The list of designations to be scribed.</param>
    /// <param name="map">The map associated with the designations.</param>
    public static void Scribe_Designations(ref List<Designation> designations, Map map)
    {
        ArgumentNullException.ThrowIfNull(designations);
        ArgumentNullException.ThrowIfNull(map);

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            for (var i = designations.Count - 1; i >= 0; i--)
            {
                var item = designations[i];
                if (!map.designationManager.AllDesignations.Contains(item))
                {
                    designations.RemoveAt(i);
                }
            }
        }

        Scribe_Collections.Look(ref designations, "designations", LookMode.Deep);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            for (var i = 0; i < designations.Count; i++)
            {
                var loaded = designations[i];
                designations[i] = FindGameDesignation(loaded.target, loaded.def, map) ?? loaded;
            }
        }
    }

    /// <summary>
    /// Determines whether a designation is still in the game. Deleting one that isn't logs a
    /// warning.
    /// </summary>
    /// <param name="designation">The designation to check.</param>
    /// <returns>True if the designation has been added to a map and not removed since.</returns>
    public static bool IsInGame(this Designation designation)
    {
        ArgumentNullException.ThrowIfNull(designation);

        return designation.designationManager is { map: { } map }
            && FindGameDesignation(designation.target, designation.def, map) == designation;
    }

    /// <summary>
    /// Finds the game's own instance of a designation, such as one a job saved the target and def of.
    /// The def's target type decides the lookup, since a designation the game indexes by cell can
    /// still target a thing.
    /// </summary>
    /// <param name="target">What is designated.</param>
    /// <param name="def">The designation's def. Nothing is found if it is null.</param>
    /// <param name="map">The map the designation is on.</param>
    /// <returns>The designation, or null if there is none.</returns>
    public static Designation? FindGameDesignation(
        LocalTargetInfo target,
        DesignationDef? def,
        Map map
    )
    {
        ArgumentNullException.ThrowIfNull(map);

        return def?.targetType switch
        {
            TargetType.Thing when target.HasThing => map.designationManager.DesignationOn(
                target.Thing,
                def
            ),
            TargetType.Cell when target.Cell.InBounds(map) => map.designationManager.DesignationAt(
                target.Cell,
                def
            ),
            _ => null,
        };
    }

    /// <summary>
    /// Determines whether a position is within a job's area-of-operation restriction, optionally inverted.
    /// </summary>
    /// <param name="hasArea">Whether an area restriction is set at all.</param>
    /// <param name="areaContainsPosition">Whether the restricted area contains the position in question.</param>
    /// <param name="invert">When true, the restriction is inverted: the position must be outside the area instead of inside it.</param>
    internal static bool IsInAllowedArea(bool hasArea, bool areaContainsPosition, bool invert) =>
        !hasArea || (areaContainsPosition != invert);

    /// <summary>
    /// Determines whether a position is within a job's area-of-operation restriction, optionally inverted.
    /// </summary>
    /// <param name="area">The area restriction, or <see langword="null"/> if unrestricted.</param>
    /// <param name="position">The position to check.</param>
    /// <param name="invert">When true, the restriction is inverted: the position must be outside the area instead of inside it.</param>
    public static bool IsInAllowedArea(Area? area, IntVec3 position, bool invert) =>
        IsInAllowedArea(area != null, area?.ActiveCells.Contains(position) ?? false, invert);

    /// <summary>
    /// Serializes and deserializes an <see cref="Area"/> reference by its label using the provided <see cref="AreaManager"/>.
    /// </summary>
    /// <param name="area">The area reference to be scribed.</param>
    /// <param name="tmpAreaLabel">A temporary string to hold the area's label during serialization.</param>
    /// <param name="label">The label used for scribing.</param>
    /// <param name="areaManager">The <see cref="AreaManager"/> used to resolve the area by label during deserialization.</param>
    public static void Scribe_AreaByLabel(
        ref Area? area,
        ref string? tmpAreaLabel,
        string label,
        AreaManager areaManager
    )
    {
        ArgumentNullException.ThrowIfNull(areaManager);

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            tmpAreaLabel = area?.Label;
        }

        ColonyManagerReduxMod.Instance.LogDebug(
            $"Scribed '{label}' with area label: '{tmpAreaLabel}' before with {Scribe.mode}"
        );
        Scribe_Values.Look(ref tmpAreaLabel, label);
        ColonyManagerReduxMod.Instance.LogDebug(
            $"Scribed '{label}' with area label: '{tmpAreaLabel}' after with {Scribe.mode}"
        );

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            ColonyManagerReduxMod.Instance.LogDebug(
                $"Attempting to load '{label}' by its area label: '{tmpAreaLabel}' from the areaManager"
            );
            area = areaManager.GetLabeled(tmpAreaLabel);
            tmpAreaLabel = null;
        }
    }

    /// <summary>
    /// Serializes and deserializes a set of <see cref="Area"/> references by their labels using the provided <see cref="AreaManager"/>.
    /// </summary>
    /// <param name="areas">The set of areas to be scribed.</param>
    /// <param name="tmpAreaLabels">A temporary list to hold the area labels during serialization.</param>
    /// <param name="label">The label used for scribing.</param>
    /// <param name="areaManager">The <see cref="AreaManager"/> used to resolve areas by label during deserialization.</param>
    public static void Scribe_AreasByLabel(
        ref HashSet<Area> areas,
        ref List<string>? tmpAreaLabels,
        string label,
        AreaManager areaManager
    )
    {
        ArgumentNullException.ThrowIfNull(areaManager);

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            tmpAreaLabels = areas?.Select(a => a.Label).ToList();
        }
        ColonyManagerReduxMod.Instance.LogDebug(
            $"Scribed '{label}' with area labels: '{string.Join(", ", tmpAreaLabels ?? [])}' before with {Scribe.mode}"
        );
        Scribe_Collections.Look(ref tmpAreaLabels, label, LookMode.Value);
        ColonyManagerReduxMod.Instance.LogDebug(
            $"Scribed '{label}' with area labels: '{string.Join(", ", tmpAreaLabels ?? [])}' after with {Scribe.mode}"
        );

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            ColonyManagerReduxMod.Instance.LogDebug(
                $"Attempting to load '{label}' by its area labels: '{string.Join(", ", tmpAreaLabels ?? [])}' from the areaManager"
            );
            areas = tmpAreaLabels?.Select(areaManager.GetLabeled).OfType<Area>().ToHashSet() ?? [];
            tmpAreaLabels = null;
        }
    }

    /// <summary>
    /// Saves and loads a set of defs a job allows. While loading, defs that aren't loaded, such as
    /// those of a mod that is no longer active, are left out of the set with one warning that names
    /// the job and the defs.
    /// </summary>
    /// <typeparam name="T">The type of the defs.</typeparam>
    /// <param name="defs">The set of defs to be scribed.</param>
    /// <param name="label">The label used for scribing.</param>
    /// <param name="job">The job the set belongs to, whose own data has been scribed already.</param>
    public static void Scribe_AllowedDefs<T>(ref HashSet<T> defs, string label, ManagerJob job)
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(job);

        ScribeMissingUtility.LookLoadedDefs(
            ref defs,
            label,
            missing =>
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"Job {job.GetUniqueLoadID()} no longer allows {string.Join(", ", missing)} "
                        + $"({label}), no longer loaded."
                )
        );
    }

    /// <summary>
    /// Saves and loads the values a job has for some defs, such as amounts per item. While loading,
    /// the values of defs that aren't loaded, such as those of a mod that is no longer active, are
    /// left out with one warning that names the job and the defs.
    /// </summary>
    /// <typeparam name="TDef">The type of the defs.</typeparam>
    /// <typeparam name="TValue">The type of the values, which are saved by value.</typeparam>
    /// <param name="values">The values to be scribed.</param>
    /// <param name="label">The label used for scribing.</param>
    /// <param name="job">The job the values belong to, whose own data has been scribed already.</param>
    public static void Scribe_ValuesByDef<TDef, TValue>(
        ref Dictionary<TDef, TValue> values,
        string label,
        ManagerJob job
    )
        where TDef : Def
    {
        ArgumentNullException.ThrowIfNull(job);

        List<string> missing = [];
        if (
            Scribe.mode == LoadSaveMode.LoadingVars
            && Scribe.loader.curXmlParent?[label] is { } node
            && node["keys"] is { } keysNode
            && node["values"] is { } valuesNode
        )
        {
            var savedKeys = keysNode.ChildNodes.OfType<XmlElement>().ToList();
            var savedValues = valuesNode.ChildNodes.OfType<XmlElement>().ToList();
            for (var i = 0; i < Math.Min(savedKeys.Count, savedValues.Count); i++)
            {
                if (ScribeMissingUtility.IsMissingDef<TDef>(savedKeys[i]))
                {
                    missing.Add(savedKeys[i].InnerText);
                    _ = keysNode.RemoveChild(savedKeys[i]);
                    _ = valuesNode.RemoveChild(savedValues[i]);
                }
            }
        }

        Scribe_Collections.Look(ref values, label, LookMode.Def, LookMode.Value);

        if (missing.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Job {job.GetUniqueLoadID()} no longer has values for "
                    + $"{string.Join(", ", missing)} ({label}), no longer loaded."
            );
        }
    }

    /// <summary>
    /// Saves and loads a def a job refers to. While loading, a def that isn't loaded, such as one
    /// of a mod that is no longer active, is loaded as null without an error.
    /// </summary>
    /// <typeparam name="T">The type of the def.</typeparam>
    /// <param name="def">The def to be scribed.</param>
    /// <param name="label">The label used for scribing.</param>
    /// <returns>
    /// The saved name of the def if it isn't loaded; null otherwise, or if no def was saved.
    /// </returns>
    public static string? Scribe_DefOrMissingName<T>(ref T? def, string label)
        where T : Def, new()
    {
        string? missing = null;
        if (
            Scribe.mode == LoadSaveMode.LoadingVars
            && Scribe.loader.curXmlParent?[label] is { } node
            && ScribeMissingUtility.IsMissingDef<T>(node)
        )
        {
            // Scribe saves a null def as "null", which names no def.
            missing = node.InnerText == "null" ? null : node.InnerText;
            _ = Scribe.loader.curXmlParent.RemoveChild(node);
        }

        Scribe_Defs.Look(ref def, label);
        return missing;
    }

    /// <summary>
    /// Determines whether the specified pawn is incapable of performing all tasks in the given work type.
    /// </summary>
    /// <param name="pawn">The pawn to check.</param>
    /// <param name="work">The work type definition to check against.</param>
    /// <returns>True if the pawn is incapable of all work givers in the work type; otherwise, false.</returns>
    // PawnColumnWorker_WorkPriority.IsIncapableOfWholeWorkType, but static
    public static bool IsIncapableOfWholeWorkType(this Pawn pawn, WorkTypeDef work)
    {
        ArgumentNullException.ThrowIfNull(pawn);
        ArgumentNullException.ThrowIfNull(work);

        for (var i = 0; i < work.workGiversByPriority.Count; i++)
        {
            var flag = true;
            for (var j = 0; j < work.workGiversByPriority[i].requiredCapacities.Count; j++)
            {
                var capacity = work.workGiversByPriority[i].requiredCapacities[j];
                if (!pawn.health.capacities.CapableOf(capacity))
                {
                    flag = false;
                    break;
                }
            }
            if (flag)
            {
                return false;
            }
        }
        return true;
    }

    internal static bool IsLikelyAnonymous(Delegate delegat)
    {
        var method = delegat.Method;
        var declaringType = method.DeclaringType;

        // Lambdas and local functions usually have generated names containing things like:
        // "<>c__DisplayClass", "<>c", "<SomeMethodName>b__..."
#if v1_5
        return method.Name.Contains('<')
#else
        return method.Name.Contains('<', StringComparison.Ordinal)
#endif
            || (
                declaringType != null
                && declaringType
                    .GetCustomAttributes(typeof(CompilerGeneratedAttribute), false)
                    .Length != 0
            );
    }

    // Delegate.GetHashCode() on CoreCLR (1.7) ignores the method, so delegates to different
    // methods on the same target all hash the same.
    internal static int GetDelegateId(Delegate delegat) =>
        unchecked(
            (delegat.Method.GetHashCode() * 397)
            ^ (delegat.Target is { } target ? RuntimeHelpers.GetHashCode(target) : 0)
        );
}
