// Trigger_Threshold.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Runtime.ExceptionServices;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// Represents a trigger that activates based on a threshold value for a product or resource.
/// </summary>
[HotSwappable]
public sealed class Trigger_Threshold : Trigger
{
    /// <summary>
    /// Supported comparison operations for the threshold trigger.
    /// </summary>
    public enum Ops
    {
        /// <summary>
        /// The current count is less than the target count.
        /// </summary>
        LowerThan,

        /// <summary>
        /// The current count is equal to the target count.
        /// </summary>
        Equals,

        /// <summary>
        /// The current count is greater than the target count.
        /// </summary>
        HigherThan,

        /// <summary>
        /// The current count is not equal to the target count.
        /// </summary>
        NotEquals,

        /// <summary>
        /// There is no threshold: the job is always active, whatever the current count is, and
        /// the target count is ignored.
        /// </summary>
        NoThreshold,
    }

    /// <summary>
    /// Indicates which direction, if any, a job should move its managed count in order to
    /// satisfy this trigger.
    /// </summary>
    public enum Directive
    {
        /// <summary>
        /// The count should be increased (e.g. more designations should be added).
        /// </summary>
        Increase,

        /// <summary>
        /// The count should be decreased (e.g. designations should be removed).
        /// </summary>
        Decrease,

        /// <summary>
        /// The count already satisfies the trigger; no directional change is needed.
        /// </summary>
        Hold,
    }

    /// <summary>
    /// All defined <see cref="Ops"/> values, in order of preference — the first entry is used
    /// as the fallback/default op (see <see cref="DefaultOp"/>).
    /// </summary>
    public static readonly IReadOnlyList<Ops> AllOps =
    [
        Ops.LowerThan,
        Ops.Equals,
        Ops.HigherThan,
        Ops.NotEquals,
        Ops.NoThreshold,
    ];

    /// <summary>
    /// Ops usable by jobs that can only add to their tracked count (via designations) or
    /// stop/undo pending work — never actively deplete stock that's already been collected.
    /// Excludes <see cref="Ops.HigherThan"/>, whose entire purpose is driving an active
    /// decrease.
    /// </summary>
    public static readonly IReadOnlyList<Ops> AccumulationOnlyOps =
    [
        Ops.LowerThan,
        Ops.Equals,
        Ops.NotEquals,
        Ops.NoThreshold,
    ];

    private IReadOnlyList<Ops> _supportedOps;
    private HashSet<Ops> _supportedOpsSet;

    /// <summary>
    /// Gets the set of <see cref="Ops"/> values that the owning job supports.
    /// </summary>
    public IReadOnlyCollection<Ops> SupportedOps => _supportedOpsSet;

    /// <summary>
    /// Gets the op used as this job's default and as the fallback when a saved game specifies
    /// an op that's no longer in <see cref="SupportedOps"/> — the first entry of the
    /// <c>supportedOps</c> collection passed to the constructor.
    /// </summary>
    public Ops DefaultOp => _supportedOps[0];

    /// <summary>
    /// Gets whether the given <paramref name="op"/> is supported by the owning job.
    /// </summary>
    public bool SupportsOp(Ops op) => _supportedOpsSet.Contains(op);

    /// <summary>
    /// Narrows this trigger's supported ops to <paramref name="supportedOps"/>, migrating the
    /// current op to its new <see cref="DefaultOp"/> if it's no longer supported.
    /// </summary>
    /// <param name="supportedOps">
    /// The <see cref="Ops"/> values the owning job supports, in order of preference — see
    /// <see cref="DefaultOp"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="supportedOps"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="supportedOps"/> is empty.</exception>
    public void RestrictSupportedOps(IReadOnlyList<Ops> supportedOps)
    {
        ArgumentNullException.ThrowIfNull(supportedOps);
        if (supportedOps.Count == 0)
        {
            throw new ArgumentException(
                $"{nameof(supportedOps)} must not be empty.",
                nameof(supportedOps)
            );
        }
        InvalidateCount();
        _supportedOps = supportedOps;
        _supportedOpsSet = [.. supportedOps];

        if (!SupportsOp(op))
        {
            var unsupportedOp = op;
            op = MigrateUnsupportedOp(op, SupportedOps, DefaultOp);
            ColonyManagerReduxMod.Instance.LogWarningOnce(
                $"Trigger_Threshold operator '{unsupportedOp}' is no longer supported by "
                    + $"this job; falling back to {op}.",
                ref _hasReportedUnsupportedOperator
            );
        }
    }

    private bool allowAnyThreshold;

    /// <summary>
    /// Gets or sets whether any threshold is allowed (ignores parent filter restrictions).
    /// </summary>
    public bool AllowAnyThreshold
    {
        get => allowAnyThreshold;
        set
        {
            allowAnyThreshold = value;
            if (allowAnyThreshold)
            {
                ParentFilter = ThingFilter.CreateOnlyEverStorableThingFilter();
            }
        }
    }

    private bool countAllOnMap;

    /// <summary>
    /// Gets or sets whether to count all matching items on the map, not just in stockpiles.
    /// </summary>
    public bool CountAllOnMap
    {
        get => countAllOnMap;
        set
        {
            if (countAllOnMap != value)
            {
                countAllOnMap = value;
                InvalidateCount();
            }
        }
    }

    private bool countInstalledBuildings;

    /// <summary>
    /// Gets or sets whether to count installed buildings, not just packed ones. They are counted
    /// anywhere on the map, or only in <see cref="Stockpile"/> if one is set.
    /// </summary>
    public bool CountInstalledBuildings
    {
        get => countInstalledBuildings;
        set
        {
            if (countInstalledBuildings != value)
            {
                countInstalledBuildings = value;
                InvalidateCount();
            }
        }
    }

    private bool? _allowsBuildings;

    /// <summary>
    /// Gets whether the threshold filter allows any building, i.e. whether
    /// <see cref="CountInstalledBuildings"/> can affect the count.
    /// </summary>
    public bool AllowsBuildings =>
        _allowsBuildings ??= ThresholdFilter.AllowedThingDefs.Any(def =>
            def?.category == ThingCategory.Building
        );

    private int maxUpperThreshold;

    /// <summary>
    /// Gets or sets the maximum allowed value for the upper threshold.
    /// </summary>
    public int MaxUpperThreshold
    {
        get => maxUpperThreshold;
        set => maxUpperThreshold = value;
    }

    private Ops op;

    /// <summary>
    /// Gets or sets the comparison operation for the threshold.
    /// </summary>
    public Ops Op
    {
        get => op;
        set
        {
            op = value;
            _hasReportedIncorrectOperator = false;
        }
    }

    /// <summary>
    /// Gets whether the job's activity depends on the count, i.e. whether <see cref="Op"/> is
    /// anything but <see cref="Ops.NoThreshold"/>.
    /// </summary>
    public bool HasThreshold => op != Ops.NoThreshold;

    /// <summary>
    /// Gets the parent filter used for allowed things.
    /// </summary>
    public ThingFilter ParentFilter { get; private set; }

    private Zone_Stockpile? stockpile;

    /// <summary>
    /// Gets or sets the stockpile associated with this trigger.
    /// </summary>
    public Zone_Stockpile? Stockpile
    {
        get => stockpile;
        set
        {
            if (stockpile != value)
            {
                stockpile = value;
                InvalidateCount();
            }
        }
    }

    /// <summary>
    /// Gets a reference to the stockpile associated with this trigger. Writing through it
    /// doesn't refresh the cached count; set <see cref="Stockpile"/> to change the stockpile.
    /// </summary>
    [Obsolete(
        "Set Stockpile instead, which also refreshes the cached count; "
            + "this property will be removed in a future version."
    )]
    public ref Zone_Stockpile? StockpileRef => ref stockpile;

    /// <summary>
    /// How a threshold's target count is set.
    /// </summary>
    public enum TargetModes
    {
        /// <summary>
        /// The target is a fixed count.
        /// </summary>
        Fixed,

        /// <summary>
        /// The target is <see cref="TargetPerColonist"/> for each colonist (and, if asked for,
        /// each prisoner and guest), rounded up, plus <see cref="TargetBase"/>.
        /// </summary>
        PerColonist,
    }

    private int targetCount;

    /// <summary>
    /// Gets or sets the target count for the threshold. In
    /// <see cref="TargetModes.PerColonist"/> mode, it's computed from the colony's current
    /// population. Setting it switches the trigger to <see cref="TargetModes.Fixed"/> mode.
    /// Negative values are clamped to 0 - a negative target has no sensible meaning here and
    /// would otherwise flow unchanged into shortfall/scheduling math that assumes a non-negative
    /// count.
    /// </summary>
    public int TargetCount
    {
        get =>
            targetMode == TargetModes.PerColonist
                ? ComputePerColonistTarget(targetPerColonist, Population, targetBase)
                : targetCount;
        set
        {
            targetMode = TargetModes.Fixed;
            targetCount = ClampTargetCount(value);
        }
    }

    /// <summary>
    /// Gets <see cref="TargetCount"/>, or 0 when there is no threshold. Use it where a target is
    /// recorded, such as a history chapter's target line.
    /// </summary>
    public int EffectiveTargetCount => HasThreshold ? TargetCount : 0;

    private TargetModes targetMode;

    /// <summary>
    /// Gets or sets how the target count is set. Switching modes keeps the target about where it
    /// is: switching to <see cref="TargetModes.PerColonist"/> sets
    /// <see cref="TargetPerColonist"/> to the fixed target divided by the population, with no
    /// <see cref="TargetBase"/> (or, with nobody to count, makes the fixed target the
    /// <see cref="TargetBase"/>), and switching to <see cref="TargetModes.Fixed"/> sets the fixed
    /// target to the per-colonist target's current value.
    /// </summary>
    public TargetModes TargetMode
    {
        get => targetMode;
        set
        {
            if (targetMode == value)
            {
                return;
            }
            if (value == TargetModes.PerColonist)
            {
                (targetPerColonist, targetBase) = PerColonistTargetFor(
                    targetCount,
                    Population,
                    targetPerColonist
                );
            }
            else
            {
                targetCount = TargetCount;
            }
            targetMode = value;
        }
    }

    /// <summary>
    /// Gets whether the target count scales with the colony's population.
    /// </summary>
    public bool IsPerColonist => targetMode == TargetModes.PerColonist;

    private float targetPerColonist = 1f;

    /// <summary>
    /// Gets or sets the target amount per colonist in <see cref="TargetModes.PerColonist"/>
    /// mode. Rounded to two decimals; negative values are clamped to 0.
    /// </summary>
    public float TargetPerColonist
    {
        get => targetPerColonist;
        set => targetPerColonist = ClampTargetPerColonist(value);
    }

    private int targetBase;

    /// <summary>
    /// Gets or sets the amount added to the per-colonist target in
    /// <see cref="TargetModes.PerColonist"/> mode. Negative values are clamped to 0.
    /// </summary>
    public int TargetBase
    {
        get => targetBase;
        set => targetBase = ClampTargetCount(value);
    }

    private bool perColonistCountsPrisoners;

    /// <summary>
    /// Gets or sets whether a per-colonist target counts the colony's prisoners as well.
    /// </summary>
    public bool PerColonistCountsPrisoners
    {
        get => perColonistCountsPrisoners;
        set => perColonistCountsPrisoners = value;
    }

    private bool perColonistCountsGuests;

    /// <summary>
    /// Gets or sets whether a per-colonist target counts the colony's guests as well.
    /// </summary>
    public bool PerColonistCountsGuests
    {
        get => perColonistCountsGuests;
        set => perColonistCountsGuests = value;
    }

    /// <summary>
    /// Who a per-colonist target counts.
    /// </summary>
    public enum CountedPeople
    {
        /// <summary>
        /// Only the colonists.
        /// </summary>
        Colonists,

        /// <summary>
        /// The colonists and the colony's prisoners.
        /// </summary>
        ColonistsAndPrisoners,

        /// <summary>
        /// The colonists and the colony's guests.
        /// </summary>
        ColonistsAndGuests,

        /// <summary>
        /// The colonists, prisoners and guests.
        /// </summary>
        Everyone,
    }

    /// <summary>
    /// Gets or sets <see cref="PerColonistCountsPrisoners"/> and
    /// <see cref="PerColonistCountsGuests"/> together.
    /// </summary>
    public CountedPeople PerColonistCountedPeople
    {
        get =>
            (perColonistCountsPrisoners, perColonistCountsGuests) switch
            {
                (true, true) => CountedPeople.Everyone,
                (true, false) => CountedPeople.ColonistsAndPrisoners,
                (false, true) => CountedPeople.ColonistsAndGuests,
                _ => CountedPeople.Colonists,
            };
        set
        {
            perColonistCountsPrisoners =
                value is CountedPeople.ColonistsAndPrisoners or CountedPeople.Everyone;
            perColonistCountsGuests =
                value is CountedPeople.ColonistsAndGuests or CountedPeople.Everyone;
        }
    }

    /// <summary>
    /// Gets the number of people a per-colonist target is multiplied by: the colonists, plus the
    /// prisoners and guests if <see cref="PerColonistCountsPrisoners"/> and
    /// <see cref="PerColonistCountsGuests"/> say so.
    /// </summary>
    public int Population =>
        Job.Manager.Population.Count(perColonistCountsPrisoners, perColonistCountsGuests);

    /// <summary>
    /// Computes a per-colonist target: <paramref name="perColonist"/> times
    /// <paramref name="population"/>, rounded up, plus <paramref name="baseCount"/>.
    /// </summary>
    internal static int ComputePerColonistTarget(float perColonist, int population, int baseCount)
    {
        // Rounded to two decimals first, so float error such as 1.1 × 10 = 11.0000002 doesn't
        // round up a whole extra item.
        var scaled = Math.Ceiling(Math.Round((double)perColonist * population, 2));
        return (int)Math.Min(Math.Max(scaled + baseCount, 0), int.MaxValue);
    }

    internal static float ClampTargetPerColonist(float value) =>
        float.IsNaN(value) ? 0f : (float)Math.Round(Math.Max(0f, value), 2);

    // The per-colonist amount and base whose target is closest to targetCount without going under
    // it. With nobody to count, the target becomes the base and the amount is left as it is.
    internal static (float PerColonist, int Base) PerColonistTargetFor(
        int targetCount,
        int population,
        float currentPerColonist
    )
    {
        if (population <= 0)
        {
            return (currentPerColonist, targetCount);
        }
        var amount = (float)Math.Ceiling(targetCount * 100.0 / population) / 100f;
        return (ClampTargetPerColonist(amount), 0);
    }

    // A slider over the per-colonist amount reaches about MaxUpperThreshold at the current
    // population, and always reaches the current amount.
    internal static int PerColonistSliderMax(int maxUpperThreshold, int population, float current)
    {
        var max = (int)Math.Ceiling((double)maxUpperThreshold / Math.Max(1, population));
        return Math.Max(Math.Max(1, max), (int)Math.Ceiling(current));
    }

    // Turning AllowAnyThreshold on resets the parent filter to everything storable; turning it
    // off restricts the threshold filter to what the parent filter allows.
    internal static (
        bool ResetParentFilter,
        bool DisallowAllOutsideParent
    ) DecideAllowAnyThresholdChange(bool wasOn, bool nowOn) => (nowOn && !wasOn, wasOn && !nowOn);

    // Kept separate from the TargetCount setter so it's unit-testable without constructing a
    // live Trigger_Threshold (its constructors require a real ManagerJob).
    internal static int ClampTargetCount(int value) => Math.Max(0, value);

    // Kept separate from the constructor so it's unit-testable without constructing a live
    // Trigger_Threshold. A freshly constructed ThingFilter leaves AllowedHitPointsPercents and
    // AllowedQualityLevels at their zeroed struct default (0%-0% hitpoints, no quality levels
    // allowed) rather than "allow everything", so a job created in the current session (before
    // any save/load round trip re-populates them) would otherwise reject every item.
    internal static ThingFilter CreateThresholdFilter(Action settingsChangedCallback)
    {
        var filter = new ThingFilter(settingsChangedCallback);
        filter.SetDisallowAll();
        filter.AllowedHitPointsPercents = FloatRange.ZeroToOne;
        filter.AllowedQualityLevels = QualityRange.All;
        return filter;
    }

    /// <summary>
    /// Gets a label representing the operation and target count, followed in
    /// <see cref="TargetModes.PerColonist"/> mode by how it's calculated (such as "&lt; 35 (10 ×
    /// 3 colonists (=30) + 5)"), or saying that there is no threshold.
    /// </summary>
    public string TargetLabel =>
        !HasThreshold ? $"({TargetCountLabel})"
        : IsPerColonist ? $"{OpString} {TargetCount} ({PerColonistSummary})"
        : $"{OpString} {TargetCount}";

    private string PerColonistSummary
    {
        get
        {
            var population = Job.Manager.Population;
            return FormatPerColonistSummary(
                targetPerColonist,
                population.Colonists,
                perColonistCountsPrisoners ? population.Prisoners : null,
                perColonistCountsGuests ? population.Guests : null,
                targetBase
            );
        }
    }

    /// <summary>
    /// Gets a label representing the operation and target count alone, or saying that there is
    /// no threshold.
    /// </summary>
    public string ShortTargetLabel =>
        HasThreshold ? $"{OpString} {TargetCount}" : $"({TargetCountLabel})";

    // the calculation without its result; people counted besides colonists are summed up as people
    internal static string FormatPerColonistSummary(
        float perColonist,
        int colonists,
        int? prisoners,
        int? guests,
        int baseCount
    )
    {
        var amount = perColonist.ToString("0.##", CultureInfo.InvariantCulture);
        var total = colonists + (prisoners ?? 0) + (guests ?? 0);
        var people =
            prisoners == null && guests == null
                ? CountOf(
                    colonists,
                    n => LanguageData.Threshold.PerColonist.Colonist(n),
                    n => LanguageData.Threshold.PerColonist.Colonists(n)
                )
                : CountOf(
                    total,
                    n => LanguageData.Threshold.PerColonist.Person(n),
                    n => LanguageData.Threshold.PerColonist.Persons(n)
                );
        return baseCount > 0
            ? LanguageData.Threshold.PerColonist.SummaryWithBase(
                amount,
                people,
                ComputePerColonistTarget(perColonist, total, 0),
                baseCount
            )
            : LanguageData.Threshold.PerColonist.Summary(amount, people);
    }

    private static string CountOf(int count, Func<int, string> one, Func<int, string> many) =>
        count == 1 ? one(count) : many(count);

    /// <summary>
    /// Gets a label for the target count alone, or one saying that there is no threshold.
    /// </summary>
    public string TargetCountLabel =>
        HasThreshold
            ? TargetCount.ToString(CultureInfo.InvariantCulture)
            : LanguageData.Threshold.NoThreshold.Inline;

    private ThingFilter thresholdFilter;

    /// <summary>
    /// Gets the filter used to determine which things are counted toward the threshold.
    /// </summary>
    public ThingFilter ThresholdFilter => thresholdFilter;
    private readonly CachedValue<int> _cachedCurrentCount = new(0, updated: false);

    // Schedules the display's refreshes of an expired count; its own value is unused, since a
    // refresh stores its count in _cachedCurrentCount.
    private readonly MultiTickCachedValue<int> _countRefresh;

    // Bumped by every settings change that affects the count; _countedGeneration is the
    // generation of the latest stored count.
    private int _countGeneration;
    private int _countedGeneration = -1;

    private string? _stockpile_scribe;

    /// <summary>
    /// Event invoked when settings are changed.
    /// </summary>
    public Action? SettingsChanged { get; set; }

    /// <summary>
    /// Event invoked when AllowAnyThreshold is changed.
    /// </summary>
    public Action? AllowAnyThresholdChanged { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Trigger_Threshold"/> class.
    /// Starts out supporting <see cref="AllOps"/>.
    /// </summary>
    /// <param name="job">The manager job associated with this trigger.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="job"/> is null.</exception>
    public Trigger_Threshold(ManagerJob job)
        : this(job, AllOps) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="Trigger_Threshold"/> class.
    /// </summary>
    /// <param name="job">The manager job associated with this trigger.</param>
    /// <param name="supportedOps">
    /// The <see cref="Ops"/> values the owning job supports, in order of preference — the
    /// first entry becomes <see cref="DefaultOp"/>, used both as this trigger's initial op and
    /// as the fallback when migrating a saved game whose op is no longer supported.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="job"/> or <paramref name="supportedOps"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="supportedOps"/> is empty.</exception>
    public Trigger_Threshold(ManagerJob job, IReadOnlyList<Ops> supportedOps)
        : base(job)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(supportedOps);
        if (supportedOps.Count == 0)
        {
            throw new ArgumentException(
                $"{nameof(supportedOps)} must not be empty.",
                nameof(supportedOps)
            );
        }
        _supportedOps = supportedOps;
        _supportedOpsSet = [.. _supportedOps];

        var settings = ColonyManagerReduxMod.Settings;
        countAllOnMap = settings.DefaultCountAllOnMap;
        countInstalledBuildings = settings.DefaultCountInstalledBuildings;

        ParentFilter = ThingFilter.CreateOnlyEverStorableThingFilter();

        thresholdFilter = CreateThresholdFilter(ThresholdFilter_SettingsChanged);

        op = DefaultOp;
        maxUpperThreshold = job.MaxUpperThreshold;
        targetCount = settings.DefaultTargetCount;

        TryCountCurrentItems = TryCountCurrentItemsOnMap;
        CountCurrentItemsCoroutine = GetCurrentCountCoroutine;
        _countRefresh = new(0, RefreshCountCoroutine);
    }

    private void InvalidateCount()
    {
        _cachedCurrentCount.Invalidate();
        _allowsBuildings = null;
        _countGeneration++;
    }

    private void ThresholdFilter_SettingsChanged()
    {
        InvalidateCount();
        SettingsChanged?.Invoke();
    }

    internal delegate bool TryCountItems(out int count, out AggregateException? failure);

    /// <summary>Counts the items matching the threshold filter; replaceable by tests.</summary>
    internal TryCountItems TryCountCurrentItems { get; set; }

    private bool TryCountCurrentItemsOnMap(out int count, out AggregateException? failure) =>
        Job.Manager.map.TryCountProducts(
            ThresholdFilter,
            out count,
            out failure,
            stockpile,
            CountAllOnMap,
            CountInstalledBuildings
        );

    private int _lastSuccessfulCount;
    private ExceptionDispatchInfo? _countFailure;

    /// <summary>
    /// Gets whether the latest count failed. While it has, the display count is the last
    /// successful one.
    /// </summary>
    public bool CountFailed => _countFailure != null;

    /// <summary>
    /// Gets the current count of items matching the threshold filter. UI code should use
    /// <see cref="GetCurrentCountForDisplay"/> instead.
    /// </summary>
    /// <param name="cached">Whether to use the cached value if available.</param>
    /// <returns>The current count.</returns>
    /// <exception cref="AggregateException">Thrown if the latest count failed.</exception>
    public int GetCurrentCount(bool cached = true)
    {
        var count = GetCurrentCountSynchronously(cached);
        _countFailure?.Throw();
        return count;
    }

    /// <summary>
    /// Gets the current count of items matching the threshold filter without throwing. If the
    /// latest count failed, returns the last successful count and sets <see cref="CountFailed"/>.
    /// An expired count is refreshed by a coroutine, and the previous count is returned until
    /// it has finished; the first count, and the first one after a settings change, are counted
    /// right away.
    /// </summary>
    /// <param name="cached">
    /// Whether to use the cached value if available. If not, the count is counted right away.
    /// </param>
    /// <returns>The current count, or the last successful one if counting failed.</returns>
    public int GetCurrentCountForDisplay(bool cached = true)
    {
        if (!cached || _countedGeneration != _countGeneration)
        {
            return GetCurrentCountSynchronously(cached: false);
        }
        if (_cachedCurrentCount.TryGetValue(out var value))
        {
            return value;
        }
        _ = _countRefresh.DoUpdateIfNeeded();
        return _lastSuccessfulCount;
    }

    private int GetCurrentCountSynchronously(bool cached)
    {
        if (cached && _cachedCurrentCount.TryGetValue(out var value))
        {
            return value;
        }

        var generation = _countGeneration;
        return TryCountCurrentItems(out var count, out var failure) || failure is null
            ? StoreCount(count, generation)
            : StoreCountFailure(failure, generation);
    }

    private int StoreCount(int count, int generation)
    {
        _countFailure = null;
        _lastSuccessfulCount = count;
        _countedGeneration = generation;
        return _cachedCurrentCount.Update(count);
    }

    private int StoreCountFailure(AggregateException failure, int generation)
    {
        // Only the first failure in a row is logged, since a failing count is retried every
        // time the cache expires.
        if (_countFailure == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Counting the threshold items of job {Job.GetUniqueLoadID()} failed; "
                    + "showing the last successful count, and not logging further failures "
                    + $"until counting works again:\n{failure}"
            );
        }
        _countFailure = ExceptionDispatchInfo.Capture(failure);
        _countedGeneration = generation;
        return _cachedCurrentCount.Update(_lastSuccessfulCount);
    }

    /// <summary>Counts the items matching the threshold filter; replaceable by tests.</summary>
    internal Func<Boxed<int>, Coroutine> CountCurrentItemsCoroutine { get; set; }

    private Coroutine RefreshCountCoroutine(AnyBoxed<int> result)
    {
        var generation = _countGeneration;
        Boxed<int> count = new(0);
        var countHandle = MultiTickCoroutineManager.StartCoroutine(
            CountCurrentItemsCoroutine(count),
            debugHandle: $"{nameof(Trigger_Threshold)}.{nameof(CountCurrentItemsCoroutine)}"
        );
        yield return countHandle.ResumeWhenOtherCoroutineIsCompleted();

        // A count started before a settings change, or cancelled, counts nothing current.
        if (generation != _countGeneration || countHandle.IsCancelled)
        {
            yield break;
        }
        result.Value = countHandle.Exception is { } exception
            ? StoreCountFailure(
                new AggregateException("Counting the threshold items failed", exception),
                generation
            )
            : StoreCount(count.Value, generation);
    }

    /// <summary>
    /// Gets the current count for display, marked in red when the latest count failed.
    /// </summary>
    public string CurrentCountLabel =>
        Utilities.CountLabel(GetCurrentCountForDisplay(), CountFailed);

    /// <summary>
    /// Appends a note explaining the marked counts to <paramref name="tooltip"/> when the latest
    /// count, or counting the job's <see cref="ManagerJob.ExpectedAdditionalCount"/>, failed.
    /// </summary>
    /// <param name="tooltip">The tooltip to append the note to.</param>
    /// <returns>The tooltip, with the note if a count failed.</returns>
    public string WithCountFailureNote(string tooltip) =>
        Utilities.WithCountFailureNote(tooltip, CountFailed || Job.ExpectedAdditionalCountFailed);

    /// <summary>
    /// Gets a coroutine that updates the count of items matching the threshold filter.
    /// </summary>
    /// <param name="count">A boxed integer to store the result.</param>
    /// <returns>A coroutine for updating the count.</returns>
    public Coroutine GetCurrentCountCoroutine(Boxed<int> count) =>
        Job.Manager.map.CountProductsCoroutine(
            ThresholdFilter,
            count,
            stockpile,
            CountAllOnMap,
            CountInstalledBuildings
        );

    /// <summary>
    /// Gets a window displaying details for this threshold trigger.
    /// </summary>
    public WindowTriggerThresholdDetails DetailsWindow
    {
        get
        {
            var window = new WindowTriggerThresholdDetails(this)
            {
                closeOnClickedOutside = true,
                draggable = true,
            };
            return window;
        }
    }

    /// <summary>
    /// Gets whether the trigger is valid (at least one allowed def in the filter).
    /// </summary>
    public bool IsValid => ThresholdFilter.AllowedDefCount > 0;

    /// <summary>
    /// Gets the string representation of the current operation.
    /// </summary>
    public string OpString =>
        op switch
        {
            Ops.LowerThan => "<\u200B",
            Ops.Equals => "=",
            Ops.HigherThan => ">",
            Ops.NotEquals => "!=",
            Ops.NoThreshold => LanguageData.Threshold.NoThreshold.Self,
            _ => "?",
        };

    private bool _hasReportedIncorrectOperator;
    private bool _hasReportedUnsupportedOperator;

    /// <summary>
    /// Gets the current state of the trigger (whether the job should be active).
    /// </summary>
    public override bool State => !HasThreshold || !DoesCountMeetTarget(GetCurrentCount());

    /// <inheritdoc/>
    public override string StatusTooltip
    {
        get
        {
            if (Job.ExpectedAdditionalCount > 0 || Job.ExpectedAdditionalCountFailed)
            {
                var expected = Utilities.CountLabel(
                    Job.ExpectedAdditionalCount,
                    Job.ExpectedAdditionalCountFailed
                );
                return HasThreshold
                    ? LanguageData.Thresholds.ThresholdCountWithExpected(
                        CurrentCountLabel,
                        expected,
                        TargetLabel
                    )
                    : LanguageData.Thresholds.AlwaysActiveWithExpected(CurrentCountLabel, expected);
            }
            return HasThreshold
                ? LanguageData.Thresholds.ThresholdCount(CurrentCountLabel, TargetLabel)
                : LanguageData.Thresholds.AlwaysActive(CurrentCountLabel);
        }
    }

    /// <inheritdoc/>
    public override void DrawVerticalProgressBars(Rect progressRect, bool active)
    {
        progressRect.xMin += progressRect.width - 10;
        var tooltip = WithCountFailureNote(StatusTooltip);
        if (!HasThreshold)
        {
            TooltipHandler.TipRegion(progressRect, tooltip);
            return;
        }
        DrawVerticalProgressBar(
            progressRect,
            GetCurrentCountForDisplay(),
            TargetCount,
            tooltip,
            active,
            Resources.BarBackgroundActiveTexture,
            Job.ExpectedAdditionalCount
        );
    }

    /// <inheritdoc/>
    public override void DrawHorizontalProgressBars(Rect progressRect, bool active)
    {
        progressRect.height = SmallIconSize;
        var tooltip = WithCountFailureNote(StatusTooltip);
        if (!HasThreshold)
        {
            TooltipHandler.TipRegion(progressRect, tooltip);
            return;
        }
        DrawHorizontalProgressBar(
            progressRect,
            GetCurrentCountForDisplay(),
            TargetCount,
            tooltip,
            active,
            Resources.BarBackgroundActiveTexture,
            Job.ExpectedAdditionalCount
        );
    }

    /// <inheritdoc/>
    public override void DrawTriggerConfig(
        ref Vector2 cur,
        float width,
        float entryHeight,
        string? label = null,
        string? tooltip = null,
        List<Designation>? targets = null,
        Action? onOpenFilterDetails = null,
        Func<Designation, string?>? designationLabelGetter = null
    )
    {
        ArgumentNullException.ThrowIfNull(targets);

        var hasTargets = !targets.NullOrEmpty();

        if (!HasThreshold)
        {
            // The caller's label and tooltip describe a target.
            label = StatusTooltip;
            tooltip = LanguageData.Thresholds.AlwaysActiveTooltip(CurrentCountLabel);
        }

        if (label.NullOrEmpty())
        {
            label = LanguageData.Thresholds.ThresholdCount(CurrentCountLabel, TargetLabel) + ":";
        }

        if (tooltip.NullOrEmpty())
        {
            tooltip = LanguageData.Thresholds.ThresholdCountTooltip(
                CurrentCountLabel,
                ShortTargetLabel
            );
        }

        if (HasThreshold && IsPerColonist)
        {
            tooltip += "\n\n" + PerColonistFormula;
        }

        // target threshold; the label's text stays clear of the cog, and the row grows to fit it
        // if it needs more than one line
        var labelAreaWidth = width - (hasTargets ? SmallIconSize + (Margin * 2) : 0f);
        var labelTextWidth = labelAreaWidth - SmallIconSize - (Margin * 2);
        var oldFont = Text.Font;
        Text.Font = GameFont.Small;
        var labelHeight = Mathf.Max(entryHeight, Text.CalcHeight(label, labelTextWidth));
        Text.Font = oldFont;
        var thresholdLabelRect = new Rect(cur.x, cur.y, labelAreaWidth, labelHeight);
        var labelTextRect = new Rect(cur.x, cur.y, labelTextWidth, labelHeight);
        var detailsWindowButtonRect = new Rect(
            thresholdLabelRect.xMax - SmallIconSize - Margin,
            cur.y + ((labelHeight - SmallIconSize) / 2f),
            SmallIconSize,
            SmallIconSize
        );
        var targetsButtonRect = new Rect(
            thresholdLabelRect.xMax + Margin,
            cur.y + ((labelHeight - SmallIconSize) / 2f),
            SmallIconSize,
            SmallIconSize
        );
        cur.y += labelHeight;

        var thresholdRect = new Rect(cur.x, cur.y, width, SliderHeight);
        if (HasThreshold)
        {
            cur.y += SliderHeight;
        }

        Widgets.DrawHighlightIfMouseover(thresholdLabelRect);
        TooltipHandler.TipRegion(thresholdLabelRect, WithCountFailureNote(tooltip!));
        IlyvionWidgets.Label(labelTextRect, label!, TextAnchor.MiddleLeft);

        // add a little icon to mark interactivity
        GUI.color = Mouse.IsOver(thresholdLabelRect) ? GenUI.MouseoverColor : Color.white;
        GUI.DrawTexture(detailsWindowButtonRect, Resources.Cog);
        GUI.color = Color.white;
        if (Widgets.ButtonInvisible(thresholdLabelRect))
        {
            onOpenFilterDetails?.Invoke();
            Find.WindowStack.Add(DetailsWindow);
        }

        // target list
        if (hasTargets)
        {
            if (Widgets.ButtonImage(targetsButtonRect, Resources.Search))
            {
                var options = new List<FloatMenuOption>();
                foreach (var designation in targets!)
                {
                    var option = string.Empty;
                    Action? onClick = () =>
                        Find.WindowStack.TryRemove(typeof(MainTabWindow_Manager), false);
                    Action<Rect>? onHover = null;
                    if (designation.target.HasThing)
                    {
                        var thing = designation.target.Thing;
                        option = designationLabelGetter?.Invoke(designation) ?? thing.LabelCap;
                        onClick += () => CameraJumper.TryJumpAndSelect(thing);
                        onHover += (c) =>
                        {
                            if (!Find.CameraDriver.IsPanning())
                            {
                                CameraJumper.TryJump(thing);
                            }
                        };
                    }
                    else
                    {
                        var cell = designation.target.Cell;
                        if (cell.IsValid)
                        {
                            var map = designation.Map;
                            option =
                                designationLabelGetter?.Invoke(designation)
                                ?? cell.GetTerrain(map).LabelCap;
                            onClick += () => CameraJumper.TryJump(cell, map);
                            onHover += (c) =>
                            {
                                if (!Find.CameraDriver.IsPanning())
                                {
                                    CameraJumper.TryJump(cell, map);
                                }
                            };
                        }
                        else
                        {
                            option = "Invalid designation. This should never happen.";
                            onClick = null;
                        }
                    }

                    options.Add(
                        new FloatMenuOption(option, onClick, MenuOptionPriority.Default, onHover)
                    );
                }

                Find.WindowStack.Add(new FloatMenu(options));
            }
        }

        // var allowAnyThresholdLabel = "ColonyManagerRedux.Threshold.AllowAnyThreshold".Translate();
        // Text.Font = GameFont.Medium;
        // var allowAnyThresholdLabelHeight = Text.CalcHeight(allowAnyThresholdLabel, width - Margin);

        var allowAnyThresholdRect = new Rect(
            cur.x,
            cur.y,
            width,
            //allowAnyThresholdLabelHeight
            entryHeight
        );
        cur.y += entryHeight; //allowAnyThresholdLabelHeight;

        var currentAllowAnyThreshold = allowAnyThreshold;
        //allowAnyThresholdRect.height = allowAnyThresholdLabelHeight;
        Utilities.DrawToggle(
            allowAnyThresholdRect,
            LanguageData.Threshold.AllowAnyThreshold.Self,
            LanguageData.Threshold.AllowAnyThreshold.Tip,
            ref allowAnyThreshold,
            leaveRoomForAdditionalIcon: false
        );
        var (resetParentFilter, disallowAllOutsideParent) = DecideAllowAnyThresholdChange(
            currentAllowAnyThreshold,
            allowAnyThreshold
        );
        if (resetParentFilter)
        {
            ParentFilter = ThingFilter.CreateOnlyEverStorableThingFilter();
        }
        if (currentAllowAnyThreshold != allowAnyThreshold)
        {
            AllowAnyThresholdChanged?.Invoke();
        }
        if (disallowAllOutsideParent)
        {
            ThresholdFilter.SetDisallowAll(ParentFilter.AllowedThingDefs);
        }

        // var iconRect = new Rect(
        //     allowAnyThresholdRect.xMax - SmallIconSize - Margin,
        //     0f,
        //     SmallIconSize,
        //     SmallIconSize).CenteredOnYIn(allowAnyThresholdRect);
        // iconRect.x -= SmallIconSize + Margin;
        // TooltipHandler.TipRegion(
        //     iconRect,
        //     "ColonyManagerRedux.Threshold.AllowAnyThreshold.Warning".Translate());
        // GUI.color = allowAnyThreshold
        //     ? Resources.Orange
        //     : Color.grey;
        // GUI.DrawTexture(iconRect, Resources.Warning);
        // GUI.color = Color.white;

        var countAllOnMapRect = new Rect(cur.x, cur.y, width, entryHeight);
        cur.y += entryHeight;

        var currentCountAllOnMap = countAllOnMap;
        Utilities.DrawToggle(
            countAllOnMapRect,
            LanguageData.Threshold.CountAllOnMap.Self,
            LanguageData.Threshold.CountAllOnMap.Tip,
            ref countAllOnMap,
            true
        );
        if (currentCountAllOnMap != countAllOnMap)
        {
            InvalidateCount();
        }
        DrawCountInstalledBuildingsToggle(ref cur, width);
        if (HasThreshold)
        {
            DrawTargetSlider(thresholdRect);
            TooltipHandler.TipRegion(
                thresholdRect,
                IsPerColonist
                    ? LanguageData.Threshold.Slider.PerColonistTip
                    : LanguageData.Threshold.Slider.Tip
            );
        }
    }

    /// <summary>
    /// Draws a slider over the target: the fixed target count, from 0 to
    /// <see cref="MaxUpperThreshold"/>, or in <see cref="TargetModes.PerColonist"/> mode the
    /// whole amount per colonist.
    /// </summary>
    /// <param name="rect">Where to draw the slider.</param>
    public void DrawTargetSlider(Rect rect)
    {
        if (!IsPerColonist)
        {
            targetCount = (int)Widgets.HorizontalSlider(rect, targetCount, 0, maxUpperThreshold);
            return;
        }

        var max = PerColonistSliderMax(maxUpperThreshold, Population, targetPerColonist);
        var value = Widgets.HorizontalSlider(rect, targetPerColonist, 0, max);
        // Moving the slider snaps to whole amounts; leaving it alone keeps a typed decimal amount.
        if (value != targetPerColonist)
        {
            TargetPerColonist = Mathf.Round(value);
        }
    }

    /// <summary>
    /// Gets the per-colonist target's calculation, such as "15 × 7 colonists + 10 = 115".
    /// </summary>
    public string PerColonistFormula
    {
        get
        {
            var population = Job.Manager.Population;
            return FormatPerColonistFormula(
                targetPerColonist,
                population.Colonists,
                perColonistCountsPrisoners ? population.Prisoners : null,
                perColonistCountsGuests ? population.Guests : null,
                targetBase
            );
        }
    }

    internal static string FormatPerColonistFormula(
        float perColonist,
        int colonists,
        int? prisoners,
        int? guests,
        int baseCount
    )
    {
        var amount = perColonist.ToString("0.##", CultureInfo.InvariantCulture);
        var people = CountOf(
            colonists,
            n => LanguageData.Threshold.PerColonist.Colonist(n),
            n => LanguageData.Threshold.PerColonist.Colonists(n)
        );
        if (prisoners != null || guests != null)
        {
            List<string> parts = [people];
            if (prisoners != null)
            {
                parts.Add(
                    CountOf(
                        prisoners.Value,
                        n => LanguageData.Threshold.PerColonist.Prisoner(n),
                        n => LanguageData.Threshold.PerColonist.Prisoners(n)
                    )
                );
            }
            if (guests != null)
            {
                parts.Add(
                    CountOf(
                        guests.Value,
                        n => LanguageData.Threshold.PerColonist.Guest(n),
                        n => LanguageData.Threshold.PerColonist.Guests(n)
                    )
                );
            }
            people = LanguageData.Threshold.PerColonist.People(
                colonists + (prisoners ?? 0) + (guests ?? 0),
                parts.ToCommaList()
            );
        }
        var total = ComputePerColonistTarget(
            perColonist,
            colonists + (prisoners ?? 0) + (guests ?? 0),
            baseCount
        );
        return baseCount > 0
            ? LanguageData.Threshold.PerColonist.FormulaWithBase(amount, people, baseCount, total)
            : LanguageData.Threshold.PerColonist.Formula(amount, people, total);
    }

    /// <summary>
    /// Draws the toggle for <see cref="TargetModes.PerColonist"/> mode and, while it's on, the
    /// target's calculation and the toggles for <see cref="PerColonistCountsPrisoners"/> and
    /// <see cref="PerColonistCountsGuests"/>, indented under it. Draws nothing if there is no
    /// threshold. For a tab with no threshold details window to hold these settings.
    /// </summary>
    /// <param name="pos">The position to draw at, moved below what's drawn.</param>
    /// <param name="width">The width to draw in.</param>
    /// <param name="entryHeight">The height of each row.</param>
    public void DrawPerColonistConfig(ref Vector2 pos, float width, float entryHeight)
    {
        if (!HasThreshold)
        {
            return;
        }

        var perColonist = IsPerColonist;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.PerColonist.Self,
            LanguageData.Threshold.PerColonist.Tip,
            ref perColonist
        );
        TargetMode = perColonist ? TargetModes.PerColonist : TargetModes.Fixed;
        if (!perColonist)
        {
            return;
        }

        const float Indent = Margin * 3;
        var indented = new Vector2(pos.x + Indent, pos.y);
        var indentedWidth = width - Indent;

        var formulaRect = new Rect(indented.x, indented.y, indentedWidth, entryHeight);
        indented.y += entryHeight;
        IlyvionWidgets.Label(
            formulaRect,
            PerColonistFormula,
            TextAnchor.MiddleLeft,
            leftMargin: Margin
        );
        TooltipHandler.TipRegion(formulaRect, LanguageData.Threshold.PerColonist.FormulaTip);

        Utilities.DrawToggle(
            ref indented,
            indentedWidth,
            LanguageData.Threshold.PerColonist.CountPrisoners.Self,
            LanguageData.Threshold.PerColonist.CountPrisoners.Tip,
            ref perColonistCountsPrisoners
        );
        Utilities.DrawToggle(
            ref indented,
            indentedWidth,
            LanguageData.Threshold.PerColonist.CountGuests.Self,
            LanguageData.Threshold.PerColonist.CountGuests.Tip,
            ref perColonistCountsGuests
        );
        pos.y = indented.y;
    }

    /// <summary>
    /// Draws the threshold details window's rows for how the target is set: a menu to choose its
    /// <see cref="TargetMode"/> and, in <see cref="TargetModes.PerColonist"/> mode, the amount
    /// and base fields and a menu to choose <see cref="PerColonistCountedPeople"/>.
    /// </summary>
    /// <param name="pos">The position to draw at, moved below what's drawn.</param>
    /// <param name="width">The width to draw in.</param>
    /// <param name="entryHeight">The height of each row.</param>
    /// <param name="rowGap">The space below each row.</param>
    /// <param name="fields">The amount and base fields, kept by the caller.</param>
    internal void DrawTargetModeConfig(
        ref Vector2 pos,
        float width,
        float entryHeight,
        float rowGap,
        PerColonistTargetFields fields
    )
    {
        var labelWidth = TargetModeLabelWidth;

        if (
            DrawLabeledMenuButton(
                new Rect(pos.x, pos.y, width, entryHeight),
                labelWidth,
                LanguageData.Threshold.TargetMode.Self,
                LanguageData.Threshold.TargetMode.Of(targetMode),
                LanguageData.Threshold.TargetMode.Tip
            )
        )
        {
            Find.WindowStack.Add(
                new FloatMenu([
                    .. TargetModesInMenu.Select(mode => new FloatMenuOption(
                        LanguageData.Threshold.TargetMode.Of(mode),
                        () => TargetMode = mode
                    )),
                ])
            );
        }
        pos.y += entryHeight + rowGap;

        if (!IsPerColonist)
        {
            return;
        }

        fields.Draw(new Rect(pos.x, pos.y, width, entryHeight), this, labelWidth);
        pos.y += entryHeight + rowGap;

        if (
            DrawLabeledMenuButton(
                new Rect(pos.x, pos.y, width, entryHeight),
                labelWidth,
                LanguageData.Threshold.PerColonist.Count.Self,
                LanguageData.Threshold.PerColonist.Count.Of(PerColonistCountedPeople),
                LanguageData.Threshold.PerColonist.Count.Tip
            )
        )
        {
            Find.WindowStack.Add(
                new FloatMenu([
                    .. CountedPeopleInMenu.Select(people => new FloatMenuOption(
                        LanguageData.Threshold.PerColonist.Count.Of(people),
                        () => PerColonistCountedPeople = people
                    )),
                ])
            );
        }
        pos.y += entryHeight + rowGap;
    }

    private static readonly TargetModes[] TargetModesInMenu =
    [
        TargetModes.Fixed,
        TargetModes.PerColonist,
    ];

    private static readonly CountedPeople[] CountedPeopleInMenu =
    [
        CountedPeople.Colonists,
        CountedPeople.ColonistsAndPrisoners,
        CountedPeople.ColonistsAndGuests,
        CountedPeople.Everyone,
    ];

    /// <summary>
    /// The number of rows <see cref="DrawTargetModeConfig"/> draws.
    /// </summary>
    internal int TargetModeConfigRows => IsPerColonist ? 3 : 1;

    // the width of the label column of DrawTargetModeConfig's rows
    private static float TargetModeLabelWidth =>
        Mathf.Ceil(
            Math.Max(
                Math.Max(
                    Text.CalcSize(LanguageData.Threshold.TargetMode.Self).x,
                    Text.CalcSize(LanguageData.Threshold.PerColonist.Count.Self).x
                ),
                PerColonistTargetFields.AmountLabelWidth
            )
        );

    // the space a menu button needs beside its text
    private const float MenuButtonPadding = 2 * Margin;

    /// <summary>
    /// The width <see cref="DrawTargetModeConfig"/> needs for every menu choice to fit its button,
    /// in the small font.
    /// </summary>
    internal static float TargetModeConfigMinWidth
    {
        get
        {
            var oldFont = Text.Font;
            Text.Font = GameFont.Small;
            try
            {
                var choices = TargetModesInMenu
                    .Select(mode => (string)LanguageData.Threshold.TargetMode.Of(mode))
                    .Concat(
                        CountedPeopleInMenu.Select(people =>
                            (string)LanguageData.Threshold.PerColonist.Count.Of(people)
                        )
                    );
                var widestChoice = choices.Max(choice => Text.CalcSize(choice).x);
                return TargetModeLabelWidth + Margin + Mathf.Ceil(widestChoice) + MenuButtonPadding;
            }
            finally
            {
                Text.Font = oldFont;
            }
        }
    }

    private static bool DrawLabeledMenuButton(
        Rect rect,
        float labelWidth,
        string label,
        string buttonText,
        string tooltip
    )
    {
        var labelRect = new Rect(rect.x, rect.y, labelWidth, rect.height);
        var buttonRect = new Rect(
            labelRect.xMax + Margin,
            rect.y,
            rect.width - labelWidth - Margin,
            rect.height
        );
        IlyvionWidgets.Label(labelRect, label, tooltip, TextAnchor.MiddleLeft);
        TooltipHandler.TipRegion(buttonRect, tooltip);
        return Widgets.ButtonText(buttonRect, buttonText);
    }

    /// <summary>
    /// Draws the toggle for <see cref="CountInstalledBuildings"/>, or nothing if the threshold
    /// filter allows no buildings.
    /// </summary>
    /// <param name="pos">The position to draw at, moved below the toggle if it's drawn.</param>
    /// <param name="width">The width of the toggle.</param>
    public void DrawCountInstalledBuildingsToggle(ref Vector2 pos, float width)
    {
        if (!AllowsBuildings)
        {
            return;
        }

        var count = CountInstalledBuildings;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.CountInstalledBuildings.Self,
            LanguageData.Threshold.CountInstalledBuildings.Tip,
            ref count
        );
        CountInstalledBuildings = count;
    }

    /// <inheritdoc />
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref targetCount, "count");
        Scribe_Values.Look(ref targetMode, "targetMode", TargetModes.Fixed);
        Scribe_Values.Look(ref targetPerColonist, "targetPerColonist", 1f);
        Scribe_Values.Look(ref targetBase, "targetBase");
        Scribe_Values.Look(ref perColonistCountsPrisoners, "perColonistCountsPrisoners");
        Scribe_Values.Look(ref perColonistCountsGuests, "perColonistCountsGuests");
        Scribe_Values.Look(ref maxUpperThreshold, "maxUpperThreshold");
        Scribe_Values.Look(ref op, "operator");
        Scribe_Deep.Look(
            ref thresholdFilter,
            "thresholdFilter",
            (object)ThresholdFilter_SettingsChanged
        );
        Scribe_Values.Look(ref allowAnyThreshold, "allowAnyThreshold");
        Scribe_Values.Look(ref countAllOnMap, "countAllOnMap");
        // Jobs saved without this setting counted installed buildings along with everything else
        // on the map.
        Scribe_Values.Look(
            ref countInstalledBuildings,
            "countInstalledBuildings",
            countAllOnMap,
            forceSave: true
        );

        // stockpile needs special treatment - is not referenceable.
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            _stockpile_scribe = stockpile?.ToString() ?? "null";
        }

        Scribe_Values.Look(ref _stockpile_scribe, "stockpile", "null");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            stockpile =
                Job.Manager.map.zoneManager.AllZones.FirstOrDefault(z =>
                    z is Zone_Stockpile && z.label == _stockpile_scribe
                ) as Zone_Stockpile;
        }
    }

    /// <summary>
    /// Determines whether the given count meets the target based on the current operation.
    /// </summary>
    /// <param name="count">The count to check.</param>
    /// <returns>True if the count meets the target; otherwise, false.</returns>
    public bool DoesCountMeetTarget(int count)
    {
        var result = Evaluate(op, count, TargetCount);
        if (result is null)
        {
            ColonyManagerReduxMod.Instance.LogWarningOnce(
                "Trigger_ThingThreshold was defined without a correct operator",
                ref _hasReportedIncorrectOperator
            );
            return true;
        }
        return result.Value;
    }

    /// <summary>
    /// Evaluates <paramref name="count"/> against <paramref name="targetCount"/> using
    /// <paramref name="op"/>. Pure function, kept separate from <see cref="DoesCountMeetTarget"/>
    /// so the comparison logic is unit-testable without a live <see cref="ManagerJob"/>.
    /// </summary>
    /// <returns>The comparison result, or <see langword="null"/> if <paramref name="op"/> is not a recognized value.</returns>
    internal static bool? Evaluate(Ops op, int count, int targetCount) =>
        op switch
        {
            Ops.LowerThan => count >= targetCount,
            Ops.Equals => count == targetCount,
            Ops.HigherThan => count <= targetCount,
            Ops.NotEquals => count != targetCount,
            Ops.NoThreshold => false,
            _ => null,
        };

    /// <summary>
    /// Determines whether the given count should be increased, decreased, or held in order
    /// to satisfy this trigger, based on the current operation. Where
    /// <see cref="DoesCountMeetTarget"/> only answers "is this satisfied", this answers
    /// "which way do I need to move it".
    /// </summary>
    /// <param name="count">The count to evaluate.</param>
    /// <returns>
    /// The direction the count should move in. Falls back to <see cref="Directive.Hold"/>
    /// (mirroring <see cref="DoesCountMeetTarget"/>'s "assume satisfied" fallback) and logs a
    /// warning once if the operation is not recognized.
    /// </returns>
    public Directive GetDirective(int count)
    {
        var result = EvaluateDirective(op, count, TargetCount);
        if (result is null)
        {
            ColonyManagerReduxMod.Instance.LogWarningOnce(
                "Trigger_ThingThreshold was defined without a correct operator",
                ref _hasReportedIncorrectOperator
            );
            return Directive.Hold;
        }
        return result.Value;
    }

    /// <summary>
    /// Evaluates <paramref name="count"/> against <paramref name="targetCount"/> using
    /// <paramref name="op"/>, producing the directive for which way the count should move.
    /// Pure function, kept separate from <see cref="GetDirective"/> so the logic is
    /// unit-testable without a live <see cref="ManagerJob"/>. For every op, a
    /// <see cref="Directive.Hold"/> result corresponds exactly to <see cref="Evaluate"/>
    /// returning <see langword="true"/> for the same arguments.
    /// </summary>
    /// <returns>The directive, or <see langword="null"/> if <paramref name="op"/> is not a recognized value.</returns>
    internal static Directive? EvaluateDirective(Ops op, int count, int targetCount) =>
        op switch
        {
            Ops.LowerThan => count < targetCount ? Directive.Increase : Directive.Hold,
            Ops.Equals => count < targetCount ? Directive.Increase
            : count > targetCount ? Directive.Decrease
            : Directive.Hold,
            Ops.HigherThan => count > targetCount ? Directive.Decrease : Directive.Hold,
            // count == targetCount must move away from target but direction is arbitrary;
            // default to Increase, mirroring LowerThan's bias toward accumulation.
            Ops.NotEquals => count == targetCount ? Directive.Increase : Directive.Hold,
            Ops.NoThreshold => Directive.Increase,
            _ => null,
        };

    /// <summary>
    /// Returns <paramref name="op"/> unchanged if it's in <paramref name="supportedOps"/>,
    /// otherwise falls back to <paramref name="fallbackOp"/> — used when a saved game
    /// specifies an op that the owning job no longer supports (e.g. after a job's
    /// supported-ops set is narrowed in an update).
    /// </summary>
    internal static Ops MigrateUnsupportedOp(
        Ops op,
        IReadOnlyCollection<Ops> supportedOps,
        Ops fallbackOp
    ) => supportedOps.Contains(op) ? op : fallbackOp;
}
