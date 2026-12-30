// ManagerJob_Mining.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Verse.AI;

namespace ColonyManagerRedux.Managers;

[CoroutineSettingsType]
internal sealed class ManagerJob_Mining
    : ManagerJob<ManagerSettings, ManagerDefaultSettings_Mining, ManagerJob_Mining.MiningWorkData>,
        INotifyStoneChunkMined
{
    // What GatherJobDataCoroutine decided needs to happen; ExecuteJobDataCoroutine applies it.
    // Gathering only ever decides on one of these paths per run.
    internal enum MiningWorkKind
    {
        // Trigger is disabled: clean up all existing designations and stop drilling.
        CleanUpAndDisableDrills,

        // Trigger is already satisfied (or too many designations exist): remove some.
        ReduceDesignations,

        // Trigger is not yet satisfied: add new designations for the configured tasks.
        AddDesignations,

        // Job already completed; only newly discovered drills need rechecking, without a
        // full CleanUp() pass (designations were already cleaned up when the job first
        // completed, and re-running CleanUp() here would needlessly redelete them and
        // double-flick the drills gathered below).
        RecheckDrillsOnly,
    }

    /// <summary>
    /// Carries the decisions made by <see cref="GatherJobDataCoroutine"/> (which doesn't touch
    /// the game) to <see cref="ExecuteJobDataCoroutine"/> (which applies them). No field here
    /// should ever be read as a signal that a change has already happened.
    /// </summary>
    /// <remarks>
    /// It is saved with the game, and executed again from the top after loading, so every execute
    /// step has to skip what is already applied.
    /// </remarks>
    internal sealed class MiningWorkData : IExposable
    {
        public MiningWorkKind Kind;

        // Kind == CleanUpAndDisableDrills or AddDesignations
        public bool ShouldEnableDrills;
        public List<(CompFlickable Flickable, ThingDef ResDef)> DrillCandidatesToFlick = [];

        // Kind == ReduceDesignations or AddDesignations
        public List<Designation> DisallowedDesignationsToRemove = [];

        // Kind == ReduceDesignations
        public List<(
            Designation Designation,
            int Yield,
            int CountAfter
        )> MineDesignationsToRemove = [];
        public List<(
            Designation Designation,
            int Yield,
            int CountAfter
        )> DeconstructDesignationsToRemove = [];
        public List<(
            Designation Designation,
            int Yield,
            int CountAfter
        )> HaulDesignationsToRemove = [];

        // Kind == AddDesignations
        public List<(
            PlannedTarget Target,
            DesignationDef Def,
            int Amount,
            int CountAfter
        )> DesignationsToAdd = [];

        private List<SavedDrill>? _savedDrills;
        private List<SavedDesignation>? _savedDisallowedDesignations;
        private List<SavedDesignation>? _savedMineDesignations;
        private List<SavedDesignation>? _savedDeconstructDesignations;
        private List<SavedDesignation>? _savedHaulDesignations;
        private List<SavedPlannedTarget>? _savedDesignationsToAdd;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Kind, "kind");
            Scribe_Values.Look(ref ShouldEnableDrills, "shouldEnableDrills");
            Scribe_WorkData.LookPlan(
                ref DrillCandidatesToFlick,
                ref _savedDrills,
                "drillsToFlick",
                d => SavedDrill.Of(d.Flickable, d.ResDef),
                s => s.Find()
            );
            Scribe_WorkData.LookPlan(
                ref DisallowedDesignationsToRemove,
                ref _savedDisallowedDesignations,
                "disallowedDesignationsToRemove",
                SavedDesignation.Of,
                s => s.Find()
            );
            LookDesignations(
                ref MineDesignationsToRemove,
                ref _savedMineDesignations,
                "mineDesignationsToRemove"
            );
            LookDesignations(
                ref DeconstructDesignationsToRemove,
                ref _savedDeconstructDesignations,
                "deconstructDesignationsToRemove"
            );
            LookDesignations(
                ref HaulDesignationsToRemove,
                ref _savedHaulDesignations,
                "haulDesignationsToRemove"
            );
            Scribe_WorkData.LookPlan(
                ref DesignationsToAdd,
                ref _savedDesignationsToAdd,
                "designationsToAdd",
                d => SavedPlannedTarget.Of(d.Target, d.Def, d.Amount, d.CountAfter),
                s =>
                    s.Target is { } target && s.Def is { } def
                        ? (target, def, s.Yield, s.CountAfter)
                        : null
            );
        }

        private static void LookDesignations(
            ref List<(Designation Designation, int Yield, int CountAfter)> plan,
            ref List<SavedDesignation>? saved,
            string label
        ) =>
            Scribe_WorkData.LookPlan(
                ref plan,
                ref saved,
                label,
                d => SavedDesignation.Of(d.Designation, d.Yield, d.CountAfter),
                s => s.Find() is { } designation ? (designation, s.Yield, s.CountAfter) : null
            );
    }

    /// <summary>A deep drill planned to be flicked, in the form it is saved in.</summary>
    internal sealed class SavedDrill : IExposable
    {
        private Thing? _drill;
        private ThingDef? _resource;

        /// <summary>The saved form of a drill, or null if it is no longer on a map.</summary>
        public static SavedDrill? Of(CompFlickable flickable, ThingDef resource) =>
            flickable.parent.Spawned
                ? new() { _drill = flickable.parent, _resource = resource }
                : null;

        /// <summary>The drill and its resource, or null if either is gone.</summary>
        public (CompFlickable Flickable, ThingDef ResDef)? Find() =>
            _resource != null && _drill?.TryGetComp<CompFlickable>() is { } flickable
                ? (flickable, _resource)
                : null;

        public void ExposeData()
        {
            Scribe_References.Look(ref _drill, "drill");
            _ = ScribeMissingUtility.LookDefOrMissingName(ref _resource, "resource");
        }
    }

    [CoroutineSettingsType]
    public sealed class History : HistoryWorker<ManagerJob_Mining>
    {
        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Mining managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            var ticksBetweenOperations =
                ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                    (Func<
                        ManagerJob_Mining,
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
                    .DesignatedCachedValue.ForceUpdate()
                    .ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
                count.Value = managerJob.DesignatedCachedValue.Value;
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryChunks)
            {
                yield return managerJob
                    .ChunksCachedValue.ForceUpdate()
                    .ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
                count.Value = managerJob.ChunksCachedValue.Value;
            }
            else
            {
                throw new ArgumentException($"Unexpected chapterDef value {chapterDef.defName}");
            }
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Mining managerJob,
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

    public enum Task
    {
        HaulChunks,
        DeconstructBuildings,
        Mine,
    }

    private const int RoofSupportGridSpacing = 5;

    internal MultiTickCachedValue<int> ChunksCachedValue { get; }
    private readonly CachedValue<ChunkProcessingKind> _chunkProductKindCachedValue = new(
        ChunkProcessingKind.Neither,
        updated: false
    );

    internal MultiTickCachedValue<int> DesignatedCachedValue { get; }

    /// <inheritdoc/>
    public override int ExpectedAdditionalCount
    {
        get
        {
            _ = ChunksCachedValue.DoUpdateIfNeeded();
            _ = DesignatedCachedValue.DoUpdateIfNeeded();
            return ChunksCachedValue.Value + DesignatedCachedValue.Value;
        }
    }

    /// <inheritdoc/>
    public override bool ExpectedAdditionalCountFailed =>
        ChunksCachedValue.IsFailed || DesignatedCachedValue.IsFailed;

    public HashSet<ThingDef> AllowedBuildings = [];

    public HashSet<ThingDef> AllowedMinerals = [];

    private readonly CachedValue<List<(Building building, CompDeepDrill drill)>> _cachedDeepDrills;
    private List<(Building building, CompDeepDrill drill)> DeepDrills =>
        [
            .. Manager
                .map.listerBuildings.allBuildingsColonist.Select(b =>
                {
                    var drill = b.TryGetComp<CompDeepDrill>();
                    return (b, drill);
                })
                .Where(d => d.drill != null)
                .Select(d => (d.b, d.drill)),
        ];

    public bool MineThickRoofs = true;
    public bool AllowMining = true;
    public bool TakeOwnershipOfMiningJobs;
    public bool ControlDeepDrills;
    public bool CheckRoofSupport = true;
    public bool CheckRoofSupportAdvanced;
    public bool CheckRoomDivision = true;
    public bool CountChunkProducts = true;
    public bool HaulMapChunks = true;
    public bool HaulMinedChunks = true;

    // Hauling chunks can't help meet the threshold when their products aren't counted.
    internal bool ShouldHaulMapChunks => CountChunkProducts && HaulMapChunks;
    internal bool ShouldHaulMinedChunks => CountChunkProducts && HaulMinedChunks;
    private bool _deconstructBuildings;
    public bool DeconstructAncientDangerWhenFogged;
    public Area? MiningArea;
    public bool InvertMiningArea;
    public Utilities.SyncDirection Sync = Utilities.SyncDirection.AllowedToFilter;

    private bool _mineralsLockedToMap = ColonyManagerReduxMod
        .Settings
        .NewJobsShouldBeResourceLocked;
    public bool MineralsLockedToMap
    {
        get => _mineralsLockedToMap;
        set
        {
            if (_mineralsLockedToMap != value)
            {
                _mineralsLockedToMap = value;
                RefreshAllBuildingsAndMinerals();
            }
        }
    }

    private bool _buildingsLockedToMap = ColonyManagerReduxMod
        .Settings
        .NewJobsShouldBeResourceLocked;
    public bool BuildingsLockedToMap
    {
        get => _buildingsLockedToMap;
        set
        {
            if (_buildingsLockedToMap != value)
            {
                _buildingsLockedToMap = value;
                RefreshAllBuildingsAndMinerals();
            }
        }
    }

    [AllowNull]
    public List<ThingDef> AllMinerals
    {
        get
        {
            field ??= [.. Utilities_Mining.GetMinerals(_mineralsLockedToMap ? Manager.map : null)];
            return field;
        }
        private set;
    }

    public bool DeconstructBuildings
    {
        get => _deconstructBuildings;
        set
        {
            _deconstructBuildings = value;

            if (!SyncFilterAndAllowed || Sync != Utilities.SyncDirection.FilterToAllowed)
            {
                return;
            }

            foreach (var building in AllDeconstructibleBuildings)
            {
                if (GetMaterialsInBuilding(building).Any(Counted))
                {
                    _ = AllowedBuildings.Add(building);
                }
            }
        }
    }

    public bool SyncFilterAndAllowed = true;
    private List<Designation> _designations = [];

    [AllowNull]
    public List<ThingDef> AllDeconstructibleBuildings
    {
        get
        {
            field ??=
            [
                .. Utilities_Mining.GetDeconstructibleBuildings(
                    _buildingsLockedToMap ? Manager.map : null
                ),
            ];
            return field;
        }
        private set;
    }

    public Trigger_Threshold TriggerThreshold => (Trigger_Threshold)Trigger!;

    public List<Task> TaskPriorityOrder = [Task.HaulChunks, Task.DeconstructBuildings, Task.Mine];

    public ManagerJob_Mining(Manager manager)
        : base(manager)
    {
        _cachedDeepDrills = new(() => DeepDrills);
        ChunksCachedValue = new(0, GetCountInChunksCoroutine);
        DesignatedCachedValue = new(0, GetCountInDesignationsCoroutine);
        // populate the trigger field
        Trigger = new Trigger_Threshold(this, Trigger_Threshold.AccumulationOnlyOps)
        {
            AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter,
        };
        ConfigureThresholdTriggerParentFilter();
        TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
    }

    internal static readonly DefaultSeeds<
        ManagerDefaultSettings_Mining,
        ManagerJob_Mining
    > DefaultSeeds = new DefaultSeeds<ManagerDefaultSettings_Mining, ManagerJob_Mining>()
        .Seed(s => s.DefaultSyncFilterAndAllowed, (j, v) => j.SyncFilterAndAllowed = v)
        .Seed(s => s.DefaultAllowMining, (j, v) => j.AllowMining = v)
        .Seed(s => s.DefaultTakeOwnershipOfMiningJobs, (j, v) => j.TakeOwnershipOfMiningJobs = v)
        .Seed(s => s.DefaultControlDeepDrills, (j, v) => j.ControlDeepDrills = v)
        .Seed(s => s.DefaultCountChunkProducts, (j, v) => j.CountChunkProducts = v)
        .Seed(s => s.DefaultHaulMapChunks, (j, v) => j.HaulMapChunks = v)
        .Seed(s => s.DefaultHaulMinedChunks, (j, v) => j.HaulMinedChunks = v)
        .Seed(s => s.DefaultDeconstructBuildings, (j, v) => j.DeconstructBuildings = v)
        .Seed(
            s => s.DefaultDeconstructAncientDangerWhenFogged,
            (j, v) => j.DeconstructAncientDangerWhenFogged = v
        )
        .Seed(s => s.DefaultCheckRoofSupport, (j, v) => j.CheckRoofSupport = v)
        .Seed(s => s.DefaultCheckRoofSupportAdvanced, (j, v) => j.CheckRoofSupportAdvanced = v)
        .Seed(s => s.DefaultCheckRoomDivision, (j, v) => j.CheckRoomDivision = v)
        .Seed(s => s.DefaultMineThickRoofs, (j, v) => j.MineThickRoofs = v)
        .Seed(s => s.DefaultTaskPriorityOrder, (j, v) => j.TaskPriorityOrder = [.. v]);

    public override void PostMake()
    {
        var miningSettings = ManagerDefaultSettings;
        if (miningSettings != null)
        {
            DefaultSeeds.Apply(this, miningSettings);
        }
    }

    public override void PostImport()
    {
        base.PostImport();

        _ = AllowedMinerals.RemoveWhere(m => !AllMinerals.Contains(m));
        _ = AllowedBuildings.RemoveWhere(b => !AllDeconstructibleBuildings.Contains(b));
    }

    // _mineralsLockedToMap/_buildingsLockedToMap are loaded directly into their backing
    // fields, bypassing the property setters that would otherwise invalidate the
    // AllMinerals/AllDeconstructibleBuildings caches. LoadingVars is the only mode in which
    // those fields' values can change, so it's the only mode in which the caches need
    // resetting.
    internal static bool ShouldResetLockedToMapCaches(LoadSaveMode mode) =>
        mode == LoadSaveMode.LoadingVars;

    public List<Designation> Designations => [.. _designations];

    public override bool IsValid => base.IsValid && TriggerThreshold != null;

    public override IEnumerable<string> Targets =>
        AllowedMinerals.Select(pk => pk.LabelCap.Resolve());

    public override WorkTypeDef WorkTypeDef => WorkTypeDefOf.Mining;

    public static bool IsDesignatedForRemoval(Building building, Map map) =>
        IsDesignatedForRemoval(
            // Mine designations are indexed by cell, so DesignationOn doesn't find them.
            (
                map.designationManager.DesignationAt(building.Position, DesignationDefOf.Mine)
                ?? map.designationManager.DesignationOn(building)
            )?.def,
            DesignationDefOf.Mine,
            DesignationDefOf.Deconstruct
        );

    /// <summary>
    /// Same as <see cref="IsDesignatedForRemoval(Building, Map)"/>, but with the actual
    /// designation def (if any) and the "removal" designation defs passed in directly so this
    /// is unit-testable without a live <see cref="Map"/>/<see cref="DesignationManager"/>.
    /// </summary>
    internal static bool IsDesignatedForRemoval(
        DesignationDef? designationOn,
        DesignationDef mine,
        DesignationDef deconstruct
    ) => designationOn != null && (designationOn == mine || designationOn == deconstruct);

    // This is called per candidate mineable/deconstructible target on every mining job
    // planning pass. A short-lived, per-(position, support) TTL cache avoids re-walking up to
    // RoofSupportRadialCellsCount neighboring cells per candidate per pass. It holds the cell
    // of another building that keeps the roof up, or IntVec3.Invalid if there is none. That
    // building is checked again on every use, so an outdated answer can only spare a target.
    private const int RoofSupportCacheTicks = 2000;
    private readonly Dictionary<
        (IntVec3 Position, IntVec3 Support),
        CachedValue<IntVec3>
    > _roofSupportCache = [];

    private bool WouldCollapseIfSupportDestroyed(
        IntVec3 position,
        IntVec3 support,
        Map map,
        HashSet<Thing>? plannedRemovals = null
    )
    {
        if (!position.InBounds(map) || !position.Roofed(map))
        {
            return false;
        }

        var key = (position, support);
        if (
            _roofSupportCache.TryGetValue(key, out var cachedValue)
            && cachedValue.TryGetValue(out var cachedHolder)
        )
        {
            if (!cachedHolder.IsValid)
            {
                return true;
            }
            if (KeepsRoofUpWithout(support, cachedHolder, map, plannedRemovals))
            {
                return false;
            }
        }

        var holder = FindOtherRoofHolder(position, support, map, plannedRemovals);
        if (!holder.IsValid && plannedRemovals is { Count: > 0 })
        {
            // Only true as long as the plan is, so it isn't cached.
            return true;
        }

        if (cachedValue != null)
        {
            _ = cachedValue.Update(holder);
        }
        else
        {
            _roofSupportCache.Add(
                key,
                new CachedValue<IntVec3>(holder, updated: true, RoofSupportCacheTicks)
            );
        }

        return !holder.IsValid;
    }

    /// <summary>
    /// Whether the building at <paramref name="candidate"/> holds up roofs, isn't about to be
    /// removed, and isn't the building at <paramref name="support"/>.
    /// </summary>
    private static bool KeepsRoofUpWithout(
        IntVec3 support,
        IntVec3 candidate,
        Map map,
        HashSet<Thing>? plannedRemovals
    ) =>
        candidate.InBounds(map)
        && map.edificeGrid[candidate] is { } building
        && building.def.holdsRoof
        && building != map.edificeGrid[support]
        && plannedRemovals?.Contains(building) != true
        && !IsDesignatedForRemoval(building, map);

    /// <summary>
    /// The cell of a building other than the one at <paramref name="support"/> that keeps up the
    /// roof over <paramref name="position"/>, or <see cref="IntVec3.Invalid"/> if there is none.
    /// </summary>
    // largely copypasta from RoofCollapseUtility.WithinRangeOfRoofHolder
    private static IntVec3 FindOtherRoofHolder(
        IntVec3 position,
        IntVec3 support,
        Map map,
        HashSet<Thing>? plannedRemovals
    )
    {
        var holder = IntVec3.Invalid;
        var collapses = WouldCollapse(
            roofed: true,
            Enumerable
                .Range(0, RoofCollapseUtility.RoofSupportRadialCellsCount)
                .Select(i => position + GenRadial.RadialPattern[i]),
            support,
            candidate =>
            {
#if DEBUG
                if (candidate.InBounds(map))
                {
                    map.debugDrawer.FlashCell(
                        candidate,
                        DebugSolidColorMats.MaterialOf(new Color(0f, 0f, 1f, .1f)),
                        ".",
                        500
                    );
                }
#endif
                if (!KeepsRoofUpWithout(support, candidate, map, plannedRemovals))
                {
                    return false;
                }

                holder = candidate;
#if DEBUG
                map.debugDrawer.FlashCell(
                    candidate,
                    DebugSolidColorMats.MaterialOf(new Color(0f, 1f, 0f, .1f)),
                    "!",
                    500
                );
                map.debugDrawer.FlashCell(
                    position,
                    DebugSolidColorMats.MaterialOf(new Color(0f, 1f, 0f, .1f)),
                    "V",
                    500
                );
#endif
                return true;
            }
        );
#if DEBUG
        if (collapses)
        {
            map.debugDrawer.FlashCell(position, DebugSolidColorMats.MaterialOf(Color.red), "X");
        }
#endif
        return collapses ? IntVec3.Invalid : holder;
    }

    /// <summary>
    /// A roofed cell collapses when no cell in <paramref name="neighbours"/> other than
    /// <paramref name="support"/> keeps the roof up; an unroofed cell never does.
    /// </summary>
    internal static bool WouldCollapse(
        bool roofed,
        IEnumerable<IntVec3> neighbours,
        IntVec3 support,
        Func<IntVec3, bool> keepsRoofUp
    ) => roofed && !neighbours.Any(candidate => candidate != support && keepsRoofUp(candidate));

    private void AddDesignation(Thing target, DesignationDef designationDef) =>
        AddDesignation(new Designation(target, designationDef));

    private void AddDesignation(Designation designation)
    {
        var designationManager = Manager.map.designationManager;
        if (
            designation.def.targetType == TargetType.Thing
            && !designationManager.HasMapDesignationOn(designation.target.Thing)
        )
        {
            designationManager.AddDesignation(designation);
        }
        else if (
            designation.def.targetType == TargetType.Cell
            && !designationManager.HasMapDesignationAt(designation.target.Cell)
        )
        {
            designationManager.AddDesignation(designation);
        }
        _designations.Add(designation);
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    public Coroutine AddRelevantGameDesignations(ManagerLog? jobLog = null)
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                AddRelevantGameDesignations
            );

        var addedMineCount = 0;
        var addedDeconstructCount = 0;
        var addedHaulCount = 0;

        if (TakeOwnershipOfMiningJobs)
        {
            foreach (
                var des in Manager
                    .map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Mine)
                    .Except(_designations)
                    .Where(des => IsValidMiningTarget(des.target, true))
            )
            {
                addedMineCount++;
                AddDesignation(des);
            }
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        foreach (
            var des in Manager
                .map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Deconstruct)
                .Except(_designations)
                .Where(des => IsValidDeconstructionTarget(des.target, true))
        )
        {
            addedDeconstructCount++;
            AddDesignation(des);
        }
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        foreach (
            var des in Manager
                .map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Haul)
                .Except(_designations)
                .Where(des =>
                    CountChunkProducts
                    && des.target.HasThing
                    && des.target.Thing.def.GetChunkProducts().Any(Counted)
                )
        )
        {
            addedHaulCount++;
            AddDesignation(des);
        }

        if (addedMineCount > 0 || addedDeconstructCount > 0 || addedHaulCount > 0)
        {
            jobLog?.AddDetail(
                LanguageData.Mining.Logs.AddRelevantGameDesignations(
                    addedMineCount,
                    addedDeconstructCount,
                    addedHaulCount
                )
            );
        }
    }

    public bool Allowed(ThingDef? thingDef) =>
        thingDef != null && (AllowedMineral(thingDef) || AllowedBuilding(thingDef));

    public bool AllowedBuilding(ThingDef? thingDef) =>
        thingDef != null && AllowedBuildings.Contains(thingDef);

    public bool AllowedMineral(ThingDef? thingDef) =>
        thingDef != null && AllowedMinerals.Contains(thingDef);

    public override void CleanUp(ManagerLog? jobLog)
    {
        CleanDeadDesignations(_designations, null, jobLog);

        var originalCount = _designations.Count;

        // cancel outstanding designation
        foreach (var designation in _designations)
        {
            designation.Delete();
        }

        // clear the list completely
        _designations.Clear();

        var newCount = _designations.Count;
        if (originalCount != newCount)
        {
            jobLog?.AddDetail(
                LanguageData.Logs.CleanJobCompletedDesignations(
                    originalCount - newCount,
                    originalCount,
                    newCount
                )
            );
        }

        if (ControlDeepDrills)
        {
            var drillData = new MiningWorkData();
            PlanDeepDrillUpdates(jobLog, null, drillData);
            // Immediately, synchronously apply the plan: CleanUp() is used outside the
            // gather/execute coroutine flow (e.g. when a job is deleted), so there's no
            // later execute phase to defer to.
            foreach (var _ in ExecuteDrillFlicks(jobLog, drillData, null)) { }
        }
    }

    public bool Counted(ThingDefCountClass thingDefCount) => Counted(thingDefCount.thingDef);

    public bool Counted(ThingDef thingDef) => TriggerThreshold.ThresholdFilter.Allows(thingDef);

    public string DesignationLabel(Designation designation)
    {
        if (designation.def == DesignationDefOf.Deconstruct)
        {
            var building = (Building)designation.target.Thing;
            var buildingCounts = GetCountsInBuilding(building);
            if (buildingCounts.Count > 1)
            {
                return LanguageData.Job.DesignationLabelMulti(
                    building.LabelCap,
                    Distance(building, Manager.map.GetBaseCenter())
                        .ToString("F0", CultureInfo.InvariantCulture),
                    buildingCounts.Join(tc => $"{tc.count}x {tc.thingDef.LabelCap}", "\n- ")
                );
            }
            else
            {
                var buildingCount = buildingCounts[0];
                return LanguageData.Job.DesignationLabel(
                    building.LabelCap,
                    Distance(building, Manager.map.GetBaseCenter())
                        .ToString("F0", CultureInfo.InvariantCulture),
                    buildingCount.count,
                    buildingCount.thingDef.LabelCap
                );
            }
        }

        if (designation.def == DesignationDefOf.Mine)
        {
            var mineable = designation.target.Cell.GetFirstMineable(Manager.map);
            return LanguageData.Job.DesignationLabel(
                mineable.LabelCap,
                Distance(mineable, Manager.map.GetBaseCenter())
                    .ToString("F0", CultureInfo.InvariantCulture),
                GetCountInMineral(mineable),
                GetMaterialsInMineral(mineable.def)?.First().LabelCap ?? "?"
            );
        }

        if (designation.def == DesignationDefOf.Haul && designation.target.HasThing)
        {
            var thing = designation.target.Thing;
            return LanguageData.Job.DesignationLabel(
                thing.LabelCap,
                Distance(thing, Manager.map.GetBaseCenter())
                    .ToString("F0", CultureInfo.InvariantCulture),
                GetCountInChunk(thing),
                thing.def.GetChunkProducts().First().thingDef.LabelCap
            );
        }

        return string.Empty;
    }

    private string? _tmpMiningAreaLabel;

    public override void ExposeData()
    {
        base.ExposeData();

        Utilities.Scribe_AllowedDefs(ref AllowedMinerals, "allowedMinerals", this);
        Utilities.Scribe_AllowedDefs(ref AllowedBuildings, "allowedBuildings", this);
        // The setting can have another value when the job is loaded.
        Scribe_Values.Look(
            ref _mineralsLockedToMap,
            "mineralsLockedToMap",
            ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked,
            forceSave: true
        );
        Scribe_Values.Look(
            ref _buildingsLockedToMap,
            "buildingsLockedToMap",
            ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked,
            forceSave: true
        );
        if (ShouldResetLockedToMapCaches(Scribe.mode))
        {
            // _mineralsLockedToMap/_buildingsLockedToMap were just loaded directly into
            // their backing fields above, bypassing the property setters that invalidate
            // these caches. The constructor already populated them using the pre-load
            // default lock state, so they must be reset here to pick up the loaded values
            // before ConfigureThresholdTriggerParentFilter() reads them during PostLoadInit.
            AllMinerals = null;
            AllDeconstructibleBuildings = null;
        }
        Scribe_Values.Look(ref Sync, "sync", Utilities.SyncDirection.AllowedToFilter);
        Scribe_Values.Look(ref SyncFilterAndAllowed, "syncFilterAndAllowed", true);
        Scribe_Values.Look(ref CountChunkProducts, "countChunkProducts", true);
        Scribe_Values.Look(ref HaulMapChunks, "haulMapChunks", true);
        Scribe_Values.Look(ref HaulMinedChunks, "haulMinedChunks", true);
        Scribe_Values.Look(ref _deconstructBuildings, "deconstructBuildings", false);
        Scribe_Values.Look(
            ref DeconstructAncientDangerWhenFogged,
            "deconstructAncientDangerWhenFogged",
            false
        );
        Scribe_Values.Look(ref CheckRoofSupport, "checkRoofSupport", true);
        Scribe_Values.Look(ref CheckRoofSupportAdvanced, "checkRoofSupportAdvanced");
        Scribe_Values.Look(ref CheckRoomDivision, "checkRoomDivision", true);
        Scribe_Values.Look(ref MineThickRoofs, "mineThickRoofs", true);
        Scribe_Values.Look(ref AllowMining, "allowMining", true);
        Scribe_Values.Look(ref TakeOwnershipOfMiningJobs, "takeOwnershipOfMiningJobs", false);
        Scribe_Values.Look(ref ControlDeepDrills, "controlDeepDrills", false);
        Scribe_Values.Look(ref InvertMiningArea, "invertMiningArea");
        Scribe_Collections.Look(ref TaskPriorityOrder, "taskPriorityOrder", LookMode.Value);

        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref MiningArea, "miningArea");

            Utilities.Scribe_Designations(ref _designations, Manager);
        }
        else
        {
            Utilities.Scribe_AreaByLabel(
                ref MiningArea,
                ref _tmpMiningAreaLabel,
                "miningArea",
                Manager.map.areaManager
            );
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            TriggerThreshold.RestrictSupportedOps(Trigger_Threshold.AccumulationOnlyOps);
            ConfigureThresholdTriggerParentFilter();
            TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
            TriggerThreshold.AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter;

            TaskPriorityOrder = Utilities_Mining.EnsureAllEnumValuesPresent(
                TaskPriorityOrder ?? [.. ManagerDefaultSettings.DefaultTaskPriorityOrder],
                [.. Enum.GetValues<Task>()]
            );
        }
    }

    public static List<ThingDefCountClass> GetCountsInBuilding(Building? building)
    {
        List<ThingDefCountClass> buildingCounts = [];

        var def = building?.def;
        if (def == null || building == null)
        {
            return buildingCounts;
        }

        foreach (var item in def.CostListAdjusted(building.Stuff, false))
        {
            var item2 = new ThingDefCountClass(item.thingDef, item.count);
            item2.count = ClampScaledCount(
                GenMath.RoundRandom(item2.count * def.resourcesFractionWhenDeconstructed),
                item2.count
            );

            if (item2.count != 0)
            {
                buildingCounts.Add(item2);
            }
        }

        return buildingCounts;
    }

    internal static int ClampScaledCount(int roundedScaledCount, int originalCount) =>
        Mathf.Min(roundedScaledCount, originalCount);

    public int GetCountInBuilding(Building? building)
    {
        var def = building?.def;
        if (def == null || building == null)
        {
            return 0;
        }

        var items = def.CostListAdjusted(building.Stuff)
            .Select(tc => (tc.count, counted: Counted(tc)));
        return SumScaledCounts(items, def.resourcesFractionWhenDeconstructed);
    }

    internal static int SumScaledCounts(
        IEnumerable<(int count, bool counted)> items,
        float fraction
    ) => Mathf.RoundToInt(items.Where(i => i.counted).Sum(i => i.count * fraction));

    public int GetCountInChunk(Thing chunk) => GetCountInChunk(chunk.def);

    public int GetCountInChunk(ThingDef chunk) =>
        !CountChunkProducts
        || (chunk.butcherProducts.NullOrEmpty() && chunk.smeltProducts.NullOrEmpty())
            ? 0
            : chunk.GetChunkProducts().Where(Counted).Sum(tc => tc.count);

    public ChunkProcessingKind GetChunkProductKind()
    {
        if (_chunkProductKindCachedValue.TryGetValue(out var chunkProductKind))
        {
            return chunkProductKind;
        }

        chunkProductKind = AccumulateChunkProcessingKind(
            DefDatabase<ThingDef>
                .AllDefs.Where(t =>
                    t.IsChunk()
                    && (
                        (t.butcherProducts?.Any(Counted) ?? false)
                        || (t.smeltProducts?.Any(Counted) ?? false)
                    )
                )
                .Select(t => (t.butcherProducts != null, t.smeltProducts != null))
        );

        _ = _chunkProductKindCachedValue.Update(chunkProductKind);
        return chunkProductKind;
    }

    internal static ChunkProcessingKind AccumulateChunkProcessingKind(
        IEnumerable<(bool hasButcherProducts, bool hasSmeltProducts)> chunks
    )
    {
        var chunkProductKind = ChunkProcessingKind.Neither;
        foreach (var (hasButcherProducts, hasSmeltProducts) in chunks)
        {
            if (hasButcherProducts)
            {
                chunkProductKind |= ChunkProcessingKind.Stonecutting;
            }
            if (hasSmeltProducts)
            {
                chunkProductKind |= ChunkProcessingKind.Smelting;
            }

            if (chunkProductKind == ChunkProcessingKind.Both)
            {
                break;
            }
        }

        return chunkProductKind;
    }

    private readonly List<Thing> _tmpAllThings = [];

    [CoroutineSettingsMethod]
    private Coroutine GetCountInChunksCoroutine(AnyBoxed<int> count)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetCountInChunksCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetCountInChunksCoroutine
            );

        _tmpAllThings.AddRange(Manager.map.listerThings.AllThings);
        using var _ = new DoOnDispose(_tmpAllThings.Clear);

        foreach (
            var (chunk, i) in _tmpAllThings
                .Where(t => t.def.IsChunk() && t.IsInAnyStorage())
                .Select((c, i) => (c, i))
        )
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            if (chunk.IsForbidden(Faction.OfPlayer))
            {
                continue;
            }

            count.Value += GetCountInChunk(chunk);
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine GetCountInDesignationsCoroutine(AnyBoxed<int> count)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetCountInDesignationsCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetCountInDesignationsCoroutine
            );

        Dictionary<ThingDef, int> mineralCounts = [];
        for (var i = 0; i < _designations.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var des = _designations[i];

            if (IsDisallowedDesignation(des))
            {
                continue;
            }

            if (des.def == DesignationDefOf.Deconstruct)
            {
                count.Value += GetCountInBuilding(des.target.Thing as Building);
            }
            else if (des.def == DesignationDefOf.Mine && des.target.Cell.IsValid)
            {
                var mineralDef = Manager
                    .map.thingGrid.ThingsListAtFast(des.target.Cell)
                    .FirstOrDefault()
                    ?.def;
                if (mineralDef == null || !Allowed(mineralDef))
                {
                    continue;
                }
                if (!mineralCounts.TryAdd(mineralDef, 1))
                {
                    mineralCounts[mineralDef]++;
                }
            }
            else if (des.def == DesignationDefOf.Haul && des.target.HasThing)
            {
                count.Value += GetCountInChunk(des.target.Thing);
            }
        }

        count.Value += mineralCounts.Sum(kv => GetCountInMineral(kv.Key) * kv.Value);
    }

    public int GetCountInMineral(Mineable rock) => GetCountInMineral(rock.def);

    public int GetCountInMineral(ThingDef? rock)
    {
        var resource = rock?.building?.mineableThing;
        if (resource == null || rock == null)
        {
            return 0;
        }

        // stone chunks
        if (resource.IsChunk())
        {
            return CalculateMineralYield(
                isChunk: true,
                GetCountInChunk(resource),
                rock.building.mineableDropChance,
                mineableYield: 0,
                mineYieldFactor: 0,
                counted: false
            );
        }

        // metals
        return CalculateMineralYield(
            isChunk: false,
            chunkCount: 0,
            rock.building.mineableDropChance,
            rock.building.mineableYield,
            Find.Storyteller.difficulty.mineYieldFactor,
            Counted(resource)
        );
    }

    internal static int CalculateMineralYield(
        bool isChunk,
        int chunkCount,
        float dropChance,
        float mineableYield,
        float mineYieldFactor,
        bool counted
    ) =>
        isChunk ? (int)(chunkCount * dropChance)
        : counted ? (int)(mineableYield * mineYieldFactor * dropChance)
        : 0;

    public static IEnumerable<ThingDef> GetMaterialsInBuilding(ThingDef building)
    {
        if (building == null)
        {
            return [];
        }

        var baseCosts = building.costList.NullOrEmpty()
            ? []
            : building.costList.Select(tc => tc.thingDef);

        return baseCosts.Concat(GenStuff.AllowedStuffsFor(building));
    }

    public static IEnumerable<ThingDef> GetMaterialsInChunk(ThingDef chunk) =>
        chunk.GetChunkProducts().Select(tc => tc.thingDef);

    private readonly CachedValues<ThingDef, List<ThingDef>> _materialsInMineralCache = new();

    public List<ThingDef> GetMaterialsInMineral(ThingDef mineral)
    {
        if (!_materialsInMineralCache.TryGetValue(mineral, out var materials))
        {
            _materialsInMineralCache.Add(mineral, () => UpdateMaterialsInMineral(mineral));
            materials = _materialsInMineralCache[mineral];
        }
        return materials!;

        static List<ThingDef> UpdateMaterialsInMineral(ThingDef mineral)
        {
            var resource = mineral.building?.mineableThing;
            if (resource == null)
            {
                return [];
            }

            // stone chunks
            if (resource.IsChunk())
            {
                return [.. GetMaterialsInChunk(resource)];
            }

            // metals
            List<ThingDef> list = [resource];
            return list;
        }
    }

    public bool IsARoofSupport_Advanced(Building building) =>
        IsARoofSupport_Advanced(building, null);

    /// <summary>
    /// Whether a roof would collapse without <paramref name="building"/>, once everything
    /// designated for removal and everything in <paramref name="plannedRemovals"/> is gone.
    /// </summary>
    private bool IsARoofSupport_Advanced(Building building, HashSet<Thing>? plannedRemovals)
    {
        if (!CheckRoofSupport || !CheckRoofSupportAdvanced || !building.def.holdsRoof)
        {
            return false;
        }

        // check if any cell in roofing range would collapse if this building were to be removed
        foreach (var cell in building.OccupiedRect())
        {
            for (var i = RoofCollapseUtility.RoofSupportRadialCellsCount - 1; i >= 0; i--)
            {
                if (
                    WouldCollapseIfSupportDestroyed(
                        GenRadial.RadialPattern[i] + cell,
                        building.Position,
                        Manager.map,
                        plannedRemovals
                    )
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The things that <paramref name="data"/> plans to mine or deconstruct.</summary>
    private static HashSet<Thing> PlannedRemovals(MiningWorkData data) =>
        [
            .. data
                .DesignationsToAdd.Where(d =>
                    d.Def == DesignationDefOf.Mine || d.Def == DesignationDefOf.Deconstruct
                )
                .Select(d => d.Target.Thing)
                .OfType<Thing>(),
        ];

    public bool IsARoofSupport_Basic(Building building)
    {
        if (!CheckRoofSupport || CheckRoofSupportAdvanced)
        {
            return false;
        }

        // simply check location, leaving a grid of pillars
        return IsARoofSupport_Basic(building.Position);
    }

    public static bool IsARoofSupport_Basic(IntVec3 cell) =>
        cell.x % RoofSupportGridSpacing == 0 && cell.z % RoofSupportGridSpacing == 0;

    private const float MaxPathCost = 500f;

    // Room-divider status rarely changes tick-to-tick (it only changes when
    // walls/doors are built or removed nearby), but this method is called
    // repeatedly for the same cells across scan passes. A short-lived,
    // per-cell TTL cache avoids re-running up to 28 pathfinds per candidate
    // on every pass, mirroring the TTL caching used elsewhere (e.g.
    // Utilities_Livestock's per-pawn caches) rather than a fully
    // invalidation-tracked grid.
    private const int RoomDividerCacheTicks = 2000;
    private readonly Dictionary<IntVec3, CachedValue<bool>> _roomDividerCache = [];

    public bool IsARoomDivider(Thing target)
    {
        if (!CheckRoomDivision)
        {
            return false;
        }

        var position = target.Position;
        if (
            _roomDividerCache.TryGetValue(position, out var cachedValue)
            && cachedValue.TryGetValue(out var cached)
        )
        {
            return cached;
        }

        var result = ComputeIsARoomDivider(position);

        if (cachedValue != null)
        {
            _ = cachedValue.Update(result);
        }
        else
        {
            _roomDividerCache.Add(
                position,
                new CachedValue<bool>(result, updated: true, RoomDividerCacheTicks)
            );
        }

        return result;
    }

    private bool ComputeIsARoomDivider(IntVec3 position)
    {
        var adjacent = GenAdjFast
            .AdjacentCells8Way(position)
            .Where(c =>
                c.InBounds(Manager.map) && !c.Fogged(Manager.map) && !c.Impassable(Manager.map)
            )
            .ToArray();

        // check if there are more than two rooms in the surrounding cells.
        var rooms = adjacent.Select(c => c.GetRoom(Manager.map)).Where(r => r != null).Distinct();

        if (rooms.Count() >= 2)
        {
            return true;
        }

        // check if any adjacent region is more than x regions from any other region
        return AnyPairFarApart(adjacent, (a, b) => RoomDividerPathCost(Manager.map, a, b));
    }

    /// <summary>
    /// The cost of walking from <paramref name="a"/> to <paramref name="b"/> without opening
    /// closed doors, or <see cref="float.PositiveInfinity"/> when no such path exists.
    /// </summary>
    internal static float RoomDividerPathCost(Map map, IntVec3 a, IntVec3 b)
    {
        var path = map.pathFinder.FindPathCmr(
            a,
            b,
            TraverseParms.For(TraverseMode.NoPassClosedDoors, Danger.Some)
        );
        var cost = path.Found ? path.TotalCost : float.PositiveInfinity;
        path.ReleaseToPool();
        return cost;
    }

    /// <summary>
    /// Whether any two of <paramref name="cells"/> are more than <see cref="MaxPathCost"/> apart
    /// according to <paramref name="pathCost"/>: a target between two such cells splits the area
    /// even when they share a room.
    /// </summary>
    internal static bool AnyPairFarApart<T>(IReadOnlyList<T> cells, Func<T, T, float> pathCost)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            for (var j = i + 1; j < cells.Count; j++)
            {
                if (pathCost(cells[i], cells[j]) > MaxPathCost)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool IsAllowedToMineRoofAt(Thing target) =>
        IsAllowedToMineRoof(
            MineThickRoofs,
            target.Map.roofGrid.RoofAt(target.Position)?.isThickRoof
        );

    // A null roofIsThick means there is no roof.
    internal static bool IsAllowedToMineRoof(bool mineThickRoofs, bool? roofIsThick) =>
        mineThickRoofs || roofIsThick != true;

    public bool IsInAllowedArea(Thing target) =>
        Utilities.IsInAllowedArea(MiningArea, target.Position, InvertMiningArea);

    public bool IsRelevantDeconstructionTarget(Building target) =>
        target.def.building.IsDeconstructible
        && target.def.resourcesFractionWhenDeconstructed > 0
        && target
            .def.CostListAdjusted(target.Stuff)
            .Any(tc => TriggerThreshold.ThresholdFilter.Allows(tc.thingDef));

    public bool IsRelevantMiningTarget(Mineable target) => GetCountInMineral(target) > 0;

    /// <summary>Whether a chunk can be designated for hauling to help meet the threshold.</summary>
    private bool IsValidHaulTarget(Thing target) =>
        target.def.IsChunk()
        && !target.IsInAnyStorage()
        && !target.IsForbidden(Faction.OfPlayer)
        && !Manager.map.reservationManager.IsReserved(target)
        && Manager.map.designationManager.DesignationOn(target) == null
        && GetCountInChunk(target) > 0;

    public bool IsValidDeconstructionTarget(Building target, bool includeDesignated = false)
    {
        if (target == null)
        {
            return false;
        }

        var designation = Manager.map.designationManager.DesignationOn(target);

        return target.Spawned
            // not ours
            && target.Faction != Faction.OfPlayer
            && (
                includeDesignated
                    ? (designation == null || designation.def == DesignationDefOf.Deconstruct)
                    : designation == null
            )
            // allowed
            && !target.IsForbidden(Faction.OfPlayer)
            && AllowedBuilding(target.def)
            // drops things we want
            && IsRelevantDeconstructionTarget(target)
            // in allowed area & reachable
            && IsInAllowedArea(target)
            && IsReachable(target, PathEndMode.InteractionCell)
            // doesn't create safety hazards
            && !IsARoofSupport_Basic(target)
            && !IsARoomDivider(target);
    }

    public bool IsValidDeconstructionTarget(
        LocalTargetInfo target,
        bool includeDesignated = false
    ) =>
        target.HasThing
        && target.IsValid
        && target.Thing is Building building
        && IsValidDeconstructionTarget(building, includeDesignated);

    private bool IsDisallowedDesignation(Designation des) =>
        des.def == DesignationDefOf.Mine
            ? des.target.IsValid
                && des.target.Cell.GetFirstThing<Mineable>(Manager.map) is Mineable mineable
                && !AllowedMineral(mineable.def)
            : des.def == DesignationDefOf.Deconstruct
                && des.target.Thing is Building building
                && !AllowedBuilding(building.def);

    private int KeptDesignationCount(MiningWorkData data) =>
        _designations.Count - data.DisallowedDesignationsToRemove.Count;

    public bool IsValidMiningTarget(LocalTargetInfo target, bool includeDesignated = false) =>
        target.IsValid
        && target.Cell.GetFirstThing<Mineable>(Manager.map) is Mineable mineable
        && IsValidMiningTarget(mineable, includeDesignated);

    public bool IsValidMiningTarget(Mineable? target, bool includeDesignated = false)
    {
        if (target == null)
        {
            return false;
        }

        var designation =
            Manager.map.designationManager.DesignationOn(target)
            ?? Manager.map.designationManager.DesignationAt(target.Position, DesignationDefOf.Mine);
        return target.def.mineable
            // allowed
            && AllowedMineral(target.def)
            // discovered
            // NOTE: also in IsReachable, but we expect a lot of fogged tiles, so move this check up a bit.
            && !target.Position.Fogged(Manager.map)
            && (
                includeDesignated
                    ? (designation == null || designation.def == DesignationDefOf.Mine)
                    : designation == null
            )
            // matches settings
            && IsInAllowedArea(target)
            && IsRelevantMiningTarget(target)
            && !IsARoomDivider(target)
            // note, is true if advanced checking is enabled - checks will then be done before designating
            && !IsARoofSupport_Basic(target)
            && IsAllowedToMineRoofAt(target)
            // can be reached
            && IsReachable(target, PathEndMode.InteractionCell);
    }

    public void Notify_ThresholdFilterChanged()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Threshold changed.");

        _chunkProductKindCachedValue.Invalidate();

        if (!SyncFilterAndAllowed || Sync == Utilities.SyncDirection.AllowedToFilter)
        {
            return;
        }

        foreach (var building in AllDeconstructibleBuildings)
        {
            _ = GetMaterialsInBuilding(building).Any(TriggerThreshold.ThresholdFilter.Allows)
                ? AllowedBuildings.Add(building)
                : AllowedBuildings.Remove(building);
        }

        foreach (var mineral in AllMinerals)
        {
            _ = GetMaterialsInMineral(mineral).Any(TriggerThreshold.ThresholdFilter.Allows)
                ? AllowedMinerals.Add(mineral)
                : AllowedMinerals.Remove(mineral);
        }
        Notify_TargetsChanged();
    }

    public void RefreshAllBuildingsAndMinerals()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Refreshing all deconstructible buildings");

        AllDeconstructibleBuildings = null;
        AllMinerals = null;

        ConfigureThresholdTriggerParentFilter();
    }

    public void SetBuildingAllowed(ThingDef building, bool allow, bool sync = true)
    {
        _ = allow ? AllowedBuildings.Add(building) : AllowedBuildings.Remove(building);
        Notify_TargetsChanged();

        if (SyncFilterAndAllowed && sync)
        {
            Sync = Utilities.SyncDirection.AllowedToFilter;

            foreach (var material in GetMaterialsInBuilding(building))
            {
                var setAllow =
                    AllowedBuildings.Any(b => GetMaterialsInBuilding(b).Contains(material))
                    || AllowedMinerals.Any(m => GetMaterialsInMineral(m).Contains(material));
                TriggerThreshold.ThresholdFilter.SetAllow(material, setAllow);
            }
        }
    }

    public void SetAllowMineral(ThingDef mineral, bool allow, bool sync = true)
    {
        _ = allow ? AllowedMinerals.Add(mineral) : AllowedMinerals.Remove(mineral);
        Notify_TargetsChanged();

        if (SyncFilterAndAllowed && sync)
        {
            Sync = Utilities.SyncDirection.AllowedToFilter;

            foreach (var material in GetMaterialsInMineral(mineral))
            {
                var setAllow =
                    AllowedBuildings.Any(b => GetMaterialsInBuilding(b).Contains(material))
                    || AllowedMinerals.Any(m => GetMaterialsInMineral(m).Contains(material));
                TriggerThreshold.ThresholdFilter.SetAllow(material, setAllow);
            }
        }
    }

    internal enum InactivePhase
    {
        /// <summary>The job has just completed and needs cleaning up.</summary>
        Complete,

        /// <summary>The job was already completed but deep drills still need checking.</summary>
        RecheckDrills,

        /// <summary>Nothing to do.</summary>
        Nothing,
    }

    internal enum ActivePhase
    {
        Reduce,
        AddNothingEnabled,
        AddCannotAddMore,
        Add,
    }

    /// <summary>
    /// Decides what to do when the trigger says the quota is met.
    /// </summary>
    internal static InactivePhase DecideInactivePhase(
        ManagerJobState currentState,
        bool controlDeepDrills
    ) =>
        currentState != ManagerJobState.Completed ? InactivePhase.Complete
        : controlDeepDrills ? InactivePhase.RecheckDrills
        : InactivePhase.Nothing;

    /// <summary>
    /// Decides what to do when the trigger says the quota is not met.
    /// </summary>
    internal static ActivePhase DecideActivePhase(
        Trigger_Threshold.Directive directive,
        bool shouldRemoveMore,
        bool anyTaskEnabled,
        bool canAddMore
    ) =>
        directive != Trigger_Threshold.Directive.Increase || shouldRemoveMore ? ActivePhase.Reduce
        : !anyTaskEnabled ? ActivePhase.AddNothingEnabled
        : !canAddMore ? ActivePhase.AddCannotAddMore
        : ActivePhase.Add;

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<MiningWorkData?> data
    )
    {
        if (!TriggerThreshold.State)
        {
            var inactivePhase = DecideInactivePhase(JobState, ControlDeepDrills);
            if (inactivePhase == InactivePhase.Complete)
            {
                jobLog.AddDetail(LanguageData.Logs.JobCompleted);

                data.Value = new MiningWorkData { Kind = MiningWorkKind.CleanUpAndDisableDrills };
            }
            else if (inactivePhase == InactivePhase.RecheckDrills)
            {
                // The quota is still met, but a deep drill placed on a new
                // deposit after the job completed wouldn't have been caught
                // by the cleanup above, so keep planning to flick off any
                // newly discovered drills here as well.
                var drillData = new MiningWorkData { Kind = MiningWorkKind.RecheckDrillsOnly };
                PlanDeepDrillUpdates(jobLog, null, drillData);
                data.Value = drillData;
            }
            yield break;
        }
        else
        {
            JobState = ManagerJobState.Active;
        }

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<MiningWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

        // Resync our own bookkeeping against designations that have disappeared or that
        // already exist in the game unbeknownst to us; this doesn't change anything in the
        // game itself, so it's safe to do while gathering.
        CleanDeadDesignations(_designations, null, jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return AddRelevantGameDesignations(jobLog).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // update counts
        yield return ChunksCachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);
        yield return DesignatedCachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // designate work until trigger is met.
        var count = new Boxed<int>(
            TriggerThreshold.GetCurrentCount()
                + ChunksCachedValue.Value
                + DesignatedCachedValue.Value
        );

        // Plan drill updates once, against the not-yet-decremented count, before branching on
        // whether to reduce or add designations below — the drill on/off decision only cares
        // whether the trigger's target is currently met, not which branch that leads to.
        var workData = new MiningWorkData();
        workData.DisallowedDesignationsToRemove.AddRange(
            PlanDisallowedDesignations(_designations, [], IsDisallowedDesignation)
        );
        if (ControlDeepDrills)
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage("Planning deep drill updates");
            PlanDeepDrillUpdates(jobLog, count, workData);
        }
        else
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage("Not updating deep drills");
        }

        var directive = TriggerThreshold.GetDirective(count.Value);
        var activePhase = DecideActivePhase(
            directive,
            ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                KeptDesignationCount(workData)
            ),
            ShouldHaulMapChunks || DeconstructBuildings || AllowMining,
            ColonyManagerReduxMod.Settings.CanAddMoreDesignations(KeptDesignationCount(workData))
        );
        if (activePhase == ActivePhase.Reduce)
        {
            workData.Kind = MiningWorkKind.ReduceDesignations;

            yield return PlanReduceDesignations(jobLog, count, workData)
                .ResumeWhenOtherCoroutineSucceeds();

            data.Value = workData;
            yield break;
        }

        workData.Kind = MiningWorkKind.AddDesignations;

        if (activePhase == ActivePhase.AddNothingEnabled)
        {
            data.Value = workData;
            yield break;
        }

        if (activePhase == ActivePhase.AddCannotAddMore)
        {
            jobLog.AddDetail(
                LanguageData.Logs.CantAddMoreDesignations(LanguageData.Mining.Logs.Rocks, Def.label)
            );
            data.Value = workData;
            yield break;
        }

        jobLog.AddDetail(
            LanguageData.Logs.CurrentCount(count.Value, TriggerThreshold.TargetCountLabel)
        );

        yield return new ResumeAfterTicks(ticksBetweenOperations);

        for (var i = 0; i < TaskPriorityOrder.Count; i++)
        {
            var task = TaskPriorityOrder[i];
            var isLastTask = i == TaskPriorityOrder.Count - 1;
            switch (task)
            {
                case Task.HaulChunks:
                    if (ShouldHaulMapChunks)
                    {
                        yield return PlanHaulChunks(count, workData)
                            .ResumeWhenOtherCoroutineSucceeds();
                    }
                    else
                    {
                        continue;
                    }
                    break;
                case Task.DeconstructBuildings:
                    if (DeconstructBuildings)
                    {
                        yield return PlanDeconstructBuildings(jobLog, count, workData)
                            .ResumeWhenOtherCoroutineSucceeds();
                    }
                    else
                    {
                        continue;
                    }
                    break;
                case Task.Mine:
                    if (AllowMining)
                    {
                        yield return PlanMineResources(count, workData)
                            .ResumeWhenOtherCoroutineSucceeds();
                    }
                    else
                    {
                        continue;
                    }
                    break;
                default:
                    ColonyManagerReduxMod.Instance.LogError($"Unknown task {task}");
                    break;
            }

            if (
                !isLastTask
                && !ColonyManagerReduxMod.Settings.CanAddMoreDesignations(
                    KeptDesignationCount(workData) + workData.DesignationsToAdd.Count
                )
            )
            {
                jobLog.AddDetail(
                    LanguageData.Logs.CantAddMoreDesignations(
                        LanguageData.Mining.Logs.Rocks,
                        Def.label
                    )
                );
                break;
            }
        }

        data.Value = workData;
    }

    /// <summary>
    /// Decides which deep drills need to be flicked on/off to reach the desired state, without
    /// actually touching them. <paramref name="count"/> being <see langword="null"/> means the
    /// trigger is disabled and drills should always be planned to flick off.
    /// </summary>
    private void PlanDeepDrillUpdates(ManagerLog? jobLog, Boxed<int>? count, MiningWorkData data)
    {
        var drills = _cachedDeepDrills.Value;
        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"Found {drills.Count} deep drills on map {Manager.map.Tile}"
        );
        data.ShouldEnableDrills = ShouldEnableDrills(
            count != null,
            count != null ? TriggerThreshold.GetDirective(count.Value) : default
        );

        foreach (var (building, drill) in drills.Where(d => d.building is { Spawned: true }))
        {
            _ = drill.GetNextResource(out var resDef, out _, out _);
            var forbidden =
                building.TryGetComp<CompForbiddable>(out var forbiddable) && forbiddable.Forbidden;
            var plan = DecideDrill(
                Counted(resDef),
                () => resDef.GetChunkProducts().Any(Counted),
                forbidden
            );
            if (plan == DrillPlan.SkipNotCounted)
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"Skipping deep drill {building.Label} - not counted because {resDef.label} is not counted"
                );
                continue;
            }

            if (plan == DrillPlan.SkipForbidden)
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"Skipping deep drill {building.Label} - forbidden"
                );
                jobLog?.AddDetail(
                    LanguageData.Mining.Logs.SkipForbiddenDeepDrill(resDef.label),
                    building
                );
                continue;
            }

            if (building.TryGetComp<CompFlickable>(out var flickable))
            {
                data.DrillCandidatesToFlick.Add((flickable, resDef));
            }
        }
    }

    internal enum DrillPlan
    {
        Flick,
        SkipNotCounted,
        SkipForbidden,
    }

    internal static bool ShouldEnableDrills(bool hasCount, Trigger_Threshold.Directive directive) =>
        hasCount && directive == Trigger_Threshold.Directive.Increase;

    /// <summary>
    /// A drill is only managed when its next resource, or a product of that resource's chunk,
    /// is counted; a managed drill that is forbidden is skipped.
    /// </summary>
    internal static DrillPlan DecideDrill(
        bool resourceCounted,
        Func<bool> chunkProductCounted,
        bool forbidden
    ) =>
        !resourceCounted && !chunkProductCounted() ? DrillPlan.SkipNotCounted
        : forbidden ? DrillPlan.SkipForbidden
        : DrillPlan.Flick;

    [CoroutineSettingsMethod]
    private Coroutine PlanReduceDesignations(
        ManagerLog jobLog,
        Boxed<int> count,
        MiningWorkData data
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanReduceDesignations
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanReduceDesignations
            );

        List<Designation> sortedMineDesignations = [];
        yield return GetThingsSorted(
                _designations
                    .Except(data.DisallowedDesignationsToRemove)
                    .Where(d =>
                        d.def == DesignationDefOf.Mine
                        && d.target.IsValid
                        && d.target.Cell.GetFirstThing<Mineable>(Manager.map) is not null
                    ),
                sortedMineDesignations,
                _ => true,
                (m, d) => -GetCountInMineral(m) / d,
                d => d.target.Cell.GetFirstThing<Mineable>(Manager.map)
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // Removal is only planned here, not applied, so _designations.Count itself never
        // shrinks as we go. Track how many we've planned to remove so far and subtract that
        // from KeptDesignationCount to get the shrinking "effective count" that stops removal
        // once back under the cap.
        var plannedRemovalCount = 0;

        // plan reducing designations until we're just above target
        for (var i = 0; i < sortedMineDesignations.Count; i++)
        {
            var designation = sortedMineDesignations[i];
            var mineable = designation.target.Cell.GetFirstThing<Mineable>(Manager.map);
            var mineableYield = GetCountInMineral(mineable);
            count.Value -= mineableYield;
            if (
                TriggerThreshold.DoesCountMeetTarget(count)
                || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                    KeptDesignationCount(data) - plannedRemovalCount
                )
            )
            {
                data.MineDesignationsToRemove.Add((designation, mineableYield, count.Value));
                plannedRemovalCount++;
            }
            else
            {
                count.Value += mineableYield;
                break;
            }

            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        if (
            TriggerThreshold.DoesCountMeetTarget(count)
            || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                KeptDesignationCount(data) - plannedRemovalCount
            )
        )
        {
            List<Designation> sortedDeconstructDesignations = [];
            yield return GetThingsSorted(
                    _designations
                        .Except(data.DisallowedDesignationsToRemove)
                        .Where(d => d.target.HasThing && d.def == DesignationDefOf.Deconstruct),
                    sortedDeconstructDesignations,
                    _ => true,
                    (b, d) => -GetCountInBuilding(b) / d,
                    d => (Building)d.target.Thing
                )
                .ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);

            for (var i = 0; i < sortedDeconstructDesignations.Count; i++)
            {
                var designation = sortedDeconstructDesignations[i];
                var building = (Building)designation.target.Thing;
                var buildingYield = GetCountInBuilding(building);
                count.Value -= buildingYield;
                if (
                    TriggerThreshold.DoesCountMeetTarget(count)
                    || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                        KeptDesignationCount(data) - plannedRemovalCount
                    )
                )
                {
                    data.DeconstructDesignationsToRemove.Add(
                        (designation, buildingYield, count.Value)
                    );
                    plannedRemovalCount++;
                }
                else
                {
                    count.Value += buildingYield;
                    break;
                }

                if (i > 0 && i % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
            }
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        if (
            TriggerThreshold.DoesCountMeetTarget(count)
            || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                KeptDesignationCount(data) - plannedRemovalCount
            )
        )
        {
            List<Designation> sortedHaulDesignations = [];
            yield return GetThingsSorted(
                    _designations.Where(d => d.target.HasThing && d.def == DesignationDefOf.Haul),
                    sortedHaulDesignations,
                    _ => true,
                    (c, d) => -GetCountInChunk(c) / d,
                    d => d.target.Thing
                )
                .ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);

            for (var i = 0; i < sortedHaulDesignations.Count; i++)
            {
                var designation = sortedHaulDesignations[i];
                var chunk = designation.target.Thing;
                var chunkCount = GetCountInChunk(chunk);
                count.Value -= chunkCount;
                if (
                    TriggerThreshold.DoesCountMeetTarget(count)
                    || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(
                        KeptDesignationCount(data) - plannedRemovalCount
                    )
                )
                {
                    data.HaulDesignationsToRemove.Add((designation, chunkCount, count.Value));
                    plannedRemovalCount++;
                }
                else
                {
                    count.Value += chunkCount;
                    break;
                }

                if (i > 0 && i % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
            }
        }

        if (
            data.MineDesignationsToRemove.Count == 0
            && data.DeconstructDesignationsToRemove.Count == 0
            && data.HaulDesignationsToRemove.Count == 0
        )
        {
            jobLog.AddDetail(
                LanguageData.Keys.Logs.TargetsAlreadySatisfied.Translate(
                    LanguageData.Mining.Logs.Rocks,
                    Def.label
                )
            );
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanHaulChunks(Boxed<int> count, MiningWorkData data)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanHaulChunks
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanHaulChunks);

        List<Thing> sortedChunks = [];
        yield return GetTargetsSorted(
                sortedChunks,
                IsValidHaulTarget,
                (c, d) => GetCountInChunk(c) / d
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var i = -1;
        foreach (
            var step in Utilities_Planning.WalkAdditions(
                count.Value,
                sortedChunks,
                GetCountInChunk,
                TriggerThreshold.DoesCountMeetTarget,
                () =>
                    ColonyManagerReduxMod.Settings.CanAddMoreDesignations(
                        KeptDesignationCount(data) + data.DesignationsToAdd.Count
                    )
            )
        )
        {
            count.Value = step.CountAfter;
            data.DesignationsToAdd.Add(
                (step.Item, DesignationDefOf.Haul, step.Yield, step.CountAfter)
            );

            if (++i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanDeconstructBuildings(
        ManagerLog jobLog,
        Boxed<int> count,
        MiningWorkData data
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanDeconstructBuildings
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanDeconstructBuildings
            );

        List<Building> sortedBuildings = [];
        yield return GetTargetsSorted(
                sortedBuildings,
                b => IsValidDeconstructionTarget(b),
                (b, d) => GetCountInBuilding(b) / d
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var ancientDangerRects = Manager.AncientDangerRects;
        List<LocalTargetInfo> skippedAncientDangerTargets = [];
        var plannedRemovals = PlannedRemovals(data);

        var i = -1;
        foreach (
            var step in Utilities_Planning.WalkAdditions(
                count.Value,
                sortedBuildings,
                GetCountInBuilding,
                TriggerThreshold.DoesCountMeetTarget,
                () =>
                    ColonyManagerReduxMod.Settings.CanAddMoreDesignations(
                        KeptDesignationCount(data) + data.DesignationsToAdd.Count
                    ),
                building =>
                {
                    if (DeconstructAncientDangerWhenFogged)
                    {
                        return !IsARoofSupport_Advanced(building, plannedRemovals);
                    }

                    for (var j = ancientDangerRects.Count - 1; j >= 0; j--)
                    {
                        var ancientDangerRect = ancientDangerRects[j];
                        if (!ancientDangerRect.CenterCell.Fogged(Manager))
                        {
                            ancientDangerRects.RemoveAt(j);
                            continue;
                        }

                        if (ancientDangerRect.Contains(building.Position))
                        {
                            skippedAncientDangerTargets.Add(building);
                            return false;
                        }
                    }

                    return !IsARoofSupport_Advanced(building, plannedRemovals);
                }
            )
        )
        {
            if (step.Accepted)
            {
                _ = plannedRemovals.Add(step.Item);
                count.Value = step.CountAfter;
                data.DesignationsToAdd.Add(
                    (step.Item, DesignationDefOf.Deconstruct, step.Yield, step.CountAfter)
                );
            }

            if (++i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
        if (skippedAncientDangerTargets.Count > 0)
        {
            jobLog.AddDetail(
                LanguageData.Mining.Logs.SkippedAncientDangerBuildings(
                    skippedAncientDangerTargets.Count
                ),
                skippedAncientDangerTargets
            );
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanMineResources(Boxed<int> count, MiningWorkData data)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanMineResources
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanMineResources);

        List<Mineable> sortedMineable = [];
        yield return GetTargetsSorted(
                sortedMineable,
                m => IsValidMiningTarget(m),
                (m, d) => GetCountInMineral(m) / d
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var plannedRemovals = PlannedRemovals(data);
        var i = -1;
        foreach (
            var step in Utilities_Planning.WalkAdditions(
                count.Value,
                sortedMineable,
                GetCountInMineral,
                TriggerThreshold.DoesCountMeetTarget,
                () =>
                    ColonyManagerReduxMod.Settings.CanAddMoreDesignations(
                        KeptDesignationCount(data) + data.DesignationsToAdd.Count
                    ),
                m => !IsARoofSupport_Advanced(m, plannedRemovals)
            )
        )
        {
            if (step.Accepted)
            {
                _ = plannedRemovals.Add(step.Item);
                count.Value = step.CountAfter;
                data.DesignationsToAdd.Add(
                    (step.Item, DesignationDefOf.Mine, step.Yield, step.CountAfter)
                );
            }

            if (++i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        MiningWorkData data,
        Boxed<bool> workDone
    )
    {
        if (data.Kind == MiningWorkKind.CleanUpAndDisableDrills)
        {
            // A completion cleanup, or flicking off newly discovered drills after completion,
            // doesn't count as "work done" for this cycle.
            // CleanUp() plans and applies its own drill flicks synchronously (data's
            // DrillCandidatesToFlick is never populated for this Kind), so there's nothing
            // left for ExecuteDrillFlicks to do here.
            // Already completed means that this was done before the game was saved; planning the
            // drill flicks again would log the forbidden drills again.
            if (JobState != ManagerJobState.Completed)
            {
                CleanUp(jobLog);
                // Only once cleaned up, so that a run discarded before this is planned again.
                JobState = ManagerJobState.Completed;
            }
            yield break;
        }

        if (data.Kind == MiningWorkKind.RecheckDrillsOnly)
        {
            // The job already completed and its designations were cleaned up previously;
            // only the newly discovered drills gathered above need flicking, so don't
            // re-run CleanUp() here.
            yield return ExecuteDrillFlicks(jobLog, data, null).ResumeWhenOtherCoroutineSucceeds();
            yield break;
        }

        yield return ExecuteDrillFlicks(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds();

        ExecuteDisallowedDesignations(
            _designations,
            data.DisallowedDesignationsToRemove,
            IsDisallowedDesignation,
            LanguageData.Mining.Logs.Targets,
            jobLog
        );

        yield return data.Kind == MiningWorkKind.ReduceDesignations
            ? ExecuteReduceDesignations(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds()
            : ExecuteAddDesignations(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds();
    }

    [CoroutineSettingsMethod]
    private static Coroutine ExecuteDrillFlicks(
        ManagerLog? jobLog,
        MiningWorkData data,
        Boxed<bool>? workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteDrillFlicks
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteDrillFlicks
            );

        var i = 0;
        foreach (var (flickable, resDef) in data.DrillCandidatesToFlick)
        {
            // The drill may have been destroyed, uninstalled or forbidden since it was planned.
            if (
                flickable.parent is not { Spawned: true }
                || flickable.parent.IsForbidden(Faction.OfPlayer)
            )
            {
                continue;
            }

            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"Flicking deep drill {flickable.parent.Label} "
                + $"{(data.ShouldEnableDrills ? "on" : "off")} - currently "
                + $"{(flickable.SwitchIsOn ? "on" : "off")}"
            );
            // A drill that is still waiting for a colonist to flick it has already been reported.
            var isNewFlick = flickable.wantSwitchOn != data.ShouldEnableDrills;
            flickable.wantSwitchOn = data.ShouldEnableDrills;
            FlickUtility.UpdateFlickDesignation(flickable.parent);
            if (isNewFlick && flickable.WantsFlick())
            {
                jobLog?.AddDetail(
                    LanguageData.Mining.Logs.FlickedDeepDrill(
                        resDef.label,
                        (
                            (string)(data.ShouldEnableDrills ? "On" : "Off").Translate()
                        ).UncapitalizeFirst()
                    ),
                    flickable.parent
                );
                if (data.ShouldEnableDrills)
                {
                    if (workDone != null)
                    {
                        workDone.Value = true;
                    }
                    else
                    {
                        ColonyManagerReduxMod.Instance.LogWarning(
                            "workDone is null when trying to enable deep drill. This is a bug."
                        );
                    }
                }
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteReduceDesignations(
        ManagerLog jobLog,
        MiningWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteReduceDesignations
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteReduceDesignations
            );

        var designationCounter = 0;

        foreach (var (designation, yieldAmount, countAfter) in data.MineDesignationsToRemove)
        {
            _ = _designations.Remove(designation);
            if (!designation.IsInGame())
            {
                continue;
            }

            var mineable = designation.target.Cell.GetFirstThing<Mineable>(Manager.map);
            designation.Delete();

            // The execute phase is gated behind ~95% of the job's work timer, so the mineable
            // planned for removal during gather may already be gone by the time we get here;
            // the designation is still cleaned up above, but there's nothing to report.
            if (!mineable.DestroyedOrNull())
            {
                jobLog.AddDetail(
                    LanguageData.Logs.RemoveDesignation(
                        DesignationDefOf.Mine.ActionText(),
                        LanguageData.Mining.Logs.Rock,
                        mineable.Label,
                        yieldAmount,
                        countAfter,
                        TriggerThreshold.TargetLabel
                    ),
                    mineable
                );
                workDone.Value = true;
            }
            designationCounter++;

            if (designationCounter > 0 && designationCounter % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (var (designation, yieldAmount, countAfter) in data.DeconstructDesignationsToRemove)
        {
            _ = _designations.Remove(designation);
            if (!designation.IsInGame())
            {
                continue;
            }

            var building = (Building)designation.target.Thing;
            designation.Delete();

            if (!building.DestroyedOrNull())
            {
                jobLog.AddDetail(
                    LanguageData.Logs.RemoveDesignation(
                        DesignationDefOf.Deconstruct.ActionText(),
                        LanguageData.Mining.Logs.Building,
                        building.Label,
                        yieldAmount,
                        countAfter,
                        TriggerThreshold.TargetLabel
                    ),
                    building
                );
                workDone.Value = true;
            }
            designationCounter++;

            if (designationCounter > 0 && designationCounter % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (var (designation, yieldAmount, countAfter) in data.HaulDesignationsToRemove)
        {
            _ = _designations.Remove(designation);
            if (!designation.IsInGame())
            {
                continue;
            }

            var chunk = designation.target.Thing;
            designation.Delete();

            if (!chunk.DestroyedOrNull())
            {
                jobLog.AddDetail(
                    LanguageData.Logs.RemoveDesignation(
                        DesignationDefOf.Haul.ActionText(),
                        LanguageData.Mining.Logs.Chunk,
                        chunk.Label,
                        yieldAmount,
                        countAfter,
                        TriggerThreshold.TargetLabel
                    ),
                    chunk
                );
                workDone.Value = true;
            }
            designationCounter++;

            if (designationCounter > 0 && designationCounter % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteAddDesignations(
        ManagerLog jobLog,
        MiningWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteAddDesignations
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteAddDesignations
            );

        var i = -1;
        foreach (var (planned, def, amount, countAfter) in data.DesignationsToAdd)
        {
            // Checking a target can be slow, so skipped targets count towards the limit too.
            if (++i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            if (planned.Find(Manager.map) is not { } target || !CanStillDesignate(target, def))
            {
                continue;
            }

            AddDesignation(target, def);
            workDone.Value = true;

            var (actionText, itemLabel) =
                def == DesignationDefOf.Haul
                    ? (DesignationDefOf.Haul.ActionText(), LanguageData.Mining.Logs.Chunk)
                : def == DesignationDefOf.Deconstruct
                    ? (DesignationDefOf.Deconstruct.ActionText(), LanguageData.Mining.Logs.Building)
                : (DesignationDefOf.Mine.ActionText(), LanguageData.Mining.Logs.Rock);

            jobLog.AddDetail(
                LanguageData.Logs.AddDesignation(
                    actionText,
                    itemLabel,
                    target.Label,
                    amount,
                    countAfter,
                    TriggerThreshold.TargetLabel
                ),
                target
            );
        }
    }

    /// <summary>
    /// Whether a target planned for designation during gather can still be designated at execute
    /// time. It may have been destroyed, designated by someone else, claimed, or hauled into
    /// storage since, which removes its designation, or become the only support of a roof.
    /// </summary>
    private bool CanStillDesignate(Thing target, DesignationDef def) =>
        Utilities_Planning.CanStillDesignate(target, Manager.map, def)
        && (
            def == DesignationDefOf.Haul ? IsValidHaulTarget(target)
            : def == DesignationDefOf.Deconstruct
                ? target is Building building
                    && IsValidDeconstructionTarget(building)
                    && !IsARoofSupport_Advanced(building)
            : target is Mineable mineable
                // AddDesignation leaves a cell that already has any designation as it is.
                && !Manager.map.designationManager.HasMapDesignationAt(mineable.Position)
                && IsValidMiningTarget(mineable)
                && !IsARoofSupport_Advanced(mineable)
        );

    protected override IEnumerable<Designation> GetIntersectionDesignations(
        DesignationDef? designationDef
    ) =>
        Manager.map.designationManager.AllDesignations.Where(d =>
            (
                d.def == DesignationDefOf.Mine
                || d.def == DesignationDefOf.Deconstruct
                || d.def == DesignationDefOf.Haul
            ) && (!d.target.HasThing || d.target.Thing.Map == Manager.map)
        );

    private void ConfigureThresholdTriggerParentFilter()
    {
        if (!TriggerThreshold.AllowAnyThreshold)
        {
            TriggerThreshold.ParentFilter.SetDisallowAll();
            foreach (var mineral in AllMinerals)
            {
                TriggerThreshold.ParentFilter.SetAllow(mineral.building.mineableThing, true);
            }
            foreach (
                var material in AllDeconstructibleBuildings
                    .SelectMany(GetMaterialsInBuilding)
                    .Distinct()
            )
            {
                TriggerThreshold.ParentFilter.SetAllow(material, true);
            }
            TriggerThreshold.ParentFilter.SetAllow(ThingCategoryDefOf.Chunks, false);
        }
    }

    public void Notify_StoneChunkMined(Pawn _, Thing thing)
    {
        if (!ShouldHaulMinedChunks)
        {
            return;
        }

        if (
            thing.def.designateHaulable
            && thing.def.GetChunkProducts().Any(Counted)
            && _designations.Any(d => d.target.Cell == thing.Position)
        )
        {
            AddDesignation(thing, DesignationDefOf.Haul);
        }
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (MiningArea == area)
        {
            MiningArea = null;
        }
    }
}

[Flags]
internal enum ChunkProcessingKind
{
    Neither = 0x0,
    Stonecutting = 0x1,
    Smelting = 0x2,
    Both = Stonecutting | Smelting,
}
