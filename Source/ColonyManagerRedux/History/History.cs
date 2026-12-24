// History.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Text;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// Stores and manages historical data for manager jobs, including plotting and update logic.
/// </summary>
[HotSwappable]
public partial class History : IExposable
{
    /// <summary>
    /// The default color used for history plot lines.
    /// </summary>
    public static readonly Color DefaultLineColor = Color.white;

    /// <summary>
    /// Gets an array of all possible <see cref="Period"/> values.
    /// </summary>
    public static readonly Period[] Periods = Enum.GetValues<Period>();

    internal const int EntriesPerInterval = 100;

    // How often to record a value for a given period
    private const int IntervalPerDay = GenDate.TicksPerDay / EntriesPerInterval;
    private const int IntervalPerMonth = GenDate.TicksPerTwelfth / EntriesPerInterval;
    private const int IntervalPerYear = GenDate.TicksPerYear / EntriesPerInterval;

    internal readonly List<Chapter> _chaptersShown = [];

    // Settings for plot
    private bool _allowTogglingLegend = true;

    /// <summary>
    /// Gets or sets whether the legend can be toggled in the plot.
    /// </summary>
    public bool AllowTogglingLegend
    {
        get => _allowTogglingLegend;
        set => _allowTogglingLegend = value;
    }
    private bool _drawInlineLegend = true;

    /// <summary>
    /// Gets or sets whether to draw the legend inline with the plot.
    /// </summary>
    public bool DrawInlineLegend
    {
        get => _drawInlineLegend;
        set => _drawInlineLegend = value;
    }
    private bool _drawOptions = true;

    /// <summary>
    /// Gets or sets whether to draw options for the plot.
    /// </summary>
    public bool DrawOptions
    {
        get => _drawOptions;
        set => _drawOptions = value;
    }

    /// <summary>
    /// Gets or sets whether the options menu offers only copying the plotted values as CSV,
    /// without the period label next to it, for plots whose period is picked elsewhere.
    /// </summary>
    public bool CopyOnlyOptions { get; set; }

    private bool _drawTargetLine = true;

    /// <summary>
    /// Gets or sets whether to draw the target line in the plot.
    /// </summary>
    public bool DrawTargetLine
    {
        get => _drawTargetLine;
        set => _drawTargetLine = value;
    }

    // Shared settings
    private Period _periodShown = Period.Day;

    /// <summary>
    /// Gets or sets the period currently shown in the plot.
    /// </summary>
    public Period PeriodShown
    {
        get => _periodShown;
        set => _periodShown = value;
    }
    private string _yAxisSuffix = string.Empty;

    /// <summary>
    /// Gets or sets the suffix for the Y axis label.
    /// </summary>
    public string YAxisSuffix
    {
        get => _yAxisSuffix;
        set => _yAxisSuffix = value;
    }

    // each chapter holds the history for all periods.
    internal List<Chapter> _chapters = [];

    /// <summary>
    /// The number of chapters (series) this history is currently recording.
    /// </summary>
    public int ChapterCount => _chapters.Count;

    // Lazily built lookup from ThingDef to chapter for Update/UpdateThingCountAndMax, so those
    // hot paths don't do an O(n) Find per value. Not scribed; rebuilt on first access after
    // being invalidated by anything that changes _chapters' contents.
    private Dictionary<ThingDef, Chapter> ChaptersByThingDef
    {
        get
        {
            if (field == null || field.Count == 0)
            {
                field = [];
                foreach (var chapter in _chapters)
                {
                    if (chapter.ThingDefCount.thingDef != null)
                    {
                        field[chapter.ThingDefCount.thingDef] = chapter;
                    }
                }
            }
            return field;
        }
    }

    // for scribe.
    /// <summary>
    /// Default constructor for scribing only.
    /// </summary>
    public History() { }

    internal History(List<ManagerJobHistoryChapterDef> chapters)
    {
        _chapters.AddRange(chapters.Select(NewChapter));

        // show all by default
        _chaptersShown.AddRange(_chapters);
    }

    private static Chapter NewChapter(ManagerJobHistoryChapterDef def) =>
        new(new ManagerJobHistoryChapterDefLabel(def), EntriesPerInterval, def.color) { def = def };

    /// <summary>
    /// Makes the chapters those of <paramref name="defs"/>, in the same order, since values are
    /// recorded by the chapters' positions. Chapters already there keep their values, new ones
    /// start with zeros, and those of other defs are removed.
    /// </summary>
    internal void MatchChaptersTo(List<ManagerJobHistoryChapterDef> defs)
    {
        if (_chapters.Select(c => c.def).SequenceEqual(defs))
        {
            return;
        }

        List<Chapter> unmatched = [.. _chapters];
        var entryCounts = EntryCounts();
        List<Chapter> matched = [];
        foreach (var def in defs)
        {
            var index = unmatched.FindIndex(c => c.def == def);
            if (index >= 0)
            {
                matched.Add(unmatched[index]);
                unmatched.RemoveAt(index);
            }
            else
            {
                var chapter = NewChapter(def);
                FillWithZeros(chapter, entryCounts);
                matched.Add(chapter);
            }
        }
        _chapters = matched;

        _chaptersShown.Clear();
        _chaptersShown.AddRange(_chapters);
        graphRenderer = null;
    }

    /// <summary>
    /// The number of entries the chapters have for each period, or zeros if there are no chapters.
    /// </summary>
    private int[] EntryCounts() =>
        _chapters.Count > 0
            ? [.. _chapters[0].counts.Select(c => c.Size)]
            : new int[Periods.Length];

    /// <summary>
    /// Fills a new chapter up to <paramref name="entryCounts"/> entries per period, so that it has
    /// as many as the other chapters in its graph.
    /// </summary>
    private static void FillWithZeros(Chapter chapter, int[] entryCounts)
    {
        for (var i = 0; i < entryCounts.Length; i++)
        {
            // A new chapter's buffers already have a single 0 entry (see Chapter.BuildBuffers).
            for (var j = 1; j < entryCounts[i]; j++)
            {
                chapter.counts[i].PushBack(0);
            }
        }
    }

    /// <summary>
    /// Creates a new history with the specified labels and optional colors.
    /// </summary>
    /// <param name="labels">The labels for each chapter.</param>
    /// <param name="colors">Optional colors for each chapter.</param>
    public History(HistoryLabel[] labels, Color[]? colors = null)
    {
        ArgumentNullException.ThrowIfNull(labels);

        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"History created: {string.Join(", ", labels.Select(l => l.ToString()))}"
        );

        // get range of colors if not set
        // default to white for single line
        colors =
            colors is { Length: > 0 } ? colors
            : labels.Length == 1 ? [DefaultLineColor]
            // rainbow!
            : HSV_Helper.Range(labels.Length);

        // create a chapter for each label
        for (var i = 0; i < labels.Length; i++)
        {
            _chapters.Add(new Chapter(labels[i], EntriesPerInterval, colors[i % colors.Length]));
        }

        // show all by default
        _chaptersShown.AddRange(_chapters);
    }

    /// <summary>
    /// Creates a new history with the specified thing counts and optional colors.
    /// </summary>
    /// <param name="thingCounts">The thing counts for each chapter.</param>
    /// <param name="colors">Optional colors for each chapter.</param>
    public History(ThingDefCount[] thingCounts, Color[]? colors = null)
    {
        ArgumentNullException.ThrowIfNull(thingCounts);

        // get range of colors if not set
        // default to white for single line
        colors =
            colors is { Length: > 0 } ? colors
            : thingCounts.Length == 1 ? [Color.white]
            // rainbow!
            : HSV_Helper.Range(thingCounts.Length);

        // create a chapter for each label
        for (var i = 0; i < thingCounts.Length; i++)
        {
            _chapters.Add(
                new Chapter(
                    new ThingDefCountClass(thingCounts[i].ThingDef, thingCounts[i].Count),
                    EntriesPerInterval,
                    colors[i % colors.Length]
                )
            );
        }

        // show all by default
        _chaptersShown.AddRange(_chapters);
    }

    /// <summary>
    /// Gets whether the current tick is an update tick for any period.
    /// </summary>
    public static bool IsUpdateTick => IsUpdateTickFor(Find.TickManager.TicksGame);

    /// <summary>
    /// True if <paramref name="ticksGame"/> is an update tick boundary for any period.
    /// </summary>
    /// <remarks>Kept separate from <see cref="IsUpdateTick"/> so this is unit-testable
    /// without a live <see cref="TickManager"/>.</remarks>
    internal static bool IsUpdateTickFor(int ticksGame) =>
        Periods.Any(p => ticksGame % PeriodTickInterval(p) == 0);

    /// <inheritdoc/>
    public void ExposeData()
    {
        // settings
        Scribe_Values.Look(ref _allowTogglingLegend, "allowToggingLegend", true);
        Scribe_Values.Look(ref _drawInlineLegend, "showLegend", true);
        Scribe_Values.Look(ref _drawTargetLine, "drawTargetLine", true);
        Scribe_Values.Look(ref _drawOptions, "drawOptions", true);
        Scribe_Values.Look(ref _periodShown, "periodShown", Period.Day);
        Scribe_Values.Look(ref _yAxisSuffix, "suffix", "");

        // Nothing records values for a chapter whose def isn't loaded, and values are recorded by
        // the chapters' positions.
        ScribeMissingUtility.RemoveEntriesOfMissingDef<ManagerJobHistoryChapterDef>("chapters");
        Scribe_Collections.Look(ref _chapters, "chapters", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            // Scribe loads a missing list, and an entry that it can't read, as null.
            _chapters ??= [];
            _ = _chapters.RemoveAll(c => c == null);
        }

        // some post load tweaks
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            // set chapters shown to the newly loaded chapters (instead of the default created empty chapters).
            _chaptersShown.Clear();
            _chaptersShown.AddRange(_chapters);
            ChaptersByThingDef.Clear();
        }
    }

    /// <summary>
    /// Gets the tick interval for the specified period.
    /// </summary>
    /// <param name="period">The period to get the interval for.</param>
    /// <returns>The tick interval for the period.</returns>
    public static int PeriodTickInterval(Period period) =>
        period switch
        {
            Period.Month => IntervalPerMonth,
            Period.Year => IntervalPerYear,
            Period.Day => IntervalPerDay,
            _ => throw new NotImplementedException(),
        };

    /// <summary>
    /// The shown chapters that have a positive (or, for <paramref name="negativeOnly"/>, negative)
    /// value in <paramref name="period"/> when filtering, in chapter order.
    /// </summary>
    internal static List<Chapter> SelectChaptersToDraw(
        IEnumerable<Chapter> shown,
        IReadOnlyList<Chapter> all,
        Period period,
        bool positiveOnly,
        bool negativeOnly
    ) =>
        [
            .. shown
                .Where(chapter => !positiveOnly || chapter.counts[(int)period].Any(i => i > 0))
                .Where(chapter => !negativeOnly || chapter.counts[(int)period].Any(i => i < 0))
                .OrderBy(chapter => IndexOf(all, chapter)),
        ];

    private static int IndexOf(IReadOnlyList<Chapter> chapters, Chapter chapter)
    {
        for (var i = 0; i < chapters.Count; i++)
        {
            if (chapters[i] == chapter)
            {
                return i;
            }
        }
        return -1;
    }

    private GraphRenderer? graphRenderer;
    private readonly List<Chapter> _tmpChapters = [];

    /// <summary>
    /// Draws the plot for the history, including legend and options.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw.</param>
    /// <param name="positiveOnly">Whether to show only positive chapters.</param>
    /// <param name="negativeOnly">Whether to show only negative chapters.</param>
    public void DrawPlot(in Rect rect, bool positiveOnly = false, bool negativeOnly = false)
    {
        var recordHistoricalData = ColonyManagerReduxMod.Settings.RecordHistoricalData;

        var sign = negativeOnly ? -1 : 1;

        graphRenderer ??= new([
            .. _chapters.Select(c =>
            {
                c.GraphSeries ??= new GraphSeries()
                {
                    Color = c.LineColor,
                    Label = c.label.Label,
                    UnitLabel = c.ChapterSuffix ?? "",
                };
                return c.GraphSeries;
            }),
        ])
        {
            LegendLabel = LanguageData.History.Legend,
            NoDataLabel = LanguageData.History.NoChapters,
        };

        graphRenderer.DrawInlineLegend = DrawInlineLegend;
        graphRenderer.DrawTargetLine = DrawTargetLine;
        graphRenderer.Interactive = recordHistoricalData;
        graphRenderer.MaxEntries = EntriesPerInterval;
        graphRenderer.YAxisUnitLabel = YAxisSuffix;

        foreach (var chapter in _chapters)
        {
            chapter.GraphSeries!.Hidden = true;
        }

        // subset chapters
        _tmpChapters.AddRange(
            SelectChaptersToDraw(_chaptersShown, _chapters, PeriodShown, positiveOnly, negativeOnly)
        );
        using var _ = new DoOnDispose(_tmpChapters.Clear);

        foreach (var chapter in _tmpChapters)
        {
            chapter.GraphSeries!.Hidden = false;
        }

        graphRenderer.DrawGraph(
            rect,
            [.. _tmpChapters.Select(c => c.ValuesFor(PeriodShown, sign))],
            [.. _tmpChapters.Select(c => c.TargetsFor(PeriodShown, sign))]
        );

        // period / variables picker
        if (DrawOptions)
        {
            var switchRect = new Rect(
                rect.xMax - SmallIconSize - Margin,
                rect.yMin + Margin,
                SmallIconSize,
                SmallIconSize
            );
            if (recordHistoricalData)
            {
                Widgets.DrawHighlightIfMouseover(switchRect);
                if (Widgets.ButtonImage(switchRect, Resources.Cog))
                {
                    Find.WindowStack.Add(
                        new FloatMenu(OptionsMenuOptions(positiveOnly, negativeOnly))
                    );
                }
            }
            else
            {
                GUI.DrawTexture(switchRect, Resources.Cog);
            }

            IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
                Widgets.DrawRectFast(switchRect, ColorLibrary.Aquamarine.ToTransparent(.5f))
            );

            if (!CopyOnlyOptions)
            {
                DrawPeriodLabel(switchRect);
            }
        }

        if (!recordHistoricalData)
        {
            Widgets.DrawRectFast(rect, Color.white.ToTransparent(.2f));
            var bgRect = new Rect(rect);
            bgRect.yMin += (rect.height / 2) - 50f;
            bgRect.yMax -= (rect.height / 2) - 50f;
            bgRect = bgRect.ContractedBy(10f);
            Widgets.DrawRectFast(bgRect, Color.black.ToTransparent(.8f));
            IlyvionWidgets.Label(
                new(rect) { height = rect.height - 15f },
                LanguageData.History.HistoryRecordingDisabled,
                TextAnchor.MiddleCenter,
                GameFont.Medium
            );
            IlyvionWidgets.Label(
                new(rect) { y = rect.y + 20, height = rect.height - 15f },
                "(" + LanguageData.History.ClickToEnableHistoryRecording + ")",
                TextAnchor.MiddleCenter,
                GameFont.Small
            );

            if (Widgets.ButtonInvisible(rect, false))
            {
                ColonyManagerReduxMod.Settings.RecordHistoricalData = true;
                ColonyManagerReduxMod.Settings.Write();
            }
        }
    }

    private void DrawPeriodLabel(Rect switchRect)
    {
        using var _f = GUIScope.Font(GameFont.Tiny);
        var periodShown =
            LanguageData.History.Period + ": " + LanguageData.History.PeriodShown(PeriodShown);
        var labelSize = Text.CalcSize(periodShown);

        var labelRect = switchRect;
        labelRect.width = labelSize.x;
        labelRect.height = labelSize.y;
        labelRect.x -= Margin + labelRect.width;
        GUI.color = Color.white;
        Widgets.Label(labelRect, periodShown);

        IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
            Widgets.DrawRectFast(labelRect, ColorLibrary.Khaki.ToTransparent(.5f))
        );
    }

    /// <summary>
    /// The options (cog) menu's entries for a plot drawn with <paramref name="positiveOnly"/>
    /// and <paramref name="negativeOnly"/>.
    /// </summary>
    internal List<FloatMenuOption> OptionsMenuOptions(bool positiveOnly, bool negativeOnly)
    {
        var copyAsCsv = new FloatMenuOption(
            LanguageData.History.CopyAsCsv.Self,
            delegate
            {
                GUIUtility.systemCopyBuffer = ToCsv(PeriodShown, positiveOnly, negativeOnly);
                Messages.Message(
                    LanguageData.History.CopyAsCsv.Done,
                    MessageTypeDefOf.TaskCompletion,
                    false
                );
            }
        );
        if (CopyOnlyOptions)
        {
            return [copyAsCsv];
        }

        var options = Periods
            .Select(p => new FloatMenuOption(
                LanguageData.History.Period
                    + ": "
                    + LanguageData.History.PeriodShown(p).CapitalizeFirst(),
                () => PeriodShown = p
            ))
            .ToList();
        // add option to show/hide legend if appropriate.
        if (AllowTogglingLegend && _chapters.Count > 1)
        {
            options.Add(
                new FloatMenuOption(
                    LanguageData.History.ShowHideLegend,
                    delegate
                    {
                        DrawInlineLegend = !DrawInlineLegend;
                    }
                )
            );
        }

        options.Add(copyAsCsv);

        options.Add(
            new FloatMenuOption(
                LanguageData.History.ClearThisJob.Self,
                delegate
                {
                    Find.WindowStack.Add(
                        new Dialog_Confirm(LanguageData.History.ClearThisJob.Confirm, Clear)
                    );
                }
            )
        );

        return options;
    }

    /// <summary>
    /// The recorded values of every chapter in <paramref name="period"/> as CSV: an entry index
    /// column, then a column per chapter and a target column per chapter that has targets, with
    /// one row per entry, oldest first. Shorter chapters are aligned on their newest entry.
    /// <paramref name="positiveOnly"/> and <paramref name="negativeOnly"/> keep the chapters and
    /// signs that <see cref="DrawPlot"/> plots for them.
    /// </summary>
    internal string ToCsv(Period period, bool positiveOnly = false, bool negativeOnly = false)
    {
        var sign = negativeOnly ? -1 : 1;
        List<(string header, int[] values)> columns = [];
        foreach (
            var chapter in SelectChaptersToDraw(
                _chapters,
                _chapters,
                period,
                positiveOnly,
                negativeOnly
            )
        )
        {
            var label = chapter.label.Label;
            columns.Add((label, chapter.ValuesFor(period, sign)));
            if (chapter.TargetsFor(period, sign) is { } chapterTargets)
            {
                columns.Add(
                    ((string)LanguageData.History.CopyAsCsv.TargetHeader(label), chapterTargets)
                );
            }
        }

        var rows = columns.Count == 0 ? 0 : columns.Max(c => c.values.Length);
        var csv = new StringBuilder();
        _ = csv.Append(CsvField(LanguageData.History.CopyAsCsv.EntryHeader));
        foreach (var (header, _) in columns)
        {
            _ = csv.Append(',').Append(CsvField(header));
        }
        _ = csv.Append("\r\n");

        for (var row = 0; row < rows; row++)
        {
            _ = csv.Append((row + 1).ToString(CultureInfo.InvariantCulture));
            foreach (var (_, values) in columns)
            {
                _ = csv.Append(',');
                var index = row - (rows - values.Length);
                if (index >= 0)
                {
                    _ = csv.Append(values[index].ToString(CultureInfo.InvariantCulture));
                }
            }
            _ = csv.Append("\r\n");
        }
        return csv.ToString();
    }

    internal static string CsvField(string value) =>
        value.IndexOfAny(['"', ',', '\r', '\n']) >= 0
#if v1_5
            ? "\"" + value.Replace("\"", "\"\"") + "\""
#else
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
#endif
            : value;

    /// <summary>
    /// Clears all recorded historical data (counts, targets, and observed maximums) for every
    /// chapter, without removing the chapters themselves.
    /// </summary>
    public void Clear()
    {
        foreach (var chapter in _chapters)
        {
            chapter.Clear();
        }
    }

    /// <summary>
    /// Updates the history with new counts and targets for each chapter, joining
    /// <paramref name="values"/> to chapters by <see cref="ThingDefCountClass.thingDef"/> rather
    /// than by position, since a chapter's index can drift out of step with the current
    /// <see cref="ThingDef"/> ordering (e.g. after mods adding/removing power buildings shift
    /// <c>DefDatabase&lt;ThingDef&gt;</c>'s ordering) even though the chapters themselves survive.
    /// </summary>
    /// <param name="tick">The current tick.</param>
    /// <param name="values">The thing def, count and target for each chapter.</param>
    public void Update(int tick, params (ThingDef thingDef, int count, int target)[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        foreach (var (thingDef, count, target) in values)
        {
            if (!ChaptersByThingDef.TryGetValue(thingDef, out var chapter))
            {
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"History updated with a value for {thingDef}, which has no matching chapter"
                );
                continue;
            }

            chapter.Add(count, target, tick);
        }
    }

    /// <summary>
    /// Updates the history with new counts and targets for each chapter.
    /// </summary>
    /// <param name="tick">The current tick.</param>
    /// <param name="counts">The counts for each chapter.</param>
    /// <param name="targets">The targets for each chapter.</param>
    public void Update(int tick, int[] counts, int[] targets)
    {
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentNullException.ThrowIfNull(targets);

        if (counts.Length != _chapters.Count || targets.Length != _chapters.Count)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"History updated with incorrect number of chapters; got counts={counts.Length} and targets={targets.Length}, expected {_chapters.Count}"
            );
        }

        for (var i = 0; i < counts.Length; i++)
        {
            _chapters[i].Add(counts[i], targets[i], tick);
        }
    }

    /// <summary>
    /// Updates the maximum values for each chapter.
    /// </summary>
    /// <param name="maxes">The maximum values for each chapter.</param>
    public void UpdateMax(params int[] maxes)
    {
        ArgumentNullException.ThrowIfNull(maxes);

        if (maxes.Length != _chapters.Count)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"History maxes updated with incorrect number of chapters; got {maxes.Length}, expected {_chapters.Count}"
            );
        }

        for (var i = 0; i < maxes.Length; i++)
        {
            _chapters[i].TrueMax = maxes[i];
        }
    }

    /// <summary>
    /// Updates the thing count and maximum for each chapter, joining <paramref name="values"/>
    /// to chapters by <see cref="ThingDefCountClass.thingDef"/> rather than by position - see
    /// <see cref="Update(int, ValueTuple{ThingDef, int, int}[])"/> for why.
    /// </summary>
    /// <param name="values">The thing def, count and maximum for each chapter.</param>
    public void UpdateThingCountAndMax(IEnumerable<(ThingDef thingDef, int count, int max)> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        foreach (var (thingDef, count, max) in values)
        {
            if (!ChaptersByThingDef.TryGetValue(thingDef, out var chapter))
            {
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"History updated with a value for {thingDef}, which has no matching chapter"
                );
                continue;
            }

            if (chapter.ThingDefCount.count != count)
            {
                chapter.TrueMax = max;
                chapter.ThingDefCount.count = count;
            }
        }
    }

    /// <summary>
    /// Updates the thing counts for each chapter.
    /// </summary>
    /// <param name="counts">The thing counts for each chapter.</param>
    public void UpdateThingCounts(params int[] counts)
    {
        ArgumentNullException.ThrowIfNull(counts);

        if (counts.Length != _chapters.Count)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"History updated with incorrect number of chapters; got {counts.Length}, expected {_chapters.Count}"
            );
        }

        for (var i = 0; i < counts.Length; i++)
        {
            _chapters[i].ThingDefCount.count = counts[i];
        }
    }

    /// <summary>
    /// Updates the thing definitions and colors for each chapter.
    /// </summary>
    /// <param name="newTraderDefs">The new thing definitions.</param>
    /// <param name="colors">Optional colors for each chapter.</param>
    public void UpdateThingDefs(in List<ThingDef> newTraderDefs, Color[]? colors = null) =>
        UpdateThingDefs(newTraderDefs, false, colors);

    /// <summary>
    /// Updates the thing definitions and colors for each chapter.
    /// </summary>
    /// <param name="newTraderDefs">The new thing definitions.</param>
    /// <param name="removalsExpected">
    /// Whether chapters for defs missing from <paramref name="newTraderDefs"/> are removed as a
    /// normal part of editing the tracked defs; if not, each removal logs a warning.
    /// </param>
    /// <param name="colors">Optional colors for each chapter.</param>
    public void UpdateThingDefs(
        in List<ThingDef> newTraderDefs,
        bool removalsExpected,
        Color[]? colors = null
    )
    {
        // So we don't modify a list passed to us
        List<ThingDef> traderDefs = [.. newTraderDefs];
        var previouslyKnown = _chapters.ToHashSet();

        // get range of colors if not set
        // default to white for single line
        colors ??=
            traderDefs.Count == 1
                ? [Color.white]
                // rainbow!
                : HSV_Helper.Range(traderDefs.Count);

        for (var i = _chapters.Count - 1; i >= 0; i--)
        {
            var chapter = _chapters[i];
            if (!traderDefs.Remove(chapter.ThingDefCount.thingDef))
            {
                if (removalsExpected)
                {
                    ColonyManagerReduxMod.Instance.LogDebug(
                        "Removing thingDef chapter "
                            + chapter.ThingDefCount.thingDef
                            + " because it is no longer tracked."
                    );
                    _chapters.RemoveAt(i);
                    continue;
                }

                // Attempted to remove a def we don't actually have. This most likely means it's a
                // building that no longer exists. Let's remove it.
                ColonyManagerReduxMod.Instance.LogWarning(
                    "Removing thingDef chapter "
                        + (chapter.ThingDefCount.thingDef?.defName ?? chapter.MissingThingDefName)
                        + " because it no longer exists. "
                        + "(Most likely cause: a mod with a building consuming/producing power "
                        + "was removed.)"
                );
                _chapters.RemoveAt(i);
            }
        }
        if (traderDefs.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogDebug("New defs: " + traderDefs.Join(t => t.defName));

            // create a chapter for each new def
            var currentChapterCount = _chapters.Count;
            var entryCounts = EntryCounts();
            for (var i = 0; i < traderDefs.Count; i++)
            {
                Chapter chapter = new(
                    new ThingDefCountClass(traderDefs[i], 0),
                    EntriesPerInterval,
                    colors[(currentChapterCount + i) % colors.Length]
                );
                FillWithZeros(chapter, entryCounts);
                _chapters.Add(chapter);
            }
        }

        ChaptersByThingDef.Clear();

        _ = _chaptersShown.RemoveAll(c => !_chapters.Contains(c));
        _chaptersShown.AddRange(
            _chapters.Where(c => !_chaptersShown.Contains(c) && !previouslyKnown.Contains(c))
        );
        graphRenderer = null;
    }
}

/// <summary>
/// Represents the period for which history is tracked (day, month, year).
/// </summary>
public enum Period
{
    /// <summary>
    /// Daily period.
    /// </summary>
    Day = 0,

    /// <summary>
    /// Monthly period.
    /// </summary>
    Month = 1,

    /// <summary>
    /// Yearly period.
    /// </summary>
    Year = 2,
}
