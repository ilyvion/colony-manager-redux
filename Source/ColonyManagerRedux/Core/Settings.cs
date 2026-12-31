// Settings.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using System.Xml;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using Verse.Sound;
using static ColonyManagerRedux.Constants;
using TabRecord = ilyvion.Laboratory.UI.TabRecord;

namespace ColonyManagerRedux;

/// <summary>
/// Stores and manages all mod settings for Colony Manager Redux, including general, threshold, alert, and performance settings.
/// </summary>
[StaticConstructorOnStartup]
public class Settings : ModSettings
{
    private readonly SharedManagerSettings _sharedManagerSettings;
    private readonly JobDefaultsTab _jobDefaultsTab;
    private readonly PerformanceSettings _performanceSettings;
    private List<ManagerSettings> _managerSettings = [];
    private List<ManagerDefaultSettings> _managerDefaultSettings = [];
    private Tab _currentManagerSettings;

    private int _defaultUpdateIntervalTicks = GenDate.TicksPerDay;

    /// <summary>
    /// Gets the default update interval in ticks.
    /// </summary>
    public int DefaultUpdateIntervalTicks
    {
        get => _defaultUpdateIntervalTicks;
        internal set => _defaultUpdateIntervalTicks = value;
    }

    private DefaultTarget _defaultTarget = new();
    private readonly ScaledTargetFields _defaultTargetFields = new("Settings_DefaultTarget");

    /// <summary>
    /// Gets the target a new threshold starts with, unless its job type's
    /// <see cref="ManagerDefaultSettings.TargetOverride"/> replaces it.
    /// </summary>
    public DefaultTarget DefaultTarget
    {
        get => _defaultTarget;
        internal set => _defaultTarget = value;
    }

    /// <summary>
    /// Gets the fixed target count of <see cref="DefaultTarget"/>.
    /// </summary>
    [Obsolete(
        "Use DefaultTarget, which can also scale the target; "
            + "this property will be removed in a future version."
    )]
    public int DefaultTargetCount => _defaultTarget.TargetCount;

    private bool _defaultCountAllOnMap;

    /// <summary>
    /// Gets whether to count all items on the map by default.
    /// </summary>
    public bool DefaultCountAllOnMap
    {
        get => _defaultCountAllOnMap;
        internal set => _defaultCountAllOnMap = value;
    }

    private bool _defaultCountInstalledBuildings;

    /// <summary>
    /// Gets whether to count installed buildings, not just packed ones, by default.
    /// </summary>
    public bool DefaultCountInstalledBuildings
    {
        get => _defaultCountInstalledBuildings;
        internal set => _defaultCountInstalledBuildings = value;
    }

    private bool _defaultShouldCheckReachable = true;

    /// <summary>
    /// Gets whether to check reachability by default.
    /// </summary>
    public bool DefaultShouldCheckReachable
    {
        get => _defaultShouldCheckReachable;
        internal set => _defaultShouldCheckReachable = value;
    }

    private bool _defaultUsePathBasedDistance;

    /// <summary>
    /// Gets whether to use path-based distance by default.
    /// </summary>
    public bool DefaultUsePathBasedDistance
    {
        get => _defaultUsePathBasedDistance;
        internal set => _defaultUsePathBasedDistance = value;
    }

    private bool _newJobsAreImmediatelyOutdated = true;

    /// <summary>
    /// Gets whether new jobs are immediately marked as outdated.
    /// </summary>
    public bool NewJobsAreImmediatelyOutdated
    {
        get => _newJobsAreImmediatelyOutdated;
        internal set => _newJobsAreImmediatelyOutdated = value;
    }

    private bool _recordHistoricalData = true;

    /// <summary>
    /// Gets whether to record historical data.
    /// </summary>
    public bool RecordHistoricalData
    {
        get => _recordHistoricalData;
        internal set => _recordHistoricalData = value;
    }

    private bool _newJobsShouldBeResourceLocked = true;

    /// <summary>
    /// Gets whether new jobs should be resource locked by default.
    /// </summary>
    public bool NewJobsShouldBeResourceLocked
    {
        get => _newJobsShouldBeResourceLocked;
        internal set => _newJobsShouldBeResourceLocked = value;
    }

    private bool _autoApplyDefaultTemplateOnFirstStation = true;

    /// <summary>
    /// Gets whether the configured default job template should automatically be applied the
    /// first time a manager station is built on a map.
    /// </summary>
    public bool AutoApplyDefaultTemplateOnFirstStation
    {
        get => _autoApplyDefaultTemplateOnFirstStation;
        internal set => _autoApplyDefaultTemplateOnFirstStation = value;
    }

    private string? _defaultTemplateName;

    /// <summary>
    /// Gets the name of the manager job template to automatically apply to a map the first time
    /// a manager station is built there. <see langword="null"/> or empty means no default
    /// template is configured.
    /// </summary>
    public string? DefaultTemplateName
    {
        get => _defaultTemplateName;
        set => _defaultTemplateName = value;
    }

    private bool _showInfoCardButtonsWherePossible = true;

    /// <summary>
    /// Gets whether to show info card buttons where possible.
    /// </summary>
    public bool ShowInfoCardButtonsWherePossible
    {
        get => _showInfoCardButtonsWherePossible;
        internal set => _showInfoCardButtonsWherePossible = value;
    }

    private int _maxDesignationsPerJob;

    /// <summary>
    /// Gets the maximum number of designations allowed per job.
    /// </summary>
    public int MaxDesignationsPerJob
    {
        get => ScaleUpMaxDesignationsPerJob(_maxDesignationsPerJob);
        internal set => _maxDesignationsPerJob = ScaleDownMaxDesignationsPerJob(value);
    }

    /// <summary>
    /// Pure scaling behind <see cref="MaxDesignationsPerJob"/>'s getter: the raw stored value is
    /// in units of 10 so the settings UI slider can work in steps of 10.
    /// </summary>
    internal static int ScaleUpMaxDesignationsPerJob(int raw) => raw * 10;

    /// <summary>
    /// Pure scaling behind <see cref="MaxDesignationsPerJob"/>'s setter; truncates via integer
    /// division, so values not a multiple of 10 don't round-trip exactly.
    /// </summary>
    internal static int ScaleDownMaxDesignationsPerJob(int value) => value / 10;

    /// <summary>
    /// Determines if more designations can be added to a job.
    /// </summary>
    public bool CanAddMoreDesignations(int currentCount) =>
        CanAddMoreDesignations(MaxDesignationsPerJob, currentCount);

    /// <summary>
    /// Determines if more designations should be removed from a job.
    /// </summary>
    public bool ShouldRemoveMoreDesignations(int currentCount) =>
        ShouldRemoveMoreDesignations(MaxDesignationsPerJob, currentCount);

    /// <summary>
    /// Pure comparison behind <see cref="CanAddMoreDesignations(int)"/>, kept separate so it's
    /// unit-testable without a live <see cref="Settings"/> instance. A limit of 0 means "no limit".
    /// </summary>
    internal static bool CanAddMoreDesignations(int maxDesignationsPerJob, int currentCount) =>
        maxDesignationsPerJob == 0 || maxDesignationsPerJob > currentCount;

    /// <summary>
    /// Pure comparison behind <see cref="ShouldRemoveMoreDesignations(int)"/>, kept separate so
    /// it's unit-testable without a live <see cref="Settings"/> instance. A limit of 0 means "no
    /// limit", so nothing should ever be removed for being over it.
    /// </summary>
    internal static bool ShouldRemoveMoreDesignations(
        int maxDesignationsPerJob,
        int currentCount
    ) => maxDesignationsPerJob != 0 && maxDesignationsPerJob < currentCount;

    private const int DefaultJobTimeLimitHours = 12;
    private const int MaxJobTimeLimitHours = 72;

    private int _jobTimeLimitHours = DefaultJobTimeLimitHours;

    /// <summary>
    /// Gets the number of in-game hours managers may work on one job before they stop. 0 means no
    /// limit.
    /// </summary>
    public int JobTimeLimitHours
    {
        get => _jobTimeLimitHours;
        internal set => _jobTimeLimitHours = value;
    }

    /// <summary>Gets <see cref="JobTimeLimitHours"/> in ticks.</summary>
    public int JobTimeLimitTicks => JobTimeLimitHours * GenDate.TicksPerHour;

    /// <summary>
    /// Whether a job that has been worked on for <paramref name="ticks"/> is over the time limit.
    /// </summary>
    internal bool IsOverJobTimeLimit(int ticks) =>
        JobTimeLimitTicks > 0 && ticks > JobTimeLimitTicks;

    private List<int> _customUpdateIntervalTickList = [];

    /// <summary>
    /// Gets the list of custom update intervals in ticks.
    /// </summary>
    public List<int> CustomUpdateIntervalTickList
    {
        get => _customUpdateIntervalTickList;
        internal set => _customUpdateIntervalTickList = value;
    }

    private bool _showNoManagerAlert = true;

    /// <summary>
    /// Gets whether to show the 'No Manager' alert.
    /// </summary>
    public bool ShowNoManagerAlert
    {
        get => _showNoManagerAlert;
        internal set => _showNoManagerAlert = value;
    }

    private bool _showNoTableAlert = true;

    /// <summary>
    /// Gets whether to show the 'No Table' alert.
    /// </summary>
    public bool ShowNoTableAlert
    {
        get => _showNoTableAlert;
        internal set => _showNoTableAlert = value;
    }

    private bool _showJobsNotUpdatingAlert = true;

    /// <summary>
    /// Gets whether to show the 'Jobs Not Updating' alert.
    /// </summary>
    public bool ShowJobsNotUpdatingAlert
    {
        get => _showJobsNotUpdatingAlert;
        internal set => _showJobsNotUpdatingAlert = value;
    }

    private float _daysBeforeShowingAlert = 0.5f;

    /// <summary>
    /// Gets the number of days before showing the alert.
    /// </summary>
    public float DaysBeforeShowingAlert
    {
        get => _daysBeforeShowingAlert;
        internal set => _daysBeforeShowingAlert = value;
    }

    private float _daysBeforeShowingHighAlert = 1f;

    /// <summary>
    /// Gets the number of days before showing the high alert.
    /// </summary>
    public float DaysBeforeShowingHighAlert
    {
        get => _daysBeforeShowingHighAlert;
        internal set => _daysBeforeShowingHighAlert = value;
    }

    private float _daysBeforeShowingCriticalAlert = 2f;

    /// <summary>
    /// Gets the number of days before showing the critical alert.
    /// </summary>
    public float DaysBeforeShowingCriticalAlert
    {
        get => _daysBeforeShowingCriticalAlert;
        internal set => _daysBeforeShowingCriticalAlert = value;
    }

    private bool _showNoTableNeededAlert = true;

    /// <summary>
    /// Gets whether to show the 'No Table Needed' alert.
    /// </summary>
    public bool ShowNoTableNeededAlert
    {
        get => _showNoTableNeededAlert;
        internal set => _showNoTableNeededAlert = value;
    }

    private bool _showJobsErroredAlert = true;

    /// <summary>
    /// Gets whether to show the 'Jobs Errored' alert.
    /// </summary>
    public bool ShowJobsErroredAlert
    {
        get => _showJobsErroredAlert;
        internal set => _showJobsErroredAlert = value;
    }

#if !v1_5
    private GravshipJobConflictResolution _gravshipJobConflictResolution =
        GravshipJobConflictResolution.AlwaysAsk;

    /// <summary>
    /// Gets how to resolve manager jobs conflicting between a landing gravship and the map it's
    /// landing on.
    /// </summary>
    public GravshipJobConflictResolution GravshipJobConflictResolution
    {
        get => _gravshipJobConflictResolution;
        internal set => _gravshipJobConflictResolution = value;
    }
#endif // !v1_5

    private HashSet<ManagerDef> _disabledManagers = [];
    private readonly MissingDefEntries _missingDisabledManagers = new();

    /// <summary>
    /// Gets the set of disabled manager definitions.
    /// </summary>
    public HashSet<ManagerDef> DisabledManagers => _disabledManagers;

    /// <summary>
    /// Gets the default update interval as an <see cref="UpdateInterval"/>.
    /// </summary>
    public UpdateInterval DefaultUpdateInterval
    {
        get => TicksToInterval(DefaultUpdateIntervalTicks);
        internal set => DefaultUpdateIntervalTicks = value.Ticks;
    }

    private int _operationsPerTick = 10;

    /// <summary>
    /// Gets the number of operations performed per tick.
    /// </summary>
    public int OperationsPerTick
    {
        get => _operationsPerTick;
        internal set => _operationsPerTick = value;
    }

    private int _ticksBetweenOperations;

    /// <summary>
    /// Gets the number of ticks between operations.
    /// </summary>
    public int TicksBetweenOperations
    {
        get => _ticksBetweenOperations;
        internal set => _ticksBetweenOperations = value;
    }

    private bool _showAdvancedPerformanceSettings;

    /// <summary>
    /// Gets whether to show advanced performance settings.
    /// </summary>
    public bool ShowAdvancedPerformanceSettings
    {
        get => _showAdvancedPerformanceSettings;
        internal set => _showAdvancedPerformanceSettings = value;
    }

    private Dictionary<string, int> _coroutineOperationsPerTick = [];
    private Dictionary<string, int> _coroutineTicksBetweenOperations = [];

    private static readonly List<CoroutineSettingsMethodAttribute> _coroutineMethods = [];

    static Settings()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Finding coroutine settings...");
        foreach (var type in CoroutineSettingsTypeAttribute.AllTypesWithAttribute)
        {
            var methods = type.GetMethods(
                BindingFlags.DeclaredOnly
                    | BindingFlags.Public
                    | BindingFlags.NonPublic
                    | BindingFlags.Instance
                    | BindingFlags.Static
            );
            ColonyManagerReduxMod.Instance.LogDebug(
                $"Found coroutine settings type {type.FullName} with "
                    + $"{methods.Count(m => m.HasAttribute<CoroutineSettingsMethodAttribute>())} methods"
            );
            foreach (var method in methods)
            {
                var coroutineMethod = method.GetCustomAttribute<CoroutineSettingsMethodAttribute>();
                if (coroutineMethod == null)
                {
                    continue;
                }

                coroutineMethod.Type = type;
                coroutineMethod.Method = method;
                if (!coroutineMethod.HasAnySetting)
                {
                    ColonyManagerReduxMod.Instance.LogError(
                        $"Coroutine settings method {coroutineMethod.FullName} has both "
                            + $"{nameof(CoroutineSettingsMethodAttribute.HasOperationsPerTickSetting)} and "
                            + $"{nameof(CoroutineSettingsMethodAttribute.HasTicksBetweenOperationsSetting)} "
                            + "set to false; skipping it."
                    );
                    continue;
                }
                _coroutineMethods.Add(coroutineMethod);
                ColonyManagerReduxMod.Instance.LogDebug(
                    $"- {method.Name} ({coroutineMethod.FullName})"
                );
            }
        }
        ColonyManagerReduxMod.Instance.LogDebug(
            $"Finished finding coroutine settings; found {_coroutineMethods.Count}."
        );
    }

    private static readonly Dictionary<MethodInfo, string> _fullNameCache = [];

    private static string GetFullName(Delegate del)
    {
        var method = del.Method;
        if (_fullNameCache.TryGetValue(method, out var fullName))
        {
            return fullName;
        }

        fullName = $"{method.DeclaringType?.FullName}.{method.Name}";
        _fullNameCache[method] = fullName;
        return fullName;
    }

    /// <summary>
    /// Gets the number of operations per tick for a specific coroutine.
    /// </summary>
    /// <param name="coroutine">The coroutine delegate.</param>
    /// <returns>The number of operations per tick.</returns>
    public int GetOperationsPerTickForCoroutine(Delegate coroutine)
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        var fullName = GetFullName(coroutine);
        var hasOverride = _coroutineOperationsPerTick.TryGetValue(
            fullName,
            out var operationsPerTick
        );

        return ResolveCoroutineSetting(
            ShowAdvancedPerformanceSettings,
            OperationsPerTick,
            hasOverride,
            operationsPerTick,
            minValidOverride: 1
        );
    }

    // The "no override" sentinel differs between the two coroutine settings: 0 operations per
    // tick is invalid (nothing would ever run), but 0 ticks between operations is a valid
    // explicit override (run every tick). `minValidOverride` captures that difference: an
    // override is only used if it's >= minValidOverride.
    internal static int ResolveCoroutineSetting(
        bool showAdvanced,
        int globalValue,
        bool hasOverride,
        int overrideValue,
        int minValidOverride
    ) =>
        showAdvanced && hasOverride && overrideValue >= minValidOverride
            ? overrideValue
            : globalValue;

    /// <summary>
    /// Gets the number of ticks between operations for a specific coroutine.
    /// </summary>
    /// <param name="coroutine">The coroutine delegate.</param>
    /// <returns>The number of ticks between operations.</returns>
    public int GetTicksBetweenOperationsForCoroutine(Delegate coroutine)
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        var fullName = GetFullName(coroutine);
        var hasOverride = _coroutineTicksBetweenOperations.TryGetValue(
            fullName,
            out var ticksBetweenOperations
        );

        return ResolveCoroutineSetting(
            ShowAdvancedPerformanceSettings,
            TicksBetweenOperations,
            hasOverride,
            ticksBetweenOperations,
            minValidOverride: 0
        );
    }

    [AllowNull]
    private List<TabRecord> TabList
    {
        get
        {
            field ??=
            [
                .. Gen.YieldSingle<Tab>(_sharedManagerSettings)
                    .Concat(Gen.YieldSingle<Tab>(_jobDefaultsTab))
                    .Concat(Gen.YieldSingle<Tab>(_performanceSettings))
                    .Concat(_managerSettings.Where(m => m.Show))
                    .Select(m => new TabRecord(m, () => ref _currentManagerSettings)),
            ];
            return field;
        }
        set;
    }

    private sealed class SharedManagerSettings(Settings settings) : Tab
    {
        public override string Title => LanguageData.SharedSettingsTabLabel;

        public override void DoTabContents(Rect inRect)
        {
            Widgets_Section.BeginSectionColumn(
                inRect,
                "Shared.Settings",
                out var position,
                out var width
            );

            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawGeneralSettings,
                LanguageData.GeneralSettingsTabLabel
            );
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawThreshold,
                LanguageData.ManagerSettings.DefaultThresholdSettings
            );
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawCustomUpdateIntervals,
                LanguageData.ManagerSettings.CustomUpdateIntervals
            );
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawAlertSettings,
                LanguageData.ManagerSettings.AlertSettings.Self
            );
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawDisableManagers,
                LanguageData.ManagerSettings.DisableManagers.Self
            );
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawTemplateSettings,
                LanguageData.ManagerSettings.TemplateSettings
            );
#if !v1_5
            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawGravshipSettings,
                LanguageData.ManagerSettings.GravshipSettings
            );
#endif // !v1_5
            Widgets_Section.Section(
                ref position,
                width,
                DrawIntegrations,
                LanguageData.ManagerSettings.Integrations.Self
            );
            if (Current.ProgramState == ProgramState.Playing)
            {
                Widgets_Section.Section(
                    ref position,
                    width,
                    DrawWorkPriorityRepair,
                    LanguageData.ManagerSettings.WorkPriorityRepair.Self
                );
            }

            Widgets_Section.EndSectionColumn("Shared.Settings", position);
        }
    }

    private sealed class JobDefaultsTab(Settings settings) : Tab
    {
        public override string Title => LanguageData.JobDefaultsTabLabel;

        internal ManagerDef? Selected { get; private set; }

        private readonly ScrollViewStatus _jobDefListScrollViewStatus = new();

        private static List<ManagerDef> DefsWithDefaultSettings =>
            [
                .. DefDatabase<ManagerDef>
                    .AllDefs.Where(d =>
                        d.managerDefaultSettingsClass != null
                        && !ColonyManagerReduxMod.Settings.DisabledManagers.Contains(d)
                    )
                    .OrderBy(d => d.order),
            ];

        public override void DoTabContents(Rect canvas)
        {
            var leftRow = new Rect(0f, 0f, ManagerTab.DefaultLeftRowSize, canvas.height);
            var contentCanvas = new Rect(
                leftRow.xMax + Margin,
                0f,
                canvas.width - leftRow.width - Margin,
                canvas.height
            );

            var defs = DefsWithDefaultSettings;
            if (Selected == null || !defs.Contains(Selected))
            {
                Selected = defs.FirstOrDefault();
            }

            DoJobDefList(leftRow, defs);

            if (
                Selected != null
                && settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(Selected)
                    is ManagerDefaultSettings defaultSettings
            )
            {
                using var _g = GUIScope.WidgetGroup(contentCanvas);
                defaultSettings.DoTabContents(contentCanvas.AtZero());
            }
        }

        private void DoJobDefList(Rect rect, List<ManagerDef> defs)
        {
            Widgets.DrawMenuSection(rect);

            using var scrollView = GUIScope.ScrollView(rect, _jobDefListScrollViewStatus);
            using var _g = GUIScope.WidgetGroup(scrollView.ViewRect);

            var y = 0f;
            for (var i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                var row = new Rect(0f, y, scrollView.ViewRect.width, ListEntryHeight);

                Widgets.DrawHighlightIfMouseover(row);
                if (Selected == def)
                {
                    Widgets.DrawHighlightSelected(row);
                }
                if (i % 2 == 1)
                {
                    Widgets.DrawAltRect(row);
                }

                IlyvionWidgets.Label(
                    row.TrimLeft(Margin).TrimRight(Margin),
                    def.label.CapitalizeFirst(),
                    TextAnchor.MiddleLeft
                );

                if (Widgets.ButtonInvisible(row))
                {
                    Selected = def;
                }

                y += row.height;
            }

            scrollView.Height = y;
        }
    }

    private sealed class PerformanceSettings(Settings settings) : Tab
    {
        public override string Title => LanguageData.PerformanceSettingsTabLabel;

        public override void DoTabContents(Rect inRect)
        {
            Widgets_Section.BeginSectionColumn(
                inRect,
                "Performance.Settings",
                out var position,
                out var width
            );

            Widgets_Section.Section(
                ref position,
                width,
                settings.DrawPerformanceSettings,
                LanguageData.PerformanceSettingsTabLabel
            );

            if (settings._showAdvancedPerformanceSettings)
            {
                var method = 0;
                foreach (
                    var (coroutineMethod, header) in _coroutineMethods
                        .Select(m =>
                            (
                                m,
                                $"ColonyManagerRedux.PerformanceSettings.{XmlConvert.EncodeName(m.FullName)}".Translate()
                            )
                        )
                        .OrderBy(m => m.Item2.RawText)
                )
                {
                    Widgets_Section.Section(
                        ref position,
                        width,
                        (pos, width) => settings.DrawCoroutineSettings(coroutineMethod, pos, width),
                        header,
                        (_coroutineMethods.GetHashCode() + method++).GetHashCode()
                    );
                }
            }

            Widgets_Section.EndSectionColumn("Performance.Settings", position);
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Settings"/> class.
    /// </summary>
    public Settings()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Loading manager job defs");
        _managerSettings.AddRange(MakeManagerSettings());
        _managerDefaultSettings.AddRange(MakeManagerDefaultSettings());

        _currentManagerSettings = _sharedManagerSettings = new(this);
        _jobDefaultsTab = new(this);
        _performanceSettings = new(this);
    }

    private static IEnumerable<ManagerSettings> MakeManagerSettings()
    {
        foreach (
            var managerDef in DefDatabase<ManagerDef>
                .AllDefs.Where(m => m.managerSettingsClass != null)
                .OrderBy(m => m.order)
        )
        {
            ManagerSettings? managerSettings = null;
            try
            {
                managerSettings = ManagerDefMaker.MakeManagerSettings(managerDef)!;
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    $"Could not create {nameof(ManagerSettings)} instance for "
                        + $"{managerDef.defName} because it threw an exception: \n{err}"
                );
                continue;
            }
            yield return managerSettings;
        }
    }

    private static IEnumerable<ManagerDefaultSettings> MakeManagerDefaultSettings()
    {
        foreach (
            var managerDef in DefDatabase<ManagerDef>
                .AllDefs.Where(m => m.managerDefaultSettingsClass != null)
                .OrderBy(m => m.order)
        )
        {
            ManagerDefaultSettings? managerDefaultSettings = null;
            try
            {
                managerDefaultSettings = ManagerDefMaker.MakeManagerDefaultSettings(managerDef)!;
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    $"Could not create {nameof(ManagerDefaultSettings)} instance for "
                        + $"{managerDef.defName} because it threw an exception: \n{err}"
                );
                continue;
            }
            yield return managerDefaultSettings;
        }
    }

    internal void DoSettingsWindowContents(Rect rect)
    {
        var rowCount = (int)Math.Ceiling((double)(_managerSettings.Count + 2) / 5);
        rect.yMin += (rowCount * SectionHeaderHeight) + Margin;
        var resetButtonsRect = new Rect(
            rect.x,
            rect.yMax - ListEntryHeight,
            rect.width,
            ListEntryHeight
        );
        rect.yMax -= ListEntryHeight + Margin;
        Widgets.DrawMenuSection(rect);
        _ = TabDrawer.DrawTabs(rect, TabList, rowCount, null);

        try
        {
            using (GUIScope.WidgetGroup(rect))
            {
                _currentManagerSettings.DoTabContents(rect.AtZero());
            }
            DrawResetButtons(resetButtonsRect);
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Exception while calling DoTabContents for {_currentManagerSettings.Title}:\n"
                    + err
            );
        }
    }

    private float DrawGeneralSettings(Vector2 pos, float width)
    {
        var start = pos;

        var rect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;

        // labels
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(rect.TrimLeft(Margin), LanguageData.ManagerDefaultUpdateInterval.Self);
        Text.Anchor = TextAnchor.MiddleRight;
        Widgets.Label(rect.TrimRight(Margin), DefaultUpdateInterval.Label);
        Text.Anchor = TextAnchor.UpperLeft;

        // interaction
        Widgets.DrawHighlightIfMouseover(rect);
        TooltipHandler.TipRegion(rect, LanguageData.ManagerDefaultUpdateInterval.Tip);
        if (Widgets.ButtonInvisible(rect))
        {
            var options = new List<FloatMenuOption>();
            foreach (var interval in Utilities.UpdateIntervalOptions)
            {
                options.Add(
                    new FloatMenuOption(interval.Label, () => DefaultUpdateInterval = interval)
                );
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.NewJobsAreImmediatelyOutdated.Self,
            LanguageData.NewJobsAreImmediatelyOutdated.Tip,
            ref _newJobsAreImmediatelyOutdated
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.RecordHistoricalData.Self,
            LanguageData.RecordHistoricalData.Tip,
            ref _recordHistoricalData,
            true
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.NewJobsShouldBeResourceLocked.Self,
            LanguageData.NewJobsShouldBeResourceLocked.Tip,
            ref _newJobsShouldBeResourceLocked
        );

        DrawIntSliderConfig(
            _maxDesignationsPerJob,
            v => _maxDesignationsPerJob = v,
            150,
            ref pos,
            width,
            SliderHeight,
            MaxDesignationsPerJob > 0
                ? LanguageData.ManagerSettings.MaxDesignationsPerJob.Self(MaxDesignationsPerJob)
                : LanguageData.ManagerSettings.NoMaxDesignationsPerJob,
            LanguageData.ManagerSettings.MaxDesignationsPerJob.Tip
        );

        DrawIntSliderConfig(
            _jobTimeLimitHours,
            v => _jobTimeLimitHours = v,
            MaxJobTimeLimitHours,
            ref pos,
            width,
            SliderHeight,
            JobTimeLimitHours > 0
                ? LanguageData.ManagerSettings.JobTimeLimit.Self(
                    JobTimeLimitTicks.ToStringTicksToPeriodVerboseFull()
                )
                : LanguageData.ManagerSettings.NoJobTimeLimit,
            LanguageData.ManagerSettings.JobTimeLimit.Tip
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ShowInfoCardButtonsWherePossible.Self,
            LanguageData.ShowInfoCardButtonsWherePossible.Tip,
            ref _showInfoCardButtonsWherePossible
        );

        return pos.y - start.y;
    }

    private static float DrawWorkPriorityRepair(Vector2 pos, float width)
    {
        var start = pos;

        DrawWorkPriorityRepairOption(
            ref pos,
            width,
            LanguageData.ManagerSettings.WorkPriorityRepair.Explanation,
            LanguageData.ManagerSettings.WorkPriorityRepair.Button,
            LanguageData.ManagerSettings.WorkPriorityRepair.Confirm,
            TradingWorkTypePriorities.Repair
        );
        pos.y += Margin;
        DrawWorkPriorityRepairOption(
            ref pos,
            width,
            LanguageData.ManagerSettings.WorkPriorityRepair.AddedMod.Explanation,
            LanguageData.ManagerSettings.WorkPriorityRepair.AddedMod.Button,
            LanguageData.ManagerSettings.WorkPriorityRepair.AddedMod.Confirm,
            TradingWorkTypePriorities.RepairSecondTradingEntry
        );

        return pos.y - start.y;
    }

    private static void DrawWorkPriorityRepairOption(
        ref Vector2 pos,
        float width,
        string explanation,
        string buttonLabel,
        TaggedString confirmation,
        Func<IEnumerable<Pawn>, int> repair
    )
    {
        var textHeight = Text.CalcHeight(explanation, width - (2 * Margin));
        Widgets.Label(
            new Rect(pos.x + Margin, pos.y, width - (2 * Margin), textHeight),
            explanation
        );
        pos.y += textHeight + Margin;

        var buttonRect = new Rect(pos.x + Margin, pos.y, width - (2 * Margin), ListEntryHeight);
        pos.y += ListEntryHeight + Margin;
        if (Widgets.ButtonText(buttonRect, buttonLabel))
        {
            Find.WindowStack.Add(
                Dialog_MessageBox.CreateConfirmation(
                    confirmation,
                    () =>
                        Messages.Message(
                            LanguageData.ManagerSettings.WorkPriorityRepair.Done(
                                repair(TradingWorkTypePriorities.AllPawnsInGame)
                            ),
                            MessageTypeDefOf.PositiveEvent,
                            false
                        ),
                    true
                )
            );
        }
    }

    private static float DrawIntegrations(Vector2 pos, float width)
    {
        var start = pos;

        string text = LanguageData.ManagerSettings.Integrations.Explanation;
        var textHeight = Text.CalcHeight(text, width - (2 * Margin));
        Widgets.Label(new Rect(pos.x + Margin, pos.y, width - (2 * Margin), textHeight), text);
        pos.y += textHeight + Margin;

        for (var i = 0; i < ModIntegrations.All.Count; i++)
        {
            var integration = ModIntegrations.All[i];
            var status = integration.Status;
            var rect = new Rect(pos.x + Margin, pos.y, width - (2 * Margin), ListEntryHeight);
            pos.y += ListEntryHeight;

            if (i % 2 == 0)
            {
                Widgets.DrawLightHighlight(rect);
            }
            Widgets.DrawHighlightIfMouseover(rect);

            var steamRect = new Rect(
                rect.x + Margin,
                rect.y + ((rect.height - SteamIconSize) / 2),
                SteamIconSize,
                SteamIconSize
            );
            TooltipHandler.TipRegion(
                steamRect,
                LanguageData.ManagerSettings.Integrations.OpenWorkshopPage
            );
            if (Widgets.ButtonImage(steamRect, Resources.Steam))
            {
                SteamUtility.OpenUrl(integration.WorkshopUrl);
            }

            IlyvionWidgets.Label(
                rect.TrimLeft(steamRect.xMax - rect.x + Margin),
                integration.Label,
                TextAnchor.MiddleLeft
            );
            IlyvionWidgets.Label(
                rect.TrimRight(Margin),
                LanguageData.ManagerSettings.Integrations.Status.Self(status),
                TextAnchor.MiddleRight,
                color: IntegrationStatusColor(status)
            );

            TooltipHandler.TipRegion(rect, IntegrationStatusTip(integration, status));
        }

        return pos.y - start.y;
    }

    private static Color IntegrationStatusColor(ModIntegrationStatus status) =>
        status switch
        {
            ModIntegrationStatus.Active => Color.green,
            ModIntegrationStatus.NotLoaded => ColorLibrary.RedReadable,
            ModIntegrationStatus.Failed => Color.yellow,
            ModIntegrationStatus.NotInstalled => NotInstalledColor,
            ModIntegrationStatus.Inactive or _ => Color.grey,
        };

    private const float SteamIconSize = 18f;

    private static readonly Color NotInstalledColor = new(0.4f, 0.4f, 0.4f);

    private static string IntegrationStatusTip(
        ModIntegration integration,
        ModIntegrationStatus status
    )
    {
        string tip = LanguageData.ManagerSettings.Integrations.Status.Tip(status);
        return status == ModIntegrationStatus.Failed
            ? tip + "\n\n" + integration.Problems.ToLineList("- ")
            : tip;
    }

    private float DrawThreshold(Vector2 pos, float width)
    {
        var start = pos;

        pos.y += _defaultTarget.Draw(pos, width, _defaultTargetFields);

        var countAllOnMapToggleRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        Utilities.DrawToggle(
            countAllOnMapToggleRect,
            LanguageData.Threshold.CountAllOnMap.Self,
            LanguageData.Threshold.CountAllOnMap.Tip,
            ref _defaultCountAllOnMap,
            true
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.CountInstalledBuildings.Self,
            LanguageData.Threshold.CountInstalledBuildings.Tip,
            ref _defaultCountInstalledBuildings
        );

        Utilities.DrawReachabilityToggle(ref pos, width, ref _defaultShouldCheckReachable);
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.PathBasedDistance.Self,
            LanguageData.Threshold.PathBasedDistance.Tip,
            ref _defaultUsePathBasedDistance,
            true
        );

        return pos.y - start.y;
    }

    private const int DefaultCustomUpdateIntervalTicks = GenDate.TicksPerDay;
    private int _addCustomUpdateIntervalTicks = DefaultCustomUpdateIntervalTicks;

    private static readonly (string Unit, int TicksPerUnit)[] _customUpdateIntervalUnits =
    [
        ("Hour", GenDate.TicksPerHour),
        ("Day", GenDate.TicksPerDay),
        ("Year", GenDate.TicksPerYear),
    ];

    private float DrawCustomUpdateIntervals(Vector2 pos, float width)
    {
        var start = pos;

        var periodLabel = _addCustomUpdateIntervalTicks.ToStringTicksToPeriodVerboseFull();
        var periodLabelAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        IlyvionWidgets.Label(periodLabelAreaRect, periodLabel, TextAnchor.MiddleLeft);

        var adjustButtonLabels = new string[1 + (2 * _customUpdateIntervalUnits.Length)];
        adjustButtonLabels[0] = "0";
        for (var i = 0; i < _customUpdateIntervalUnits.Length; i++)
        {
            var unit = _customUpdateIntervalUnits[i].Unit;
            adjustButtonLabels[1 + (2 * i)] =
                $"ColonyManagerRedux.ManagerSettings.DecreaseCustomUpdateIntervalBy{unit}".Translate();
            adjustButtonLabels[2 + (2 * i)] =
                $"ColonyManagerRedux.ManagerSettings.IncreaseCustomUpdateIntervalBy{unit}".Translate();
        }
        var addButtonLabel = LanguageData.ManagerSettings.AddCustomUpdateIntervals;

        var totalButtonsWidth = Margin;
        foreach (var label in adjustButtonLabels)
        {
            totalButtonsWidth += RowButtonWidth(label) + Margin;
        }
        totalButtonsWidth += RowButtonWidth(addButtonLabel);

        var rowPos = new Vector2(pos.x + width - totalButtonsWidth, pos.y);
        var labelIndex = 0;
        if (RowButton(adjustButtonLabels[labelIndex++], ref rowPos))
        {
            _addCustomUpdateIntervalTicks = 0;
        }
        foreach (var (_, ticksPerUnit) in _customUpdateIntervalUnits)
        {
            if (RowButton(adjustButtonLabels[labelIndex++], ref rowPos))
            {
                _addCustomUpdateIntervalTicks = AdjustCustomIntervalTicks(
                    _addCustomUpdateIntervalTicks,
                    -ticksPerUnit
                );
            }
            if (RowButton(adjustButtonLabels[labelIndex++], ref rowPos))
            {
                _addCustomUpdateIntervalTicks = AdjustCustomIntervalTicks(
                    _addCustomUpdateIntervalTicks,
                    ticksPerUnit
                );
            }
        }
        rowPos.x += Margin;
        if (RowButton(addButtonLabel, ref rowPos))
        {
            var rejection = TryAddCustomUpdateInterval(_addCustomUpdateIntervalTicks) switch
            {
                AddCustomUpdateIntervalResult.NotPositive => LanguageData
                    .ManagerSettings
                    .CustomUpdateIntervalNotPositive,
                AddCustomUpdateIntervalResult.AlreadyExists =>
                    LanguageData.ManagerSettings.CustomUpdateIntervalAlreadyExists(
                        _addCustomUpdateIntervalTicks.ToStringTicksToPeriodVerboseFull()
                    ),
                AddCustomUpdateIntervalResult.Added or _ => (TaggedString?)null,
            };
            if (rejection is { } message)
            {
                Messages.Message(message, MessageTypeDefOf.RejectInput, false);
            }
            else
            {
                _addCustomUpdateIntervalTicks = DefaultCustomUpdateIntervalTicks;
            }
        }
        pos.y += ListEntryHeight + Margin;

        for (var i = 0; i < _customUpdateIntervalTickList.Count; i++)
        {
            var customUpdateIntervalTicks = _customUpdateIntervalTickList[i];
            var rect = new Rect(Margin + pos.x, pos.y, width - (2 * Margin), ListEntryHeight);
            pos.y += ListEntryHeight;
            if (i % 2 == 0)
            {
                Widgets.DrawLightHighlight(rect);
            }
            IlyvionWidgets.Label(
                new Rect(rect.x + 4f, rect.y, rect.width - 4f, rect.height),
                customUpdateIntervalTicks.ToStringTicksToPeriodVerboseFull(),
                TextAnchor.MiddleLeft
            );
            if (
                Widgets.ButtonImage(
                    new Rect(rect.xMax - ListEntryHeight, rect.y, ListEntryHeight, ListEntryHeight),
                    TexButton.Delete,
                    Color.white,
                    GenUI.SubtleMouseoverColor
                )
            )
            {
                _customUpdateIntervalTickList.RemoveAt(i);
                i--;
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            }
        }

        return pos.y - start.y;
    }

    private static float RowButtonWidth(string buttonLabel) =>
        Text.CalcSize(buttonLabel).x + (4 * Margin);

    private static bool RowButton(string buttonLabel, ref Vector2 pos)
    {
        var buttonWidth = RowButtonWidth(buttonLabel);
        Rect buttonRect = new(pos.x, pos.y, buttonWidth, ListEntryHeight);
        pos.x += buttonWidth + Margin;
        return Widgets.ButtonText(buttonRect, buttonLabel);
    }

    private float DrawAlertSettings(Vector2 pos, float width)
    {
        const float MaxAlertDays = 30f;

        var start = pos;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AlertSettings.ShowNoManagerAlert.Self,
            LanguageData.ManagerSettings.AlertSettings.ShowNoManagerAlert.Tip,
            ref _showNoManagerAlert
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AlertSettings.ShowNoTableAlert.Self,
            LanguageData.ManagerSettings.AlertSettings.ShowNoTableAlert.Tip,
            ref _showNoTableAlert
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AlertSettings.ShowNoTableNeededAlert.Self,
            LanguageData.ManagerSettings.AlertSettings.ShowNoTableNeededAlert.Tip,
            ref _showNoTableNeededAlert
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AlertSettings.ShowJobsErroredAlert.Self,
            LanguageData.ManagerSettings.AlertSettings.ShowJobsErroredAlert.Tip,
            ref _showJobsErroredAlert
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AlertSettings.ShowJobsNotUpdatingAlert.Self,
            LanguageData.ManagerSettings.AlertSettings.ShowJobsNotUpdatingAlert.Tip,
            ref _showJobsNotUpdatingAlert
        );

        if (_showJobsNotUpdatingAlert)
        {
            pos.x += Margin;
            width -= 2 * Margin;

            DrawSliderConfig(
                _daysBeforeShowingAlert,
                v => _daysBeforeShowingAlert = v,
                MaxAlertDays,
                ref pos,
                width,
                SliderHeight,
                LanguageData.ManagerSettings.AlertSettings.DaysBeforeShowingAlert(
                    _daysBeforeShowingAlert.ToString("F1", CultureInfo.InvariantCulture)
                ),
                minValue: 0.5f,
                roundTo: 0.5f
            );

            (_daysBeforeShowingHighAlert, _) = ClampAlertTiers(
                _daysBeforeShowingAlert,
                _daysBeforeShowingHighAlert,
                _daysBeforeShowingCriticalAlert
            );

            DrawSliderConfig(
                _daysBeforeShowingHighAlert,
                v => _daysBeforeShowingHighAlert = v,
                MaxAlertDays,
                ref pos,
                width,
                SliderHeight,
                LanguageData.ManagerSettings.AlertSettings.DaysBeforeShowingHighAlert(
                    _daysBeforeShowingHighAlert.ToString("F1", CultureInfo.InvariantCulture)
                ),
                minValue: _daysBeforeShowingAlert,
                roundTo: 0.5f
            );

            (_, _daysBeforeShowingCriticalAlert) = ClampAlertTiers(
                _daysBeforeShowingAlert,
                _daysBeforeShowingHighAlert,
                _daysBeforeShowingCriticalAlert
            );

            DrawSliderConfig(
                _daysBeforeShowingCriticalAlert,
                v => _daysBeforeShowingCriticalAlert = v,
                MaxAlertDays,
                ref pos,
                width,
                SliderHeight,
                LanguageData.ManagerSettings.AlertSettings.DaysBeforeShowingCriticalAlert(
                    _daysBeforeShowingCriticalAlert.ToString("F1", CultureInfo.InvariantCulture)
                ),
                minValue: _daysBeforeShowingHighAlert,
                roundTo: 0.5f
            );

            pos.x -= Margin;
            width += 2 * Margin;
        }

        return pos.y - start.y;
    }

    /// <summary>
    /// Pure ordering-invariant enforcement behind <see cref="DrawAlertSettings"/>: ratchets
    /// <paramref name="high"/> and <paramref name="critical"/> up so that
    /// <c>alert &lt;= high &lt;= critical</c> always holds, without ever lowering either tier.
    /// </summary>
    internal static (float high, float critical) ClampAlertTiers(
        float alert,
        float high,
        float critical
    )
    {
        if (high < alert)
        {
            high = alert;
        }
        if (critical < high)
        {
            critical = high;
        }
        return (high, critical);
    }

    /// <summary>
    /// Pure clamp behind the custom-update-interval adjust buttons in
    /// <see cref="DrawCustomUpdateIntervals"/>: applies <paramref name="delta"/> to
    /// <paramref name="current"/>, never letting the result go below zero.
    /// </summary>
    internal static int AdjustCustomIntervalTicks(int current, int delta) =>
        Mathf.Max(0, current + delta);

    internal enum AddCustomUpdateIntervalResult
    {
        Added,
        NotPositive,
        AlreadyExists,
    }

    /// <summary>
    /// Adds a custom update interval unless it is zero or less, or a built-in or existing custom
    /// interval already has that tick count.
    /// </summary>
    internal AddCustomUpdateIntervalResult TryAddCustomUpdateInterval(int ticks)
    {
        if (ticks <= 0)
        {
            return AddCustomUpdateIntervalResult.NotPositive;
        }
        if (
            UpdateInterval.BuiltInTicks.Contains(ticks)
            || _customUpdateIntervalTickList.Contains(ticks)
        )
        {
            return AddCustomUpdateIntervalResult.AlreadyExists;
        }

        _customUpdateIntervalTickList.Add(ticks);
        _customUpdateIntervalTickList.Sort();
        return AddCustomUpdateIntervalResult.Added;
    }

    /// <summary>
    /// Returns the given custom update intervals sorted, without values of zero or less,
    /// duplicates, or values a built-in interval has.
    /// </summary>
    internal static List<int> NormalizeCustomUpdateIntervals(IEnumerable<int> ticks) =>
        [
            .. ticks
                .Where(t => t > 0 && !UpdateInterval.BuiltInTicks.Contains(t))
                .Distinct()
                .OrderBy(t => t),
        ];

    private float DrawDisableManagers(Vector2 pos, float width)
    {
        var start = pos;

        var text = LanguageData.ManagerSettings.DisableManagers.Tip;
        float height = -1;
        using (GUIScope.Font(GameFont.Tiny))
        {
            height = Text.CalcHeight(text, width);
        }
        IlyvionWidgets.Label(ref pos, width, height, text, gameFont: GameFont.Tiny);

        foreach (var managerDef in DefDatabase<ManagerDef>.AllDefs.OrderBy(m => m.order))
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                managerDef.LabelCap,
                null,
                !_disabledManagers.Contains(managerDef),
                () => _disabledManagers.Remove(managerDef),
                () => _disabledManagers.Add(managerDef),
                wrap: false
            );
        }

        return pos.y - start.y;
    }

    private float DrawTemplateSettings(Vector2 pos, float width)
    {
        var start = pos;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.AutoApplyDefaultTemplateOnFirstStation.Self,
            LanguageData.ManagerSettings.AutoApplyDefaultTemplateOnFirstStation.Tip,
            ref _autoApplyDefaultTemplateOnFirstStation
        );

        var rect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;

        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(rect.TrimLeft(Margin), LanguageData.ManagerSettings.DefaultTemplate.Self);
        Text.Anchor = TextAnchor.MiddleRight;
        Widgets.Label(
            rect.TrimRight(Margin),
            string.IsNullOrEmpty(_defaultTemplateName)
                ? LanguageData.ManagerSettings.DefaultTemplate.None.Resolve()
                : _defaultTemplateName
        );
        Text.Anchor = TextAnchor.UpperLeft;

        Widgets.DrawHighlightIfMouseover(rect);
        if (Widgets.ButtonInvisible(rect))
        {
            var options = new List<FloatMenuOption>
            {
                new(
                    LanguageData.ManagerSettings.DefaultTemplate.None,
                    () => DefaultTemplateName = null
                ),
            };
            foreach (var templateName in ManagerJobTemplates.GetTemplateNames())
            {
                options.Add(
                    new FloatMenuOption(templateName, () => DefaultTemplateName = templateName)
                );
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        return pos.y - start.y;
    }

#if !v1_5
    private static readonly GravshipJobConflictResolution[] _gravshipJobConflictResolutions =
        Enum.GetValues<GravshipJobConflictResolution>();

    private float DrawGravshipSettings(Vector2 pos, float width)
    {
        var start = pos;

        var rect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;

        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(
            rect.TrimLeft(Margin),
            LanguageData.ManagerSettings.GravshipJobConflictResolution.Self
        );
        Text.Anchor = TextAnchor.MiddleRight;
        Widgets.Label(
            rect.TrimRight(Margin),
            LanguageData.ManagerSettings.GravshipJobConflictResolution.Of(
                _gravshipJobConflictResolution
            )
        );
        Text.Anchor = TextAnchor.UpperLeft;

        Widgets.DrawHighlightIfMouseover(rect);
        if (Widgets.ButtonInvisible(rect))
        {
            var options = _gravshipJobConflictResolutions.Select(resolution => new FloatMenuOption(
                LanguageData.ManagerSettings.GravshipJobConflictResolution.Of(resolution),
                () => GravshipJobConflictResolution = resolution
            ));

            Find.WindowStack.Add(new FloatMenu([.. options]));
        }

        return pos.y - start.y;
    }
#endif // !v1_5

    private const int MaxOperationsPerTick = 30;
    private const int MaxTicksBetweenOperations = 60;

    private float DrawPerformanceSettings(Vector2 pos, float width)
    {
        var start = pos;

        DrawIntSliderConfig(
            _operationsPerTick,
            v => _operationsPerTick = v,
            MaxOperationsPerTick,
            ref pos,
            width,
            SliderHeight,
            LanguageData.PerformanceSettings.OperationsPerTick.Self(
                _operationsPerTick.ToString(CultureInfo.InvariantCulture)
            ),
            LanguageData.PerformanceSettings.OperationsPerTick.Tip,
            1
        );

        var ticsBetweenOperationsText =
            $"{_ticksBetweenOperations} ({_ticksBetweenOperations.ToStringSecondsFromTicks()})";
        DrawIntSliderConfig(
            _ticksBetweenOperations,
            v => _ticksBetweenOperations = v,
            MaxTicksBetweenOperations,
            ref pos,
            width,
            SliderHeight,
            LanguageData.PerformanceSettings.TicksBetweenOperations.Self(ticsBetweenOperationsText),
            LanguageData.PerformanceSettings.TicksBetweenOperations.Tip
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.PerformanceSettings.AdvancedPerformanceSettings.Self,
            LanguageData.PerformanceSettings.AdvancedPerformanceSettings.Tip,
            ref _showAdvancedPerformanceSettings
        );

        return pos.y - start.y;
    }

    private static void DrawCoroutineSlider(
        int value,
        Action<int> setValue,
        int maxValue,
        ref Vector2 pos,
        float width,
        string labelKey,
        string tipKey,
        string globalValueKey,
        int globalValue,
        Func<int, string>? valueFormatter = null
    )
    {
        var isGlobal = value == globalValue;
        string valueText = labelKey.Translate(
            isGlobal
                ? globalValueKey.Translate()
                : (
                    valueFormatter != null
                        ? valueFormatter(value)
                        : value.ToString(CultureInfo.InvariantCulture)
                )
        );
        string valueTip = tipKey.Translate(
            isGlobal ? globalValueKey.Translate() : value.ToString(CultureInfo.InvariantCulture)
        );
        DrawIntSliderConfig(
            value,
            setValue,
            maxValue,
            ref pos,
            width,
            SliderHeight,
            valueText,
            valueTip,
            globalValue
        );
    }

    private float DrawCoroutineSettings(
        CoroutineSettingsMethodAttribute coroutineSettings,
        Vector2 pos,
        float width
    )
    {
        ArgumentNullException.ThrowIfNull(coroutineSettings);

        var start = pos;

        if (coroutineSettings.HasOperationsPerTickSetting)
        {
            var value = _coroutineOperationsPerTick.TryGetValue(coroutineSettings.FullName);
            DrawCoroutineSlider(
                value,
                v => _coroutineOperationsPerTick[coroutineSettings.FullName] = v,
                MaxOperationsPerTick,
                ref pos,
                width,
                LanguageData.Keys.PerformanceSettings.OperationsPerTick.Self,
                LanguageData.Keys.PerformanceSettings.OperationsPerTick.Tip,
                LanguageData.Keys.PerformanceSettings.UseGlobalValue.Self,
                0
            );
        }

        if (coroutineSettings.HasTicksBetweenOperationsSetting)
        {
            var value = _coroutineTicksBetweenOperations.TryGetValue(
                coroutineSettings.FullName,
                -1
            );
            DrawCoroutineSlider(
                value,
                v => _coroutineTicksBetweenOperations[coroutineSettings.FullName] = v,
                MaxTicksBetweenOperations,
                ref pos,
                width,
                LanguageData.Keys.PerformanceSettings.TicksBetweenOperations.Self,
                LanguageData.Keys.PerformanceSettings.TicksBetweenOperations.Tip,
                LanguageData.Keys.PerformanceSettings.UseGlobalValue.Self,
                -1,
                v => $"{v} ({v.ToStringSecondsFromTicks()})"
            );
        }

        return pos.y - start.y;
    }

    private static void DrawSliderConfig(
        float value,
        Action<float> setValue,
        float maxValue,
        ref Vector2 cur,
        float width,
        float entryHeight,
        string label,
        string? tooltip = null,
        float minValue = 0,
        float roundTo = -1f
    )
    {
        var sliderRect = new Rect(
            Margin + cur.x,
            cur.y + (2 * Margin),
            width - (2 * Margin),
            entryHeight
        );
        cur.y += entryHeight + (3 * Margin);

        var newValue = Widgets.HorizontalSlider(
            sliderRect,
            value,
            minValue,
            maxValue,
            label: " ",
            leftAlignedLabel: label,
            roundTo: roundTo
        );
        if (value != newValue)
        {
            setValue?.Invoke(newValue);
        }

        if (!tooltip.NullOrEmpty())
        {
            TooltipHandler.TipRegion(sliderRect, tooltip);
        }
    }

    /// <summary>
    /// Draws an integer slider configuration UI element.
    /// </summary>
    /// <param name="value">The current value of the slider.</param>
    /// <param name="setValue">The action to set the new value.</param>
    /// <param name="maxValue">The maximum value of the slider.</param>
    /// <param name="cur">The current position vector, passed by reference.</param>
    /// <param name="width">The width of the slider.</param>
    /// <param name="entryHeight">The height of the slider entry.</param>
    /// <param name="label">The label for the slider.</param>
    /// <param name="tooltip">The tooltip for the slider (optional).</param>
    /// <param name="minValue">The minimum value of the slider (default is 0).</param>
    public static void DrawIntSliderConfig(
        int value,
        Action<int> setValue,
        int maxValue,
        ref Vector2 cur,
        float width,
        float entryHeight,
        string label,
        string? tooltip = null,
        int minValue = 0
    ) =>
        DrawSliderConfig(
            value,
            v => setValue((int)v),
            maxValue,
            ref cur,
            width,
            entryHeight,
            label,
            tooltip,
            minValue,
            roundTo: 1f
        );

    private static UpdateInterval TicksToInterval(int ticks) =>
        Utilities.UpdateIntervalFromTicks(ticks) ?? UpdateInterval.Daily;

    /// <inheritdoc/>
    public override void ExposeData()
    {
        Scribe_Values.Look(
            ref _defaultUpdateIntervalTicks,
            "defaultUpdateInterval",
            GenDate.TicksPerDay
        );
        ExposeDefaultTarget();
        Scribe_Values.Look(ref _defaultShouldCheckReachable, "defaultShouldCheckReachable", true);
        Scribe_Values.Look(ref _defaultUsePathBasedDistance, "defaultUsePathBasedDistance", false);
        Scribe_Values.Look(ref _defaultCountAllOnMap, "defaultCountAllOnMap", false);
        Scribe_Values.Look(
            ref _defaultCountInstalledBuildings,
            "defaultCountInstalledBuildings",
            false
        );
        Scribe_Values.Look(
            ref _newJobsAreImmediatelyOutdated,
            "newJobsAreImmediatelyOutdated",
            true
        );
        Scribe_Values.Look(ref _recordHistoricalData, "recordHistoricalData", true);
        Scribe_Values.Look(
            ref _newJobsShouldBeResourceLocked,
            "newJobsShouldBeResourceLocked",
            true
        );
        Scribe_Values.Look(
            ref _showInfoCardButtonsWherePossible,
            "showInfoCardButtonsWherePossible",
            true
        );
        Scribe_Values.Look(ref _maxDesignationsPerJob, "maxDesignationsPerJob");
        Scribe_Values.Look(ref _jobTimeLimitHours, "jobTimeLimitHours", DefaultJobTimeLimitHours);
        Scribe_Values.Look(
            ref _autoApplyDefaultTemplateOnFirstStation,
            "autoApplyDefaultTemplateOnFirstStation",
            true
        );
        Scribe_Values.Look(ref _defaultTemplateName, "defaultTemplateName");
        Scribe_Collections.Look(
            ref _customUpdateIntervalTickList,
            "customUpdateIntervalTickList",
            LookMode.Value
        );
        Scribe_Values.Look(ref _showNoManagerAlert, "showNoManagerAlert", true);
        Scribe_Values.Look(ref _showNoTableAlert, "showNoTableAlert", true);
        Scribe_Values.Look(ref _showJobsNotUpdatingAlert, "showJobsNotUpdatingAlert", true);
        Scribe_Values.Look(ref _daysBeforeShowingAlert, "daysBeforeShowingAlert", 0.5f);
        Scribe_Values.Look(ref _daysBeforeShowingHighAlert, "daysBeforeShowingHighAlert", 1f);
        Scribe_Values.Look(
            ref _daysBeforeShowingCriticalAlert,
            "daysBeforeShowingCriticalAlert",
            2f
        );
        Scribe_Values.Look(ref _showNoTableNeededAlert, "showNoTableNeededAlert", true);
        Scribe_Values.Look(ref _showJobsErroredAlert, "showJobsErroredAlert", true);

#if !v1_5
        Scribe_Values.Look(
            ref _gravshipJobConflictResolution,
            "gravshipJobConflictResolution",
            GravshipJobConflictResolution.AlwaysAsk
        );
#endif // !v1_5

        RemoveEntriesOfUnknownClass<ManagerSettings>("jobSettings");
        Scribe_Collections.Look(ref _managerSettings, "jobSettings", LookMode.Deep);
        RemoveEntriesOfUnknownClass<ManagerDefaultSettings>("jobDefaultSettings");
        Scribe_Collections.Look(ref _managerDefaultSettings, "jobDefaultSettings", LookMode.Deep);
        _missingDisabledManagers.Look(ref _disabledManagers, "disabledManagers");

        Scribe_Values.Look(ref _operationsPerTick, "operationsPerTick", 10);
        Scribe_Values.Look(ref _ticksBetweenOperations, "ticksBetweenOperations", 0);
        Scribe_Values.Look(
            ref _showAdvancedPerformanceSettings,
            "showAdvancedPerformanceSettings",
            false
        );
        Scribe_Collections.Look(
            ref _coroutineOperationsPerTick,
            "coroutineOperationsPerTick",
            LookMode.Value,
            LookMode.Value
        );
        Scribe_Collections.Look(
            ref _coroutineTicksBetweenOperations,
            "coroutineTicksBetweenOperations",
            LookMode.Value,
            LookMode.Value
        );

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _managerSettings ??= [.. MakeManagerSettings()];
            _managerDefaultSettings ??= [.. MakeManagerDefaultSettings()];

            _disabledManagers ??= [];
            _customUpdateIntervalTickList = NormalizeCustomUpdateIntervals(
                _customUpdateIntervalTickList ?? []
            );

            _coroutineOperationsPerTick ??= [];
            _coroutineTicksBetweenOperations ??= [];
        }
        else if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            // Migrate before reconciling: reconciliation below prunes any jobSettings entry
            // whose def no longer has a managerSettingsClass, which is exactly what identifies a
            // legacy entry here. Migration runs in PostLoadInit so that legacy entries' own
            // PostLoadInit-conditioned fixups (e.g. ManagerSettings_Livestock's
            // defaultButcherExcess-to-cullingStrategy conversion) have already applied by the
            // time their values are copied out.
            MigrateLegacyManagerDefaultSettings();

            EnsureManagerSettingsAreCorrect();
            EnsureManagerDefaultSettingsAreCorrect();
        }
    }

    // Settings saved with only a fixed default target have it as "defaultTargetCount".
    private void ExposeDefaultTarget()
    {
        Scribe_Deep.Look(ref _defaultTarget, "defaultTarget");
        if (Scribe.mode != LoadSaveMode.LoadingVars || _defaultTarget != null)
        {
            return;
        }

        var legacyCount = DefaultTarget.InitialTargetCount;
        Scribe_Values.Look(ref legacyCount, "defaultTargetCount", DefaultTarget.InitialTargetCount);
        _defaultTarget = new() { TargetCount = legacyCount };
    }

    /// <summary>
    /// While loading, removes the entries of the deep-saved list <paramref name="label"/> whose
    /// <c>Class</c> no loaded assembly defines, such as the settings of a manager feature added
    /// by a mod that is no longer active, so Scribe skips them instead of logging errors.
    /// </summary>
    internal static void RemoveEntriesOfUnknownClass<T>(string label) =>
        ScribeMissingUtility.RemoveEntriesOfUnknownClass<T>(
            label,
            classNames =>
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"Skipping {label} entries of classes no active mod defines: "
                    + string.Join(", ", classNames)
                )
        );

    /// <summary>
    /// One-time migration for a save written before default-value settings for a job (target
    /// counts, culling behavior, etc.) moved out of that job's own <see cref="ManagerSettings"/>
    /// subclass into a dedicated <see cref="ManagerDefaultSettings"/> subclass. The old
    /// per-job classes (e.g. ManagerSettings_Foraging) still exist, unreferenced by any
    /// <see cref="ManagerDef.managerSettingsClass"/>, purely so Scribe can still deserialize old
    /// save data into them here, for <see cref="ManagerDefaultSettings.MigrateFrom"/> to read.
    /// A migrated legacy entry is removed from <see cref="_managerSettings"/> so it's neither
    /// migrated again nor saved again; since no <see cref="ManagerDef"/> references these legacy
    /// classes any more, nothing ever re-creates one.
    /// </summary>
    private void MigrateLegacyManagerDefaultSettings() =>
        MigrateLegacyManagerDefaultSettings(_managerSettings, _managerDefaultSettings);

    internal static void MigrateLegacyManagerDefaultSettings(
        List<ManagerSettings> managerSettings,
        List<ManagerDefaultSettings> managerDefaultSettings
    )
    {
        List<ManagerSettings>? migrated = null;
        foreach (var legacy in managerSettings)
        {
            if (legacy == null || legacy.Def == null)
            {
                continue;
            }

            var def = legacy.Def;
            var target = FindManagerDefaultSettingsFor(managerDefaultSettings, def);
            if (target == null || !target.MigrateFrom(legacy))
            {
                continue;
            }

            migrated ??= [];
            migrated.Add(legacy);
            ColonyManagerReduxMod.Instance.LogMessage(
                $"Migrated legacy default settings for {def} to the new Job Defaults format"
            );
        }

        if (migrated != null)
        {
            _ = managerSettings.RemoveAll(migrated.Contains);
        }
    }

    // Migration runs in PostLoadInit before EnsureManagerDefaultSettingsAreCorrect(), which is
    // what normally strips null/invalid entries left behind by Scribe's Deep collection loading
    // — so, unlike the other Def-keyed lookups on these lists, this one must tolerate nulls in
    // settingsList itself.
    internal static ManagerDefaultSettings? FindManagerDefaultSettingsFor(
        List<ManagerDefaultSettings> settingsList,
        ManagerDef def
    ) => settingsList.Find(s => s != null && s.Def == def);

    private void EnsureManagerSettingsAreCorrect() =>
        EnsureManagerDefSettingsAreCorrect(
            _managerSettings,
            [.. DefDatabase<ManagerDef>.AllDefs.Where(m => m.managerSettingsClass != null)],
            d => ManagerDefMaker.MakeManagerSettings(d)!
        );

    private void EnsureManagerDefaultSettingsAreCorrect() =>
        EnsureManagerDefSettingsAreCorrect(
            _managerDefaultSettings,
            [.. DefDatabase<ManagerDef>.AllDefs.Where(m => m.managerDefaultSettingsClass != null)],
            d => ManagerDefMaker.MakeManagerDefaultSettings(d)!
        );

    /// <summary>
    /// Reconciles a list of per-<see cref="ManagerDef"/> settings entries (either
    /// <see cref="ManagerSettings"/> or <see cref="ManagerDefaultSettings"/>) against the
    /// currently registered defs (<paramref name="allManagerDefs"/>, those that have a settings
    /// class): entries whose def no longer exists (or is otherwise invalid) are removed, and
    /// entries missing for a registered def are created via <paramref name="factory"/>.
    /// </summary>
    internal static void EnsureManagerDefSettingsAreCorrect<TSettings>(
        List<TSettings> settingsList,
        HashSet<ManagerDef> allManagerDefs,
        Func<ManagerDef, TSettings> factory
    )
        where TSettings : class, IManagerDefOwnedSettings
    {
        // remove settings that should no longer be here
        for (var i = settingsList.Count - 1; i >= 0; i--)
        {
            var item = settingsList[i];
            if (item == null)
            {
                ColonyManagerReduxMod.Instance.LogWarning($"Job settings entry {i} is null");
                settingsList.RemoveAt(i);
            }
            else if (item.Def == null)
            {
                ColonyManagerReduxMod.Instance.LogWarning($"Job settings entry {i}'s Def is null");
                settingsList.RemoveAt(i);
            }
            else if (!ShouldKeepManagerSettingsEntry(item.Def, allManagerDefs))
            {
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"Job settings exist for {item.Def} but no such ManagerDef was found"
                );
                settingsList.RemoveAt(i);
            }
        }

        // add any settings that are missing
        var presentManagerDefs = settingsList.Select(s => s.Def).ToHashSet();
        foreach (var missingDef in FindMissingManagerDefs(allManagerDefs, presentManagerDefs))
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"Creating new settings instance for {missingDef} since it was missing"
            );
            settingsList.Add(factory(missingDef));
        }

        settingsList.SortBy(s => s.Def.order);
    }

    /// <summary>
    /// Pure membership check behind <see cref="EnsureManagerSettingsAreCorrect"/>: an entry is
    /// kept only if its def still exists among the currently registered defs.
    /// </summary>
    internal static bool ShouldKeepManagerSettingsEntry<TDef>(
        TDef def,
        IReadOnlyCollection<TDef> validDefs
    )
        where TDef : notnull => validDefs.Contains(def);

    /// <summary>
    /// Pure set-difference behind <see cref="EnsureManagerSettingsAreCorrect"/>: which known defs
    /// don't yet have a settings entry and need one created for them.
    /// </summary>
    internal static IEnumerable<TDef> FindMissingManagerDefs<TDef>(
        IReadOnlyCollection<TDef> allDefs,
        IReadOnlyCollection<TDef> presentDefs
    )
        where TDef : notnull => allDefs.Where(d => !presentDefs.Contains(d));

    /// <summary>
    /// Gets the manager settings for a specific manager definition.
    /// </summary>
    /// <typeparam name="T">The type of manager settings.</typeparam>
    /// <param name="def">The manager definition.</param>
    /// <returns>The manager settings instance, or null if not found.</returns>
    public T? ManagerSettingsFor<T>(ManagerDef def)
        where T : ManagerSettings => _managerSettings.Find(s => s.Def == def) as T;

    /// <summary>
    /// Gets the manager default settings for a specific manager definition.
    /// </summary>
    /// <typeparam name="T">The type of manager default settings.</typeparam>
    /// <param name="def">The manager definition.</param>
    /// <returns>The manager default settings instance, or null if not found.</returns>
    public T? ManagerDefaultSettingsFor<T>(ManagerDef def)
        where T : ManagerDefaultSettings => _managerDefaultSettings.Find(s => s.Def == def) as T;

    /// <summary>
    /// Sets every setting on the Shared tab back to its default value.
    /// </summary>
    internal void ResetSharedSettings()
    {
        var fresh = new Settings();

        _defaultUpdateIntervalTicks = fresh._defaultUpdateIntervalTicks;
        _newJobsAreImmediatelyOutdated = fresh._newJobsAreImmediatelyOutdated;
        _recordHistoricalData = fresh._recordHistoricalData;
        _newJobsShouldBeResourceLocked = fresh._newJobsShouldBeResourceLocked;
        _maxDesignationsPerJob = fresh._maxDesignationsPerJob;
        _jobTimeLimitHours = fresh._jobTimeLimitHours;
        _showInfoCardButtonsWherePossible = fresh._showInfoCardButtonsWherePossible;

        _defaultTarget = fresh._defaultTarget;
        _defaultCountAllOnMap = fresh._defaultCountAllOnMap;
        _defaultCountInstalledBuildings = fresh._defaultCountInstalledBuildings;
        _defaultShouldCheckReachable = fresh._defaultShouldCheckReachable;
        _defaultUsePathBasedDistance = fresh._defaultUsePathBasedDistance;

        _customUpdateIntervalTickList = fresh._customUpdateIntervalTickList;
        _addCustomUpdateIntervalTicks = fresh._addCustomUpdateIntervalTicks;

        _showNoManagerAlert = fresh._showNoManagerAlert;
        _showNoTableAlert = fresh._showNoTableAlert;
        _showNoTableNeededAlert = fresh._showNoTableNeededAlert;
        _showJobsErroredAlert = fresh._showJobsErroredAlert;
        _showJobsNotUpdatingAlert = fresh._showJobsNotUpdatingAlert;
        _daysBeforeShowingAlert = fresh._daysBeforeShowingAlert;
        _daysBeforeShowingHighAlert = fresh._daysBeforeShowingHighAlert;
        _daysBeforeShowingCriticalAlert = fresh._daysBeforeShowingCriticalAlert;

        _disabledManagers = fresh._disabledManagers;
        _missingDisabledManagers.CopyFrom(fresh._missingDisabledManagers);

        _autoApplyDefaultTemplateOnFirstStation = fresh._autoApplyDefaultTemplateOnFirstStation;
        _defaultTemplateName = fresh._defaultTemplateName;

#if !v1_5
        _gravshipJobConflictResolution = fresh._gravshipJobConflictResolution;
#endif // !v1_5

        TabList = null;
    }

    /// <summary>
    /// Sets every setting on the Performance tab back to its default value, removing every
    /// per-coroutine override.
    /// </summary>
    internal void ResetPerformanceSettings()
    {
        var fresh = new Settings();

        _operationsPerTick = fresh._operationsPerTick;
        _ticksBetweenOperations = fresh._ticksBetweenOperations;
        _showAdvancedPerformanceSettings = fresh._showAdvancedPerformanceSettings;
        _coroutineOperationsPerTick = fresh._coroutineOperationsPerTick;
        _coroutineTicksBetweenOperations = fresh._coroutineTicksBetweenOperations;
    }

    /// <summary>
    /// Replaces <paramref name="def"/>'s <see cref="ManagerSettings"/> with a newly made one.
    /// </summary>
    internal void ResetManagerSettings(ManagerDef def)
    {
        var index = _managerSettings.FindIndex(s => s.Def == def);
        if (index < 0 || ManagerDefMaker.MakeManagerSettings(def) is not { } fresh)
        {
            return;
        }

        if (_currentManagerSettings == _managerSettings[index])
        {
            _currentManagerSettings = fresh;
        }
        _managerSettings[index] = fresh;
        TabList = null;
    }

    /// <summary>
    /// Replaces <paramref name="def"/>'s <see cref="ManagerDefaultSettings"/> with a newly made
    /// one.
    /// </summary>
    internal void ResetManagerDefaultSettings(ManagerDef def)
    {
        var index = _managerDefaultSettings.FindIndex(s => s.Def == def);
        if (index < 0 || ManagerDefMaker.MakeManagerDefaultSettings(def) is not { } fresh)
        {
            return;
        }

        _managerDefaultSettings[index] = fresh;
    }

    /// <summary>
    /// Replaces every job type's <see cref="ManagerDefaultSettings"/> with a newly made one.
    /// </summary>
    internal void ResetAllManagerDefaultSettings()
    {
        foreach (var def in _managerDefaultSettings.Select(s => s.Def).ToList())
        {
            ResetManagerDefaultSettings(def);
        }
    }

    /// <summary>
    /// Sets every setting on every tab back to its default value.
    /// </summary>
    internal void ResetAllSettings()
    {
        ResetSharedSettings();
        ResetPerformanceSettings();
        foreach (var def in _managerSettings.Select(s => s.Def).ToList())
        {
            ResetManagerSettings(def);
        }
        ResetAllManagerDefaultSettings();
    }

    private IEnumerable<(string Label, string Confirmation, Action Reset)> ResetButtonsFor(Tab tab)
    {
        if (tab == _jobDefaultsTab)
        {
            if (_jobDefaultsTab.Selected is { } selected)
            {
                var job = selected.LabelCap.Resolve();
                yield return (
                    LanguageData.ManagerSettings.Reset.Job.Self(job),
                    LanguageData.ManagerSettings.Reset.Job.Confirm(job),
                    () => ResetManagerDefaultSettings(selected)
                );
            }
            yield return (
                LanguageData.ManagerSettings.Reset.AllJobs.Self,
                LanguageData.ManagerSettings.Reset.AllJobs.Confirm,
                ResetAllManagerDefaultSettings
            );
            yield break;
        }

        Action? reset =
            tab == _sharedManagerSettings ? ResetSharedSettings
            : tab == _performanceSettings ? ResetPerformanceSettings
            : tab is ManagerSettings managerSettings
                ? () => ResetManagerSettings(managerSettings.Def)
            : null;
        if (reset != null)
        {
            yield return (
                LanguageData.ManagerSettings.Reset.Tab.Self(tab.Title),
                LanguageData.ManagerSettings.Reset.Tab.Confirm(tab.Title),
                reset
            );
        }
    }

    private void DrawResetButtons(Rect rect)
    {
        string resetAllLabel = LanguageData.ManagerSettings.Reset.All.Self;
        if (
            Widgets.ButtonText(
                new Rect(rect.x, rect.y, RowButtonWidth(resetAllLabel), rect.height),
                resetAllLabel
            )
        )
        {
            ConfirmReset(LanguageData.ManagerSettings.Reset.All.Confirm, ResetAllSettings);
        }

        var x = rect.xMax;
        foreach (var (label, confirmation, reset) in ResetButtonsFor(_currentManagerSettings))
        {
            var buttonWidth = RowButtonWidth(label);
            x -= buttonWidth;
            if (Widgets.ButtonText(new Rect(x, rect.y, buttonWidth, rect.height), label))
            {
                ConfirmReset(confirmation, reset);
            }
            x -= Margin;
        }
    }

    private static void ConfirmReset(string confirmation, Action reset) =>
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(confirmation, reset, true));

    /// <summary>
    /// Resets the tab list before opening the settings window.
    /// </summary>
    internal void PreOpen() => TabList = null;
}

/// <summary>
/// Implemented by per-<see cref="ManagerDef"/> settings entries (<see cref="ManagerSettings"/>
/// and <see cref="ManagerDefaultSettings"/>) so their storage/reconciliation logic in
/// <see cref="Settings"/> can be shared between the two.
/// </summary>
internal interface IManagerDefOwnedSettings
{
    /// <summary>
    /// Gets the manager definition this settings entry belongs to.
    /// </summary>
    ManagerDef Def { get; }
}

/// <summary>
/// Attribute to mark a type as containing coroutine settings.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class CoroutineSettingsTypeAttribute : Attribute
{
    /// <summary>
    /// Gets all types with the <see cref="CoroutineSettingsTypeAttribute"/> applied.
    /// </summary>
    public static List<Type> AllTypesWithAttribute =>
        field ??= [.. GenTypes.AllTypesWithAttribute<CoroutineSettingsTypeAttribute>()];
}

/// <summary>
/// Attribute to mark a method as a coroutine settings method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class CoroutineSettingsMethodAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the type that declares the coroutine method.
    /// </summary>
    public Type? Type { get; set; }

    /// <summary>
    /// Gets or sets the coroutine method info.
    /// </summary>
    public MethodInfo? Method { get; set; }

    /// <summary>
    /// Gets the full name of the coroutine method.
    /// </summary>
    public string FullName => $"{Type?.FullName}.{Method?.Name}";

    /// <summary>
    /// Gets or sets whether this coroutine method has an operations-per-tick setting.
    /// </summary>
    public bool HasOperationsPerTickSetting { get; set; } = true;

    /// <summary>
    /// Gets or sets whether this coroutine method has a ticks-between-operations setting.
    /// </summary>
    public bool HasTicksBetweenOperationsSetting { get; set; } = true;

    internal bool HasAnySetting => HasOperationsPerTickSetting || HasTicksBetweenOperationsSetting;
}

#if !v1_5
/// <summary>
/// Determines how manager jobs are resolved when a landing gravship's manager database and the
/// map it's landing on both have manager jobs configured.
/// </summary>
public enum GravshipJobConflictResolution
{
    /// <summary>
    /// Ask the player which jobs to keep every time a conflict occurs.
    /// </summary>
    AlwaysAsk,

    /// <summary>
    /// Always keep only the jobs already on the map, discarding the gravship's jobs.
    /// </summary>
    KeepLocalJobs,

    /// <summary>
    /// Always keep only the jobs carried by the gravship, discarding the map's existing jobs.
    /// </summary>
    KeepGravshipJobs,

    /// <summary>
    /// Always keep both the map's existing jobs and the gravship's jobs, importing the gravship's
    /// jobs alongside the map's without removing anything.
    /// </summary>
    MergeJobs,
}
#endif // !v1_5
