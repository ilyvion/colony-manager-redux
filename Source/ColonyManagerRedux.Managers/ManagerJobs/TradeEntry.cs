// TradeEntry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// A single row in one of a <see cref="ManagerJob_Trading"/>'s sell or buy entry lists: targets
/// either a specific <see cref="ThingDef"/> or a whole <see cref="ThingCategoryDef"/> (never
/// both), with the count to sell down to or buy up to.
/// </summary>
[HotSwappable]
public sealed class TradeEntry : IExposable
{
    private ThingDef? _thing;
    private ThingCategoryDef? _category;
    private TradeDirection _direction;
    private int _count;

    /// <summary>
    /// The specific <see cref="ThingDef"/> this entry targets, or <see langword="null"/> if it
    /// targets a <see cref="Category"/> instead.
    /// </summary>
    public ThingDef? Thing
    {
        get => _thing;
        set => _thing = value;
    }

    /// <summary>
    /// The <see cref="ThingCategoryDef"/> this entry targets, or <see langword="null"/> if it
    /// targets a specific <see cref="Thing"/> instead.
    /// </summary>
    public ThingCategoryDef? Category
    {
        get => _category;
        set => _category = value;
    }

    /// <summary>Whether this entry sells or buys its items.</summary>
    public TradeDirection Direction
    {
        get => _direction;
        set => _direction = value;
    }

    /// <summary>
    /// For a sell entry, "sell the surplus down to this count" - once colony stock exceeds this,
    /// the surplus is offered for sale. For a buy entry, "buy so the stock goes up to this count"
    /// - once colony stock drops below this, the shortfall is bought.
    /// </summary>
    public int Count
    {
        get => _count;
        set => _count = value;
    }

    /// <summary>
    /// The quality/hit points ranges of the items that count toward <see cref="Count"/> and get
    /// traded.
    /// </summary>
    public TradeItemFilter Filter { get; set; } = TradeItemFilter.All;

    /// <summary>Whether this entry covers its target's items with quality, without it, or both.</summary>
    public PresenceFilter QualityPresence { get; set; }

    /// <summary>
    /// Whether this entry covers its target's items with hit points, without them, or both.
    /// </summary>
    public PresenceFilter HitPointsPresence { get; set; }

    /// <summary>
    /// Whether a buy entry counts items the colony owns but can't sell (see
    /// <see cref="IsUnsellableItem"/>) toward <see cref="Count"/>. Sell entries never count them.
    /// </summary>
    public bool CountUnsellable { get; set; } = true;

    private string? _missingThingName;
    private string? _missingCategoryName;

    /// <summary>
    /// The saved def name of the <see cref="Thing"/> or <see cref="Category"/> this entry was
    /// loaded with, if that def isn't loaded. It is saved again, so the entry gets its target back
    /// once the def is loaded.
    /// </summary>
    internal string? MissingTargetName =>
        Thing == null && Category == null ? _missingThingName ?? _missingCategoryName : null;

    /// <summary>
    /// Gets a label describing this entry's target, for use in the tab UI. A target that isn't
    /// loaded is described by its def name.
    /// </summary>
    public string Label =>
        MissingTargetName is not { } missingName ? LabelFor(Thing, Category)
        : _missingThingName != null ? missingName
        : LanguageData.Trading.CategoryLabel(missingName);

    /// <summary>
    /// Gets the label for a trade target: a thing's name, or a category's full path prefixed to
    /// mark it as a category.
    /// </summary>
    public static string LabelFor(ThingDef? thing, ThingCategoryDef? category) =>
        thing?.LabelCap.Resolve()
        ?? (category != null ? LanguageData.Trading.CategoryLabel(CategoryPath(category)) : "?");

    /// <summary>
    /// Gets a category's names from the top-most category down to itself, separated by ' > '.
    /// </summary>
    public static string CategoryPath(ThingCategoryDef category)
    {
        var parts = new List<string>();
        for (
            var current = category;
            current != null && current != ThingCategoryDefOf.Root;
            current = current.parent
        )
        {
            parts.Add(current.LabelCap.Resolve());
        }
        parts.Reverse();
        return string.Join(" > ", parts);
    }

    /// <summary>
    /// Gets whether exactly one of <see cref="Thing"/>/<see cref="Category"/> is set - a
    /// freshly-created entry that hasn't been assigned a target yet is not valid.
    /// </summary>
    public bool HasTarget => (Thing != null) ^ (Category != null);

    /// <summary>For scribing only.</summary>
    public TradeEntry() { }

    /// <summary>Creates an entry targeting a specific <see cref="ThingDef"/>.</summary>
    public TradeEntry(ThingDef thing, TradeDirection direction)
    {
        _thing = thing;
        _direction = direction;
    }

    /// <summary>Creates an entry targeting a whole <see cref="ThingCategoryDef"/>.</summary>
    public TradeEntry(ThingCategoryDef category, TradeDirection direction)
    {
        _category = category;
        _direction = direction;
    }

    /// <summary>Creates an entry with the same target, direction, count and filters as this one.</summary>
    public TradeEntry Copy() =>
        new()
        {
            _thing = _thing,
            _category = _category,
            _missingThingName = _missingThingName,
            _missingCategoryName = _missingCategoryName,
            _direction = _direction,
            _count = _count,
            Filter = Filter,
            QualityPresence = QualityPresence,
            HitPointsPresence = HitPointsPresence,
            CountUnsellable = CountUnsellable,
        };

    /// <summary>
    /// Whether this entry and <paramref name="other"/> target the same thing or category, which
    /// doesn't have to be loaded.
    /// </summary>
    public bool SharesTargetWith(TradeEntry other) =>
        other != null
        && (
            HasTarget
                ? Thing == other.Thing && Category == other.Category
                : MissingTargetName != null
                    && other.MissingTargetName != null
                    && _missingThingName == other._missingThingName
                    && _missingCategoryName == other._missingCategoryName
        );

    /// <summary>
    /// Whether <paramref name="def"/> is the silver trades are paid with, which no entry covers.
    /// </summary>
    internal static bool IsCurrency(ThingDef def) => def == ThingDefOf.Silver;

    private IEnumerable<ThingDef> TargetThingDefs =>
        (Thing != null ? [Thing] : Category?.DescendantThingDefs ?? []).Where(d => !IsCurrency(d));

    /// <summary>
    /// Gets every concrete <see cref="ThingDef"/> this entry resolves to: itself for a
    /// Thing-entry, or every descendant thing def for a Category-entry, limited to the items
    /// <see cref="QualityPresence"/> and <see cref="HitPointsPresence"/> cover. Never includes
    /// silver (see <see cref="IsCurrency"/>).
    /// </summary>
    public IEnumerable<ThingDef> ResolvedThingDefs
    {
        get
        {
            var allowed = AllowedTraits;
            return allowed == AllTraits
                ? TargetThingDefs
                : TargetThingDefs.Where(d => (TraitsOf(d) & allowed) != 0);
        }
    }

    /// <inheritdoc/>
    public void ExposeData()
    {
        var isTargetMissing = MissingTargetName != null;
        LookTarget(ref _thing, ref _missingThingName, "thing", isTargetMissing);
        LookTarget(ref _category, ref _missingCategoryName, "category", isTargetMissing);
        Scribe_Values.Look(ref _direction, "direction");
        Scribe_Values.Look(ref _count, "count");
        var qualities = Filter.Qualities;
        var hitPointsPercents = Filter.HitPointsPercents;
        Scribe_Values.Look(ref qualities, "qualities", QualityRange.All);
        Scribe_Values.Look(ref hitPointsPercents, "hitPointsPercents", FloatRange.ZeroToOne);
        Filter = new(qualities, hitPointsPercents);
        var qualityPresence = QualityPresence;
        var hitPointsPresence = HitPointsPresence;
        Scribe_Values.Look(ref qualityPresence, "qualityPresence", PresenceFilter.Any);
        Scribe_Values.Look(ref hitPointsPresence, "hitPointsPresence", PresenceFilter.Any);
        QualityPresence = qualityPresence;
        HitPointsPresence = hitPointsPresence;
        var countUnsellable = CountUnsellable;
        Scribe_Values.Look(ref countUnsellable, "countUnsellable", true);
        CountUnsellable = countUnsellable;
    }

    private static void LookTarget<T>(
        ref T? def,
        ref string? missingName,
        string label,
        bool isTargetMissing
    )
        where T : Def, new()
    {
        if (Scribe.mode == LoadSaveMode.Saving && isTargetMissing && missingName != null)
        {
            // Saved the way the def would be.
            Scribe_Values.Look(ref missingName, label);
            return;
        }
        missingName = ScribeMissingUtility.LookDefOrMissingName(ref def, label) ?? missingName;
    }

    /// <summary>
    /// Whether the game refuses to let <paramref name="thing"/> (or its inner thing, if minified)
    /// be sold because of its condition: it's rotten, apparel worn by a corpse, or biocoded. Must
    /// match the item checks in <see cref="TradeUtility.PlayerSellableNow"/>.
    /// </summary>
    internal static bool IsUnsellableItem(Thing thing)
    {
        var inner = thing.GetInnerIfMinified();
        return inner.IsNotFresh()
            || inner is Apparel { WornByCorpse: true }
            || CompBiocodable.IsBiocoded(inner);
    }

    /// <summary>
    /// Whether items of <paramref name="def"/> can become unsellable (see
    /// <see cref="IsUnsellableItem"/>).
    /// </summary>
    internal static bool CanBecomeUnsellable(ThingDef def) =>
        def.IsApparel
        || def.comps.Any(c =>
            typeof(CompRottable).IsAssignableFrom(c.compClass)
            || typeof(CompBiocodable).IsAssignableFrom(c.compClass)
        );

    private static readonly Dictionary<Def, bool> CanBecomeUnsellableCache = [];

    /// <summary>
    /// Whether the tab offers <see cref="CountUnsellable"/> for this entry: it buys, and its
    /// target holds items that can become unsellable. Cached per target since defs don't change
    /// once loaded.
    /// </summary>
    internal bool CanChooseCountUnsellable
    {
        get
        {
            var key = (Def?)Thing ?? Category;
            if (Direction != TradeDirection.Buy || key == null)
            {
                return false;
            }
            if (!CanBecomeUnsellableCache.TryGetValue(key, out var result))
            {
                result = TargetThingDefs.Any(CanBecomeUnsellable);
                CanBecomeUnsellableCache[key] = result;
            }
            return result;
        }
    }

    /// <summary>
    /// Which combinations of quality and hit points the items of a def or category have.
    /// </summary>
    [Flags]
    internal enum ItemTraits
    {
        None = 0,
        Neither = 1,
        QualityOnly = 2,
        HitPointsOnly = 4,
        QualityAndHitPoints = 8,
    }

    internal const ItemTraits AllTraits =
        ItemTraits.Neither
        | ItemTraits.QualityOnly
        | ItemTraits.HitPointsOnly
        | ItemTraits.QualityAndHitPoints;

    internal const ItemTraits WithQuality = ItemTraits.QualityOnly | ItemTraits.QualityAndHitPoints;
    internal const ItemTraits WithHitPoints =
        ItemTraits.HitPointsOnly | ItemTraits.QualityAndHitPoints;

    /// <summary>
    /// Gets the quality/hit points combinations of the items that <paramref name="quality"/> and
    /// <paramref name="hitPoints"/> cover.
    /// </summary>
    internal static ItemTraits AllowedTraitsFor(PresenceFilter quality, PresenceFilter hitPoints) =>
        AllowedTraitsFor(quality, WithQuality) & AllowedTraitsFor(hitPoints, WithHitPoints);

    private static ItemTraits AllowedTraitsFor(PresenceFilter presence, ItemTraits with) =>
        presence switch
        {
            PresenceFilter.OnlyWith => with,
            PresenceFilter.OnlyWithout => AllTraits & ~with,
            PresenceFilter.Any or _ => AllTraits,
        };

    internal ItemTraits AllowedTraits => AllowedTraitsFor(QualityPresence, HitPointsPresence);

    private static readonly Dictionary<Def, ItemTraits> TraitsCache = [];

    /// <summary>Gets the quality/hit points combination of <paramref name="def"/>'s items.</summary>
    internal static ItemTraits TraitsOf(ThingDef def) =>
        (def.HasComp<CompQuality>(), def.useHitPoints) switch
        {
            (true, true) => ItemTraits.QualityAndHitPoints,
            (true, false) => ItemTraits.QualityOnly,
            (false, true) => ItemTraits.HitPointsOnly,
            (false, false) => ItemTraits.Neither,
        };

    /// <summary>
    /// Gets every quality/hit points combination among <paramref name="defs"/>' items.
    /// </summary>
    internal static ItemTraits TraitsOf(IEnumerable<ThingDef> defs) =>
        defs.Aggregate(ItemTraits.None, (traits, def) => traits | TraitsOf(def));

    /// <summary>
    /// Gets every quality/hit points combination among the items this entry's target holds,
    /// cached per target since defs don't change once loaded.
    /// </summary>
    internal ItemTraits TargetTraits
    {
        get
        {
            var key = (Def?)Thing ?? Category;
            if (key == null)
            {
                return ItemTraits.None;
            }
            if (!TraitsCache.TryGetValue(key, out var traits))
            {
                traits = TraitsOf(TargetThingDefs);
                TraitsCache[key] = traits;
            }
            return traits;
        }
    }

    /// <summary>Gets every quality/hit points combination among the items this entry covers.</summary>
    internal ItemTraits Traits => TargetTraits & AllowedTraits;

    /// <summary>Whether any item this entry covers has a quality.</summary>
    public bool SupportsQuality => (Traits & WithQuality) != 0;

    /// <summary>Whether any item this entry covers has hit points.</summary>
    public bool SupportsHitPoints => (Traits & WithHitPoints) != 0;

    /// <summary>
    /// Whether this entry's target holds items both with and without a quality, or
    /// <see cref="QualityPresence"/> is already set, so the tab offers to choose between them.
    /// </summary>
    public bool CanChooseQualityPresence =>
        QualityPresence != PresenceFilter.Any || HoldsItemsWithAndWithout(WithQuality);

    /// <summary>
    /// Whether this entry's target holds items both with and without hit points, or
    /// <see cref="HitPointsPresence"/> is already set, so the tab offers to choose between them.
    /// </summary>
    public bool CanChooseHitPointsPresence =>
        HitPointsPresence != PresenceFilter.Any || HoldsItemsWithAndWithout(WithHitPoints);

    private bool HoldsItemsWithAndWithout(ItemTraits with) =>
        (TargetTraits & with) != 0 && (TargetTraits & AllTraits & ~with) != 0;

    /// <summary>
    /// Gets the quality/hit points combinations among <paramref name="traits"/> whose items could
    /// pass both <paramref name="first"/> and <paramref name="second"/>.
    /// </summary>
    internal static ItemTraits OverlappingTraits(
        ItemTraits traits,
        TradeItemFilter first,
        TradeItemFilter second
    )
    {
        var overlapping = traits & ItemTraits.Neither;
        if (
            (traits & ItemTraits.QualityOnly) != 0
            && first.Overlaps(second, hasQuality: true, useHitPoints: false)
        )
        {
            overlapping |= ItemTraits.QualityOnly;
        }
        if (
            (traits & ItemTraits.HitPointsOnly) != 0
            && first.Overlaps(second, hasQuality: false, useHitPoints: true)
        )
        {
            overlapping |= ItemTraits.HitPointsOnly;
        }
        if (
            (traits & ItemTraits.QualityAndHitPoints) != 0
            && first.Overlaps(second, hasQuality: true, useHitPoints: true)
        )
        {
            overlapping |= ItemTraits.QualityAndHitPoints;
        }
        return overlapping;
    }

    /// <summary>
    /// Whether an item with any of <paramref name="traits"/>' quality/hit points combinations
    /// could pass both <paramref name="sellFilter"/> and <paramref name="buyFilter"/>.
    /// </summary>
    internal static bool FiltersOverlap(
        ItemTraits traits,
        TradeItemFilter sellFilter,
        TradeItemFilter buyFilter
    ) => OverlappingTraits(traits, sellFilter, buyFilter) != ItemTraits.None;

    /// <summary>
    /// Whether <paramref name="other"/>, an entry trading the other way for the same target,
    /// wants to buy back items this entry sells, or the other way around: the sell entry's count
    /// is lower than the buy entry's and some item can pass both of their filters.
    /// </summary>
    internal bool ConflictsWith(TradeEntry other)
    {
        if (other == this || other.Direction == Direction || !SharesTargetWith(other))
        {
            return false;
        }
        var (sell, buy) = Direction == TradeDirection.Sell ? (this, other) : (other, this);
        return !IsValidThreshold(sell.Count, buy.Count)
            && FiltersOverlap(Traits & other.Traits, sell.Filter, buy.Filter);
    }

    /// <summary>
    /// Gets the entries in <paramref name="entries"/> that conflict with this one (see
    /// <see cref="ConflictsWith"/>).
    /// </summary>
    public IEnumerable<TradeEntry> ConflictingEntriesAmong(IEnumerable<TradeEntry> entries) =>
        entries.Where(ConflictsWith);

    /// <summary>
    /// Determines whether <paramref name="sellOverCount"/>/<paramref name="buyUnderCount"/> is a
    /// valid combination - when both are set, sell-over may not be lower than buy-under (that
    /// would mean simultaneously wanting to sell surplus down to below the point we'd also want
    /// to buy back up to).
    /// </summary>
    internal static bool IsValidThreshold(int? sellOverCount, int? buyUnderCount) =>
        sellOverCount is not int sellOver
        || buyUnderCount is not int buyUnder
        || sellOver >= buyUnder;

    /// <summary>
    /// Finds every (Thing-entry, Category-entry) pair in <paramref name="entries"/> where the
    /// Thing-entry's target is a descendant of the Category-entry's target - a non-fatal
    /// configuration overlap the tab UI surfaces as a warning.
    /// </summary>
    internal static IEnumerable<(TradeEntry ThingEntry, TradeEntry CategoryEntry)> FindOverlaps(
        IReadOnlyList<TradeEntry> entries
    )
    {
        ArgumentNullException.ThrowIfNull(entries);

        var thingEntries = entries.Where(e => e.Thing != null).ToList();
        var categoryEntries = entries.Where(e => e.Category != null).ToList();

        foreach (var thingEntry in thingEntries)
        {
            foreach (var categoryEntry in categoryEntries)
            {
                if (
                    thingEntry.ResolvedThingDefs.Any()
                    && categoryEntry.ResolvedThingDefs.Contains(thingEntry.Thing)
                )
                {
                    yield return (thingEntry, categoryEntry);
                }
            }
        }
    }

    /// <summary>
    /// Finds every pair of Category-entries in <paramref name="entries"/> with different targets
    /// that cover a common item, such as a category and one of its subcategories - a non-fatal
    /// configuration overlap the tab UI surfaces as a warning.
    /// </summary>
    internal static IEnumerable<(TradeEntry First, TradeEntry Second)> FindCategoryOverlaps(
        IReadOnlyList<TradeEntry> entries
    )
    {
        ArgumentNullException.ThrowIfNull(entries);

        var categoryEntries = entries.Where(e => e.Category != null).ToList();
        var resolved = categoryEntries.Select(e => e.ResolvedThingDefs.ToHashSet()).ToList();

        for (var i = 0; i < categoryEntries.Count; i++)
        {
            for (var j = i + 1; j < categoryEntries.Count; j++)
            {
                if (
                    !categoryEntries[i].SharesTargetWith(categoryEntries[j])
                    && resolved[i].Overlaps(resolved[j])
                )
                {
                    yield return (categoryEntries[i], categoryEntries[j]);
                }
            }
        }
    }

    /// <summary>
    /// Gets the quality/hit points combinations whose items could pass both this entry's and
    /// <paramref name="other"/>'s filters, when both entries trade the same way for the same
    /// thing or category.
    /// </summary>
    internal ItemTraits SameTargetOverlapWith(TradeEntry other) =>
        other == this || other.Direction != Direction || !SharesTargetWith(other)
            ? ItemTraits.None
            : OverlappingTraits(Traits & other.Traits, Filter, other.Filter);

    /// <summary>
    /// Finds every pair of entries in <paramref name="entries"/> that trade the same way for the
    /// same target where an item could pass both entries' filters, and so count toward both,
    /// with the quality/hit points combinations of those items - a non-fatal configuration
    /// overlap the tab UI surfaces as a note.
    /// </summary>
    internal static IEnumerable<(
        TradeEntry First,
        TradeEntry Second,
        ItemTraits Traits
    )> FindSameTargetOverlaps(IReadOnlyList<TradeEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        for (var i = 0; i < entries.Count; i++)
        {
            var first = entries[i];
            for (var j = i + 1; j < entries.Count; j++)
            {
                var second = entries[j];
                var traits = first.SameTargetOverlapWith(second);
                if (traits != ItemTraits.None)
                {
                    yield return (first, second, traits);
                }
            }
        }
    }

    /// <summary>
    /// Gets the items this entry covers whose quality/hit points combination is one of
    /// <paramref name="traits"/>, ordered by label.
    /// </summary>
    internal IEnumerable<ThingDef> ResolvedThingDefsWith(ItemTraits traits) =>
        ResolvedThingDefs
            .Where(d => (TraitsOf(d) & traits) != 0)
            .OrderBy(d => d.label, StringComparer.CurrentCultureIgnoreCase);
}
