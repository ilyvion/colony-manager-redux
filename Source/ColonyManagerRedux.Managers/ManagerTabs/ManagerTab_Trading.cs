// ManagerTab_Trading.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;
using TabRecord = ilyvion.Laboratory.UI.TabRecord;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Manager tab for <see cref="ManagerJob_Trading"/> - a map-wide singleton job, like
/// <see cref="ManagerTab_Power"/>, so this tab always shows and edits that one job directly
/// rather than offering a job list/"new job" button.
/// </summary>
[HotSwappable]
internal sealed class ManagerTab_Trading(Manager manager) : ManagerTab<ManagerJob_Trading>(manager)
{
    protected override bool CreateNewSelectedJobOnMake => false;
    protected override bool ShouldHaveNewJobButton => false;

    private new ManagerJob_Trading SelectedJob
    {
        get
        {
            // A gravship landing can replace the selected job.
            if (base.SelectedJob is not { } selected || !Manager.JobTracker.HasJob(selected))
            {
                var job = Manager.JobTracker.JobsOfType<ManagerJob_Trading>().SingleOrDefault();
                if (job == null)
                {
                    job = Manager.NewJob<ManagerJob_Trading>(Def);
                    Manager.JobTracker.Add(job);
                    job.IsManaged = true;
                }
                Selected = job;
            }
            // We've ensured that SelectedJob is never null by setting Selected above.
            return base.SelectedJob!;
        }
    }

    public override void PreOpen()
    {
        base.PreOpen();
        Refresh();
        _ = SelectedJob;
    }

    public override void PostClose()
    {
        base.PostClose();

        // The job may have been edited while this tab was open.
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Trading>())
        {
            job.InvalidateTradeOpportunity();
        }
    }

    // Overview tab integration: at-a-glance status, since no dedicated alert exists for this job.
    public override string GetSubLabel(ManagerJob job)
    {
        var tradingJob = (ManagerJob_Trading)job;
        return tradingJob.CachedHasAnyCurrentTradeOpportunity
            ? "ColonyManagerRedux.Trading.SubLabel.TradePending".Translate()
            : "ColonyManagerRedux.Trading.SubLabel.Idle".Translate(
                tradingJob.SellEntries.Count + tradingJob.BuyEntries.Count
            );
    }

    internal readonly record struct AvailableTarget(ThingDef? Thing, ThingCategoryDef? Category)
    {
        public string Label => TradeEntry.LabelFor(Thing, Category);
    }

    private readonly QuickSearchWidget _quickSearchWidget = new();
    private readonly List<AvailableTarget> _availableTargets = [];
    private List<AvailableTarget> _visibleTargets = [];
    private readonly ScrollViewStatus _availableScrollViewStatus = new();
    private readonly ScrollViewStatus _sellScrollViewStatus = new();
    private readonly ScrollViewStatus _buyScrollViewStatus = new();

    protected override void Refresh()
    {
        _availableTargets.Clear();
        _availableTargets.AddRange(
            ComputeAvailableTargets(
                DefDatabase<ThingDef>.AllDefsListForReading,
                DefDatabase<ThingCategoryDef>.AllDefsListForReading,
                CanExistAsTradeGood
            )
        );
        UpdateVisibleTargets();
    }

    /// <summary>
    /// Whether the def is something a colony can hold and trade: an item, a pawn or a minifiable
    /// building (so not blueprints, frames, filth, plants, spots, etc.) that has a market value
    /// and isn't the silver trades are paid with.
    /// </summary>
    internal static bool CanExistAsTradeGood(ThingDef def) =>
        !TradeEntry.IsCurrency(def)
        && (
            def.category is ThingCategory.Item or ThingCategory.Pawn
            || (def.category == ThingCategory.Building && def.Minifiable)
        )
        && def.GetStatValueAbstract(StatDefOf.MarketValue) > 0f;

    /// <summary>
    /// The tradeable things, then the categories with a tradeable descendant (never the root
    /// category, which contains everything); each group ordered by label ignoring case. Targets
    /// already in use stay available, since a target can have several entries. When given,
    /// <paramref name="isTradeGood"/> must also accept a thing for it (or a category's
    /// descendant) to be included.
    /// </summary>
    internal static List<AvailableTarget> ComputeAvailableTargets(
        IEnumerable<ThingDef> allThings,
        IEnumerable<ThingCategoryDef> allCategories,
        Func<ThingDef, bool>? isTradeGood = null
    ) =>
        [
            .. allThings
                .Where(td =>
                    td.tradeability != Tradeability.None && (isTradeGood?.Invoke(td) ?? true)
                )
                .OrderBy(td => td.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .Select(td => new AvailableTarget(td, null)),
            .. allCategories
                .Where(c =>
                    c != ThingCategoryDefOf.Root
                    && c.DescendantThingDefs.Any(td =>
                        td.tradeability != Tradeability.None && (isTradeGood?.Invoke(td) ?? true)
                    )
                )
                .OrderBy(TradeEntry.CategoryPath, StringComparer.OrdinalIgnoreCase)
                .Select(c => new AvailableTarget(null, c)),
        ];

    private void UpdateVisibleTargets() =>
        _visibleTargets = _quickSearchWidget.filter.Active
            ? [.. _availableTargets.Where(t => _quickSearchWidget.filter.Matches(t.Label))]
            : _availableTargets;

    private Tab? _currentTab;
    private List<TabRecord> TabList =>
        field ??= [
            new TabRecord(new AvailableTab(this), () => ref _currentTab!),
            new TabRecord(new EntriesTab(this, TradeDirection.Sell), () => ref _currentTab!),
            new TabRecord(new EntriesTab(this, TradeDirection.Buy), () => ref _currentTab!),
        ];

    private Tab EntriesTabFor(TradeDirection direction) =>
        TabList[direction == TradeDirection.Sell ? 1 : 2].Tab;

    private sealed class AvailableTab(ManagerTab_Trading tab) : Tab
    {
        public override string Title => "ColonyManagerRedux.Thresholds.Available".Translate();

        public override void DoTabContents(Rect inRect) => tab.DrawAvailableList(inRect);
    }

    private sealed class EntriesTab(ManagerTab_Trading tab, TradeDirection direction) : Tab
    {
        public override string Title => $"ColonyManagerRedux.Trading.{direction}".Translate();

        public override void DoTabContents(Rect inRect) => tab.DrawEntryList(inRect, direction);
    }

    private void DrawEntriesPanel(Rect rect)
    {
        rect.yMin += 31f;
        _currentTab ??= EntriesTabFor(TradeDirection.Sell);

        using (GUIScope.WidgetGroup(rect))
        {
            _currentTab.DoTabContents(rect.AtZero());
        }

        _ = TabDrawer.DrawTabs(rect, TabList);
    }

    private void DrawAvailableList(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        var searchRect = new Rect(
            Margin,
            Margin,
            rect.width - (2 * Margin),
            QuickSearchWidget.WidgetHeight
        );
        _quickSearchWidget.OnGUI(searchRect, UpdateVisibleTargets);

        var listRect = new Rect(
            0f,
            searchRect.yMax + Margin,
            rect.width,
            rect.height - searchRect.yMax - Margin
        );

        using var scrollView = GUIScope.ScrollView(listRect, _availableScrollViewStatus);
        var cur = Vector2.zero;

        for (var i = 0; i < _visibleTargets.Count; i++)
        {
            DrawAvailableRow(scrollView, _visibleTargets[i], ref cur, i);
        }

        if (_visibleTargets.Count == 0)
        {
            Widgets.Label(
                new Rect(Margin, cur.y, scrollView.ViewRect.width - (2 * Margin), ListEntryHeight),
                "ColonyManagerRedux.Trading.NoTargetsFound".Translate()
            );
            cur.y += ListEntryHeight;
        }

        if (Event.current.type == EventType.Layout)
        {
            scrollView.Height = cur.y;
        }
    }

    private void DrawAvailableRow(
        ScrollViewScope scrollView,
        AvailableTarget target,
        ref Vector2 cur,
        int index
    )
    {
        const float AddButtonWidth = 60f;

        var rowRect = new Rect(0f, cur.y, scrollView.ViewRect.width, ListEntryHeight);
        if (!scrollView.CanCull(rowRect.height, rowRect.y))
        {
            if (index % 2 == 0)
            {
                Widgets.DrawAltRect(rowRect);
            }
            Widgets.DrawHighlightIfMouseover(rowRect);

            var buyRect = new Rect(
                rowRect.xMax - Margin - AddButtonWidth,
                rowRect.y + 2f,
                AddButtonWidth,
                rowRect.height - 4f
            );
            var sellRect = buyRect with { x = buyRect.x - Margin - AddButtonWidth };
            DrawAddButton(sellRect, target, TradeDirection.Sell);
            DrawAddButton(buyRect, target, TradeDirection.Buy);

            var labelRect = rowRect.TrimLeft(Margin);
            labelRect.xMax = sellRect.xMin - Margin;
            if (
                target.Thing != null
                && ColonyManagerReduxMod.Settings.ShowInfoCardButtonsWherePossible
            )
            {
                _ = Widgets.InfoCardButton(
                    new Rect(
                        rowRect.xMin + Margin,
                        rowRect.yMin + ((ListEntryHeight - SmallIconSize) / 2) - 2,
                        SmallIconSize,
                        SmallIconSize
                    ),
                    target.Thing
                );
                labelRect.xMin += SmallIconSize + Margin;
            }
            if (target.Thing != null)
            {
                Widgets.DefIcon(
                    new Rect(labelRect.xMin, labelRect.yMin, ListEntryHeight, ListEntryHeight),
                    target.Thing
                );
                labelRect.xMin += ListEntryHeight + Margin;
            }
            IlyvionWidgets.Label(labelRect, target.Label, TextAnchor.MiddleLeft);
        }
        cur.y += rowRect.height;
    }

    private void DrawAddButton(Rect rect, AvailableTarget target, TradeDirection direction)
    {
        TooltipHandler.TipRegion(
            rect,
            $"ColonyManagerRedux.Trading.Add{direction}.Tip".Translate(target.Label)
        );
        if (!Widgets.ButtonText(rect, $"ColonyManagerRedux.Trading.{direction}".Translate()))
        {
            return;
        }

        var job = SelectedJob;
        job.EntriesFor(direction).Add(job.NewEntry(target.Thing, target.Category, direction));
        job.Notify_TargetsChanged();
        _currentTab = EntriesTabFor(direction);
    }

    /// <summary>
    /// The count of the entry in <paramref name="others"/> that <paramref name="entry"/> conflicts
    /// with the most: for a sell entry, the highest count a conflicting buy entry buys up to; for
    /// a buy entry, the lowest count a conflicting sell entry sells down to. <see langword="null"/>
    /// when it conflicts with none.
    /// </summary>
    internal static int? ConflictingCount(TradeEntry entry, IEnumerable<TradeEntry> others)
    {
        var counts = entry.ConflictingEntriesAmong(others).Select(e => e.Count).ToList();
        return counts.Count == 0 ? null
            : entry.Direction == TradeDirection.Sell ? counts.Max()
            : counts.Min();
    }

    /// <summary>
    /// The overlap warning shown under <paramref name="entry"/>, one line per kind of overlap:
    /// <paramref name="overlapsItemOrCategoryEntry"/> when an item entry and a category entry
    /// containing it overlap, <paramref name="overlapsCategoryEntry"/> when it is a category entry
    /// sharing items with another one. <see langword="null"/> when there's neither.
    /// </summary>
    internal static string? OverlapWarning(
        TradeEntry entry,
        bool overlapsItemOrCategoryEntry,
        bool overlapsCategoryEntry
    )
    {
        List<string> lines = [];
        if (overlapsItemOrCategoryEntry)
        {
            lines.Add(
                (
                    entry.Thing != null
                        ? "ColonyManagerRedux.Trading.OverlapWarning"
                        : "ColonyManagerRedux.Trading.CategoryOverlapWarning"
                )
                    .Translate(entry.Label)
                    .Resolve()
            );
        }
        if (overlapsCategoryEntry)
        {
            lines.Add(
                "ColonyManagerRedux.Trading.NestedCategoryOverlapWarning"
                    .Translate(entry.Label)
                    .Resolve()
            );
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    private readonly Dictionary<TradeEntry, string> _countInputBuffers = [];

    private void DrawEntryList(Rect rect, TradeDirection direction)
    {
        Widgets.DrawMenuSection(rect);

        var job = SelectedJob;
        var entries = job.EntriesFor(direction);
        var otherEntries = job.EntriesFor(
            direction == TradeDirection.Sell ? TradeDirection.Buy : TradeDirection.Sell
        );
        var overlaps = TradeEntry.FindOverlaps([.. job.AllEntries]).ToList();
        var categoryOverlaps = TradeEntry.FindCategoryOverlaps([.. job.AllEntries]).ToList();
        var sameTargetOverlaps = TradeEntry.FindSameTargetOverlaps(entries).ToList();

        using var scrollView = GUIScope.ScrollView(
            rect,
            direction == TradeDirection.Sell ? _sellScrollViewStatus : _buyScrollViewStatus
        );
        var cur = Vector2.zero;
        (int From, int To)? swap = null;
        var toRemove = -1;
        var toDuplicate = -1;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var hasOverlap = overlaps.Any(o => o.ThingEntry == entry || o.CategoryEntry == entry);
            var hasCategoryOverlap = categoryOverlaps.Any(o =>
                o.First == entry || o.Second == entry
            );
            var sameTargetOverlap = sameTargetOverlaps
                .Where(o => o.First == entry || o.Second == entry)
                .Aggregate(TradeEntry.ItemTraits.None, (traits, o) => traits | o.Traits);
            var rowIndex = i;
            DrawEntryRow(
                entry,
                i,
                entries.Count,
                ref cur,
                scrollView.ViewRect.width,
                OverlapWarning(entry, hasOverlap, hasCategoryOverlap),
                ConflictingCount(entry, otherEntries),
                sameTargetOverlap,
                (from, to) => swap = (from, to),
                () => toDuplicate = rowIndex,
                () => toRemove = rowIndex
            );
        }

        if (swap != null)
        {
            entries.Swap(swap.Value.From, swap.Value.To);
        }
        if (toDuplicate >= 0)
        {
            entries.Insert(toDuplicate + 1, entries[toDuplicate].Copy());
            job.Notify_TargetsChanged();
        }
        if (toRemove >= 0)
        {
            entries.RemoveAt(toRemove);
            job.Notify_TargetsChanged();
        }

        if (entries.Count == 0)
        {
            Widgets.Label(
                new Rect(Margin, cur.y, scrollView.ViewRect.width - (2 * Margin), ListEntryHeight),
                "ColonyManagerRedux.Common.None".Translate()
            );
            cur.y += ListEntryHeight;
        }

        if (Event.current.type == EventType.Layout)
        {
            scrollView.Height = cur.y;
        }
    }

    private void DrawEntryRow(
        TradeEntry entry,
        int index,
        int count,
        ref Vector2 cur,
        float width,
        string? warning,
        int? conflictingCount,
        TradeEntry.ItemTraits sameTargetOverlap,
        Action<int, int> requestSwap,
        Action duplicate,
        Action remove
    )
    {
        const float ReorderButtonWidth = 22f;
        const float ReorderButtonHeight = 22f;
        const float RemoveButtonSize = 24f;

        var warnWidth = width - (2 * Margin);
        var warnHeight =
            warning != null ? Mathf.Max(ListEntryHeight, Text.CalcHeight(warning, warnWidth)) : 0f;

        var conflict = conflictingCount is { } otherCount
            ? $"ColonyManagerRedux.Trading.ConflictWarning.{entry.Direction}"
                .Translate(entry.Label, otherCount)
                .Resolve()
            : null;
        var conflictHeight =
            conflict != null
                ? Mathf.Max(ListEntryHeight, Text.CalcHeight(conflict, warnWidth))
                : 0f;

        var note =
            sameTargetOverlap != TradeEntry.ItemTraits.None
                ? SameTargetOverlapNoteKey(sameTargetOverlap).Translate(entry.Label).Resolve()
                : null;
        var noteHeight =
            note != null ? Mathf.Max(ListEntryHeight, Text.CalcHeight(note, warnWidth)) : 0f;

        var presenceHeight =
            entry.CanChooseQualityPresence || entry.CanChooseHitPointsPresence
                ? ListEntryHeight
                : 0f;

        var filtersHeight = FilterSlidersHeight(entry.SupportsQuality, entry.SupportsHitPoints);

        var countUnsellableHeight = entry.CanChooseCountUnsellable ? ListEntryHeight : 0f;

        var headerRect = new Rect(0f, cur.y, width, ListEntryHeight);
        if (index % 2 == 1)
        {
            Widgets.DrawAltRect(
                new Rect(
                    0f,
                    cur.y,
                    width,
                    ListEntryHeight
                        + warnHeight
                        + conflictHeight
                        + noteHeight
                        + ListEntryHeight
                        + countUnsellableHeight
                        + presenceHeight
                        + filtersHeight
                        + Margin
                )
            );
        }

        var removeRect = new Rect(
            headerRect.xMax - Margin - RemoveButtonSize,
            headerRect.y + ((ListEntryHeight - RemoveButtonSize) / 2),
            RemoveButtonSize,
            RemoveButtonSize
        );
        var duplicateRect = new Rect(
            removeRect.xMin - Margin - RemoveButtonSize,
            removeRect.y,
            RemoveButtonSize,
            RemoveButtonSize
        );
        var downRect = new Rect(
            duplicateRect.xMin - ReorderButtonWidth - Margin,
            headerRect.yMin + ((ListEntryHeight - ReorderButtonHeight) / 2) - 1,
            ReorderButtonWidth,
            ReorderButtonHeight
        );
        var upRect = new Rect(
            downRect.xMin - ReorderButtonWidth,
            headerRect.yMin + ((ListEntryHeight - ReorderButtonHeight) / 2) + 1,
            ReorderButtonWidth,
            ReorderButtonHeight
        );
        var labelRect = new Rect(
            Margin,
            headerRect.y,
            upRect.xMin - Margin - Margin,
            ListEntryHeight
        );

        Widgets.DefIcon(
            new Rect(labelRect.x, labelRect.y, ListEntryHeight, ListEntryHeight),
            entry.Thing != null ? entry.Thing : entry.Category
        );
        IlyvionWidgets.Label(
            labelRect.TrimLeft(ListEntryHeight + Margin),
            entry.Label,
            TextAnchor.MiddleLeft
        );

        _ = Utilities.DrawReorderButton(
            upRect,
            Resources.ArrowUp,
            "ColonyManagerRedux.Task.IncreasePriority".Translate(),
            index == 0,
            () => requestSwap(index, index - 1)
        );
        _ = Utilities.DrawReorderButton(
            downRect,
            Resources.ArrowDown,
            "ColonyManagerRedux.Task.DecreasePriority".Translate(),
            index == count - 1,
            () => requestSwap(index, index + 1)
        );

        TooltipHandler.TipRegion(
            duplicateRect,
            "ColonyManagerRedux.Trading.DuplicateEntry".Translate()
        );
        if (
            Widgets.ButtonImage(
                duplicateRect,
                TexButton.Copy,
                Color.white,
                GenUI.SubtleMouseoverColor
            )
        )
        {
            duplicate();
        }

        if (
            Widgets.ButtonImage(
                removeRect,
                TexButton.Delete,
                Color.white,
                GenUI.SubtleMouseoverColor
            )
        )
        {
            remove();
        }

        cur.y += headerRect.height;

        if (warning != null)
        {
            var warnRect = new Rect(Margin, cur.y, warnWidth, warnHeight);
            var oldColor = GUI.color;
            GUI.color = Resources.Orange;
            Widgets.Label(warnRect, warning);
            GUI.color = oldColor;
            cur.y += warnHeight;
        }

        if (conflict != null)
        {
            var conflictRect = new Rect(Margin, cur.y, warnWidth, conflictHeight);
            var oldColor = GUI.color;
            GUI.color = new Color(1f, 0f, 0f);
            Widgets.Label(conflictRect, conflict);
            GUI.color = oldColor;
            cur.y += conflictHeight;
        }

        if (note != null)
        {
            var noteRect = new Rect(Margin, cur.y, warnWidth, noteHeight);
            var oldColor = GUI.color;
            GUI.color = Color.gray;
            Widgets.Label(noteRect, note);
            GUI.color = oldColor;
            Widgets.DrawHighlightIfMouseover(noteRect);
            TooltipHandler.TipRegion(
                noteRect,
                () => SameTargetOverlapTip(entry, sameTargetOverlap),
                Gen.HashCombineInt(entry.GetHashCode(), 3)
            );
            cur.y += noteHeight;
        }

        var thresholdRect = new Rect(Margin, cur.y, width - (2 * Margin), ListEntryHeight);
        var half = (thresholdRect.width - Margin) / 2f;
        DrawCountField(thresholdRect, entry, conflictingCount != null);
        cur.y += ListEntryHeight;

        if (countUnsellableHeight > 0f)
        {
            var countUnsellable = entry.CountUnsellable;
            Utilities.DrawToggle(
                new Rect(thresholdRect.x, cur.y, thresholdRect.width, countUnsellableHeight),
                "ColonyManagerRedux.Trading.CountUnsellable".Translate(),
                "ColonyManagerRedux.Trading.CountUnsellable.Tip".Translate(),
                ref countUnsellable
            );
            entry.CountUnsellable = countUnsellable;
            cur.y += countUnsellableHeight;
        }

        if (presenceHeight > 0f)
        {
            if (entry.CanChooseQualityPresence)
            {
                DrawPresenceButton(
                    new Rect(thresholdRect.x, cur.y, half, ListEntryHeight),
                    "Quality",
                    entry.QualityPresence,
                    presence => entry.QualityPresence = presence
                );
            }
            if (entry.CanChooseHitPointsPresence)
            {
                DrawPresenceButton(
                    new Rect(thresholdRect.x + half + Margin, cur.y, half, ListEntryHeight),
                    "HitPoints",
                    entry.HitPointsPresence,
                    presence => entry.HitPointsPresence = presence
                );
            }
            cur.y += presenceHeight;
        }

        if (filtersHeight > 0f)
        {
            entry.Filter = DrawFilterSliders(
                new Rect(thresholdRect.x, cur.y, thresholdRect.width, filtersHeight),
                entry
            );
            cur.y += filtersHeight;
        }

        cur.y += Margin;
    }

    /// <summary>
    /// The note explaining why some items count toward several same-target entries: they have no
    /// quality, no hit points, neither, or simply fit both entries' ranges.
    /// </summary>
    internal static string SameTargetOverlapNoteKey(TradeEntry.ItemTraits overlapping) =>
        overlapping == TradeEntry.ItemTraits.Neither
            ? "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoQualityOrHitPoints"
        : (overlapping & TradeEntry.WithQuality) == 0
            ? "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoQuality"
        : (overlapping & TradeEntry.WithHitPoints) == 0
            ? "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoHitPoints"
        : "ColonyManagerRedux.Trading.SameTargetOverlapNote";

    internal const int MaxListedOverlapItems = 30;

    /// <summary>
    /// Lists the items that count toward <paramref name="entry"/> and another entry for the same
    /// target, up to <see cref="MaxListedOverlapItems"/> of them.
    /// </summary>
    internal static string SameTargetOverlapTip(TradeEntry entry, TradeEntry.ItemTraits overlapping)
    {
        var defs = entry.ResolvedThingDefsWith(overlapping).ToList();
        var builder = new StringBuilder(
            "ColonyManagerRedux.Trading.SameTargetOverlapNote.Tip".Translate()
        );
        foreach (var def in defs.Take(MaxListedOverlapItems))
        {
            _ = builder.Append("\n  - ").Append(def.LabelCap);
        }
        if (defs.Count > MaxListedOverlapItems)
        {
            _ = builder
                .Append('\n')
                .Append(
                    "ColonyManagerRedux.Trading.SameTargetOverlapNote.TipMore".Translate(
                        defs.Count - MaxListedOverlapItems
                    )
                );
        }
        return builder.ToString();
    }

    private static void DrawPresenceButton(
        Rect rect,
        string property,
        PresenceFilter current,
        Action<PresenceFilter> set
    )
    {
        TooltipHandler.TipRegion(
            rect,
            $"ColonyManagerRedux.Trading.Presence.{property}.Tip".Translate()
        );
        if (
            Widgets.ButtonText(
                rect,
                $"ColonyManagerRedux.Trading.Presence.{property}.{current}".Translate()
            )
        )
        {
            Find.WindowStack.Add(
                new FloatMenu([
                    .. Enum.GetValues<PresenceFilter>()
                        .Select(presence => new FloatMenuOption(
                            $"ColonyManagerRedux.Trading.Presence.{property}.{presence}".Translate(),
                            () => set(presence)
                        )),
                ])
            );
        }
    }

    internal const float FilterSliderHeight = 32f;

    /// <summary>
    /// The height of an entry's quality/hit points sliders: one row per range its items support.
    /// </summary>
    internal static float FilterSlidersHeight(bool supportsQuality, bool supportsHitPoints) =>
        ((supportsQuality ? 1 : 0) + (supportsHitPoints ? 1 : 0)) * FilterSliderHeight;

    private static TradeItemFilter DrawFilterSliders(Rect rect, TradeEntry entry)
    {
        TooltipHandler.TipRegion(
            rect,
            $"ColonyManagerRedux.Trading.{entry.Direction}Filter.Tip".Translate()
        );

        var filter = entry.Filter;
        var sliderRect = new Rect(rect.x, rect.y, rect.width, FilterSliderHeight);
        var idBase = Gen.HashCombineInt(entry.GetHashCode(), 1);
        if (entry.SupportsQuality)
        {
            var qualities = filter.Qualities;
            Widgets.QualityRange(sliderRect, Gen.HashCombineInt(idBase, 1), ref qualities);
            filter = filter with { Qualities = qualities };
            sliderRect.y += FilterSliderHeight;
        }
        if (entry.SupportsHitPoints)
        {
            var hitPoints = filter.HitPointsPercents;
            Widgets.FloatRange(
                sliderRect,
                Gen.HashCombineInt(idBase, 2),
                ref hitPoints,
                0f,
                1f,
                "HitPoints",
#if v1_5
                ToStringStyle.PercentZero
#else
                ToStringStyle.PercentZero,
                roundTo: 0.01f
#endif
            );
            filter = filter with { HitPointsPercents = hitPoints };
        }
        return filter;
    }

    private void DrawCountField(Rect rect, TradeEntry entry, bool conflicting)
    {
        TooltipHandler.TipRegion(
            rect,
            (
                entry.Direction == TradeDirection.Sell
                    ? "ColonyManagerRedux.Trading.SellOver.Tip"
                    : "ColonyManagerRedux.Trading.BuyUnder.Tip"
            ).Translate()
        );

        const float FieldWidth = 60f;

        var fieldRect = new Rect(rect.xMax - FieldWidth, rect.y, FieldWidth, rect.height);
        var labelRect = new Rect(rect.x, rect.y, fieldRect.xMin - rect.x - Margin, rect.height);

        IlyvionWidgets.Label(
            labelRect,
            (
                entry.Direction == TradeDirection.Sell
                    ? "ColonyManagerRedux.Trading.SellOver"
                    : "ColonyManagerRedux.Trading.BuyUnder"
            ).Translate(),
            TextAnchor.MiddleLeft
        );

        var controlName = $"ManagerTab_Trading_{entry.GetHashCode()}";
        if (
            GUI.GetNameOfFocusedControl() != controlName
            || !_countInputBuffers.TryGetValue(entry, out var buffer)
        )
        {
            buffer = entry.Count.ToString(CultureInfo.InvariantCulture);
        }

        var oldColor = GUI.color;
        if (int.TryParse(buffer, out var parsed) && parsed >= 0)
        {
            entry.Count = parsed;
        }
        else
        {
            GUI.color = new Color(1f, 0f, 0f);
        }
        if (conflicting)
        {
            GUI.color = new Color(1f, 0f, 0f);
        }
        buffer = Widgets_TextField.TextField(fieldRect, buffer, controlName);
        _countInputBuffers[entry] = buffer;
        GUI.color = oldColor;
    }

    private void DrawSidePanel(Rect rect)
    {
        Widgets_Section.BeginSectionColumn(rect, "Trading.Side", out var position, out var width);
        Widgets_Section.Section(
            ref position,
            width,
            DrawMode,
            "ColonyManagerRedux.Trading.Mode".Translate()
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawReserveSilver,
            "ColonyManagerRedux.Trading.ReserveSilver.Heading".Translate()
        );
        Widgets_Section.Section(ref position, width, DrawExcludeImpairedPawns);
        Widgets_Section.Section(ref position, width, DrawSendAutoTradeLetter);
        Widgets_Section.Section(
            ref position,
            width,
            DrawStockArea,
            "ColonyManagerRedux.Trading.StockArea".Translate()
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawSilverHistory,
            "ColonyManagerRedux.Trading.SilverBalance".Translate()
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTradeVolumeHistory,
            "ColonyManagerRedux.Trading.TradeVolume".Translate()
        );
        Widgets_Section.EndSectionColumn("Trading.Side", position);
    }

    private float DrawMode(Vector2 pos, float width)
    {
        var start = pos;
        var job = SelectedJob;

        var modes = Enum.GetValues<TradeMode>();
        var cellWidth = width / modes.Length;
        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var mode in modes)
        {
            Utilities.DrawToggle(
                cellRect,
                $"ColonyManagerRedux.Trading.Mode.{mode}".Translate(),
                $"ColonyManagerRedux.Trading.Mode.{mode}.Tip".Translate(),
                job.Mode == mode,
                () => job.Mode = mode,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        pos.y += ListEntryHeight;
        return pos.y - start.y;
    }

    private string _reserveSilverInput = "";

    private float DrawReserveSilver(Vector2 pos, float width)
    {
        var start = pos;
        var job = SelectedJob;

        const float FieldWidth = 80f;
        var labelRect = new Rect(pos.x, pos.y, width - FieldWidth - Margin, ListEntryHeight);
        var fieldRect = new Rect(labelRect.xMax + Margin, pos.y, FieldWidth, ListEntryHeight);

        IlyvionWidgets.Label(
            labelRect,
            "ColonyManagerRedux.Trading.ReserveSilver".Translate(job.ReserveSilver),
            "ColonyManagerRedux.Trading.ReserveSilver.Tip".Translate(),
            TextAnchor.MiddleLeft
        );

        if (GUI.GetNameOfFocusedControl() != "ManagerTab_Trading_ReserveSilver")
        {
            _reserveSilverInput = job.ReserveSilver.ToString(CultureInfo.InvariantCulture);
        }
        var oldColor = GUI.color;
        if (int.TryParse(_reserveSilverInput, out var parsed) && parsed >= 0)
        {
            job.ReserveSilver = parsed;
        }
        else
        {
            GUI.color = new Color(1f, 0f, 0f);
        }
        _reserveSilverInput = Widgets_TextField.TextField(
            fieldRect,
            _reserveSilverInput,
            "ManagerTab_Trading_ReserveSilver"
        );
        GUI.color = oldColor;

        pos.y += ListEntryHeight;
        return pos.y - start.y;
    }

    private float DrawExcludeImpairedPawns(Vector2 pos, float width)
    {
        var job = SelectedJob;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Trading.ExcludeImpairedPawns".Translate(),
            "ColonyManagerRedux.Trading.ExcludeImpairedPawns.Tip".Translate(),
            ref job.ExcludeImpairedPawns
        );

        return ListEntryHeight;
    }

    private float DrawSendAutoTradeLetter(Vector2 pos, float width)
    {
        var job = SelectedJob;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Trading.SendAutoTradeLetter".Translate(),
            "ColonyManagerRedux.Trading.SendAutoTradeLetter.Tip".Translate(),
            ref job.SendAutoTradeLetter
        );

        return ListEntryHeight;
    }

    private float DrawStockArea(Vector2 pos, float width)
    {
        var start = pos;
        AreaAllowedGUI.DoAllowedAreaSelectors(
            ref pos,
            width,
            ref SelectedJob.StockArea,
            5,
            Manager
        );
        return pos.y - start.y;
    }

    private float DrawSilverHistory(Vector2 pos, float width)
    {
        const float PlotHeight = 150f;
        var rect = new Rect(pos.x, pos.y, width, PlotHeight);
        if (SelectedJob.CompOfType<CompManagerJobHistory>() is { } historyComp)
        {
            historyComp.History.DrawPlot(rect);
        }
        return PlotHeight;
    }

    // The inline legend lists one row per recorded series (plus its header) and sits inside the
    // plot rect, so the plot needs room for all of them and still leave space for the graph.
    internal static float TradeVolumePlotHeight(int seriesCount, float lineHeight) =>
        Mathf.Max(150f, ((seriesCount + 1) * lineHeight) + 100f);

    private float DrawTradeVolumeHistory(Vector2 pos, float width)
    {
        var plotHeight = TradeVolumePlotHeight(
            SelectedJob.tradeVolumeHistory.ChapterCount,
            Text.LineHeightOf(GameFont.Tiny)
        );
        var rect = new Rect(pos.x, pos.y, width, plotHeight);
        SelectedJob.tradeVolumeHistory.DrawPlot(rect);
        return plotHeight;
    }

    protected override void DoTabContents(Rect canvas)
    {
        var entriesWidth = canvas.width * 3 / 5f;
        var entriesRect = new Rect(0f, 0f, entriesWidth, canvas.height);
        var sideRect = new Rect(
            entriesRect.xMax + Margin,
            0f,
            canvas.width - entriesWidth - Margin,
            canvas.height
        );

        Widgets.DrawMenuSection(sideRect);

        DrawEntriesPanel(entriesRect);
        DrawSidePanel(sideRect);
    }
}
