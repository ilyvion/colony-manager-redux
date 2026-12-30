// ManagerJob_Hunting.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using Verse.AI;

namespace ColonyManagerRedux.Managers;

[CoroutineSettingsType]
internal sealed class ManagerJob_Hunting
    : ManagerJob_Designating<
        ManagerDefaultSettings_Hunting,
        ManagerJob_Hunting.HuntingWorkData,
        Pawn
    >
{
    // What GatherJobDataCoroutine decided needs to happen; ExecuteJobDataCoroutine applies it.
    // Gathering only ever decides on one of these paths per run.
    internal enum HuntingWorkKind
    {
        // Trigger is disabled: clean up all existing designations and stop hunting.
        CleanUp,

        // Trigger is already satisfied (or too many designations exist): remove some.
        ReduceDesignations,

        // Trigger is not yet satisfied: unforbid corpses and/or add new designations.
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
    internal sealed class HuntingWorkData : DesignatingWorkData<Pawn>, IExposable
    {
        public HuntingWorkKind Kind;

        // Kind == AddDesignations
        public List<(Corpse Corpse, int Yield, int CountAfter)> CorpsesToUnforbid = [];

        private List<SavedDesignationTarget>? _savedCorpsesToUnforbid;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Kind, "kind");
            ExposeDesignatingData();
            Scribe_WorkData.LookPlan(
                ref CorpsesToUnforbid,
                ref _savedCorpsesToUnforbid,
                "corpsesToUnforbid",
                c => SavedDesignationTarget.Of(c.Corpse, c.Yield, c.CountAfter),
                s => s.Target is Corpse corpse ? (corpse, s.Yield, s.CountAfter) : null
            );
        }
    }

    [CoroutineSettingsType]
    public sealed class History : HistoryWorker<ManagerJob_Hunting>
    {
        [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Hunting managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            var ticksBetweenOperations =
                ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                    (Func<
                        ManagerJob_Hunting,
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
                var cachedValue = managerJob.GetYieldInDesignationsCache();
                yield return cachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
                count.Value = cachedValue.Value;
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryCorpses)
            {
                var cachedValue = managerJob.GetYieldInCorpsesCache();
                yield return cachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);
                count.Value = cachedValue.Value;
            }
            else
            {
                throw new ArgumentException($"Unexpected chapterDef value {chapterDef.defName}");
            }
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Hunting managerJob,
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

    public enum HuntingTargetResource
    {
        Leather,
        Meat,
    }

    private readonly MultiTickCachedValue<int> _corpseMeatCachedValue;
    private readonly MultiTickCachedValue<int> _corpseLeatherCachedValue;
    private readonly MultiTickCachedValue<int> _designatedMeatCachedValue;
    private readonly MultiTickCachedValue<int> _designatedLeatherCachedValue;

    private HashSet<PawnKindDef> _allowedAnimalsMeat = [];
    public HashSet<PawnKindDef> _allowedAnimalsLeather = [];

    public HashSet<PawnKindDef> AllowedAnimals =>
        TargetResource == HuntingTargetResource.Meat ? _allowedAnimalsMeat : _allowedAnimalsLeather;

    public Area? HuntingGrounds;
    public bool InvertHuntingGrounds;

    public Utilities.SyncDirection Sync = Utilities.SyncDirection.AllowedToFilter;
    public bool SyncFilterAndAllowed = true;

    private bool _unforbidCorpses = true;
    public ref bool UnforbidCorpses => ref _unforbidCorpses;
    private bool _unforbidAllCorpses = true;
    public ref bool UnforbidAllCorpses => ref _unforbidAllCorpses;
    private bool _unforbidHumanCorpses;
    public ref bool UnforbidHumanCorpses => ref _unforbidHumanCorpses;

    /// <summary>Whether Kill For Me is active, so jobs can use its kill designation.</summary>
    internal static bool KillForMeAvailable => ManagerDesignationDefOf.KFM_Kill != null;

    private bool _useKillForMe;

    /// <summary>
    /// Whether the job marks animals for Kill For Me's animal packs instead of for hunters. Has
    /// no effect while <see cref="KillForMeAvailable"/> is false.
    /// </summary>
    public bool UseKillForMe
    {
        get => _useKillForMe;
        set
        {
            if (_useKillForMe == value)
            {
                return;
            }

            // The job only tracks designations of its current def, so the ones it already
            // placed have to go while that def is still theirs.
            if (KillForMeAvailable)
            {
                CleanUp(null);
            }
            _useKillForMe = value;
        }
    }

    protected override DesignationDef DesignationDef =>
        _useKillForMe && ManagerDesignationDefOf.KFM_Kill is { } kill
            ? kill
            : DesignationDefOf.Hunt;
    protected override Area? DesignationArea => HuntingGrounds;
    protected override bool InvertDesignationArea => InvertHuntingGrounds;
    protected override string DesignationTargetLabel => LanguageData.Hunting.Logs.Animal;
    protected override string DesignationTargetsLabel => LanguageData.Hunting.Logs.Animals;

    protected override int YieldOf(Pawn target) => target.EstimatedYield(TargetResource);

    private bool _animalsLockedToMap = ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked;
    public bool AnimalsLockedToMap
    {
        get => _animalsLockedToMap;
        set
        {
            if (_animalsLockedToMap != value)
            {
                _animalsLockedToMap = value;
                RefreshAllAnimals();
            }
        }
    }

    [AllowNull]
    public List<PawnKindDef> AllAnimals
    {
        get
        {
            field ??=
            [
                .. Utilities_Hunting.GetMapPawnKindDefs(_animalsLockedToMap ? Manager.map : null),
            ];
            return field;
        }
        private set;
    }

    private HuntingTargetResource _targetResource = HuntingTargetResource.Meat;

    public ManagerJob_Hunting(Manager manager)
        : base(manager)
    {
        _corpseMeatCachedValue = new(0, GetMeatInCorpsesCoroutine);
        _corpseLeatherCachedValue = new(0, GetLeatherInCorpsesCoroutine);
        _designatedMeatCachedValue = new(0, GetMeatInDesignationsCoroutine);
        _designatedLeatherCachedValue = new(0, GetLeatherInDesignationsCoroutine);

        // populate the trigger field
        Trigger = new Trigger_Threshold(this, Trigger_Threshold.AccumulationOnlyOps)
        {
            AllowAnyThresholdChanged = ConfigureThresholdTriggerParentFilter,
        };

        TriggerThreshold.SettingsChanged = Notify_ThresholdFilterChanged;
    }

    internal static readonly DefaultSeeds<
        ManagerDefaultSettings_Hunting,
        ManagerJob_Hunting
    > DefaultSeeds = new DefaultSeeds<ManagerDefaultSettings_Hunting, ManagerJob_Hunting>()
        .Seed(
            s => s.DefaultTargetResource,
            (j, v) =>
            {
                j._targetResource = v;
                j.ConfigureThresholdTriggerParentFilter();
            }
        )
        .Seed(s => s.DefaultUnforbidCorpses, (j, v) => j._unforbidCorpses = v)
        .Seed(s => s.DefaultUnforbidAllCorpses, (j, v) => j._unforbidAllCorpses = v)
        .Seed(s => s.DefaultUnforbidHumanCorpses, (j, v) => j._unforbidHumanCorpses = v)
        .Seed(s => s.DefaultUseKillForMe, (j, v) => j._useKillForMe = v)
        .Seed(s => s.DefaultSyncFilterAndAllowed, (j, v) => j.SyncFilterAndAllowed = v)
        .Seed(
            s => s.DefaultAllowHumanLikeMeat,
            (j, v) =>
            {
                foreach (var def in HumanLikeMeatDefs)
                {
                    j.TriggerThreshold.ThresholdFilter.SetAllow(def, v);
                }
            }
        )
        .Seed(
            s => s.DefaultAllowInsectMeat,
            (j, v) =>
                j.TriggerThreshold.ThresholdFilter.SetAllow(ManagerThingDefOf.Meat_Megaspider, v)
        )
        .Seed(
            s => s.DefaultAllowTwistedMeat,
            (j, v) =>
            {
                if (ModsConfig.AnomalyActive)
                {
                    j.TriggerThreshold.ThresholdFilter.SetAllow(ManagerThingDefOf.Meat_Twisted, v);
                }
            }
        );

    public override void PostMake()
    {
        var huntingSettings = ManagerDefaultSettings;
        if (huntingSettings != null)
        {
            DefaultSeeds.Apply(this, huntingSettings);
        }
    }

    public override void PostImport()
    {
        base.PostImport();

        _ = _allowedAnimalsMeat.RemoveWhere(a => !AllAnimals.Contains(a));
        _ = _allowedAnimalsLeather.RemoveWhere(a => !AllAnimals.Contains(a));
    }

    public bool AllowAllHumanLikeMeat =>
        HumanLikeMeatDefs.All(TriggerThreshold.ThresholdFilter.Allows);
    public bool AllowNoneHumanLikeMeat =>
        !HumanLikeMeatDefs.Any(TriggerThreshold.ThresholdFilter.Allows);
    public bool AllowHumanLikeMeat
    {
        set
        {
            // update filter
            Sync = Utilities.SyncDirection.FilterToAllowed;
            foreach (var def in HumanLikeMeatDefs)
            {
                TriggerThreshold.ThresholdFilter.SetAllow(def, value);
            }
        }
    }

    public bool AllowInsectMeat
    {
        set
        {
            // update filter
            Sync = Utilities.SyncDirection.FilterToAllowed;
            TriggerThreshold.ThresholdFilter.SetAllow(ManagerThingDefOf.Meat_Megaspider, value);
        }
    }

    public bool AllowTwistedMeat
    {
        set
        {
            // update filter
            Sync = Utilities.SyncDirection.FilterToAllowed;
            TriggerThreshold.ThresholdFilter.SetAllow(ManagerThingDefOf.Meat_Twisted, value);
        }
    }

    /// <summary>
    /// Corpses in the hunting grounds, regardless of the unforbid settings; the meat or leather
    /// in them counts towards the threshold when the threshold filter allows it.
    /// </summary>
    private IEnumerable<Corpse> CorpsesInHuntingGrounds
    {
        get
        {
            var corpses = Manager
                .map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)
                .ConvertAll(thing => (Corpse)thing);
            return corpses.Where(thing =>
                thing?.InnerPawn != null
                && Utilities.IsInAllowedArea(HuntingGrounds, thing.Position, InvertHuntingGrounds)
            );
        }
    }

    /// <summary>Corpses in the hunting grounds that the unforbid settings apply to.</summary>
    public IEnumerable<Corpse> Corpses =>
        CorpsesInHuntingGrounds.Where(thing =>
            ShouldUnforbidCorpse(
                _unforbidAllCorpses,
                _unforbidHumanCorpses,
                AllowedAnimals.Contains(thing.InnerPawn.kindDef),
                thing.InnerPawn.RaceProps.Humanlike
            )
        );

    public static List<ThingDef> HumanLikeMeatDefs
    {
        get
        {
            field ??=
            [
                .. DefDatabase<ThingDef>
                    .AllDefsListForReading.Where(def =>
                        def.category == ThingCategory.Pawn
                        && def.race != null
                        && def.race.hasMeat
                        && def.race.Humanlike
                        && def.race.IsFlesh
                        && CheckAndReportIfInvalidMeatDef(def)
                    )
                    .Select(pk => pk.race.meatDef)
                    .Distinct(),
            ];

            return field;

            static bool CheckAndReportIfInvalidMeatDef(ThingDef def)
            {
                if (def.race.meatDef != null)
                {
                    return true;
                }

                ColonyManagerReduxMod.Instance.LogWarning(
                    $"The race of {def} (from {def.modContentPack.Name}) claims to have "
                        + "humanlike meat, but its meatDef is null. This race is probably missing "
                        + "having the property `hasMeat` set to `false`."
                );
                return false;
            }
        }
    }

    public override bool IsValid => base.IsValid && TriggerThreshold != null;

    public override IEnumerable<string> Targets =>
        AllowedAnimals.Select(pk => pk.LabelCap.Resolve());

    public HuntingTargetResource TargetResource
    {
        get => _targetResource;
        set
        {
            _targetResource = value;
            RefreshAllAnimals();
        }
    }

    public override WorkTypeDef WorkTypeDef => WorkTypeDefOf.Hunting;

    public string? DesignationLabel(Designation designation)
    {
        if (!designation.target.HasThing)
        {
            return null;
        }

        // label, dist, yield.
        var pawn = (Pawn)designation.target.Thing;
        var resourceDef = SelectResourceDef(
            TargetResource,
            pawn.RaceProps.meatDef,
            pawn.RaceProps.leatherDef
        );
        var resourceLabel =
            resourceDef?.LabelCap.RawText
            ?? LanguageData
                .Hunting.TargetResource.Of(TargetResource)
                .RawText.ToLower(CultureInfo.CurrentCulture);
        return LanguageData.Job.DesignationLabel(
            pawn.LabelCap,
            Distance(pawn, Manager.map.GetBaseCenter())
                .ToString("F0", CultureInfo.InvariantCulture),
            pawn.EstimatedYield(TargetResource),
            resourceLabel
        );
    }

    private string? _tmpHuntingGroundsLabel;

    public override void ExposeData()
    {
        // scribe base things
        base.ExposeData();

        // settings
        Scribe_Values.Look(ref _targetResource, "targetResource", HuntingTargetResource.Meat);
        Utilities.Scribe_AllowedDefs(ref _allowedAnimalsMeat, "allowedAnimals", this);
        Utilities.Scribe_AllowedDefs(ref _allowedAnimalsLeather, "allowedAnimalsLeather", this);
        Scribe_Values.Look(ref Sync, "sync", Utilities.SyncDirection.AllowedToFilter);
        Scribe_Values.Look(ref SyncFilterAndAllowed, "syncFilterAndAllowed", true);
        Scribe_Values.Look(ref _unforbidCorpses, "unforbidCorpses", true);
        Scribe_Values.Look(ref _unforbidAllCorpses, "unforbidAllCorpses", true);
        Scribe_Values.Look(ref _unforbidHumanCorpses, "unforbidHumanCorpses", false);
        Scribe_Values.Look(ref _useKillForMe, "useKillForMe", false);
        Scribe_Values.Look(
            ref _animalsLockedToMap,
            "animalsLockedToMap",
            ColonyManagerReduxMod.Settings.NewJobsShouldBeResourceLocked,
            // The setting can have another value when the job is loaded.
            forceSave: true
        );
        Scribe_Values.Look(ref InvertHuntingGrounds, "invertHuntingGrounds");

        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref HuntingGrounds, "huntingGrounds");

            ScribeDesignations();
        }
        else
        {
            Utilities.Scribe_AreaByLabel(
                ref HuntingGrounds,
                ref _tmpHuntingGroundsLabel,
                "huntingGrounds",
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

    /// <inheritdoc/>
    public override int ExpectedAdditionalCount
    {
        get
        {
            var corpsesCache = GetYieldInCorpsesCache();
            _ = corpsesCache.DoUpdateIfNeeded();
            var designationsCache = GetYieldInDesignationsCache();
            _ = designationsCache.DoUpdateIfNeeded();
            return corpsesCache.Value + designationsCache.Value;
        }
    }

    /// <inheritdoc/>
    public override bool ExpectedAdditionalCountFailed =>
        GetYieldInCorpsesCache().IsFailed || GetYieldInDesignationsCache().IsFailed;

    public MultiTickCachedValue<int> GetYieldInCorpsesCache() =>
        TargetResource == HuntingTargetResource.Meat
            ? _corpseMeatCachedValue
            : _corpseLeatherCachedValue;

    private Coroutine GetMeatInCorpsesCoroutine(AnyBoxed<int> count) =>
        GetResourceInCorpses(count, c => c.EstimatedMeatCount());

    private Coroutine GetLeatherInCorpsesCoroutine(AnyBoxed<int> count) =>
        GetResourceInCorpses(count, c => c.EstimatedLeatherCount());

    [CoroutineSettingsMethod]
    private Coroutine GetResourceInCorpses(AnyBoxed<int> count, Func<Corpse, int> resourceCounter)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetResourceInCorpses
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetResourceInCorpses
            );

        // Buried corpses sit unspawned in their grave, so the lister never yields them.
        foreach (var (corpse, i) in CorpsesInHuntingGrounds.Select((c, i) => (c, i)))
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            // make sure it's not forbidden and can be reached.
            if (
                IsCountedResource(corpse)
                && !corpse.IsForbidden(Faction.OfPlayer)
                && Manager.map.reachability.CanReachColony(corpse.Position)
            )
            {
                // get the rottable comp and check how far gone it is.
                if (!corpse.IsNotFresh())
                {
                    count.Value += resourceCounter(corpse);
                }
            }
        }
    }

    public MultiTickCachedValue<int> GetYieldInDesignationsCache() =>
        TargetResource == HuntingTargetResource.Meat
            ? _designatedMeatCachedValue
            : _designatedLeatherCachedValue;

    [CoroutineSettingsMethod]
    private Coroutine GetMeatInDesignationsCoroutine(AnyBoxed<int> count)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetMeatInDesignationsCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetMeatInDesignationsCoroutine
            );

        // designated animals
        for (var i = 0; i < ManagedDesignations.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var des = ManagedDesignations[i];
            if (des.target.Thing is Pawn target && IsValidDesignatedTarget(target))
            {
                count.Value += target.EstimatedMeatCount();
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine GetLeatherInDesignationsCoroutine(AnyBoxed<int> count)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetLeatherInDesignationsCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetLeatherInDesignationsCoroutine
            );

        // designated animals
        for (var i = 0; i < ManagedDesignations.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var des = ManagedDesignations[i];
            if (des.target.Thing is Pawn target && IsValidDesignatedTarget(target))
            {
                count.Value += target.EstimatedLeatherCount();
            }
        }
    }

    public void RefreshAllAnimals()
    {
        AllAnimals = null;
        ConfigureThresholdTriggerParentFilter();
    }

    public void SetAnimalAllowed(PawnKindDef animal, bool allow, bool sync = true)
    {
        _ = allow ? AllowedAnimals.Add(animal) : AllowedAnimals.Remove(animal);
        Notify_TargetsChanged();

        if (SyncFilterAndAllowed && sync)
        {
            ThingDef? AnimalResource(PawnKindDef animal)
            {
                return SelectResourceDef(
                    TargetResource,
                    animal.RaceProps.meatDef,
                    animal.RaceProps.leatherDef
                );
            }

            // A race without the target resource has nothing in the threshold filter to sync.
            if (AnimalResource(animal) is not { } resource)
            {
                return;
            }

            Sync = Utilities.SyncDirection.AllowedToFilter;

            var setAllow = Utilities_ResourceSync.ShouldResourceStayAllowed(
                AllowedAnimals,
                AnimalResource,
                resource
            );
            TriggerThreshold.ThresholdFilter.SetAllow(resource, setAllow);
        }
    }

    [CoroutineSettingsMethod]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<HuntingWorkData?> data
    )
    {
        if (!TriggerThreshold.State)
        {
            if (JobState != ManagerJobState.Completed)
            {
                jobLog.AddDetail(LanguageData.Logs.JobCompleted);

                data.Value = new HuntingWorkData { Kind = HuntingWorkKind.CleanUp };
            }
            yield break;
        }
        else
        {
            JobState = ManagerJobState.Active;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            (Func<ManagerLog, AnyBoxed<HuntingWorkData?>, Coroutine>)GatherJobDataCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<HuntingWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

        // Resync our own bookkeeping against designations that have disappeared or that
        // already exist in the game unbeknownst to us; this doesn't change anything in the
        // game itself, so it's safe to do while gathering.
        CleanDeadDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        AddRelevantGameDesignations(jobLog);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var workData = new HuntingWorkData();
        var keptDesignations = PlanDesignationCleanup(workData);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // get the total count of meat in storage, expected meat in corpses and
        // expected meat in designations.
        var corpsesCachedValue = GetYieldInCorpsesCache();
        yield return corpsesCachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var designationsCachedValue = GetYieldInDesignationsCache();
        yield return designationsCachedValue.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var count = new Boxed<int>(
            TriggerThreshold.GetCurrentCount()
                + corpsesCachedValue.Value
                + designationsCachedValue.Value
        );

        var directive = TriggerThreshold.GetDirective(count.Value);
        if (
            directive != Trigger_Threshold.Directive.Increase
            || ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations(keptDesignations.Count)
        )
        {
            workData.Kind = HuntingWorkKind.ReduceDesignations;

            yield return PlanReduceDesignations(keptDesignations, count, workData)
                .ResumeWhenOtherCoroutineSucceeds();

            data.Value = workData;
            yield break;
        }

        workData.Kind = HuntingWorkKind.AddDesignations;

        jobLog.AddDetail(
            LanguageData.Logs.CurrentCount(count.Value, TriggerThreshold.TargetCountLabel)
        );

        // plan unforbidding corpses if allowed
        if (_unforbidCorpses)
        {
            yield return PlanUnforbidCorpses(count, workData).ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);

            if (workData.CorpsesToUnforbid.Count > 0 && TriggerThreshold.DoesCountMeetTarget(count))
            {
                data.Value = workData;
                yield break;
            }
        }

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

    /// <summary>
    /// Decides whether a corpse is eligible to be unforbidden, given the job's corpse-unforbid
    /// settings. Unforbidding a disallowed animal's corpse (<paramref name="unforbidAllCorpses"/>)
    /// is gated separately from unforbidding a humanlike corpse
    /// (<paramref name="unforbidHumanCorpses"/>), so that "also unforbid corpses of disallowed
    /// animals" does not implicitly sweep up human corpses too.
    /// </summary>
    internal static bool ShouldUnforbidCorpse(
        bool unforbidAllCorpses,
        bool unforbidHumanCorpses,
        bool isAllowedAnimal,
        bool isHumanlike
    ) => (unforbidAllCorpses || isAllowedAnimal) && (unforbidHumanCorpses || !isHumanlike);

    [CoroutineSettingsMethod]
    private Coroutine PlanReduceDesignations(
        List<Designation> keptDesignations,
        Boxed<int> count,
        HuntingWorkData data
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

    // originally copypasta from autohuntbeacon by Carry
    // https://ludeon.com/forums/index.php?topic=8930.0
    [CoroutineSettingsMethod]
    private Coroutine PlanUnforbidCorpses(Boxed<int> count, HuntingWorkData data)
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanUnforbidCorpses
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanUnforbidCorpses
            );

        foreach (var (corpse, i) in Corpses.Select((c, i) => (c, i)))
        {
            // Only what the threshold filter allows counts towards the target; corpses it
            // doesn't allow are still unforbidden, but add nothing to the count.
            var counted = IsCountedResource(corpse);
            var targetMet = counted && TriggerThreshold.DoesCountMeetTarget(count);

            // don't unforbid corpses in storage - we're going to assume they were
            // intentionally forbidden.
            if (
                !targetMet
                && corpse != null
                && !corpse.IsInAnyStorage()
                && corpse.IsForbidden(Faction.OfPlayer)
                && !corpse.IsNotFresh()
            )
            {
                var yield = counted ? corpse.EstimatedYield(TargetResource) : 0;
                count.Value += yield;
                data.CorpsesToUnforbid.Add((corpse, yield, count.Value));
            }

            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        HuntingWorkData data,
        Boxed<bool> workDone
    )
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, HuntingWorkData, Boxed<bool>, Coroutine>)ExecuteJobDataCoroutine
            );

        if (data.Kind == HuntingWorkKind.CleanUp)
        {
            // A completion cleanup doesn't count as "work done" for this cycle.
            CleanUp(jobLog);
            // Only once cleaned up, so that a run discarded before this is planned again.
            JobState = ManagerJobState.Completed;
            yield break;
        }

        ExecuteDesignationCleanup(jobLog, data);
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        if (data.Kind == HuntingWorkKind.ReduceDesignations)
        {
            yield return ExecuteReduceDesignations(jobLog, data, workDone)
                .ResumeWhenOtherCoroutineSucceeds();
            yield break;
        }

        yield return ExecuteUnforbidCorpses(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return ExecuteAddDesignations(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
    }

    protected override bool IsDisallowedDesignation(Designation des) =>
        des.target.Thing is Pawn pawn && !AllowedAnimals.Contains(pawn.kindDef);

    [CoroutineSettingsMethod]
    private Coroutine ExecuteReduceDesignations(
        ManagerLog jobLog,
        HuntingWorkData data,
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
    private Coroutine ExecuteUnforbidCorpses(
        ManagerLog jobLog,
        HuntingWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteUnforbidCorpses
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteUnforbidCorpses
            );

        var i = 0;
        foreach (var (corpse, yieldAmount, countAfter) in data.CorpsesToUnforbid)
        {
            // The target planned for unforbidding during gather may have been destroyed,
            // hauled into storage, unforbidden, or started rotting by the time the (now much
            // later) execute phase actually runs; re-validate before touching it.
            if (
                corpse.DestroyedOrNull()
                || corpse.IsInAnyStorage()
                || !corpse.IsForbidden(Faction.OfPlayer)
                || corpse.IsNotFresh()
            )
            {
                continue;
            }

            corpse.SetForbidden(false, false);
            workDone.Value = true;

            jobLog.AddDetail(
                LanguageData.Hunting.Logs.UnforbidCorpse(
                    corpse.Label,
                    yieldAmount,
                    countAfter,
                    TriggerThreshold.TargetCountLabel
                ),
                corpse
            );

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteAddDesignations(
        ManagerLog jobLog,
        HuntingWorkData data,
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

    // Another hunting job may have marked the animal with the other designation since it was
    // planned; an animal must not be marked for both hunters and packs. It may also have been tamed,
    // which removes its designations, or have left the hunting grounds.
    protected override bool CanStillDesignate(Pawn target) =>
        base.CanStillDesignate(target)
        && IsValidDesignatedTarget(target)
        && Manager.map.designationManager.DesignationOn(target) == null;

    protected override bool IsValidUndesignatedTarget(Pawn target) =>
        target.RaceProps.Animal
        && target.Map == Manager.map
        && !target.health.Dead
        && AllowedAnimals.Contains(target.kindDef)
        && target.Spawned
        && Manager.map.designationManager.DesignationOn(target) == null
        // wild animals only
        && target.Faction == null
        // non-biome animals won't be on the list
        && Utilities.IsInAllowedArea(HuntingGrounds, target.Position, InvertHuntingGrounds)
        && IsReachable(target, PathEndMode.Touch);

    protected override bool IsValidDesignatedTarget(Pawn target) =>
        target.RaceProps.Animal
        && target.Map == Manager.map
        && !target.health.Dead
        && AllowedAnimals.Contains(target.kindDef)
        && target.Spawned
        // wild animals only
        && target.Faction == null
        // non-biome animals won't be on the list
        && Utilities.IsInAllowedArea(HuntingGrounds, target.Position, InvertHuntingGrounds);

    /// <summary>
    /// Picks the meat or leather def a pawn kind's resource threshold should track, depending on
    /// <paramref name="targetResource"/>. Kept separate from <see cref="IsCountedResource(PawnKindDef)"/>
    /// / <see cref="IsValidResource(PawnKindDef)"/> so the null-selection logic (the subject of
    /// CHANGELOG 0.5.3/0.5.4's NullReferenceException fixes) is unit-testable without a live
    /// <see cref="PawnKindDef"/>.
    /// </summary>
    internal static T? SelectResourceDef<T>(
        HuntingTargetResource targetResource,
        T? meatDef,
        T? leatherDef
    )
        where T : class => targetResource == HuntingTargetResource.Meat ? meatDef : leatherDef;

    private bool IsCountedResource(PawnKindDef pawnKindDef)
    {
        var resourceDef = SelectResourceDef(
            TargetResource,
            pawnKindDef.RaceProps.meatDef,
            pawnKindDef.RaceProps.leatherDef
        );
        return resourceDef != null && TriggerThreshold.ThresholdFilter.Allows(resourceDef);
    }

    private bool IsValidResource(PawnKindDef pawnKindDef)
    {
        var resourceDef = SelectResourceDef(
            TargetResource,
            pawnKindDef.RaceProps.meatDef,
            pawnKindDef.RaceProps.leatherDef
        );
        return resourceDef != null;
    }

    private bool IsCountedResource(Pawn pawn) => IsCountedResource(pawn.kindDef);

    private bool IsCountedResource(Corpse corpse) => IsCountedResource(corpse.InnerPawn);

    private void ConfigureThresholdTriggerParentFilter()
    {
        if (!TriggerThreshold.AllowAnyThreshold)
        {
            TriggerThreshold.ParentFilter.SetDisallowAll();
            if (TargetResource == HuntingTargetResource.Meat)
            {
                foreach (var item in AllAnimals.Where(IsValidResource))
                {
                    TriggerThreshold.ParentFilter.SetAllow(item.RaceProps.meatDef, true);
                }

                // Hard code human meats, insect meat and twisted meat
                foreach (var meatDef in HumanLikeMeatDefs)
                {
                    TriggerThreshold.ParentFilter.SetAllow(meatDef, true);
                }

                TriggerThreshold.ParentFilter.SetAllow(ManagerThingDefOf.Meat_Megaspider, true);

                if (ModsConfig.AnomalyActive)
                {
                    TriggerThreshold.ParentFilter.SetAllow(ManagerThingDefOf.Meat_Twisted, true);
                }
            }
            else
            {
                foreach (var item in AllAnimals.Where(IsValidResource))
                {
                    TriggerThreshold.ParentFilter.SetAllow(item.RaceProps.leatherDef, true);
                }
            }
        }
    }

    public void Notify_ThresholdFilterChanged()
    {
        ColonyManagerReduxMod.Instance.LogDebug("Threshold changed.");

        if (!SyncFilterAndAllowed || Sync == Utilities.SyncDirection.AllowedToFilter)
        {
            return;
        }

        foreach (var pawnKindDef in AllAnimals)
        {
            _ = IsCountedResource(pawnKindDef)
                ? AllowedAnimals.Add(pawnKindDef)
                : AllowedAnimals.Remove(pawnKindDef);
        }
        Notify_TargetsChanged();
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (HuntingGrounds == area)
        {
            HuntingGrounds = null;
        }
    }
}
