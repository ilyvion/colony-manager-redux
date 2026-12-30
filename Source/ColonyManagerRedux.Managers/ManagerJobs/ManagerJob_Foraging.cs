// ManagerJob_Foraging.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using Verse.AI;

namespace ColonyManagerRedux.Managers;

[CoroutineSettingsType]
internal sealed class ManagerJob_Foraging
    : ManagerJob_Designating<
        ManagerDefaultSettings_Foraging,
        ManagerJob_Foraging.ForagingWorkData,
        Plant
    >
{
    // What GatherJobDataCoroutine decided needs to happen; ExecuteJobDataCoroutine applies it.
    // Gathering only ever decides on one of these paths per run.
    internal enum ForagingWorkKind
    {
        // Trigger is disabled: clean up all existing designations and stop foraging.
        CleanUp,

        // Trigger is already satisfied (or too many designations exist): remove some.
        ReduceDesignations,

        // Trigger is not yet satisfied: add new designations for the allowed plants.
        AddDesignations,
    }

    /// <summary>
    /// Carries the decisions made by <see cref="GatherJobDataCoroutine"/> (which doesn't touch
    /// the game) to <see cref="ExecuteJobDataCoroutine"/> (which applies them). No field here
    /// should ever be read as a signal that a change has already happened.
    /// </summary>
    /// <remarks>
    /// The designation cleanup lists are considered regardless of <see cref="Kind"/> (except
    /// CleanUp, where CleanUp() deletes every outstanding designation anyway);
    /// <see cref="DesignatingWorkData{TTarget}.DesignationsToRemove"/> is used only when Kind
    /// is ReduceDesignations and <see cref="DesignatingWorkData{TTarget}.DesignationsToAdd"/>
    /// only when it is AddDesignations.
    /// <para>
    /// It is saved with the game, and executed again from the top after loading, so every execute
    /// step has to skip what is already applied.
    /// </para>
    /// </remarks>
    internal sealed class ForagingWorkData : DesignatingWorkData<Plant>, IExposable
    {
        public ForagingWorkKind Kind;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Kind, "kind");
            ExposeDesignatingData();
        }
    }

    [CoroutineSettingsType]
    public sealed class History : HistoryWorker<ManagerJob_Foraging>
    {
        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Foraging managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            var ticksBetweenOperations =
                ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                    (Func<
                        ManagerJob_Foraging,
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
            ManagerJob_Foraging managerJob,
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

    public HashSet<ThingDef> AllowedPlants = [];
    public Area? ForagingArea;
    public bool InvertForagingArea;
    public bool ForceFullyMature;
    public Utilities.SyncDirection Sync = Utilities.SyncDirection.AllowedToFilter;
    public bool SyncFilterAndAllowed = true;

    protected override DesignationDef DesignationDef => DesignationDefOf.HarvestPlant;
    protected override Area? DesignationArea => ForagingArea;
    protected override bool InvertDesignationArea => InvertForagingArea;
    protected override string DesignationTargetLabel => LanguageData.Foraging.Logs.Plant;
    protected override string DesignationTargetsLabel => LanguageData.Foraging.Logs.Plants;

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
                RefreshAllPlants();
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
                .. Utilities_Plants.GetForagingPlants(_plantsLockedToMap ? Manager.map : null),
            ];
            return field;
        }
        private set;
    }

    public override bool IsValid => base.IsValid && TriggerThreshold != null;

    public override IEnumerable<string> Targets =>
        AllowedPlants.Select(plant => plant.LabelCap.Resolve());

    public override WorkTypeDef WorkTypeDef => WorkTypeDefOf.Growing;

    public ManagerJob_Foraging(Manager manager)
        : base(manager)
    {
        CachedCurrentDesignatedCount = new(0, GetCurrentDesignatedCountCoroutine);

        // populate the trigger field, count all harvested thingdefs from the allowed plant list
        Trigger = new Trigger_Threshold(this, Trigger_Threshold.AccumulationOnlyOps);
        ConfigureThresholdTrigger();
    }

    internal static readonly DefaultSeeds<
        ManagerDefaultSettings_Foraging,
        ManagerJob_Foraging
    > DefaultSeeds = new DefaultSeeds<ManagerDefaultSettings_Foraging, ManagerJob_Foraging>()
        .Seed(s => s.DefaultSyncFilterAndAllowed, (j, v) => j.SyncFilterAndAllowed = v)
        .Seed(s => s.DefaultForceFullyMature, (j, v) => j.ForceFullyMature = v);

    public override void PostMake()
    {
        var foragingSettings = ManagerDefaultSettings;
        if (foragingSettings != null)
        {
            DefaultSeeds.Apply(this, foragingSettings);
        }
    }

    public override void PostImport()
    {
        base.PostImport();

        _ = AllowedPlants.RemoveWhere(p => !AllPlants.Contains(p));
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

            if (!plant.def.TrySpecialDesigationCount(count))
            {
                count.Value += plant.YieldNow();
            }
        }
    }

    public string? DesignationLabel(Designation designation)
    {
        if (!designation.target.HasThing)
        {
            return null;
        }

        // label, dist, yield.
        var plant = (Plant)designation.target.Thing;
        return plant.def.TrySpecialDesignationYieldTooltip(out var tooltip)
            ? (string)
                LanguageData.Job.DesignationLabelMulti(
                    plant.LabelCap,
                    Distance(plant, Manager.map.GetBaseCenter())
                        .ToString("F0", CultureInfo.InvariantCulture),
                    tooltip
                )
            : (string)
                LanguageData.Job.DesignationLabel(
                    plant.LabelCap,
                    Distance(plant, Manager.map.GetBaseCenter())
                        .ToString("F0", CultureInfo.InvariantCulture),
                    plant.YieldNow(),
                    plant.def.plant.harvestedThingDef.LabelCap
                );
    }

    private string? _tmpForagingAreaLabel;

    public override void ExposeData()
    {
        base.ExposeData();

        Utilities.Scribe_AllowedDefs(ref AllowedPlants, "allowedPlants", this);
        Scribe_Values.Look(ref Sync, "sync", Utilities.SyncDirection.AllowedToFilter);
        Scribe_Values.Look(ref SyncFilterAndAllowed, "syncFilterAndAllowed", true);
        Scribe_Values.Look(ref ForceFullyMature, "forceFullyMature");
        Scribe_Values.Look(
            ref _plantsLockedToMap,
            "plantsLockedToMap",
            ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked,
            // The setting can have another value when the job is loaded.
            forceSave: true
        );
        Scribe_Values.Look(ref InvertForagingArea, "invertForagingArea");

        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref ForagingArea, "foragingArea");

            ScribeDesignations();
        }
        else
        {
            Utilities.Scribe_AreaByLabel(
                ref ForagingArea,
                ref _tmpForagingAreaLabel,
                "foragingArea",
                Manager.map.areaManager
            );
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            TriggerThreshold.RestrictSupportedOps(Trigger_Threshold.AccumulationOnlyOps);
            TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
            TriggerThreshold.AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter;
            ConfigureThresholdTriggerParentFilter();
        }
    }

    public void Notify_ThresholdFilterChanged()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Threshold changed.");
        if (!SyncFilterAndAllowed || Sync == Utilities.SyncDirection.AllowedToFilter)
        {
            return;
        }

        foreach (var plant in AllPlants)
        {
            var shouldAllowPlant = false;
            if (!plant.TrySpecialFilterSync(TriggerThreshold.ThresholdFilter, ref shouldAllowPlant))
            {
                shouldAllowPlant = TriggerThreshold.ThresholdFilter.Allows(
                    plant.plant.harvestedThingDef
                );
            }

            _ = shouldAllowPlant ? AllowedPlants.Add(plant) : AllowedPlants.Remove(plant);
        }
        Notify_TargetsChanged();
    }

    public void RefreshAllPlants()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Refreshing all plants");

        // all plants that yield something, and it isn't wood.
        AllPlants = null;
        var options = AllPlants;

        // remove stuff not in new list
        foreach (var plant in AllowedPlants.ToList())
        {
            if (!options.Contains(plant))
            {
                _ = AllowedPlants.Remove(plant);
            }
        }
        Notify_TargetsChanged();
        ConfigureThresholdTriggerParentFilter();
    }

    public void SetPlantAllowed(ThingDef plant, bool allow, bool sync = true)
    {
        _ = allow ? AllowedPlants.Add(plant) : AllowedPlants.Remove(plant);
        Notify_TargetsChanged();

        if (SyncFilterAndAllowed && sync)
        {
            Sync = Utilities.SyncDirection.AllowedToFilter;

            if (!plant.TrySpecialAllowedSync(AllowedPlants, TriggerThreshold.ThresholdFilter))
            {
                var harvestedThingDef = plant.plant.harvestedThingDef;
                var setAllow = Utilities_ResourceSync.ShouldResourceStayAllowed(
                    AllowedPlants,
                    p => p.plant.harvestedThingDef,
                    harvestedThingDef
                );
                TriggerThreshold.ThresholdFilter.SetAllow(harvestedThingDef, setAllow);
            }
        }
    }

    [CoroutineSettingsMethod]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<ForagingWorkData?> data
    )
    {
        if (!TriggerThreshold.State)
        {
            if (JobState != ManagerJobState.Completed)
            {
                jobLog.AddDetail(LanguageData.Logs.JobCompleted);

                data.Value = new ForagingWorkData { Kind = ForagingWorkKind.CleanUp };
            }
            yield break;
        }
        else
        {
            JobState = ManagerJobState.Active;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            (Func<ManagerLog, AnyBoxed<ForagingWorkData?>, Coroutine>)GatherJobDataCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<ForagingWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

        // Resync our own bookkeeping against designations that have disappeared or that
        // already exist in the game unbeknownst to us; this doesn't change anything in the
        // game itself, so it's safe to do while gathering.
        CleanDeadDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        AddRelevantGameDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var workData = new ForagingWorkData();
        var keptDesignations = PlanDesignationCleanup(workData);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // designate plants until trigger is met.
        yield return CachedCurrentDesignatedCount.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);
        var count = new Boxed<int>(
            TriggerThreshold.GetCurrentCount() + CachedCurrentDesignatedCount.Value
        );

        var directive = TriggerThreshold.GetDirective(count.Value);
        if (
            directive != Trigger_Threshold.Directive.Increase
            || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(keptDesignations.Count)
        )
        {
            workData.Kind = ForagingWorkKind.ReduceDesignations;

            yield return PlanReduceDesignationsCore(
                    operationsPerTick,
                    ticksBetweenOperations,
                    keptDesignations,
                    count,
                    workData
                )
                .ResumeWhenOtherCoroutineSucceeds();

            data.Value = workData;
            yield break;
        }

        workData.Kind = ForagingWorkKind.AddDesignations;

        jobLog.AddDetail(
            LanguageData.Logs.CurrentCount(count.Value, TriggerThreshold.TargetCountLabel)
        );

        yield return PlanAddDesignationsCore(
                jobLog,
                operationsPerTick,
                ticksBetweenOperations,
                keptDesignations.Count,
                count,
                workData
            )
            .ResumeWhenOtherCoroutineSucceeds();

        data.Value = workData;
    }

    [CoroutineSettingsMethod]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        ForagingWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            (Func<ManagerLog, ForagingWorkData, Boxed<bool>, Coroutine>)ExecuteJobDataCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, ForagingWorkData, Boxed<bool>, Coroutine>)ExecuteJobDataCoroutine
            );

        if (data.Kind == ForagingWorkKind.CleanUp)
        {
            // A completion cleanup doesn't count as "work done" for this cycle.
            CleanUp(jobLog);
            // Only once cleaned up, so that a run discarded before this is planned again.
            JobState = ManagerJobState.Completed;
            yield break;
        }

        ExecuteDesignationCleanup(jobLog, data);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return data.Kind == ForagingWorkKind.ReduceDesignations
            ? ExecuteReduceDesignationsCore(
                    jobLog,
                    data,
                    operationsPerTick,
                    ticksBetweenOperations,
                    workDone
                )
                .ResumeWhenOtherCoroutineSucceeds()
            : ExecuteAddDesignationsCore(
                    jobLog,
                    data,
                    operationsPerTick,
                    ticksBetweenOperations,
                    workDone
                )
                .ResumeWhenOtherCoroutineSucceeds();
    }

    protected override bool IsDisallowedDesignation(Designation des) =>
        des.target.HasThing && !AllowedPlants.Contains(des.target.Thing.def);

    // Only mature plants, or non-mature that yield something right now.
    private bool IsReadyToHarvest(Plant plant) =>
        (!ForceFullyMature && plant.YieldNow() > 1) || plant.LifeStage == PlantLifeStage.Mature;

    // Most foraged plants stay and regrow after a harvest, so one that has been harvested since it
    // was planned is still there without a designation.
    protected override bool CanStillDesignate(Plant target) =>
        base.CanStillDesignate(target) && IsReadyToHarvest(target);

    protected override bool IsValidUndesignatedTarget(Plant target) =>
        target.def.plant != null
        && target.Map == Manager.map
        && AllowedPlants.Contains(target.def)
        && target.Spawned
        && Manager.map.designationManager.DesignationOn(target) == null
        && IsReadyToHarvest(target)
        && Utilities.IsInAllowedArea(ForagingArea, target.Position, InvertForagingArea)
        && IsReachable(target, PathEndMode.Touch);

    protected override bool IsValidDesignatedTarget(Plant target) =>
        target.def.plant != null
        && target.Map == Manager.map
        && AllowedPlants.Contains(target.def)
        && target.Spawned
        && Utilities.IsInAllowedArea(ForagingArea, target.Position, InvertForagingArea);

    private void ConfigureThresholdTrigger()
    {
        TriggerThreshold.AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter;
        TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
        TriggerThreshold.ThresholdFilter.SetDisallowAll();
        if (Scribe.mode == LoadSaveMode.Inactive)
        {
            ConfigureThresholdTriggerParentFilter();
        }
    }

    private void ConfigureThresholdTriggerParentFilter()
    {
        if (!TriggerThreshold.AllowAnyThreshold)
        {
            var parentFilter = TriggerThreshold.ParentFilter;
            parentFilter.SetDisallowAll();
            foreach (var harvestedThingDef in AllPlants.Select(p => p.plant.harvestedThingDef))
            {
                parentFilter.SetAllow(harvestedThingDef, true);
            }

            if (ModsConfig.IsActive(Constants.SurvivalistsAdditionsModId))
            {
                parentFilter.SetAllow(ManagerThingDefOf.SRV_Turnip, true);
                parentFilter.SetAllow(ManagerThingDefOf.SRV_Turnip_Green, true);
            }
        }
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (ForagingArea == area)
        {
            ForagingArea = null;
        }
    }
}
