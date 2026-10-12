// TradeEntry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// A single row in a <see cref="ManagerJob_Trading"/>'s entry list: targets either a specific
/// <see cref="ThingDef"/> or a whole <see cref="ThingCategoryDef"/> (never both), with an
/// optional sell-over and/or buy-under threshold.
/// </summary>
[HotSwappable]
public sealed class TradeEntry : IExposable
{
    private ThingDef? _thing;
    private ThingCategoryDef? _category;
    private int? _sellOverCount;
    private int? _buyUnderCount;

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

    /// <summary>
    /// "Sell the surplus down to this count" - once colony stock exceeds this, the surplus is
    /// offered for sale. <see langword="null"/> means this entry never sells.
    /// </summary>
    public int? SellOverCount
    {
        get => _sellOverCount;
        set => _sellOverCount = value;
    }

    /// <summary>
    /// "Buy so the stock goes up to this count" - once colony stock drops below this, the
    /// shortfall is bought. <see langword="null"/> means this entry never buys.
    /// </summary>
    public int? BuyUnderCount
    {
        get => _buyUnderCount;
        set => _buyUnderCount = value;
    }

    /// <summary>
    /// The quality/hit points ranges of the items that count toward <see cref="SellOverCount"/>
    /// and get sold.
    /// </summary>
    public TradeItemFilter SellFilter { get; set; } = TradeItemFilter.All;

    /// <summary>
    /// The quality/hit points ranges of the items that count toward <see cref="BuyUnderCount"/>
    /// and get bought.
    /// </summary>
    public TradeItemFilter BuyFilter { get; set; } = TradeItemFilter.All;

    /// <summary>Gets a label describing this entry's target, for use in the tab UI.</summary>
    public string Label => LabelFor(Thing, Category);

    /// <summary>
    /// Gets the label for a trade target: a thing's name, or a category's full path prefixed to
    /// mark it as a category.
    /// </summary>
    public static string LabelFor(ThingDef? thing, ThingCategoryDef? category) =>
        thing?.LabelCap.Resolve()
        ?? (
            category != null
                ? "ColonyManagerRedux.Trading.CategoryLabel".Translate(CategoryPath(category))
                : "?"
        );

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
    public TradeEntry(ThingDef thing)
    {
        _thing = thing;
    }

    /// <summary>Creates an entry targeting a whole <see cref="ThingCategoryDef"/>.</summary>
    public TradeEntry(ThingCategoryDef category)
    {
        _category = category;
    }

    /// <summary>Creates an entry with the same target, thresholds and filters as this one.</summary>
    public TradeEntry Copy() =>
        new()
        {
            _thing = _thing,
            _category = _category,
            _sellOverCount = _sellOverCount,
            _buyUnderCount = _buyUnderCount,
            SellFilter = SellFilter,
            BuyFilter = BuyFilter,
        };

    /// <summary>Whether this entry and <paramref name="other"/> target the same thing or category.</summary>
    public bool SharesTargetWith(TradeEntry other) =>
        other != null && HasTarget && Thing == other.Thing && Category == other.Category;

    /// <summary>
    /// Gets every concrete <see cref="ThingDef"/> this entry resolves to: itself for a
    /// Thing-entry, or every descendant thing def for a Category-entry.
    /// </summary>
    public IEnumerable<ThingDef> ResolvedThingDefs =>
        Thing != null ? [Thing] : Category?.DescendantThingDefs ?? [];

    /// <inheritdoc/>
    public void ExposeData()
    {
        Scribe_Defs.Look(ref _thing, "thing");
        Scribe_Defs.Look(ref _category, "category");
        Scribe_Values.Look(ref _sellOverCount, "sellOverCount");
        Scribe_Values.Look(ref _buyUnderCount, "buyUnderCount");
        SellFilter = LookFilter(SellFilter, "sell");
        BuyFilter = LookFilter(BuyFilter, "buy");
    }

    private static TradeItemFilter LookFilter(TradeItemFilter filter, string prefix)
    {
        var qualities = filter.Qualities;
        var hitPointsPercents = filter.HitPointsPercents;
        Scribe_Values.Look(ref qualities, prefix + "Qualities", QualityRange.All);
        Scribe_Values.Look(
            ref hitPointsPercents,
            prefix + "HitPointsPercents",
            FloatRange.ZeroToOne
        );
        return new(qualities, hitPointsPercents);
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
    /// Gets every quality/hit points combination among the items this entry targets, cached per
    /// target since defs don't change once loaded.
    /// </summary>
    internal ItemTraits Traits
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
                traits = TraitsOf(ResolvedThingDefs);
                TraitsCache[key] = traits;
            }
            return traits;
        }
    }

    /// <summary>Whether any item this entry targets has a quality.</summary>
    public bool SupportsQuality =>
        (Traits & (ItemTraits.QualityOnly | ItemTraits.QualityAndHitPoints)) != 0;

    /// <summary>Whether any item this entry targets has hit points.</summary>
    public bool SupportsHitPoints =>
        (Traits & (ItemTraits.HitPointsOnly | ItemTraits.QualityAndHitPoints)) != 0;

    /// <summary>
    /// Whether an item with any of <paramref name="traits"/>' quality/hit points combinations
    /// could pass both <paramref name="sellFilter"/> and <paramref name="buyFilter"/>.
    /// </summary>
    internal static bool FiltersOverlap(
        ItemTraits traits,
        TradeItemFilter sellFilter,
        TradeItemFilter buyFilter
    ) =>
        ((traits & ItemTraits.Neither) != 0)
        || (
            (traits & ItemTraits.QualityOnly) != 0
            && sellFilter.Overlaps(buyFilter, hasQuality: true, useHitPoints: false)
        )
        || (
            (traits & ItemTraits.HitPointsOnly) != 0
            && sellFilter.Overlaps(buyFilter, hasQuality: false, useHitPoints: true)
        )
        || (
            (traits & ItemTraits.QualityAndHitPoints) != 0
            && sellFilter.Overlaps(buyFilter, hasQuality: true, useHitPoints: true)
        );

    /// <summary>
    /// Whether this entry's thresholds are a valid combination: sell-over may only be lower than
    /// buy-under when no item can pass both the sell and the buy filter.
    /// </summary>
    public bool HasValidThresholds =>
        IsValidThreshold(SellOverCount, BuyUnderCount)
        || !FiltersOverlap(Traits, SellFilter, BuyFilter);

    /// <summary>
    /// Whether <paramref name="other"/>, an entry with the same target, wants to buy back items
    /// this entry sells, or the other way around: one's sell-over is lower than the other's
    /// buy-under and some item can pass both of those filters.
    /// </summary>
    internal bool ThresholdsConflictWith(TradeEntry other) =>
        other != this
        && SharesTargetWith(other)
        && (
            (
                !IsValidThreshold(SellOverCount, other.BuyUnderCount)
                && FiltersOverlap(Traits, SellFilter, other.BuyFilter)
            )
            || (
                !IsValidThreshold(other.SellOverCount, BuyUnderCount)
                && FiltersOverlap(Traits, other.SellFilter, BuyFilter)
            )
        );

    /// <summary>
    /// Whether this entry's thresholds are valid on their own and against every other entry in
    /// <paramref name="entries"/> with the same target.
    /// </summary>
    public bool HasValidThresholdsAmong(IEnumerable<TradeEntry> entries) =>
        HasValidThresholds && !entries.Any(ThresholdsConflictWith);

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
        if (entries == null)
        {
            throw new ArgumentNullException(nameof(entries));
        }

        var thingEntries = entries.Where(e => e.Thing != null).ToList();
        var categoryEntries = entries.Where(e => e.Category != null).ToList();

        foreach (var thingEntry in thingEntries)
        {
            foreach (var categoryEntry in categoryEntries)
            {
                if (categoryEntry.Category!.DescendantThingDefs.Contains(thingEntry.Thing!))
                {
                    yield return (thingEntry, categoryEntry);
                }
            }
        }
    }

    /// <summary>
    /// Finds every pair of entries in <paramref name="entries"/> with the same target where an
    /// item could pass both entries' sell filters or both entries' buy filters, and so count
    /// toward both - a non-fatal configuration overlap the tab UI surfaces as a warning.
    /// </summary>
    internal static IEnumerable<(TradeEntry First, TradeEntry Second)> FindSameTargetOverlaps(
        IReadOnlyList<TradeEntry> entries
    )
    {
        if (entries == null)
        {
            throw new ArgumentNullException(nameof(entries));
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var first = entries[i];
            for (var j = i + 1; j < entries.Count; j++)
            {
                var second = entries[j];
                if (!first.SharesTargetWith(second))
                {
                    continue;
                }
                var traits = first.Traits;
                if (
                    (
                        first.SellOverCount != null
                        && second.SellOverCount != null
                        && FiltersOverlap(traits, first.SellFilter, second.SellFilter)
                    )
                    || (
                        first.BuyUnderCount != null
                        && second.BuyUnderCount != null
                        && FiltersOverlap(traits, first.BuyFilter, second.BuyFilter)
                    )
                )
                {
                    yield return (first, second);
                }
            }
        }
    }
}
