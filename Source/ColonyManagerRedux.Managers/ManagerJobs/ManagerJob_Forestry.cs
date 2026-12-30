// ManagerJob_Forestry.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using Verse.AI;

namespace ColonyManagerRedux.Managers;

[CoroutineSettingsType]
internal sealed class ManagerJob_Forestry
    : ManagerJob_Designating<
        ManagerDefaultSettings_Forestry,
        ManagerJob_Forestry.ForestryWorkData,
        Plant
    >
{
    // What GatherJobDataCoroutine decided needs to happen; ExecuteJobDataCoroutine applies it.
    // Gathering only ever decides on one of these paths per run.
    internal enum ForestryWorkKind
    {
        // Nothing to execute this cycle (e.g. Type == ClearArea with no clear areas
        // configured, or an invalid/unhandled ForestryJobType value).
        None,

        // Type == Logging, trigger is disabled: clean up existing designations and stop.
        CleanUp,

        // Type == ClearArea: designate matching trees within the configured clear areas.
        ClearArea,

        // Type == Logging, trigger already satisfied (or too many designations exist):
        // remove some.
        ReduceDesignations,

        // Type == Logging, trigger not yet satisfied: add new designations for the
        // configured trees.
        AddDesignations,
    }

    /// <summary>
    /// Carries the decisions made by <see cref="GatherJobDataCoroutine"/> (which doesn't touch
    /// the game) to <see cref="ExecuteJobDataCoroutine"/> (which applies them). No field here
    /// should ever be read as a signal that a change has already happened.
    /// </summary>
    /// <remarks>
    /// The designation cleanup lists are considered when Type is Logging, regardless of
    /// <see cref="Kind"/> (except CleanUp, where CleanUp() deletes every outstanding
    /// designation anyway); <see cref="DesignatingWorkData{TTarget}.DesignationsToRemove"/> is
    /// used only when Kind is ReduceDesignations and
    /// <see cref="DesignatingWorkData{TTarget}.DesignationsToAdd"/> only when it is
    /// AddDesignations.
    /// <para>
    /// It is saved with the game, and executed again from the top after loading, so every execute
    /// step has to skip what is already applied.
    /// </para>
    /// </remarks>
    internal sealed class ForestryWorkData : DesignatingWorkData<Plant>, IExposable
    {
        public ForestryWorkKind Kind;

        // Kind == ClearArea
        public List<(Plant Target, Area Area)> ClearAreaDesignationsToAdd = [];

        private List<SavedClearing>? _savedClearings;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Kind, "kind");
            ExposeDesignatingData();
            Scribe_WorkData.LookPlan(
                ref ClearAreaDesignationsToAdd,
                ref _savedClearings,
                "clearAreaDesignationsToAdd",
                c => SavedClearing.Of(c.Target, c.Area),
                s => s is { Target: { } target, Area: { } area } ? (target, area) : null
            );
        }
    }

    /// <summary>A plant to clear from an area, in the form it is saved in.</summary>
    internal sealed class SavedClearing : IExposable
    {
        public Plant? Target;
        public Area? Area;

        public static SavedClearing? Of(Plant target, Area area) =>
            target.Spawned && area.areaManager.AllAreas.Contains(area)
                ? new() { Target = target, Area = area }
                : null;

        public void ExposeData()
        {
            Scribe_References.Look(ref Target, "target");
            Scribe_References.Look(ref Area, "area");
        }
    }

    [CoroutineSettingsType]
    public sealed class History : HistoryWorker<ManagerJob_Forestry>
    {
        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Forestry managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            var ticksBetweenOperations =
                ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                    (Func<
                        ManagerJob_Forestry,
                        int,
                        ManagerJobHistoryChapterDef,
                        Boxed<int>,
                        Coroutine
                    >)
                        GetCountForHistoryChapterCoroutine
                );

            if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryStock)
            {
                yield return managerJob
                    .TriggerThreshold.GetCurrentCountCoroutine(count)
                    .ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryDesignated)
            {
                yield return managerJob
                    .CachedCurrentDesignatedCount.ForceUpdate()
                    .ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
                count.Value = managerJob.CachedCurrentDesignatedCount.Value;
            }
            else
            {
                throw new ArgumentException($"Unexpected chapterDef value {chapterDef.defName}");
            }
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Forestry managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> target
        )
        {
            target.Value =
                chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryStock
                    ? managerJob.TriggerThreshold.EffectiveTargetCount
                    : 0;
            yield break;
        }
    }

    public enum ForestryJobType
    {
        ClearArea,
        Logging,
    }

    public HashSet<ThingDef> AllowedTrees = [];
    public bool AllowSaplings;
    public HashSet<Area> ClearAreas = [];
    public Area? LoggingArea;
    public bool InvertLoggingArea;
    public Utilities.SyncDirection Sync = Utilities.SyncDirection.AllowedToFilter;

    public bool SyncFilterAndAllowed = true;

    protected override DesignationDef DesignationDef => DesignationDefOf.HarvestPlant;
    protected override Area? DesignationArea => LoggingArea;
    protected override bool InvertDesignationArea => InvertLoggingArea;
    protected override string DesignationTargetLabel => LanguageData.Forestry.Logs.Tree;
    protected override string DesignationTargetsLabel => LanguageData.Forestry.Logs.Trees;

    protected override int YieldOf(Plant target) => target.YieldNow();

    internal MultiTickCachedValue<int> CachedCurrentDesignatedCount { get; }

    /// <inheritdoc/>
    public override int ExpectedAdditionalCount
    {
        get
        {
            _ = CachedCurrentDesignatedCount.DoUpdateIfNeeded();
            return CachedCurrentDesignatedCount.Value;
        }
    }

    /// <inheritdoc/>
    public override bool ExpectedAdditionalCountFailed => CachedCurrentDesignatedCount.IsFailed;

    private bool _plantsLockedToMap = ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked;
    public bool PlantsLockedToMap
    {
        get => _plantsLockedToMap;
        set
        {
            if (_plantsLockedToMap != value)
            {
                _plantsLockedToMap = value;
                RefreshAllTrees();
            }
        }
    }

    [AllowNull]
    public List<ThingDef> AllPlants
    {
        get
        {
            field ??=
            [
                .. Utilities_Plants.GetForestryPlants(
                    _plantsLockedToMap ? Manager.map : null,
                    Type == ForestryJobType.ClearArea
                ),
            ];
            return field;
        }
        private set;
    }

    private ForestryJobType _type = ForestryJobType.Logging;

    public ManagerJob_Forestry(Manager manager)
        : base(manager)
    {
        CachedCurrentDesignatedCount = new(0, GetCurrentDesignatedCountCoroutine);

        // populate the trigger field, set the root category to wood.
        Trigger = new Trigger_Threshold(this, Trigger_Threshold.AccumulationOnlyOps)
        {
            AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter,
        };
        if (Scribe.mode == LoadSaveMode.Inactive)
        {
            ConfigureThresholdTriggerParentFilter();
        }
        TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
    }

    internal static readonly DefaultSeeds<
        ManagerDefaultSettings_Forestry,
        ManagerJob_Forestry
    > DefaultSeeds = new DefaultSeeds<ManagerDefaultSettings_Forestry, ManagerJob_Forestry>()
        .Seed(s => s.DefaultForestryJobType, (j, v) => j._type = v)
        .Seed(s => s.DefaultAllowSaplings, (j, v) => j.AllowSaplings = v)
        .Seed(s => s.DefaultSyncFilterAndAllowed, (j, v) => j.SyncFilterAndAllowed = v);

    public override void PostMake()
    {
        var forestrySettings = ManagerDefaultSettings;
        if (forestrySettings != null)
        {
            DefaultSeeds.Apply(this, forestrySettings);
        }
    }

    public override void PostImport()
    {
        base.PostImport();

        _ = AllowedTrees.RemoveWhere(t => !AllPlants.Contains(t));
    }

    public override bool IsValid => base.IsValid && TriggerThreshold != null;

    private bool _hasLoggedInvalidTypeInTargets;
    public override IEnumerable<string> Targets
    {
        get
        {
            switch (Type)
            {
                case ForestryJobType.Logging:
                    return AllowedTrees.Select(tree => tree.LabelCap.Resolve());
                case ForestryJobType.ClearArea:
                    if (ClearAreas.Count == 0)
                    {
                        return [LanguageData.Common.None.RawText];
                    }

                    return ClearAreas.Select(ca => ca.Label);

                default:
                    ColonyManagerReduxMod.Instance.LogErrorOnce(
                        $"Invalid ForestryJobType value: {Type}",
                        ref _hasLoggedInvalidTypeInTargets
                    );
                    return [];
            }
        }
    }

    public ForestryJobType Type
    {
        get => _type;
        set
        {
            _type = value;
            RefreshAllTrees();
            ConfigureThresholdTriggerParentFilter();
        }
    }

    public override WorkTypeDef WorkTypeDef => WorkTypeDefOf.PlantCutting;

    public string? DesignationLabel(Designation designation)
    {
        if (!designation.target.HasThing)
        {
            return null;
        }

        // label, dist, yield.
        var plant = (Plant)designation.target.Thing;
        return LanguageData.Job.DesignationLabel(
            plant.LabelCap,
            Distance(plant, Manager.map.GetBaseCenter())
                .ToString("F0", CultureInfo.InvariantCulture),
            plant.YieldNow(),
            plant.def.plant.harvestedThingDef.LabelCap
        );
    }

    private string? _tmpLoggingAreaLabel;
    private List<string>? _tmpClearAreasLabels;

    public override void ExposeData()
    {
        // scribe base things
        base.ExposeData();

        // settings, references first!
        Utilities.Scribe_AllowedDefs(ref AllowedTrees, "allowedTrees", this);
        Scribe_Values.Look(ref Sync, "sync", Utilities.SyncDirection.AllowedToFilter);
        Scribe_Values.Look(ref SyncFilterAndAllowed, "syncFilterAndAllowed", true);
        Scribe_Values.Look(ref _type, "type", ForestryJobType.Logging);
        Scribe_Values.Look(ref AllowSaplings, "allowSaplings");
        Scribe_Values.Look(
            ref _plantsLockedToMap,
            "plantsLockedToMap",
            ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked,
            // The setting can have another value when the job is loaded.
            forceSave: true
        );
        Scribe_Values.Look(ref InvertLoggingArea, "invertLoggingArea");

        // clearing areas list
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            // make sure areas list doesn't contain deleted areas
            UpdateClearAreas();
        }

        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref LoggingArea, "loggingArea");

            Scribe_Collections.Look(ref ClearAreas, "clearAreas", LookMode.Reference);
            ScribeDesignations();
        }
        else
        {
            Utilities.Scribe_AreaByLabel(
                ref LoggingArea,
                ref _tmpLoggingAreaLabel,
                "loggingArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreasByLabel(
                ref ClearAreas,
                ref _tmpClearAreasLabels,
                "clearAreas",
                Manager.map.areaManager
            );
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            TriggerThreshold.RestrictSupportedOps(Trigger_Threshold.AccumulationOnlyOps);
            ConfigureThresholdTriggerParentFilter();
            TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
            TriggerThreshold.AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter;
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine GetCurrentDesignatedCountCoroutine(AnyBoxed<int> count)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetCurrentDesignatedCountCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetCurrentDesignatedCountCoroutine
            );

        for (var i = 0; i < ManagedDesignations.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var des = ManagedDesignations[i];

            if (!des.target.HasThing)
            {
                continue;
            }

            if (des.target.Thing is not Plant plant)
            {
                continue;
            }

            if (!IsValidDesignatedTarget(plant))
            {
                continue;
            }

            count.Value += plant.YieldNow();
        }
    }

    public void Notify_ThresholdFilterChanged()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Threshold changed.");

        if (!SyncFilterAndAllowed || Sync == Utilities.SyncDirection.AllowedToFilter)
        {
            return;
        }

        foreach (var thingDef in AllPlants)
        {
            _ = TriggerThreshold.ThresholdFilter.Allows(thingDef.plant.harvestedThingDef)
                ? AllowedTrees.Add(thingDef)
                : AllowedTrees.Remove(thingDef);
        }
        Notify_TargetsChanged();
    }

    public void RefreshAllTrees()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Refreshing all trees");

        // all plants
        AllPlants = null;
        var options = AllPlants;

        // remove stuff not in new list
        foreach (var tree in AllowedTrees.ToList())
        {
            if (!options.Contains(tree))
            {
                _ = AllowedTrees.Remove(tree);
            }
        }
        Notify_TargetsChanged();
        ConfigureThresholdTriggerParentFilter();
    }

    public void SetTreeAllowed(ThingDef tree, bool allow, bool sync = true)
    {
        _ = allow ? AllowedTrees.Add(tree) : AllowedTrees.Remove(tree);
        Notify_TargetsChanged();

        if (SyncFilterAndAllowed && sync)
        {
            Sync = Utilities.SyncDirection.AllowedToFilter;

            var harvestedThingDef = tree.plant.harvestedThingDef;
            var setAllow = ComputeSetAllow(
                harvestedThingDef,
                AllowedTrees.Select(t => t.plant.harvestedThingDef)
            );
            if (setAllow == null)
            {
                return;
            }

            TriggerThreshold.ThresholdFilter.SetAllow(harvestedThingDef, setAllow.Value);
        }
    }

    /// <summary>
    /// Decides whether the threshold filter's "allow" flag for <paramref name="harvestedThingDef"/>
    /// should be set, and to what. Returns null when there's nothing to sync (a null
    /// <paramref name="harvestedThingDef"/> means the caller should bail out without touching the
    /// filter — this is the guard added for the null-<c>harvestedThingDef</c> crash fixed by
    /// commit 04a87f5).
    /// </summary>
    internal static bool? ComputeSetAllow<T>(
        T? harvestedThingDef,
        IEnumerable<T?> allowedTreesHarvestedDefs
    )
        where T : class =>
        harvestedThingDef == null
            ? null
            : allowedTreesHarvestedDefs.Any(d => d == harvestedThingDef);

    internal void UpdateClearAreas()
    {
        // iterate over existing areas, remove deleted areas.
        var Areas = new List<Area>(ClearAreas);
        foreach (var area in Areas)
        {
            if (!Manager.map.areaManager.AllAreas.Contains(area))
            {
                _ = ClearAreas.Remove(area);
            }
        }
    }

    protected override bool IsDisallowedDesignation(Designation des) =>
        des.target.HasThing && !AllowedTrees.Contains(des.target.Thing.def);

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<ForestryWorkData?> data
    )
    {
        if (Type == ForestryJobType.Logging && !TriggerThreshold.State)
        {
            if (JobState != ManagerJobState.Completed)
            {
                jobLog.AddDetail(LanguageData.Logs.JobCompleted);

                data.Value = new ForestryWorkData { Kind = ForestryWorkKind.CleanUp };
            }
            yield break;
        }
        else
        {
            JobState = ManagerJobState.Active;
        }

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<ForestryWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

        // Resync our own bookkeeping against designations that have disappeared or that
        // already exist in the game unbeknownst to us; this doesn't change anything in the
        // game itself, so it's safe to do while gathering.
        CleanDeadDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var workData = new ForestryWorkData();

        switch (Type)
        {
            case ForestryJobType.Logging:
                yield return PlanLoggingJob(jobLog, workData).ResumeWhenOtherCoroutineSucceeds();
                break;
            case ForestryJobType.ClearArea:
                if (ClearAreas.Any())
                {
                    workData.Kind = ForestryWorkKind.ClearArea;
                    yield return PlanClearAreas(jobLog, workData)
                        .ResumeWhenOtherCoroutineSucceeds();
                }
                break;
            default:
                ColonyManagerReduxMod.Instance.LogError(
                    $"Invalid/unhandled ForestryJobType value: {Type}"
                );
                break;
        }

        data.Value = workData;
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    private Coroutine PlanLoggingJob(ManagerLog jobLog, ForestryWorkData data)
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanLoggingJob);

        // add external designations
        AddRelevantGameDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // plan removing designations not in zone or on trees no longer allowed.
        var keptDesignations = PlanDesignationCleanup(data);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // get current lumber count
        yield return CachedCurrentDesignatedCount.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);
        var count = new Boxed<int>(
            TriggerThreshold.GetCurrentCount() + CachedCurrentDesignatedCount.Value
        );
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // designate until we're either out of trees or we have enough designated.
        var directive = TriggerThreshold.GetDirective(count.Value);
        if (
            directive != Trigger_Threshold.Directive.Increase
            || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(keptDesignations.Count)
        )
        {
            data.Kind = ForestryWorkKind.ReduceDesignations;

            yield return PlanReduceDesignations(keptDesignations, count, data)
                .ResumeWhenOtherCoroutineSucceeds();

            yield break;
        }

        data.Kind = ForestryWorkKind.AddDesignations;

        jobLog.AddDetail(
            LanguageData.Logs.CurrentCount(count.Value, TriggerThreshold.TargetCountLabel)
        );

        yield return PlanAddDesignations(jobLog, keptDesignations.Count, count, data)
            .ResumeWhenOtherCoroutineSucceeds();
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanReduceDesignations(
        List<Designation> keptDesignations,
        Boxed<int> count,
        ForestryWorkData data
    ) =>
        PlanReduceDesignationsCore(
            ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(PlanReduceDesignations),
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanReduceDesignations
            ),
            keptDesignations,
            count,
            data
        );

    [CoroutineSettingsMethod]
    private Coroutine PlanAddDesignations(
        ManagerLog jobLog,
        int keptDesignationCount,
        Boxed<int> count,
        ForestryWorkData data
    ) =>
        PlanAddDesignationsCore(
            jobLog,
            ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(PlanAddDesignations),
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanAddDesignations
            ),
            keptDesignationCount,
            count,
            data
        );

    private Coroutine PlanClearAreas(ManagerLog jobLog, ForestryWorkData data)
    {
        foreach (var area in ClearAreas)
        {
            yield return PlanClearAreaDesignations(jobLog, area, data)
                .ResumeWhenOtherCoroutineSucceeds(debugHandle: nameof(PlanClearAreaDesignations));
        }
    }

    /// <summary>
    /// A plant is cut only when it is still there, has no designation, its def is allowed, and it
    /// is neither in a plant-growing zone nor in a plant grower. The checks are lazy, in that order.
    /// </summary>
    internal static bool ShouldPlanClearCut(
        bool hasPlant,
        Func<bool> alreadyDesignated,
        Func<bool> defAllowed,
        Func<bool> inGrowZone,
        Func<bool> hasPlantGrower
    ) => hasPlant && !alreadyDesignated() && defAllowed() && !inGrowZone() && !hasPlantGrower();

    [CoroutineSettingsMethod]
    private Coroutine PlanClearAreaDesignations(ManagerLog jobLog, Area area, ForestryWorkData data)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanClearAreaDesignations
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanClearAreaDesignations
            );

        var map = Manager.map;
        var designationManager = map.designationManager;

        // Only allowed plants inside the area count as operations, so the time this takes doesn't
        // depend on the size of the area. The list is a snapshot because the map's plants can
        // change while this coroutine is paused.
        List<Plant> plants =
        [
            .. AllowedTrees
                .SelectMany(map.listerThings.ThingsOfDef)
                .OfType<Plant>()
                .Where(p => area[p.Position]),
        ];

        var designationsPlanned = false;
        for (var i = 0; i < plants.Count; i++)
        {
            // This is at the start so that it also includes loops that were `continue`d.
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var plant = plants[i];
            var cell = plant.Position;
            if (
                !ShouldPlanClearCut(
                    plant.Spawned,
                    () => designationManager.AllDesignationsOn(plant).Any(),
                    () => AllowedTrees.Contains(plant.def),
                    // we don't cut stuff in growing zones
                    () => map.zoneManager.ZoneAt(cell) is IPlantToGrowSettable,
                    // nor in plant pots (or hydroponics)
                    () => map.thingGrid.ThingsListAt(cell).Any(t => t is Building_PlantGrower)
                )
            )
            {
                continue;
            }

            // there's no reason not to cut it down, so plan to cut it down.
            data.ClearAreaDesignationsToAdd.Add((plant, area));
            designationsPlanned = true;
        }

        if (!designationsPlanned)
        {
            jobLog.AddDetail(
                LanguageData.Logs.NoValidTargets(LanguageData.Foraging.Logs.Plants, Def.label)
            );
        }
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        ForestryWorkData data,
        Boxed<bool> workDone
    )
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, ForestryWorkData, Boxed<bool>, Coroutine>)ExecuteJobDataCoroutine
            );

        if (data.Kind == ForestryWorkKind.None)
        {
            yield break;
        }

        if (data.Kind == ForestryWorkKind.CleanUp)
        {
            // A completion cleanup doesn't count as "work done" for this cycle.
            CleanUp(jobLog);
            // Only once cleaned up, so that a run discarded before this is planned again.
            JobState = ManagerJobState.Completed;
            yield break;
        }

        if (data.Kind == ForestryWorkKind.ClearArea)
        {
            yield return ExecuteClearAreaDesignations(jobLog, data, workDone)
                .ResumeWhenOtherCoroutineSucceeds();
            yield break;
        }

        ExecuteDesignationCleanup(jobLog, data);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return data.Kind == ForestryWorkKind.ReduceDesignations
            ? ExecuteReduceDesignations(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds()
            : ExecuteAddDesignations(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds();
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteReduceDesignations(
        ManagerLog jobLog,
        ForestryWorkData data,
        Boxed<bool> workDone
    ) =>
        ExecuteReduceDesignationsCore(
            jobLog,
            data,
            ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
                ExecuteReduceDesignations
            ),
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteReduceDesignations
            ),
            workDone
        );

    [CoroutineSettingsMethod]
    private Coroutine ExecuteAddDesignations(
        ManagerLog jobLog,
        ForestryWorkData data,
        Boxed<bool> workDone
    ) =>
        ExecuteAddDesignationsCore(
            jobLog,
            data,
            ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(ExecuteAddDesignations),
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteAddDesignations
            ),
            workDone
        );

    [CoroutineSettingsMethod]
    private Coroutine ExecuteClearAreaDesignations(
        ManagerLog jobLog,
        ForestryWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteClearAreaDesignations
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteClearAreaDesignations
            );

        var designationManager = Manager.map.designationManager;

        var i = 0;
        foreach (var (plant, area) in data.ClearAreaDesignationsToAdd)
        {
            // The execute phase is gated behind ~95% of the job's work timer, so the plant
            // planned for designation during gather may have been destroyed, harvested, uprooted, or
            // already designated by another actor by the time we get here; re-validate.
            if (!plant.Spawned || designationManager.AllDesignationsOn(plant).Any())
            {
                continue;
            }

            designationManager.AddDesignation(new Designation(plant, DesignationDefOf.CutPlant));
            jobLog.AddDetail(
                LanguageData.Forestry.Logs.AddClearingDesignation(
                    DesignationDefOf.CutPlant.ActionText(),
                    LanguageData.Foraging.Logs.Plant,
                    plant.Label,
                    area.Label
                ),
                plant
            );
            workDone.Value = true;

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    // Only mature trees, or saplings that yield something right now.
    private bool IsReadyToHarvest(Plant tree) =>
        (AllowSaplings && tree.YieldNow() > 1) || tree.LifeStage == PlantLifeStage.Mature;

    // Trees from other mods can stay and regrow after a harvest, so one that has been harvested
    // since it was planned can still be there without a designation.
    protected override bool CanStillDesignate(Plant target) =>
        base.CanStillDesignate(target) && IsReadyToHarvest(target);

    protected override bool IsValidUndesignatedTarget(Plant target) =>
        target.def.plant != null
        && target.Map == Manager.map
        && AllowedTrees.Contains(target.def)
        && target.Spawned
        && Manager.map.designationManager.DesignationOn(target) == null
        && IsReadyToHarvest(target)
        && Utilities.IsInAllowedArea(LoggingArea, target.Position, InvertLoggingArea)
        && IsReachable(target, PathEndMode.Touch);

    protected override bool IsValidDesignatedTarget(Plant target) =>
        target.def.plant != null
        && target.Map == Manager.map
        && AllowedTrees.Contains(target.def)
        && target.Spawned
        && Utilities.IsInAllowedArea(LoggingArea, target.Position, InvertLoggingArea);

    private void ConfigureThresholdTriggerParentFilter()
    {
        if (!TriggerThreshold.AllowAnyThreshold)
        {
            if (Type == ForestryJobType.Logging)
            {
                TriggerThreshold.ParentFilter.SetDisallowAll();
                foreach (var item in AllPlants)
                {
                    TriggerThreshold.ParentFilter.SetAllow(item.plant.harvestedThingDef, true);
                }
            }
        }
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (LoggingArea == area)
        {
            LoggingArea = null;
        }
        _ = ClearAreas.Remove(area);
    }
}
