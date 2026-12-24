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

    public override TaggedString GetExplanation()
    {
        var affectedMapsText = ManagerAlertMaps.AffectedMapsText(_affectedMaps.Value);
        return ManagerResearchProjectDefOf.AdvancedManagingSoftware.IsFinished
            ? LanguageData.Alerts.NoManagerOrAIManager(affectedMapsText)
            : LanguageData.Alerts.NoManager(affectedMapsText);
    }

    /// <summary>
    /// Whether <paramref name="map"/> has manager jobs to work on, but nobody to work on them.
    /// </summary>
    internal static bool NeedsManager(Map map) =>
        AnyUnsuspendedJobs(Manager.For(map).JobTracker.JobList.Select(j => !j.CanBeWorkedOn))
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
                                        (!j.CanBeWorkedOn, j.ShouldDoNow, j.TicksSinceShouldUpdate)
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
        _erroredJobs = new(() =>
            ErroredJobs(
                ManagerAlertMaps.HomeMaps.SelectMany(map => Manager.For(map).JobTracker.JobList)
            )
        );
    }

    /// <summary>
    /// The jobs that threw an exception, went over the time limit or have a
    /// <see cref="JobProblemException"/>.
    /// </summary>
    internal static List<ManagerJob> ErroredJobs(IEnumerable<ManagerJob> jobs) =>
        [.. jobs.Where(j => j.CausedException != null)];

    public override AlertPriority Priority => AlertPriority.High;

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowJobsErroredAlert && _erroredJobs.Value.Count > 0;

    public override string GetLabel() =>
        _erroredJobs.Value.All(j => j.IsSuspendedForTimeLimit)
            ? LanguageData.Alerts.JobsOverTimeLimitLabel
        : _erroredJobs.Value.All(j => j.CausedException is JobProblemException)
            ? LanguageData.Alerts.JobsWithProblemLabel
        : LanguageData.Alerts.JobsErroredLabel;

    public override TaggedString GetExplanation()
    {
        var jobs = _erroredJobs.Value.ToLookup(j => KindOf(j.CausedException));
        List<string> paragraphs = [];
        if (jobs[ErrorKind.Error].Any())
        {
            paragraphs.Add(LanguageData.Alerts.JobsErrored.Self(JobLines(jobs[ErrorKind.Error])));
        }
        if (jobs[ErrorKind.Problem].Any())
        {
            paragraphs.Add(LanguageData.Alerts.JobsWithProblem(JobLines(jobs[ErrorKind.Problem])));
        }
        if (jobs[ErrorKind.TimeLimit].Any())
        {
            paragraphs.Add(
                LanguageData.Alerts.JobsOverTimeLimit(JobLines(jobs[ErrorKind.TimeLimit]))
            );
        }
        paragraphs.Add(LanguageData.Alerts.JobsErrored.ClickToOpen);
        return string.Join("\n\n", paragraphs);
    }

    private enum ErrorKind
    {
        Error,
        Problem,
        TimeLimit,
    }

    private static ErrorKind KindOf(Exception? exception) =>
        exception switch
        {
            JobTimeLimitException => ErrorKind.TimeLimit,
            JobProblemException => ErrorKind.Problem,
            _ => ErrorKind.Error,
        };

    private static string JobLines(IEnumerable<ManagerJob> jobs) =>
        string.Join(
            "\n",
            jobs.Select(j => "  - " + ManagerAlertMaps.OnMapText(JobLabel(j), j.Manager.map))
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
        _affectedMaps = new(() => [.. ManagerAlertMaps.HomeMaps.Where(NeedsTable)]);
    }

    private static bool NeedsTable(Map map) =>
        Alert_NoManager.AnyUnsuspendedJobs(
            Manager.For(map).JobTracker.JobsOfType<ManagerJob>().Select(j => !j.CanBeWorkedOn)
        ) && !AnyManagerWorkspace(map);

    public override AlertPriority Priority => AlertPriority.Medium;

    public override AlertReport GetReport() =>
        ColonyManagerReduxMod.Settings.ShowNoTableAlert && _affectedMaps.Value.Count > 0;

    public override string GetLabel() =>
        LanguageData.Alerts.NoTableLabel(ResearchedBuildingsText()).Resolve();

    public override TaggedString GetExplanation()
    {
        var nextMapToShow = _nextMapToShow;
        var map = ManagerAlertMaps.Next(_affectedMaps.Value, ref nextMapToShow);
        return LanguageData.Alerts.NoTable.Self(ResearchedBuildingsText())
            + ManagerAlertMaps.AffectedMapsText(_affectedMaps.Value)
            + "\n\n"
            + (
                BuildingToPlace(map) is { } building
                    ? LanguageData.Alerts.NoTable.ClickToBuild(building.label)
                    : LanguageData.Alerts.NoTable.NoTableResearched
            );
    }

    /// <summary>
    /// The researched buildings that would resolve the alert: the best workspace and the AI
    /// manager, or a generic term when nothing is researched.
    /// </summary>
    private static string ResearchedBuildingsText() =>
        (BestResearchedWorkspace?.label, ResearchedAIManager?.label) switch
        {
            ({ } workspace, { } aiManager) => LanguageData
                .Alerts.NoTable.WorkspaceOrAIManager(workspace, aiManager)
                .Resolve(),
            ({ } workspace, null) => workspace,
            (null, { } aiManager) => aiManager,
            _ => LanguageData.Alerts.NoTable.Workspace.Resolve(),
        };

    private static bool AnyManagerWorkspace(Map map)
    {
        var listerBuildings = map.listerBuildings;
        return listerBuildings.AllBuildingsColonistOfClass<Building_ManagerStation>().Any()
            || listerBuildings.ColonistsHaveBuilding(ManagerThingDefOf.CM_AIManager);
    }

    protected override void OnClick()
    {
        var map = ManagerAlertMaps.Next(_affectedMaps.Value, ref _nextMapToShow);
        var buildingDef = BuildingToPlace(map);

        if (buildingDef != null)
        {
            if (map != null)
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
                    d is Designator_Build build && build.PlacingDef == buildingDef
                );
        }
        else
        {
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Research);
            var researchTabWindow = (MainTabWindow_Research)MainButtonDefOf.Research.TabWindow;
            researchTabWindow.CurTab = ManagerResearchTabDefOf.CMR_ResearchTab;
        }
    }

    private static ThingDef? ResearchedAIManager =>
        ManagerResearchProjectDefOf.AdvancedManagingSoftware.IsFinished
            ? ManagerThingDefOf.CM_AIManager
            : null;

    private static ThingDef? BestResearchedWorkspace =>
        PickBestWorkspace(
            ManagerResearchProjectDefOf.ManagingSoftware.IsFinished,
            ManagerResearchProjectDefOf.CMR_ManagingDesk.IsFinished,
            ManagerResearchProjectDefOf.CMR_ManagingSpot.IsFinished,
            ManagerThingDefOf.CM_ManagerStation,
            ManagerThingDefOf.CM_BasicManagerStation,
            ManagerThingDefOf.CMR_ManagingSpot
        );

    /// <summary>The building that clicking the alert selects for placing on that map.</summary>
    private static ThingDef? BuildingToPlace(Map? map) =>
        PickBuildingToPlace(
            BestResearchedWorkspace,
            ResearchedAIManager,
            map != null && HasVisiblePersonaCore(map)
        );

    private static bool HasVisiblePersonaCore(Map map) =>
        map.listerThings.ThingsOfDef(ThingDefOf.AIPersonaCore).Any(core => !core.Fogged());

    /// <summary>
    /// The workspace of the highest finished research tier, or null when no tier is finished.
    /// </summary>
    internal static T? PickBestWorkspace<T>(
        bool managingSoftware,
        bool managingDesk,
        bool managingSpot,
        T managerStation,
        T basicManagerStation,
        T managingSpotBuilding
    )
        where T : class =>
        managingSoftware ? managerStation
        : managingDesk ? basicManagerStation
        : managingSpot ? managingSpotBuilding
        : null;

    /// <summary>
    /// The AI manager when it's researched and there is a persona core to build it with or no
    /// workspace to build in its place, otherwise the workspace.
    /// </summary>
    internal static T? PickBuildingToPlace<T>(T? workspace, T? aiManager, bool hasPersonaCore)
        where T : class =>
        aiManager != null && (hasPersonaCore || workspace == null) ? aiManager : workspace;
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
