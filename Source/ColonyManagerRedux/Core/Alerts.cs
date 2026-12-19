// Alerts.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>An alert whose cached report depends on the state of manager jobs.</summary>
internal interface IJobStateAlert
{
    /// <summary>Makes the next report recompute instead of reading the cache.</summary>
    void InvalidateCache();
}

internal sealed class Alert_NoManager : Alert, IJobStateAlert
{
    public void InvalidateCache() => _affectedMaps.Invalidate();

    private readonly CachedValue<List<Map>> _affectedMaps;
    private int _nextMapToShow;

    public Alert_NoManager()
    {
        defaultLabel = LanguageData.Alerts.NoManagerLabel;

        _affectedMaps = new(() => [.. ManagerAlertMaps.HomeMaps.Where(NeedsManager)]);
    }

    public override AlertPriority Priority => AlertPriority.Medium;

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowNoManagerAlert && _affectedMaps.Value.Count > 0;

    public override TaggedString GetExplanation() =>
        LanguageData.Alerts.NoManager(ManagerAlertMaps.AffectedMapsText(_affectedMaps.Value));

    /// <summary>
    /// Whether <paramref name="map"/> has manager jobs to work on, but nobody to work on them.
    /// </summary>
    internal static bool NeedsManager(Map map) =>
        AnyUnsuspendedJobs(Manager.For(map).JobTracker.JobList.Select(j => j.IsSuspended))
        && !AnyConsciousManagerPawn(map);

    /// <summary>
    /// Pure filter behind the "are there jobs that actually need a manager" checks in
    /// <see cref="Alert_NoManager"/> and <see cref="Alert_NoTable"/>: a suspended job doesn't
    /// need anyone (or anything) to work on it, so it shouldn't be able to trigger either alert.
    /// </summary>
    internal static bool AnyUnsuspendedJobs(IEnumerable<bool> jobsIsSuspended) =>
        jobsIsSuspended.Any(isSuspended => !isSuspended);

    private static bool AnyConsciousManagerPawn(Map map) =>
        map.mapPawns.FreeColonistsSpawned.Any(pawn =>
            !pawn.health.Dead
            && !pawn.Downed
            && pawn.workSettings.WorkIsActive(ManagerWorkTypeDefOf.Managing)
        ) || map.listerBuildings.ColonistsHaveBuilding(ManagerThingDefOf.CM_AIManager);

    protected override void OnClick()
    {
        if (ManagerAlertMaps.Next(_affectedMaps.Value, ref _nextMapToShow) is { } map)
        {
            ManagerAlertMaps.ShowMap(map);
        }
        Find.MainTabsRoot.SetCurrentTab(ManagerMainButtonDefOf.Work);
    }
}

[HotSwappable]
internal sealed class Alert_JobsNotUpdating : Alert, IJobStateAlert
{
    public void InvalidateCache() => _mostOutdatedJobTicksPerMap.Invalidate();

    private readonly CachedValue<List<(Map Map, int Ticks)>> _mostOutdatedJobTicksPerMap;
    private int _nextMapToShow;

    public Alert_JobsNotUpdating()
    {
        defaultLabel = LanguageData.Alerts.JobsNotUpdatingLabel;

        // No need to report jobs not being updated on a map that has no manager to update them,
        // since the no manager alert covers that map
        _mostOutdatedJobTicksPerMap = new(() =>
            [
                .. ManagerAlertMaps
                    .HomeMaps.Where(map =>
                        !(
                            ColonyManagerReduxMod.Settings.ShowNoManagerAlert
                            && Alert_NoManager.NeedsManager(map)
                        )
                    )
                    .Select(map =>
                        (
                            map,
                            MostOutdatedTicks(
                                Manager
                                    .For(map)
                                    .JobTracker.JobList.Select(j =>
                                        (j.IsSuspended, j.ShouldDoNow, j.TicksSinceShouldUpdate)
                                    )
                            )
                        )
                    ),
            ]
        );
    }

    /// <summary>
    /// The maps whose most outdated job is at least <paramref name="thresholdTicks"/> overdue,
    /// most outdated first.
    /// </summary>
    internal static List<(T Map, int Ticks)> OutdatedMaps<T>(
        IEnumerable<(T Map, int Ticks)> mostOutdatedTicksPerMap,
        float thresholdTicks
    ) =>
        [
            .. mostOutdatedTicksPerMap
                .Where(m => m.Ticks >= thresholdTicks)
                .OrderByDescending(m => m.Ticks),
        ];

    private List<(Map Map, int Ticks)> AffectedMaps =>
        OutdatedMaps(
            _mostOutdatedJobTicksPerMap.Value,
            GenDate.TicksPerDay * ColonyManagerReduxMod.Settings.DaysBeforeShowingAlert
        );

    private int MostOutdatedJobTicks =>
        _mostOutdatedJobTicksPerMap.Value.Max(m => (int?)m.Ticks) ?? 0;

    /// <summary>
    /// Pure filter/max behind <see cref="_mostOutdatedJobTicksPerMap"/>: finds the largest
    /// <c>ticksSinceShouldUpdate</c> among jobs that are active (not suspended) and currently due,
    /// defaulting to 0 when there are none.
    /// </summary>
    internal static int MostOutdatedTicks(
        IEnumerable<(bool isSuspended, bool shouldDoNow, int ticksSinceShouldUpdate)> jobs
    ) =>
        jobs.Where(j => !j.isSuspended && j.shouldDoNow).Max(j => (int?)j.ticksSinceShouldUpdate)
        ?? 0;

    public override AlertPriority Priority =>
        ClassifyOutdatedPriority(
            MostOutdatedJobTicks,
            ColonyManagerReduxMod.Settings.DaysBeforeShowingCriticalAlert,
            ColonyManagerReduxMod.Settings.DaysBeforeShowingHighAlert
        );

    /// <summary>
    /// Pure threshold classification behind <see cref="Priority"/>: compares
    /// <paramref name="mostOutdatedTicks"/> against the critical/high day thresholds (converted
    /// to ticks) to pick the alert tier. Critical is checked first, so classification stays sane
    /// even if the critical/high day-threshold ordering invariant normally enforced by
    /// <see cref="Settings.ClampAlertTiers"/> were ever violated.
    /// </summary>
    internal static AlertPriority ClassifyOutdatedPriority(
        int mostOutdatedTicks,
        float criticalDays,
        float highDays
    )
    {
        if (mostOutdatedTicks >= GenDate.TicksPerDay * criticalDays)
        {
            return AlertPriority.Critical;
        }
        else if (mostOutdatedTicks >= GenDate.TicksPerDay * highDays)
        {
            return AlertPriority.High;
        }
        return AlertPriority.Medium;
    }

    private const float PulseFreq = 0.5f;

    private const float PulseAmpCritical = 0.6f;

    protected override Color BGColor
    {
        get
        {
            var num = Pulser.PulseBrightness(
                0.5f,
                Pulser.PulseBrightness(PulseFreq, PulseAmpCritical)
            );
            return new Color(num, num, num)
                * (
                    Priority switch
                    {
                        AlertPriority.High => Color.yellow.ToTransparent(.5f),
                        AlertPriority.Critical => Color.red.ToTransparent(.5f),
                        AlertPriority.Medium => Color.clear,
                        _ => throw new NotImplementedException(),
                    }
                );
        }
    }

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowJobsNotUpdatingAlert && AffectedMaps.Count > 0;

    public override TaggedString GetExplanation()
    {
        var affectedMaps = AffectedMaps;
        return LanguageData.Alerts.JobsNotUpdating(
            MostOutdatedJobTicks.ToStringTicksToPeriod(),
            ManagerAlertMaps.AffectedMapsText(affectedMaps.Select(m => m.Map))
        );
    }

    protected override void OnClick()
    {
        var affectedMaps = AffectedMaps.ConvertAll(m => m.Map);
        if (ManagerAlertMaps.Next(affectedMaps, ref _nextMapToShow) is { } map)
        {
            ManagerAlertMaps.ShowMap(map);
        }
        Find.MainTabsRoot.SetCurrentTab(ManagerMainButtonDefOf.Work);
    }
}

[HotSwappable]
internal sealed class Alert_JobsErrored : Alert, IJobStateAlert
{
    public void InvalidateCache() => _erroredJobs.Invalidate();

    private readonly CachedValue<List<ManagerJob>> _erroredJobs;
    private int _nextJobToShow;

    public Alert_JobsErrored()
    {
        defaultLabel = LanguageData.Alerts.JobsErroredLabel;

        _erroredJobs = new(() =>
            ErroredJobs(
                ManagerAlertMaps.HomeMaps.SelectMany(map => Manager.For(map).JobTracker.JobList)
            )
        );
    }

    /// <summary>
    /// The jobs that were suspended because they threw an exception.
    /// </summary>
    internal static List<ManagerJob> ErroredJobs(IEnumerable<ManagerJob> jobs) =>
        [.. jobs.Where(j => j.CausedException != null)];

    public override AlertPriority Priority => AlertPriority.High;

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowJobsErroredAlert && _erroredJobs.Value.Count > 0;

    public override TaggedString GetExplanation() =>
        LanguageData.Alerts.JobsErrored(
            string.Join(
                "\n",
                _erroredJobs.Value.Select(j =>
                    "  - " + ManagerAlertMaps.OnMapText(JobLabel(j), j.Manager.map)
                )
            )
        );

    private static string JobLabel(ManagerJob job)
    {
        try
        {
            return job.Tab.GetMainLabel(job) + " (" + job.Tab.GetSubLabel(job) + ")";
        }
        catch (Exception)
        {
            return job.Label;
        }
    }

    protected override void OnClick()
    {
        if (ManagerAlertMaps.Next(_erroredJobs.Value, ref _nextJobToShow) is { } job)
        {
            ManagerAlertMaps.ShowJob(job);
        }
    }
}

[HotSwappable]
internal sealed class Alert_NoTable : Alert
{
    private readonly CachedValue<List<Map>> _affectedMaps;
    private int _nextMapToShow;

    public Alert_NoTable()
    {
        defaultLabel = LanguageData.Alerts.NoTableLabel;

        _affectedMaps = new(() => [.. ManagerAlertMaps.HomeMaps.Where(NeedsTable)]);
    }

    private static bool NeedsTable(Map map) =>
        Alert_NoManager.AnyUnsuspendedJobs(
            Manager.For(map).JobTracker.JobsOfType<ManagerJob>().Select(j => j.IsSuspended)
        ) && !AnyManagerWorkspace(map);

    public override AlertPriority Priority => AlertPriority.Medium;

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowNoTableAlert && _affectedMaps.Value.Count > 0;

    public override TaggedString GetExplanation() =>
        LanguageData.Alerts.NoTable.Self
        + ManagerAlertMaps.AffectedMapsText(_affectedMaps.Value)
        + "\n\n"
        + (
            BestBuildingResearchedThatCanBeBuilt == null
                ? LanguageData.Alerts.NoTable.NoTableResearched
                : LanguageData.Alerts.NoTable.ClickToBuild(
                    BestBuildingResearchedThatCanBeBuilt.label
                )
        );

    private static bool AnyManagerWorkspace(Map map)
    {
        var listerBuildings = map.listerBuildings;
        return listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>().Any()
            || listerBuildings.ColonistsHaveBuilding(ManagerThingDefOf.CM_AIManager);
    }

    protected override void OnClick()
    {
        var bestBuildingDef = BestBuildingResearchedThatCanBeBuilt;

        if (bestBuildingDef != null)
        {
            if (ManagerAlertMaps.Next(_affectedMaps.Value, ref _nextMapToShow) is { } map)
            {
                ManagerAlertMaps.ShowMap(map);
            }
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Architect);
            var architectTabWindow = (MainTabWindow_Architect)MainButtonDefOf.Architect.TabWindow;
            var desPanels = architectTabWindow.desPanelsCached;

            architectTabWindow.selectedDesPanel = desPanels.Find(p =>
                p.def == DesignationCategoryDefOf.Production
            );
            architectTabWindow.forceActivatedCommand =
                DesignationCategoryDefOf.Production.AllResolvedDesignators.SingleOrDefault(d =>
                    d is Designator_Build build && build.PlacingDef == bestBuildingDef
                );
        }
        else
        {
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Research);
            var researchTabWindow = (MainTabWindow_Research)MainButtonDefOf.Research.TabWindow;
            researchTabWindow.CurTab = ManagerResearchTabDefOf.CMR_ResearchTab;
        }
    }

    private static ThingDef? BestBuildingResearchedThatCanBeBuilt =>
        PickBestBuilding(
            ManagerResearchProjectDefOf.AdvancedManagingSoftware.IsFinished,
            ManagerResearchProjectDefOf.ManagingSoftware.IsFinished,
            ManagerResearchProjectDefOf.CMR_ManagingDesk.IsFinished,
            ManagerResearchProjectDefOf.CMR_ManagingSpot.IsFinished,
            ManagerThingDefOf.CM_AIManager,
            ManagerThingDefOf.CM_ManagerStation,
            ManagerThingDefOf.CM_BasicManagerStation,
            ManagerThingDefOf.CMR_ManagingSpot
        );

    /// <summary>
    /// The building of the highest finished research tier, or null when no tier is finished.
    /// </summary>
    internal static T? PickBestBuilding<T>(
        bool advancedManagingSoftware,
        bool managingSoftware,
        bool managingDesk,
        bool managingSpot,
        T aiManager,
        T managerStation,
        T basicManagerStation,
        T managingSpotBuilding
    )
        where T : class =>
        advancedManagingSoftware ? aiManager
        : managingSoftware ? managerStation
        : managingDesk ? basicManagerStation
        : managingSpot ? managingSpotBuilding
        : null;
}

internal sealed class Alert_TableAndAI : Alert
{
    private readonly CachedValue<List<Thing>> _managerStations;

    public Alert_TableAndAI()
    {
        defaultLabel = LanguageData.Alerts.ManagerDeskAndAIManagerLabel;

        _managerStations = new(() =>
            [
                .. ManagerAlertMaps
                    .HomeMaps.Select(map => map.listerBuildings)
                    .Where(listerBuildings =>
                        listerBuildings.ColonistsHaveBuilding(ManagerThingDefOf.CM_AIManager)
                    )
                    .SelectMany(listerBuildings =>
                        listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>()
                    ),
            ]
        );
    }

    public override AlertPriority Priority => AlertPriority.Medium;

    public override AlertReport GetReport() =>
        !ColonyManagerReduxMod.Settings.ShowNoTableNeededAlert
            ? (AlertReport)false
            : AlertReport.CulpritsAre(_managerStations.Value);

    public override TaggedString GetExplanation() =>
        LanguageData.Alerts.ManagerDeskAndAIManager
        + ManagerAlertMaps.AffectedMapsText(_managerStations.Value.Select(t => t.Map).Distinct());
}
