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
    }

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
}
