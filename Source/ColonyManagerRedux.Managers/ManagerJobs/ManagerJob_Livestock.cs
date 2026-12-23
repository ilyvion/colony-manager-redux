// ManagerJob_Livestock.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Text;
using Verse.AI;
using Verse.Sound;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
[CoroutineSettingsType]
internal sealed partial class ManagerJob_Livestock
    : ManagerJob<
        ManagerSettings,
        ManagerDefaultSettings_Livestock,
        ManagerJob_Livestock.LivestockWorkData
    >
{
    /// <summary>
    /// Which UI-facing reason an area assignment in <see cref="LivestockWorkData.AreasToSet"/>
    /// was made for; used to build the matching log message once the mutation is actually
    /// applied in the execute phase, since the message text can't be resolved before then.
    /// </summary>
    internal enum AreaAssignReason
    {
        Culling,
        Milking,
        Shearing,
        Training,
        Trained,
        Restrict,
    }

    public sealed class History : HistoryWorker<ManagerJob_Livestock>
    {
        public override Coroutine GetCountForHistoryChapterCoroutine(
            ManagerJob_Livestock managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> count
        )
        {
            if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryAdultFemale)
            {
                count.Value = managerJob.TriggerPawnKind.GetCountFor(
                    AgeAndSex.AdultFemale,
                    cached: false
                );
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryAdultMale)
            {
                count.Value = managerJob.TriggerPawnKind.GetCountFor(
                    AgeAndSex.AdultMale,
                    cached: false
                );
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryJuvenileFemale)
            {
                count.Value = managerJob.TriggerPawnKind.GetCountFor(
                    AgeAndSex.JuvenileFemale,
                    cached: false
                );
            }
#pragma warning disable IDE0045
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryJuvenileMale)
            {
                count.Value = managerJob.TriggerPawnKind.GetCountFor(
                    AgeAndSex.JuvenileMale,
                    cached: false
                );
            }
            else
            {
                throw new ArgumentException($"Unexpected chapterDef value {chapterDef.defName}");
            }
#pragma warning restore IDE0045
            yield break;
        }

        public override Coroutine GetTargetForHistoryChapterCoroutine(
            ManagerJob_Livestock managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef,
            Boxed<int> target
        )
        {
            if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryAdultFemale)
            {
                target.Value = managerJob.TriggerPawnKind.GetTargetFor(AgeAndSex.AdultFemale);
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryAdultMale)
            {
                target.Value = managerJob.TriggerPawnKind.GetTargetFor(AgeAndSex.AdultMale);
            }
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryJuvenileFemale)
            {
                target.Value = managerJob.TriggerPawnKind.GetTargetFor(AgeAndSex.JuvenileFemale);
            }
#pragma warning disable IDE0045
            else if (chapterDef == ManagerJobHistoryChapterDefOf.CM_HistoryJuvenileMale)
            {
                target.Value = managerJob.TriggerPawnKind.GetTargetFor(AgeAndSex.JuvenileMale);
            }
            else
            {
                target.Value = 0;
            }
#pragma warning restore IDE0045
            yield break;
        }
    }

    public enum LivestockCullingStrategy
    {
        None,
        Butcher,
        Release,
        Sterilize,

        /// <summary>
        /// Animals are marked for the map's <see cref="ManagerJob_Trading"/> to sell.
        /// </summary>
        Trade,
    }

    /// <summary>Why animals marked for trade aren't being sold.</summary>
    public enum TradeCullingBlocker
    {
        TradingJobSuspended,

        /// <summary>
        /// The map has no Trading job, and none is created while the manager is disabled.
        /// </summary>
        TradingManagerDisabled,
    }

    /// <summary>How stored meat affects butchering, see <see cref="MeatMode"/>.</summary>
    public enum LivestockMeatMode
    {
        /// <summary>Stored meat doesn't affect butchering.</summary>
        Off,

        /// <summary>Animals above the target counts are only butchered while meat is low.</summary>
        OnlyWhenLowOnMeat,

        /// <summary>
        /// While meat is low, animals are also butchered below the target counts, down to
        /// <see cref="MinimumCounts"/>.
        /// </summary>
        AlsoSlaughterForMeat,
    }

    public enum TrainingPriority
    {
        Oldest,
        Youngest,
    }

    /// <summary>
    /// The <see cref="MinimumCounts"/> a new job starts with, and that a save without them loads
    /// with.
    /// </summary>
    internal static readonly int[] DefaultMinimumCounts = [2, 1, 0, 0];

    public bool CullTrained;
    public bool CullPregnant;
    public bool CullBonded;
    public bool AvoidCullingMilkable;
    public float AvoidCullingMilkableThreshold = 0.7f;
    public bool AvoidCullingShearable;
    public float AvoidCullingShearableThreshold = 0.7f;
    public bool AvoidCullingNamed;
    public bool FollowDrafted;
    public bool FollowFieldwork;
    public bool FollowTraining;
    public Pawn? Master;
    public MasterMode Masters;
    public Area? MilkArea;
    public bool RespectBonds = true;
    public Area?[] RestrictArea;
    public bool RestrictToArea;
    public bool SendToMilkingArea;
    public bool SendToShearingArea;
    public bool SendToCullingArea;
    public bool SendToTrainingArea;
    public bool SendToTrainedArea;

    /// <summary>Whether the job's animals roam, so its area restriction settings don't
    /// apply to them.</summary>
    public bool AnimalsCannotBeRestricted => TriggerPawnKind.pawnKind?.RaceProps.Roamer ?? false;

    public bool SetFollow;
    public Area? ShearArea;
    public Area? CullingArea;
    public Area? TameArea;
    public bool InvertTameArea;
    public Pawn? Trainer;
    public MasterMode Trainers;
    public TrainingTracker Training;
    public Area? TrainingArea;
    public Area? TrainedArea;
    public bool TryTameMore;
    public bool TamePastTargets;

    private LivestockCullingStrategy _cullingStrategy = LivestockCullingStrategy.Butcher;
    public LivestockCullingStrategy CullingStrategy
    {
        get => _cullingStrategy;
        set
        {
            _cullingStrategy = value;
            _cachedLabel.Invalidate();
        }
    }
    public bool CullExcess => CullingStrategy != LivestockCullingStrategy.None;

    /// <summary>
    /// How stored meat affects butchering; only used with the
    /// <see cref="LivestockCullingStrategy.Butcher"/> strategy.
    /// </summary>
    public LivestockMeatMode MeatMode;

    /// <summary>The meat that counts towards <see cref="MeatMode"/>, and its target.</summary>
    public Trigger_Threshold MeatThreshold;

    /// <summary>
    /// The fewest animals per <see cref="AgeAndSex"/> that
    /// <see cref="LivestockMeatMode.AlsoSlaughterForMeat"/> leaves.
    /// </summary>
    public int[] MinimumCounts = [.. DefaultMinimumCounts];

    /// <summary>The meat mode culling uses, which is off unless butchering.</summary>
    public LivestockMeatMode EffectiveMeatMode =>
        CullingStrategy == LivestockCullingStrategy.Butcher ? MeatMode : LivestockMeatMode.Off;

    /// <summary>
    /// Estimated meat in corpses of this job's animals that the meat threshold counts.
    /// </summary>
    public MultiTickCachedValue<int> MeatInCorpsesCache { get; }

    /// <summary>
    /// Estimated meat in this job's animals marked for slaughter that the meat threshold counts.
    /// </summary>
    public MultiTickCachedValue<int> MeatInSlaughterDesignationsCache { get; }

    // Rebuilt on read whenever _cullingStrategy no longer matches the strategy it was built for,
    // since the field is also assigned directly (defaults, loading).
    private LivestockCullingStrategy _cullingStrategyActionStrategy;

    public CullingAction CullingStrategyAction
    {
        get
        {
            if (field == null || _cullingStrategyActionStrategy != _cullingStrategy)
            {
                field = _cullingStrategy switch
                {
                    LivestockCullingStrategy.None => new NoneCullingAction(this),
                    LivestockCullingStrategy.Butcher => new DesignationCullingAction(
                        this,
                        DesignationDefOf.Slaughter
                    ),
                    LivestockCullingStrategy.Release => new DesignationCullingAction(
                        this,
                        DesignationDefOf.ReleaseAnimalToWild
                    ),
                    LivestockCullingStrategy.Sterilize => new SterilizeCullingAction(this),
                    LivestockCullingStrategy.Trade => new TradeCullingAction(this),
                    _ => throw new NotImplementedException($"{_cullingStrategy} not handled"),
                };
                _cullingStrategyActionStrategy = _cullingStrategy;
            }
            return field;
        }
    }

    /// <summary>
    /// Why animals this job marks for trade aren't being sold, or <see langword="null"/> if
    /// nothing stops them from being sold or this job doesn't mark any.
    /// </summary>
    public TradeCullingBlocker? CurrentTradeCullingBlocker =>
        CullingStrategy != LivestockCullingStrategy.Trade ? null
        : ManagerJob_Trading.For(Manager) is { } tradingJob
            ? tradingJob.IsSuspended ? TradeCullingBlocker.TradingJobSuspended
                : null
        : TradingManagerIsDisabled ? TradeCullingBlocker.TradingManagerDisabled
        : null;

    private static bool TradingManagerIsDisabled =>
        ColonyManagerReduxMod.Settings.DisabledManagers.Contains(ManagerDefOf.CM_TradingManager);

    private readonly CachedValue<string> _cachedLabel;
    private List<Designation> _designations;

    /// <summary>
    /// The sterilization surgeries this job queued. A sterilization surgery that isn't in this
    /// list is never cancelled by the job.
    /// </summary>
    private List<Bill_Medical> _sterilizeBills = [];

    public Trigger_PawnKind TriggerPawnKind => (Trigger_PawnKind)Trigger!;

    public ManagerJob_Livestock(Manager manager)
        : base(manager)
    {
        _cachedLabel = new CachedValue<string>(LabelGenerator);

        // init designations
        _designations = [];

        // set up the trigger, set all target counts to 5
        Trigger = new Trigger_PawnKind(this);

        MeatThreshold = CreateMeatThreshold();
        ConfigureMeatThreshold();
        MeatInCorpsesCache = new(0, GetMeatInCorpsesCoroutine);
        MeatInSlaughterDesignationsCache = new(0, GetMeatInSlaughterDesignationsCoroutine);

        // set all training to false
        Training = new TrainingTracker();

        // set areas for restriction and taming to unrestricted
        TameArea = null;
        InvertTameArea = false;
        RestrictToArea = false;
        RestrictArea = [.. Utilities_Livestock.AgeSexArray.Select(k => (Area?)null)];

        // set up sending animals designated for slaughter to an area (freezer)
        SendToCullingArea = false;
        CullingArea = null;

        // set up milking area
        SendToMilkingArea = false;
        MilkArea = null;

        // set up shearing area
        SendToShearingArea = false;
        ShearArea = null;

        // set up training area
        SendToTrainingArea = false;
        TrainingArea = null;

        // set up trained area
        SendToTrainedArea = false;
        TrainedArea = null;

        // taming
        TryTameMore = false;
        TamePastTargets = false;
        TameArea = null;
        InvertTameArea = false;

        // set defaults for culling
        CullTrained = false;
        CullPregnant = false;
        CullBonded = false;
        AvoidCullingNamed = false;

        // following
        SetFollow = true;
        FollowDrafted = true;
        FollowFieldwork = true;
        FollowTraining = false;
        Masters = MasterMode.Manual;
        Master = null;
        Trainers = MasterMode.Manual;
        Trainer = null;

        TamingPawnSortScore = DefaultTamingPawnSortScore;
        CullingPawnSorter = DefaultCullingPawnSorter;
    }

    public override void PostMake()
    {
        var livestockSettings = ManagerDefaultSettings;
        if (livestockSettings == null)
        {
            return;
        }

        var pawnKind = TriggerPawnKind.pawnKind;
        if (pawnKind == null)
        {
            return;
        }

        var pawnKindSettings = livestockSettings.GetSettingsFor(pawnKind);
        DefaultSeeds.Apply(this, pawnKindSettings);
        if (pawnKindSettings.DefaultOverrideMeatTarget)
        {
            MeatThreshold.TargetCount = pawnKindSettings.DefaultMeatTargetCount;
        }
    }

    internal static readonly DefaultSeeds<PawnKindSettings, ManagerJob_Livestock> DefaultSeeds =
        new DefaultSeeds<PawnKindSettings, ManagerJob_Livestock>()
            .Seed(
                s => s.DefaultCountTargets,
                (j, v) => Array.Copy(v, j.TriggerPawnKind.CountTargets, v.Length)
            )
            .Seed(s => s.DefaultTryTameMore, (j, v) => j.TryTameMore = v)
            .Seed(s => s.DefaultTamePastTargets, (j, v) => j.TamePastTargets = v)
            .Seed(s => s.DefaultCullTrained, (j, v) => j.CullTrained = v)
            .Seed(s => s.DefaultCullPregnant, (j, v) => j.CullPregnant = v)
            .Seed(s => s.DefaultCullBonded, (j, v) => j.CullBonded = v)
            .Seed(s => s.DefaultAvoidCullingMilkable, (j, v) => j.AvoidCullingMilkable = v)
            .Seed(
                s => s.DefaultAvoidCullingMilkableThreshold,
                (j, v) => j.AvoidCullingMilkableThreshold = v
            )
            .Seed(s => s.DefaultAvoidCullingShearable, (j, v) => j.AvoidCullingShearable = v)
            .Seed(
                s => s.DefaultAvoidCullingShearableThreshold,
                (j, v) => j.AvoidCullingShearableThreshold = v
            )
            .Seed(s => s.DefaultAvoidCullingNamed, (j, v) => j.AvoidCullingNamed = v)
            .Seed(s => s.DefaultCullingStrategy, (j, v) => j._cullingStrategy = v)
            .Seed(s => s.DefaultMeatMode, (j, v) => j.MeatMode = v)
            .Custom(s => s.DefaultOverrideMeatTarget)
            .Custom(s => s.DefaultMeatTargetCount)
            .Seed(
                s => s.DefaultMinimumCounts,
                (j, v) => Array.Copy(v, j.MinimumCounts, j.MinimumCounts.Length)
            )
            .Seed(
                s => s.EnabledTrainingTargets,
                (j, v) =>
                {
                    foreach (var def in TrainingTracker.TrainableDefs)
                    {
                        var report = CanBeTrained(
                            j.TriggerPawnKind.pawnKind!,
                            def,
                            out var visible
                        );
                        if (report.Accepted && visible && v.Contains(def))
                        {
                            j.Training[def] = true;
                        }
                    }
                }
            )
            .Seed(s => s.DefaultUnassignTraining, (j, v) => j.Training.UnassignTraining = v)
            .Seed(s => s.DefaultTrainYoung, (j, v) => j.Training.TrainYoung = v)
            .Seed(s => s.DefaultMasterMode, (j, v) => j.Masters = v)
            .Seed(s => s.DefaultRespectBonds, (j, v) => j.RespectBonds = v)
            .Seed(s => s.DefaultSetFollow, (j, v) => j.SetFollow = v)
            .Seed(s => s.DefaultFollowDrafted, (j, v) => j.FollowDrafted = v)
            .Seed(s => s.DefaultFollowFieldwork, (j, v) => j.FollowFieldwork = v)
            .Seed(s => s.DefaultFollowTraining, (j, v) => j.FollowTraining = v)
            .Seed(s => s.DefaultTrainerMode, (j, v) => j.Trainers = v);

    public override void PostImport()
    {
        base.PostImport();
        TriggerPawnKind.Job = this;
        if (TriggerPawnKind.pawnKind == null)
        {
            ReportMissingPawnKind();
        }
    }

    /// <summary>
    /// Logs that the job's pawn kind isn't loaded and shows it as the job's error. The job isn't
    /// suspended, so it works again when it is loaded with its pawn kind.
    /// </summary>
    private void ReportMissingPawnKind()
    {
        var errorText = new StringBuilder(
            "Loaded Livestock job without a valid pawn kind. This most likely means "
                + "that the mod that added this pawn kind was removed from the game. "
        );
        _ =
            TriggerPawnKind.ExpectedPawnKindNameRaw != null
                ? errorText
                    .Append("The pawn kind was saved as '")
                    .Append(TriggerPawnKind.ExpectedPawnKindNameRaw)
                    .Append("'. The job will work again if that mod is added back. ")
                : errorText
                    .Append("The pawn kind was not saved. That usually means ")
                    .Append("that the game was saved after this error had already ")
                    .Append("happened in version 0.29.0 or earlier of this mod, and the ")
                    .Append("information is therefore lost. ");
        ColonyManagerReduxMod.Instance.LogError(
            errorText
                .Append("Remember to remove jobs that reference other mods' ")
                .Append("content before removing them from your game mid-save.")
                .ToString()
        );

        CausedException = new InvalidOperationException(
            $"Loaded Livestock job without a valid pawn kind: {TriggerPawnKind.ExpectedPawnKindName}"
        );
    }

    public ManagerJob_Livestock(Manager manager, PawnKindDef pawnKindDef)
        : this(manager) // set defaults
    {
        // set pawnkind and get list of current colonist pawns of that def.
        TriggerPawnKind.pawnKind = pawnKindDef;
    }

    public List<Designation> Designations => [.. _designations];

    public string FullLabel =>
        _cachedLabel.TryGetValue(out var label)
            ? label
            : (
                TriggerPawnKind.pawnKind == null
                    ? TriggerPawnKind.ExpectedPawnKindName
                    : _cachedLabel.Value
            );

    private string LabelGenerator()
    {
        var text = Label + "\n";
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            var tame = TriggerPawnKind
                .pawnKind!.GetTame(Manager, ageSex, includeGuests: false)
                .Count();
            var culled = CullingStrategyAction.GetAlreadyCulledForAgeSex(ageSex);
            var target = TriggerPawnKind.CountTargets[(int)ageSex];
            text += FormatAgeSexBucket(
                tame,
                culled,
                target,
                CullingStrategyAction.CullingRemovesAnimals
            );
        }

        text += $"{TriggerPawnKind.pawnKind!.GetWild(Manager).Count()}";
        return text;
    }

    /// <summary>
    /// Formats a single age/sex bucket's portion of <see cref="LabelGenerator"/>'s label, e.g.
    /// "3/5(+2), " — showing the already-culled-adjusted count against the target, plus a
    /// "(+N)" suffix (the still-pending cull count) when culling doesn't actually remove
    /// animals from the tame count.
    /// </summary>
    internal static string FormatAgeSexBucket(
        int tame,
        int culled,
        int target,
        bool cullingRemovesAnimals
    )
    {
        var text = $"{tame - culled}/{target}";
        if (!cullingRemovesAnimals)
        {
            text += $"(+{culled})";
        }
        return text + ", ";
    }

    public override bool IsValid => base.IsValid && Training != null && Trigger != null;

    public override string Label =>
        (TriggerPawnKind.pawnKind?.GetLabelPlural().CapitalizeFirst())
        ?? TriggerPawnKind.ExpectedPawnKindName;

    public override IEnumerable<string> Targets => [];

    public override WorkTypeDef WorkTypeDef => WorkTypeDefOf.Handling;

    public void AddDesignation(Designation des, bool addToGame = true)
    {
        // add to game
        if (addToGame)
        {
            Manager.map.designationManager.AddDesignation(des);
        }

        // add to internal list
        _designations.Add(des);
    }

    public static AcceptanceReport CanBeTrained(
        PawnKindDef pawnKind,
        TrainableDef td,
        out bool visible
    ) => CanBeTrained(
#if !v1_5
            ModsConfig.OdysseyActive,
#else
            false,
#endif
            pawnKind, td, out visible);

    // Because .NET's lexer/parser is stupid, we can't fix this issue except by duplicating the whole
    // god damned doc comment.
#if v1_5
    /// <summary>
    /// Same as <see cref="CanBeTrained(PawnKindDef, TrainableDef, out bool)"/>, but with
    /// <c>ModsConfig.OdysseyActive</c> passed in explicitly so this logic is
    /// unit-testable without depending on which DLCs happen to be active.
    /// </summary>
#else
    /// <summary>
    /// Same as <see cref="CanBeTrained(PawnKindDef, TrainableDef, out bool)"/>, but with
    /// <see cref="ModsConfig.OdysseyActive"/> passed in explicitly so this logic is
    /// unit-testable without depending on which DLCs happen to be active.
    /// </summary>
#endif
    internal static AcceptanceReport CanBeTrained(
        bool odysseyActive,
        PawnKindDef pawnKind,
        TrainableDef td,
        out bool visible
    )
    {
        var raceProps = pawnKind.RaceProps;
        var untrainableTags = raceProps.untrainableTags;

        if (untrainableTags != null)
        {
            foreach (var tag in untrainableTags)
            {
                if (td.MatchesTag(tag))
                {
                    visible = false;
                    return false;
                }
            }
        }

#if !v1_5
        if (odysseyActive && td.specialTrainable)
        {
            var specialTrainables = raceProps.specialTrainables;
            if (specialTrainables == null || !specialTrainables.Contains(td))
            {
                visible = false;
                return false;
            }
        }
#endif

        var trainableTags = raceProps.trainableTags;
        var baseBodySize = raceProps.baseBodySize;
        var minBodySize = td.minBodySize;
        if (trainableTags != null)
        {
            foreach (var tag in trainableTags)
            {
                if (td.MatchesTag(tag))
                {
                    if (baseBodySize < minBodySize)
                    {
                        visible = true;
                        return new AcceptanceReport(
                            "CannotTrainTooSmall".Translate(pawnKind.LabelCap)
                        );
                    }

                    visible = true;
                    return true;
                }
            }
        }

        if (!td.defaultTrainable
#if !v1_5
            && !td.specialTrainable
#endif
        )
        {
            visible = false;
            return false;
        }

        if (baseBodySize < (double)td.minBodySize)
        {
            visible = true;
            return new AcceptanceReport(
                LanguageData.Livestock.CannotTrainTooSmall(
                    pawnKind.GetLabelPlural().CapitalizeFirst()
                )
            );
        }

        if (
#if !v1_5
            td.requiredTrainability != null
            &&
#endif
            raceProps.trainability.intelligenceOrder < td.requiredTrainability.intelligenceOrder)
        {
            visible = true;
            return new AcceptanceReport(
                "CannotTrainNotSmartEnough".Translate(td.requiredTrainability)
            );
        }

        visible = true;
        return true;
    }

    public override void CleanUp(ManagerLog? jobLog)
    {
        CleanDeadDesignations(_designations, null, jobLog);
        CleanUpDesignations(_designations, jobLog);

        foreach (var bill in _sterilizeBills.Where(IsStillQueued))
        {
            bill.billStack.Delete(bill);
        }
        _sterilizeBills.Clear();
    }

    public void DesignationsOfOn(DesignationDef def, AgeAndSex ageSex, List<Designation> workList)
    {
        workList.Clear();
        workList.AddRange(
            _designations.Where(des =>
                des.def == def
                && des.target.HasThing
                && des.target.Thing is Pawn pawn
                && pawn.PawnIsOfAgeSex(ageSex)
            )
        );
    }

    /// <summary>
    /// Decides which animals need their master and/or follow settings changed, without
    /// touching the game. It iterates the same potentially-large "all tame animals of this
    /// kind" set as <see cref="PlanAreaRestrictions"/>, so it's throttled per item the same way.
    /// </summary>
    [CoroutineSettingsMethod]
    private Coroutine PlanFollowSettings(LivestockWorkData data)
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanFollowSettings
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanFollowSettings
            );

        var animalCounter = -1;
        foreach (var animal in TriggerPawnKind.pawnKind.GetTame(Manager))
        {
            var decision = DecideFollow(
                animal.training.HasLearned(TrainableDefOf.Obedience),
                FollowTraining,
                () => animal.training.NextTrainableToTrain() != null,
                Trainers,
                Masters,
                SetFollow,
                FollowDrafted,
                FollowFieldwork
            );
            if (decision.Master == MasterSource.Trainer)
            {
                PlanMaster(animal, Trainers, Trainer, data);
            }
            else if (decision.Master == MasterSource.Default)
            {
                PlanMaster(animal, Masters, Master, data);
            }

            if (decision.SetFollow)
            {
                PlanFollowing(animal, decision.Drafted, decision.Fieldwork, data);
            }

            if (++animalCounter > 0 && animalCounter % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    private void PlanMaster(
        Pawn animal,
        MasterMode mode,
        Pawn? specificMaster,
        LivestockWorkData data
    )
    {
        if (mode == MasterMode.Manual)
        {
            return;
        }

        var master = mode == MasterMode.Specific ? specificMaster : GetMaster(animal, mode);
        if (animal.playerSettings.Master != master)
        {
            data.MastersToSet.Add((animal, master));
        }
    }

    private static void PlanFollowing(
        Pawn animal,
        bool drafted,
        bool fieldwork,
        LivestockWorkData data
    )
    {
        if (animal?.playerSettings == null)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Attempted to use PlanFollowing on {animal}, which is either null or has "
                    + "a null playerSettings field"
            );
            return;
        }

        if (
            FollowSettingsDiffer(
                animal.playerSettings.followDrafted,
                animal.playerSettings.followFieldwork,
                drafted,
                fieldwork
            )
        )
        {
            data.FollowSettingsToSet.Add((animal, drafted, fieldwork));
        }
    }

    internal enum MasterSource
    {
        None,
        Trainer,
        Default,
    }

    internal readonly record struct FollowDecision(
        MasterSource Master,
        bool SetFollow,
        bool Drafted,
        bool Fieldwork
    );

    /// <summary>
    /// Decides which master and follow settings to plan for an animal. Animals that have not
    /// learned obedience are left alone; an animal with training left (when following trainers)
    /// uses the trainer settings, everything else the default settings. A <see
    /// cref="MasterMode.Manual"/> mode plans no master, and for trainers also no follow.
    /// </summary>
    internal static FollowDecision DecideFollow(
        bool learnedObedience,
        bool followTraining,
        Func<bool> hasTrainableLeft,
        MasterMode trainers,
        MasterMode masters,
        bool setFollow,
        bool followDrafted,
        bool followFieldwork
    )
    {
        var training = learnedObedience && followTraining && hasTrainableLeft();
        return !learnedObedience || (training && trainers == MasterMode.Manual) ? default
            : training ? new(MasterSource.Trainer, true, false, true)
            : new(
                masters == MasterMode.Manual ? MasterSource.None : MasterSource.Default,
                setFollow,
                followDrafted,
                followFieldwork
            );
    }

    internal static bool FollowSettingsDiffer(
        bool currentDrafted,
        bool currentFieldwork,
        bool drafted,
        bool fieldwork
    ) => currentDrafted != drafted || currentFieldwork != fieldwork;

    /// <summary>
    /// Whether a tame animal planned for during gather is still a living animal of the colony on
    /// this map. It can have died, left or been sold by the time the execute phase runs, which can
    /// be up to a day later.
    /// </summary>
    private bool IsStillOurs(Pawn? animal) =>
        animal is { Spawned: true, Dead: false }
        && animal.Map == Manager.map
        && animal.Faction == Faction.OfPlayer;

    private static bool IsNullOrAlive(Pawn? master) =>
        master is null or { Dead: false, Destroyed: false };

    /// <summary>Whether <paramref name="area"/> is unrestricted, or hasn't been deleted.</summary>
    private static bool IsStillInGame(Area? area) =>
        area == null || area.areaManager.AllAreas.Contains(area);

    [CoroutineSettingsMethod]
    private Coroutine ExecuteFollowSettings(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteFollowSettings
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteFollowSettings
            );

        var i = 0;
        foreach (var (animal, master) in Utilities_Planning.TakeEach(data.MastersToSet))
        {
            // Either may have changed since gather. The game refuses a master for an animal that has
            // forgotten obedience.
            if (
                IsStillOurs(animal)
                && animal.playerSettings.Master != master
                && IsNullOrAlive(master)
                && (master == null || animal.training.HasLearned(TrainableDefOf.Obedience))
            )
            {
                animal.playerSettings.Master = master;
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.AssigningMasterOf(
                        master?.Label ?? LanguageData.Livestock.Logs.Nobody,
                        animal.Label
                    ),
                    animal,
                    master
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (
            var (animal, drafted, fieldwork) in Utilities_Planning.TakeEach(
                data.FollowSettingsToSet
            )
        )
        {
            if (IsStillOurs(animal) && animal.playerSettings != null)
            {
                if (animal.playerSettings.followDrafted != drafted)
                {
                    animal.playerSettings.followDrafted = drafted;
                    jobLog.AddDetail(
                        LanguageData.Livestock.Logs.SetFollow(
                            animal.Label,
                            drafted ? "" : LanguageData.Livestock.Logs.Not,
                            LanguageData.Livestock.Logs.Drafted
                        ),
                        animal
                    );
                    workDone.Value = true;
                }

                if (animal.playerSettings.followFieldwork != fieldwork)
                {
                    animal.playerSettings.followFieldwork = fieldwork;
                    jobLog.AddDetail(
                        LanguageData.Livestock.Logs.SetFollow(
                            animal.Label,
                            fieldwork ? "" : LanguageData.Livestock.Logs.Not,
                            LanguageData.Livestock.Logs.FieldWork
                        ),
                        animal
                    );
                    workDone.Value = true;
                }
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    private readonly string?[] _tmpRestrictAreaLabel =
    [
        .. Utilities_Livestock.AgeSexArray.Select(k => (string?)null),
    ];
    private string? _tmpTameAreaLabel;
    private string? _tmpCullingAreaLabel;
    private string? _tmpMilkAreaLabel;
    private string? _tmpShearAreaLabel;
    private string? _tmpTrainingAreaLabel;
    private string? _tmpTrainedAreaLabel;

    public override IEnumerable<object?> SettingsLeftOutOfExport => [Master, Trainer];

    /// <summary>
    /// Scribes the base job's data. The error of a missing pawn kind isn't saved, even if the job
    /// is suspended, because each load looks for the pawn kind again.
    /// </summary>
    private void ExposeBaseData()
    {
        var error = CausedException;
        if (Scribe.mode != LoadSaveMode.Saving || error == null || TriggerPawnKind.pawnKind != null)
        {
            base.ExposeData();
            return;
        }

        CausedException = null;
        try
        {
            base.ExposeData();
        }
        finally
        {
            CausedException = error;
        }
    }

    public override void ExposeData()
    {
        ExposeBaseData();

        Scribe_Values.Look(
            ref _cullingStrategy,
            "cullingStrategy",
            LivestockCullingStrategy.Butcher
        );
        ForwardCompatibleButcherExcess();
        Scribe_Values.Look(ref CullTrained, "butcherTrained");
        Scribe_Values.Look(ref CullPregnant, "butcherPregnant");
        Scribe_Values.Look(ref CullBonded, "butcherBonded");
        Scribe_Values.Look(ref AvoidCullingMilkable, "avoidCullingMilkable");
        Scribe_Values.Look(
            ref AvoidCullingMilkableThreshold,
            "avoidCullingMilkableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref AvoidCullingShearable, "avoidCullingShearable");
        Scribe_Values.Look(
            ref AvoidCullingShearableThreshold,
            "avoidCullingShearableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref AvoidCullingNamed, "avoidCullingNamed");
        Scribe_Values.Look(ref MeatMode, "meatMode", LivestockMeatMode.Off);
        Scribe_Deep.Look(ref MeatThreshold, "meatThreshold", this);
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            Scribe_Values.Look(
                ref MinimumCounts[(int)ageAndSex],
                $"{ageAndSex.ToString().UncapitalizeFirst()}MinimumCount",
                DefaultMinimumCounts[(int)ageAndSex]
            );
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            // A save from before the meat target has no meatThreshold, which leaves it null.
            MeatThreshold ??= CreateMeatThreshold();
            ConfigureMeatThreshold();
        }

        Scribe_Values.Look(ref RestrictToArea, "restrictToArea");
        Scribe_Values.Look(ref SendToCullingArea, "sendToSlaughterArea");
        Scribe_Values.Look(ref SendToMilkingArea, "sendToMilkingArea");
        Scribe_Values.Look(ref SendToShearingArea, "sendToShearingArea");
        Scribe_Values.Look(ref SendToTrainingArea, "sendToTrainingArea");
        Scribe_Values.Look(ref SendToTrainedArea, "sendToTrainedArea");
        Scribe_Values.Look(ref TryTameMore, "tryTameMore");
        Scribe_Values.Look(ref TamePastTargets, "tamePastTargets");
        Scribe_Values.Look(ref InvertTameArea, "invertTameArea");
        Scribe_Values.Look(ref SetFollow, "setFollow", true);
        Scribe_Values.Look(ref FollowDrafted, "followDrafted", true);
        Scribe_Values.Look(ref FollowFieldwork, "followFieldwork", true);
        Scribe_Values.Look(ref FollowTraining, "followTraining");
        Scribe_Values.Look(ref Masters, "masters");
        Scribe_Values.Look(ref Trainers, "trainers");
        Scribe_Values.Look(ref RespectBonds, "respectBonds", true);

        Scribe_Deep.Look(ref Training, "training");
        if (Scribe.mode == LoadSaveMode.LoadingVars && Training?.MissingTargets.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Job {GetUniqueLoadID()} no longer trains "
                    + $"{string.Join(", ", Training.MissingTargets)} (enabledTargets), "
                    + "no longer loaded."
            );
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            // Exports made by 0.28.0 and earlier have no training, which leaves it null.
            Training ??= new TrainingTracker();
        }

        if (Manager.ScribeSameGameData)
        {
            Scribe_References.Look(ref Master, "master");
            Scribe_References.Look(ref Trainer, "trainer");
        }
        if (Manager.ScribeSameMapData)
        {
            foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
            {
                Scribe_References.Look(
                    ref RestrictArea[(int)ageAndSex],
                    $"{ageAndSex.ToString().UncapitalizeFirst()}AreaRestriction"
                );
            }

            Scribe_References.Look(ref TameArea, "tameArea");
            Scribe_References.Look(ref CullingArea, "slaughterArea");
            Scribe_References.Look(ref MilkArea, "milkArea");
            Scribe_References.Look(ref ShearArea, "shearArea");
            Scribe_References.Look(ref TrainingArea, "trainingArea");
            Scribe_References.Look(ref TrainedArea, "trainedArea");

            Utilities.Scribe_Designations(ref _designations, Manager);

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                // A finished or cancelled bill isn't saved with any animal, so a reference to it
                // couldn't be resolved on load.
                var queuedSterilizeBills = _sterilizeBills.Where(IsStillQueued).ToList();
                Scribe_Collections.Look(
                    ref queuedSterilizeBills,
                    "sterilizeBills",
                    LookMode.Reference
                );
            }
            else
            {
                Scribe_Collections.Look(ref _sterilizeBills, "sterilizeBills", LookMode.Reference);
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                // Null when the save has no sterilizeBills.
                _sterilizeBills ??= [];
                _ = _sterilizeBills.RemoveAll(b => b == null);
            }

            // our current designations
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (TriggerPawnKind.pawnKind == null)
                {
                    ReportMissingPawnKind();
                }

                // populate with all designations that weren't saved with the job.
                if (CullingStrategyAction is DesignationCullingAction designationCullingAction)
                {
                    _designations.AddRange([
                        .. Manager
                            .map.designationManager.SpawnedDesignationsOfDef(
                                designationCullingAction.DesignationDef
                            )
                            .Except(_designations)
                            .Where(des =>
                                ((Pawn)des.target.Thing).kindDef == TriggerPawnKind.pawnKind
                            ),
                    ]);
                }
                if (TryTameMore)
                {
                    _designations.AddRange([
                        .. Manager
                            .map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Tame)
                            .Except(_designations)
                            .Where(des =>
                                ((Pawn)des.target.Thing).kindDef == TriggerPawnKind.pawnKind
                            ),
                    ]);
                }

                // We no longer mark livestock jobs as complete, so set them all back to active
                JobState = ManagerJobState.Active;
            }
        }
        else
        {
            foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
            {
                Utilities.Scribe_AreaByLabel(
                    ref RestrictArea[(int)ageAndSex],
                    ref _tmpRestrictAreaLabel[(int)ageAndSex],
                    $"{ageAndSex.ToString().UncapitalizeFirst()}AreaRestriction",
                    Manager.map.areaManager
                );
            }
            Utilities.Scribe_AreaByLabel(
                ref TameArea,
                ref _tmpTameAreaLabel,
                "tameArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreaByLabel(
                ref CullingArea,
                ref _tmpCullingAreaLabel,
                "slaughterArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreaByLabel(
                ref MilkArea,
                ref _tmpMilkAreaLabel,
                "milkArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreaByLabel(
                ref ShearArea,
                ref _tmpShearAreaLabel,
                "shearArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreaByLabel(
                ref TrainingArea,
                ref _tmpTrainingAreaLabel,
                "trainingArea",
                Manager.map.areaManager
            );
            Utilities.Scribe_AreaByLabel(
                ref TrainedArea,
                ref _tmpTrainedAreaLabel,
                "trainedArea",
                Manager.map.areaManager
            );
        }
    }

    private bool? _oldCullExcessValue;

    private void ForwardCompatibleButcherExcess()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (Scribe.EnterNode("butcherExcess"))
            {
                Scribe.ExitNode();
                var oldCullExcess = false;
                Scribe_Values.Look(ref oldCullExcess, "butcherExcess");
                _oldCullExcessValue = oldCullExcess;
            }
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && _oldCullExcessValue.HasValue)
        {
            ColonyManagerReduxMod.Instance.LogMessage(
                "Detected old 'butcherExcess' value while loading livestock job. "
                    + "This setting has been replaced with a more flexible 'culling strategy' setting. "
                    + $"The old value was '{_oldCullExcessValue.Value}'. "
                    + "If it was 'false', culling strategy has been set to 'None'. "
                    + "If it was 'true', culling strategy didn't change."
            );
            if (!_oldCullExcessValue.Value)
            {
                _cullingStrategy = LivestockCullingStrategy.None;
            }
            _oldCullExcessValue = null;
        }
    }

    public Pawn? GetMaster(Pawn animal, MasterMode mode)
    {
        var master = animal.playerSettings.Master;
        var options = animal.kindDef.GetMasterOptions(Manager, mode);

        // if the animal is bonded, and we care about bonds, there's no discussion
        if (RespectBonds)
        {
            var bondee = animal.relations.GetFirstDirectRelationPawn(
                PawnRelationDefOf.Bond,
                p => !p.Dead
            );
            if (bondee != null && TrainableUtility.CanBeMaster(bondee, animal))
            {
                return bondee;
            }
        }

        // cop out if no options
        if (options.NullOrEmpty())
        {
            return null;
        }

        // forceRefresh is intentional: a stale cache here caused masters to be picked based on
        // outdated follower counts, unevenly piling animals onto the same master (fixes #24).
        return ChooseMaster(
            master,
            options,
            RoughlyEquallyDistributed(options),
            p => p.GetFollowers(forceRefresh: true).Count
        );
    }

    /// <summary>
    /// Decides whether to keep <paramref name="currentMaster"/> or switch to the option with the
    /// fewest followers. Kept separate from <see cref="GetMaster"/> so the "keep vs. switch"
    /// decision is unit-testable without live <see cref="Pawn"/>s or follower-count caches.
    /// </summary>
    internal static T? ChooseMaster<T>(
        T? currentMaster,
        IReadOnlyList<T> options,
        bool currentOptionsRoughlyEquallyDistributed,
        Func<T, int> followerCount
    )
        where T : class
    {
        // if we currently have a master, our current master is a valid option,
        // and all the options have roughly equal amounts of pets following them, we don't need to take action
        if (
            currentMaster != null
            && options.Contains(currentMaster)
            && currentOptionsRoughlyEquallyDistributed
        )
        {
            return currentMaster;
        }

        // otherwise, assign a master that has the least amount of current followers.
        return options.MinBy(followerCount);
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<LivestockWorkData?> data
    )
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            ReportMissingPawnKind();
            yield break;
        }

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, AnyBoxed<LivestockWorkData?>, Coroutine>)GatherJobDataCoroutine
            );

#if v1_5
        jobLog.LogLabel = Tab.GetMainLabel(this).Replace("\n", " (") + ")";
#else
        jobLog.LogLabel =
            Tab.GetMainLabel(this).Replace("\n", " (", StringComparison.Ordinal) + ")";
#endif

        // Resync our own bookkeeping against designations that have disappeared or that
        // already exist in the game unbeknownst to us; this doesn't change anything in the
        // game itself, so it's safe to do while gathering.
        CleanDeadDesignations(_designations, null, jobLog);
        _ = _sterilizeBills.RemoveAll(b => !IsStillQueued(b));
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return AddRelevantGameDesignations(jobLog).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var workData = new LivestockWorkData();

        workData.OutdatedCullingMarks.AddRange(_designations.Where(IsOutdatedCullingMark));
        if (CullingStrategy != LivestockCullingStrategy.Sterilize)
        {
            workData.OutdatedSterilizeBills.AddRange(_sterilizeBills);
        }
        workData.OutdatedTamingMarks.AddRange(_designations.Where(IsOutdatedTamingMark));

        // handle culling
        if (CullExcess)
        {
            yield return PlanCullingJobs(jobLog, CullingStrategyAction, workData)
                .ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        // handle training
        yield return PlanTrainingJobs(workData).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // area restrictions
        // skip for roamers
        if (!(TriggerPawnKind.pawnKind?.RaceProps.Roamer ?? true))
        {
            yield return PlanAreaRestrictions(workData).ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        // follow settings
        yield return PlanFollowSettings(workData).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        // handle taming
        if (TryTameMore)
        {
            yield return PlanTamingJobs(jobLog, workData).ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        data.Value = workData;
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    protected override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                (Func<ManagerLog, LivestockWorkData, Boxed<bool>, Coroutine>)ExecuteJobDataCoroutine
            );

        if (CullingStrategy == LivestockCullingStrategy.Trade && !TradingManagerIsDisabled)
        {
            _ = ManagerJob_Trading.GetOrCreateFor(Manager);
        }

        yield return ExecuteRemoveOutdatedCullingMarks(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return ExecuteRemoveOutdatedTamingMarks(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        if (CullExcess)
        {
            yield return ExecuteCullingJobs(jobLog, CullingStrategyAction, data, workDone)
                .ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
        }

        yield return ExecuteTrainingJobs(jobLog, data, workDone).ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return ExecuteAreaRestrictions(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        yield return ExecuteFollowSettings(jobLog, data, workDone)
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        if (TryTameMore)
        {
            yield return ExecuteTamingJobs(jobLog, data, workDone)
                .ResumeWhenOtherCoroutineSucceeds();
        }
    }

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    public Coroutine AddRelevantGameDesignations(ManagerLog jobLog)
    {
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                AddRelevantGameDesignations
            );

        // get list of game designations not managed by this job that could have been assigned by this job.
        var addedCount = 0;
        List<LocalTargetInfo> newTargets = [];
        if (CullingStrategyAction is DesignationCullingAction designationCullingAction)
        {
            foreach (
                var des in Manager
                    .map.designationManager.SpawnedDesignationsOfDef(
                        designationCullingAction.DesignationDef
                    )
                    .Except(_designations)
                    .Where(des => des.target.Pawn.kindDef == TriggerPawnKind.pawnKind)
            )
            {
                addedCount++;
                AddDesignation(des, false);
                newTargets.Add(des.target);
            }
        }
        yield return new ResumeAfterTicks(ticksBetweenOperations);
        if (TryTameMore)
        {
            foreach (
                var des in Manager
                    .map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Tame)
                    .Except(_designations)
                    .Where(des => des.target.Pawn.kindDef == TriggerPawnKind.pawnKind)
            )
            {
                addedCount++;
                AddDesignation(des, false);
                newTargets.Add(des.target);
            }
        }
        if (addedCount > 0)
        {
            jobLog.AddDetail(
                LanguageData.Logs.AddRelevantGameDesignations(addedCount, Def.label),
                newTargets
            );
        }
    }

    /// <summary>
    /// Decides which animal/trainable-def combinations need their "wanted" flag changed,
    /// without touching the game.
    /// </summary>
    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    internal Coroutine PlanTrainingJobs(LivestockWorkData data)
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            yield break;
        }

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanTrainingJobs);

        var allowedAnimals = GetAnimalsAllowedToTrain();

        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            // skip juveniles if TrainYoung is not enabled.
            if (ageSex.Juvenile() && !Training.TrainYoung)
            {
                continue;
            }

            foreach (var animal in TriggerPawnKind.pawnKind.GetTame(Manager, ageSex))
            {
                foreach (var def in TrainingTracker.TrainableDefs)
                {
                    var trainingDef = Training[def];

                    if (
                        ShouldSetTraining(
                            animal.training.CanAssignToTrain(def, out _).Accepted,
                            animal.training.GetWanted(def),
                            trainingDef,
                            Training.UnassignTraining,
                            allowedAnimals?.Contains(animal)
                        )
                    )
                    {
                        data.TrainingsToSet.Add((animal, def, trainingDef));
                    }
                }
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    /// <summary>
    /// Decides whether an animal's "wanted" flag for a trainable should be changed to
    /// <paramref name="target"/>. <paramref name="withinLimit"/> is <see langword="null"/> when
    /// there is no training limit.
    /// </summary>
    internal static bool ShouldSetTraining(
        bool canAssign,
        bool currentlyWanted,
        bool target,
        bool unassignTraining,
        bool? withinLimit
    ) =>
        // only train if allowed.
        canAssign
        // only assign training, unless unassign is ticked.
        && currentlyWanted != target
        && (target || unassignTraining)
        // only assign training to animals within the training limit.
        && (!target || withinLimit != false);

    /// <summary>
    /// The animals that may be assigned new training when the training limit is enabled, or
    /// <see langword="null"/> when there is no limit.
    /// </summary>
    private HashSet<Pawn>? GetAnimalsAllowedToTrain()
    {
        if (!Training.LimitAnimals || !Training.AnyEnabled)
        {
            return null;
        }

        var enabledDefs = TrainingTracker.TrainableDefs.Where(d => Training[d]).ToList();
        var tame = Utilities_Livestock
            .AgeSexArray.SelectMany(ageSex => TriggerPawnKind.pawnKind!.GetTame(Manager, ageSex))
            .ToList();

        return
        [
            .. SelectAnimalsForTrainingLimit(
                Training.AnimalLimit,
                tame,
                p => enabledDefs.Any(d => p.training.HasLearned(d) || p.training.GetWanted(d)),
                p =>
                    (
                        Training.TrainYoung
                        || !p.ageTracker.CurLifeStage.developmentalStage.Juvenile()
                    ) && enabledDefs.Any(d => p.training.CanAssignToTrain(d, out _).Accepted),
                p =>
                    Training.IgnoreNearingEndOfLife
                    && p.ageTracker.AgeBiologicalYearsFloat
                        >= p.RaceProps.lifeExpectancy * Training.EndOfLifeThreshold,
                p => p.Name?.Numerical == false,
                p => p.BondedWithColonist(),
                p => p.ageTracker.AgeBiologicalTicks,
                Training.Priority,
                Training.PrioritizeNamed,
                Training.PrioritizeBonded
            ),
        ];
    }

    /// <summary>
    /// Picks the animals that count toward the training limit: every animal that already has
    /// (or is working towards) a training target, plus enough of the eligible remaining animals,
    /// in priority order, to fill up to <paramref name="limit"/> animals in total. Animals
    /// already trained are never dropped, even if they exceed the limit. Animals for which
    /// <paramref name="isIgnored"/> holds neither count toward the limit nor get picked.
    /// </summary>
    internal static List<T> SelectAnimalsForTrainingLimit<T>(
        int limit,
        IEnumerable<T> animals,
        Func<T, bool> hasTargetTraining,
        Func<T, bool> isEligible,
        Func<T, bool> isIgnored,
        Func<T, bool> isNamed,
        Func<T, bool> isBonded,
        Func<T, long> ageBiologicalTicks,
        TrainingPriority priority,
        bool prioritizeNamed,
        bool prioritizeBonded
    )
    {
        var selected = new List<T>();
        var candidates = new List<T>();
        foreach (var animal in animals)
        {
            if (isIgnored(animal))
            {
                continue;
            }

            if (hasTargetTraining(animal))
            {
                selected.Add(animal);
            }
            else if (isEligible(animal))
            {
                candidates.Add(animal);
            }
        }

        var slots = limit - selected.Count;
        if (slots <= 0)
        {
            return selected;
        }

        var ordered = candidates.OrderBy(a => 0);
        if (prioritizeBonded)
        {
            ordered = ordered.ThenByDescending(isBonded);
        }
        if (prioritizeNamed)
        {
            ordered = ordered.ThenByDescending(isNamed);
        }
        ordered =
            priority == TrainingPriority.Oldest
                ? ordered.ThenByDescending(ageBiologicalTicks)
                : ordered.ThenBy(ageBiologicalTicks);

        selected.AddRange(ordered.Take(slots));
        return selected;
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteTrainingJobs(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteTrainingJobs
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteTrainingJobs
            );

        var i = 0;
        foreach (var (animal, def, wanted) in Utilities_Planning.TakeEach(data.TrainingsToSet))
        {
            if (IsStillOurs(animal) && animal.training.GetWanted(def) != wanted)
            {
                animal.training.SetWanted(def, wanted);
                jobLog.AddDetail(
                    (
                        wanted
                            ? LanguageData.Keys.Livestock.Logs.AddTraining
                            : LanguageData.Keys.Livestock.Logs.RemoveTraining
                    ).Translate(def.label, animal.Label),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanAreaRestrictions(LivestockWorkData data)
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanAreaRestrictions
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                PlanAreaRestrictions
            );

        var animalCounter = -1;
        for (var i = 0; i < Utilities_Livestock.AgeSexArray.Length; i++)
        {
            foreach (
                var animal in TriggerPawnKind.pawnKind.GetTame(
                    Manager,
                    Utilities_Livestock.AgeSexArray[i]
                )
            )
            {
                var decision = DecideArea(
                    SendToCullingArea,
                    CullingStrategyAction.IsAlreadyCulling(animal),
                    SendToMilkingArea,
                    () => animal.GetComp<CompMilkable>()?.TicksTillHarvestable(),
                    SendToShearingArea,
                    () => animal.GetComp<CompShearable>()?.TicksTillHarvestable(),
                    UpdateInterval.Ticks,
                    SendToTrainingArea,
                    SendToTrainedArea,
                    animal.training.NextTrainableToTrain() != null,
                    RestrictToArea,
                    animal.playerSettings.AreaRestrictionInPawnCurrentMap,
                    CullingArea,
                    MilkArea,
                    ShearArea,
                    TrainingArea,
                    TrainedArea,
                    RestrictArea[i]
                );
                if (decision is var (area, reason))
                {
                    data.AreasToSet.Add((animal, area, reason));
                }

                if (++animalCounter > 0 && animalCounter % operationsPerTick == 0)
                {
                    yield return new ResumeAfterTicks(ticksBetweenOperations);
                }
            }
        }
    }

    /// <summary>
    /// Decides which single area, if any, an animal should be assigned to. The reasons are
    /// checked in priority order (culling, milking, shearing, training, trained, restrict) and
    /// the first applicable one wins. Every reason but culling is skipped when the animal is
    /// already in that reason's area, letting a lower-priority reason apply instead.
    /// </summary>
    internal static (TArea? Area, AreaAssignReason Reason)? DecideArea<TArea>(
        bool sendToCulling,
        bool alreadyCulling,
        bool sendToMilking,
        Func<int?> milkTicks,
        bool sendToShearing,
        Func<int?> shearTicks,
        int updateIntervalTicks,
        bool sendToTraining,
        bool sendToTrained,
        bool hasTrainableToTrain,
        bool restrictToArea,
        TArea? currentArea,
        TArea? cullingArea,
        TArea? milkArea,
        TArea? shearArea,
        TArea? trainingArea,
        TArea? trainedArea,
        TArea? restrictArea
    )
        where TArea : class
    {
        // Culling is planned unconditionally whenever it applies, even if currentArea already
        // equals cullingArea; the other branches only apply on an actual change.
        if (sendToCulling && alreadyCulling)
        {
            return (cullingArea, AreaAssignReason.Culling);
        }

        if (sendToMilking && milkTicks() < updateIntervalTicks && currentArea != milkArea)
        {
            return (milkArea, AreaAssignReason.Milking);
        }

        if (sendToShearing && shearTicks() < updateIntervalTicks && currentArea != shearArea)
        {
            return (shearArea, AreaAssignReason.Shearing);
        }

        if (sendToTraining && hasTrainableToTrain && currentArea != trainingArea)
        {
            return (trainingArea, AreaAssignReason.Training);
        }

        if (sendToTrained && !hasTrainableToTrain && currentArea != trainedArea)
        {
            return (trainedArea, AreaAssignReason.Trained);
        }

        return restrictToArea && currentArea != restrictArea
            ? (restrictArea, AreaAssignReason.Restrict)
            : null;
    }

    private static string BuildAreaLogMessage(AreaAssignReason reason, Pawn animal, Area? area) =>
        reason switch
        {
            AreaAssignReason.Culling => LanguageData
                .Livestock.Logs.AssigningToAreaFor(
                    animal,
                    AreaUtility.AreaAllowedLabel_Area(area),
                    LanguageData.Livestock.Culling
                )
                .Resolve(),
            AreaAssignReason.Milking => LanguageData
                .Livestock.Logs.AssigningToAreaFor(
                    animal,
                    AreaUtility.AreaAllowedLabel_Area(area),
                    ManagerWorkGiverDefOf.Milk.gerund
                )
                .Resolve(),
            AreaAssignReason.Shearing => LanguageData
                .Livestock.Logs.AssigningToAreaFor(
                    animal,
                    AreaUtility.AreaAllowedLabel_Area(area),
                    ManagerWorkGiverDefOf.Shear.gerund
                )
                .Resolve(),
            AreaAssignReason.Training => LanguageData
                .Livestock.Logs.AssigningToAreaFor(
                    animal,
                    AreaUtility.AreaAllowedLabel_Area(area),
                    ManagerWorkGiverDefOf.Train.gerund
                )
                .Resolve(),
            AreaAssignReason.Trained => LanguageData
                .Livestock.Logs.AssigningToAreaFor(
                    animal,
                    AreaUtility.AreaAllowedLabel_Area(area),
                    LanguageData.Livestock.Trained
                )
                .Resolve(),
            AreaAssignReason.Restrict => LanguageData
                .Livestock.Logs.AssigningToArea(animal, AreaUtility.AreaAllowedLabel_Area(area))
                .Resolve(),
            _ => throw new ArgumentException($"Unexpected {nameof(AreaAssignReason)} {reason}"),
        };

    [CoroutineSettingsMethod]
    private Coroutine ExecuteAreaRestrictions(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteAreaRestrictions
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteAreaRestrictions
            );

        var i = 0;
        foreach (var (animal, area, reason) in Utilities_Planning.TakeEach(data.AreasToSet))
        {
            if (IsStillOurs(animal) && IsStillInGame(area))
            {
                var changed = animal.playerSettings.AreaRestrictionInPawnCurrentMap != area;

                // DecideArea plans the culling reason even without a change. It is applied and
                // logged, but only counts as work done if the area actually changed.
                if (changed || reason == AreaAssignReason.Culling)
                {
                    animal.playerSettings.AreaRestrictionInPawnCurrentMap = area;
                    workDone.Value |= changed;
                    jobLog.AddDetail(BuildAreaLogMessage(reason, animal, area), animal);
                }
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    private static readonly IReadOnlyList<Trigger_Threshold.Ops> MeatThresholdOps =
    [
        Trigger_Threshold.Ops.LowerThan,
    ];

    /// <summary>A meat threshold counting all raw meat except humanlike meat.</summary>
    private Trigger_Threshold CreateMeatThreshold()
    {
        var threshold = new Trigger_Threshold(this, MeatThresholdOps);
        threshold.ThresholdFilter.SetAllow(ThingCategoryDefOf.MeatRaw, true);
        foreach (var def in ManagerJob_Hunting.HumanLikeMeatDefs)
        {
            threshold.ThresholdFilter.SetAllow(def, false);
        }
        return threshold;
    }

    // Neither the supported ops nor the parent filter are saved.
    private void ConfigureMeatThreshold()
    {
        MeatThreshold.RestrictSupportedOps(MeatThresholdOps);
        MeatThreshold.AllowAnyThresholdChanged = ConfigureMeatThresholdParentFilter;
        ConfigureMeatThresholdParentFilter();
    }

    private void ConfigureMeatThresholdParentFilter()
    {
        if (!MeatThreshold.AllowAnyThreshold)
        {
            MeatThreshold.ParentFilter.SetDisallowAll();
            MeatThreshold.ParentFilter.SetAllow(ThingCategoryDefOf.MeatRaw, true);
        }
    }

    private bool MeatThresholdCountsMeatOf(PawnKindDef? pawnKind) =>
        pawnKind?.RaceProps.meatDef is { } meatDef && MeatThreshold.ThresholdFilter.Allows(meatDef);

    [CoroutineSettingsMethod]
    private Coroutine GetMeatInCorpsesCoroutine(AnyBoxed<int> count)
    {
        var pawnKind = TriggerPawnKind.pawnKind;
        if (!MeatThresholdCountsMeatOf(pawnKind))
        {
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetMeatInCorpsesCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetMeatInCorpsesCoroutine
            );

        var corpses = Manager
            .map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)
            .ConvertAll(thing => (Corpse)thing);
        for (var i = 0; i < corpses.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            // A buried corpse is inside its grave, not spawned.
            var corpse = corpses[i];
            if (
                corpse is { Destroyed: false, Spawned: true }
                && corpse.InnerPawn?.kindDef == pawnKind
                && !corpse.IsForbidden(Faction.OfPlayer)
                && !corpse.IsNotFresh()
                && Manager.map.reachability.CanReachColony(corpse.Position)
            )
            {
                count.Value += corpse.EstimatedMeatCount();
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine GetMeatInSlaughterDesignationsCoroutine(AnyBoxed<int> count)
    {
        if (!MeatThresholdCountsMeatOf(TriggerPawnKind.pawnKind))
        {
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            GetMeatInSlaughterDesignationsCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                GetMeatInSlaughterDesignationsCoroutine
            );

        var designations = Designations;
        for (var i = 0; i < designations.Count; i++)
        {
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            var designation = designations[i];
            if (
                designation.def == DesignationDefOf.Slaughter
                && designation.target.Thing is Pawn { Dead: false, Destroyed: false } animal
            )
            {
                count.Value += animal.EstimatedMeatCount();
            }
        }
    }

    private readonly List<Designation> _tmpDesignations = [];

    [CoroutineSettingsMethod(HasOperationsPerTickSetting = false)]
    internal Coroutine PlanCullingJobs(
        ManagerLog jobLog,
        CullingAction cullingAction,
        LivestockWorkData data
    )
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            yield break;
        }

        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanCullingJobs);

        var meatMode = EffectiveMeatMode;
        var meatCount = 0;
        var storedMeatBelowTarget = false;
        if (meatMode != LivestockMeatMode.Off)
        {
            yield return MeatInCorpsesCache.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);
            yield return MeatInSlaughterDesignationsCache
                .ForceUpdate()
                .ResumeWhenOtherCoroutineSucceeds();
            yield return new ResumeAfterTicks(ticksBetweenOperations);

            var storedMeat = MeatThreshold.GetCurrentCount();
            var meatInCorpses = MeatInCorpsesCache.Value;
            var meatInDesignations = MeatInSlaughterDesignationsCache.Value;
            storedMeatBelowTarget = !MeatThreshold.DoesCountMeetTarget(storedMeat + meatInCorpses);
            meatCount = storedMeat + meatInCorpses + meatInDesignations;

            jobLog.AddDetail(
                LanguageData.Livestock.Logs.MeatCount(
                    storedMeat,
                    meatInCorpses,
                    meatInDesignations,
                    MeatThreshold.TargetLabel
                )
            );
        }

        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            // too many animals?
            var animalCount =
                TriggerPawnKind.pawnKind.GetTame(Manager, ageSex, includeGuests: false).Count()
                - cullingAction.GetAlreadyCulledForAgeSex(ageSex);
            var alreadyCulling = cullingAction.GetAlreadyCullingCountForAgeSex(ageSex);
            var target = TriggerPawnKind.CountTargets[(int)ageSex];
            var minimum = MinimumCounts[(int)ageSex];
            var targetDifference = CalculateCullingTargetDifference(
                animalCount,
                alreadyCulling,
                target
            );
            var stopDifference = CalculateCullingTargetDifference(
                animalCount,
                alreadyCulling,
                CullingStopBound(target, minimum, meatMode, storedMeatBelowTarget)
            );

            jobLog.AddDetail(
                LanguageData.Livestock.Logs.CurrentCountCulling(
                    $"ColonyManagerRedux.Livestock.Logs.{cullingAction.TranslationKey}".Translate(),
                    TriggerPawnKind.pawnKind.label,
                    ageSex.GetLabel(true),
                    animalCount,
                    target,
                    alreadyCulling,
                    $"ColonyManagerRedux.Livestock.Logs.{cullingAction.TranslationKey}.Action".Translate(),
                    targetDifference < 0
                        ? LanguageData.Livestock.Logs.TooFew(-targetDifference)
                        : LanguageData.Livestock.Logs.TooMany(targetDifference)
                )
            );

            if (
                ShouldCullAnother(
                    animalCount - alreadyCulling,
                    target,
                    minimum,
                    meatMode,
                    meatCount,
                    MeatThreshold.TargetCount
                )
            )
            {
                // get list of animals in correct sort order.
                var animalsUnsorted = TriggerPawnKind
                    .pawnKind.GetTame(Manager, ageSex, includeGuests: false)
                    .Where(p =>
                        IsEligibleForCulling(
                            cullingAction.IsAlreadyCulling(p),
                            cullingAction.IsAlreadyCulled(p),
                            CullTrained,
                            p.training.HasLearned(TrainableDefOf.Obedience),
                            CullPregnant,
                            p.VisiblyPregnant(),
                            CullBonded,
                            p.BondedWithColonist(),
                            AvoidCullingMilkable,
                            p.GetMilkFullness(),
                            AvoidCullingMilkableThreshold,
                            AvoidCullingShearable,
                            p.GetWoolFullness(),
                            AvoidCullingShearableThreshold,
                            AvoidCullingNamed,
                            p.Name?.Numerical == false
                        )
                    );
                var animals = CullingPawnSorter(ageSex, animalsUnsorted);

                List<(Pawn Animal, int CountAfter)> culls;
                (culls, meatCount) = PlanCulls(
                    animals,
                    animalCount,
                    alreadyCulling,
                    target,
                    minimum,
                    meatMode,
                    meatCount,
                    MeatThreshold.TargetCount,
                    p => p.EstimatedMeatCount()
                );
                foreach (var (animal, countAfter) in culls)
                {
                    data.AnimalsToCull.Add((animal, ageSex, countAfter, target));
                }
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }

            // plan removing extra designations
            if (stopDifference < 0)
            {
                foreach (
                    var (animal, countAfter) in Utilities_Planning.WalkRunningCount(
                        animalCount,
                        1,
                        null,
                        cullingAction.PeekCullingToStop(ageSex, -stopDifference)
                    )
                )
                {
                    data.CullingsToStop.Add((animal, ageSex, countAfter, target));
                }
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="designation"/>, one of this job's own, marks an animal for culling
    /// by another strategy than the current one.
    /// </summary>
    private bool IsOutdatedCullingMark(Designation designation) =>
        designation.def != DesignationDefOf.Tame
        && designation.def != (CullingStrategyAction as DesignationCullingAction)?.DesignationDef;

    /// <summary>
    /// Whether <paramref name="designation"/>, one of this job's own, marks an animal for taming
    /// while the job doesn't tame.
    /// </summary>
    private bool IsOutdatedTamingMark(Designation designation) =>
        !TryTameMore && designation.def == DesignationDefOf.Tame;

    /// <summary>
    /// Whether <paramref name="bill"/> is still waiting to be performed on a living animal.
    /// </summary>
    private static bool IsStillQueued(Bill_Medical bill) =>
        !bill.DeletedOrDereferenced
        && bill.billStack.billGiver is Pawn { Dead: false }
        && bill.billStack.Bills.Contains(bill);

    /// <summary>The sterilization surgery this job has queued on <paramref name="animal"/>.</summary>
    private Bill_Medical? QueuedSterilizeBillOn(Pawn animal) =>
        _sterilizeBills.Find(b => b.billStack.billGiver == animal && IsStillQueued(b));

    private void RemoveSterilizeBill(Bill_Medical bill)
    {
        bill.billStack.Delete(bill);
        _ = _sterilizeBills.Remove(bill);
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteRemoveOutdatedCullingMarks(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteRemoveOutdatedCullingMarks
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteRemoveOutdatedCullingMarks
            );

        var i = 0;
        foreach (var designation in Utilities_Planning.TakeEach(data.OutdatedCullingMarks))
        {
            // The strategy may have been changed back, and the mark removed, since gather.
            if (
                IsOutdatedCullingMark(designation)
                && designation.target.Thing is Pawn animal
                && Manager.map.designationManager.DesignationOn(animal, designation.def)
                    == designation
            )
            {
                _ = RemoveDesignationOn(animal, designation.def);
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.RemoveOutdatedDesignation(
                        DesignationCullingAction.ActionTextFor(designation.def),
                        animal.Label
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (var bill in Utilities_Planning.TakeEach(data.OutdatedSterilizeBills))
        {
            // The strategy may have been changed back, or the surgery finished, since gather.
            if (CullingStrategy != LivestockCullingStrategy.Sterilize && IsStillQueued(bill))
            {
                var animal = bill.GiverPawn;
                RemoveSterilizeBill(bill);
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.RemoveOutdatedDesignation(
                        bill.recipe.label,
                        animal.Label
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteRemoveOutdatedTamingMarks(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteRemoveOutdatedTamingMarks
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteRemoveOutdatedTamingMarks
            );

        var i = 0;
        foreach (var designation in Utilities_Planning.TakeEach(data.OutdatedTamingMarks))
        {
            // Taming may have been turned back on, or the mark removed, since gather.
            if (
                IsOutdatedTamingMark(designation)
                && designation.target.Thing is Pawn animal
                && Manager.map.designationManager.DesignationOn(animal, designation.def)
                    == designation
            )
            {
                _ = RemoveDesignationOn(animal, designation.def);
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.RemoveOutdatedTamingDesignation(
                        designation.def.ActionText(),
                        animal.Label
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteCullingJobs(
        ManagerLog jobLog,
        CullingAction cullingAction,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteCullingJobs
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                ExecuteCullingJobs
            );

        var i = 0;
        foreach (
            var (animal, ageSex, animalCountAfter, target) in Utilities_Planning.TakeEach(
                data.AnimalsToCull
            )
        )
        {
            // The animal may also have been marked, or sterilized, since gather.
            if (
                IsStillOurs(animal)
                && !cullingAction.IsAlreadyCulling(animal)
                && !cullingAction.IsAlreadyCulled(animal)
            )
            {
                cullingAction.Cull(animal);
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.AddDesignation(
                        cullingAction.ActionText,
                        ageSex.GetLabel(),
                        animal.Label,
                        animalCountAfter,
                        target
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (
            var (animal, ageSex, animalCountAfter, target) in Utilities_Planning.TakeEach(
                data.CullingsToStop
            )
        )
        {
            if (!animal.DestroyedOrNull() && cullingAction.StopCulling(animal))
            {
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.RemoveDesignation(
                        cullingAction.ActionText,
                        ageSex.GetLabel(),
                        animal.Label,
                        animalCountAfter,
                        target
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine PlanTamingJobs(ManagerLog jobLog, LivestockWorkData data)
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            yield break;
        }

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            PlanTamingJobs
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(PlanTamingJobs);

        using var _ = new DoOnDispose(_tmpDesignations.Clear);

        var animalCounter = -1;
        foreach (var ageSex in Utilities_Livestock.AgeSexArray)
        {
            // not enough animals?
            var target = TriggerPawnKind.CountTargets[(int)ageSex];
            var animalCount = TriggerPawnKind
                .pawnKind.GetTame(Manager, ageSex, includeGuests: false)
                .Count();
            DesignationsOfOn(DesignationDefOf.Tame, ageSex, _tmpDesignations);
            var alreadyTaming = _tmpDesignations.Count;
            var targetDifference = CalculateTamingTargetDifference(
                target,
                animalCount,
                alreadyTaming
            );

            if (!TamePastTargets)
            {
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.CurrentCountTame(
                        TriggerPawnKind.pawnKind.label,
                        ageSex.GetLabel(true),
                        animalCount,
                        target,
                        alreadyTaming,
                        targetDifference > 0
                            ? LanguageData.Livestock.Logs.TooFew(targetDifference)
                            : LanguageData.Livestock.Logs.TooMany(-targetDifference)
                    )
                );
            }
            else
            {
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.TamePastTargets(
                        LanguageData.Livestock.TamePastTargets.Self,
                        ageSex.GetLabel(true)
                    )
                );
            }

            if (targetDifference > 0 || TamePastTargets)
            {
                // get list of animals in sorted by youngest weighted by distance.
                List<Pawn> sortedAnimals = [];
                yield return GetThingsSorted(
                        TriggerPawnKind.pawnKind.GetWild(Manager, ageSex),
                        sortedAnimals,
                        p =>
                            p != null
                            && p.Spawned
                            && Manager.map.designationManager.DesignationOn(p) == null
                            && Utilities.IsInAllowedArea(TameArea, p.Position, InvertTameArea)
                            && IsReachable(p, PathEndMode.Touch),
                        TamingPawnSortScore,
                        t => t
                    )
                    .ResumeWhenOtherCoroutineSucceeds();
                yield return new ResumeAfterTicks(ticksBetweenOperations);

                foreach (
                    var (animal, countAfter) in Utilities_Planning.WalkRunningCount(
                        animalCount,
                        1,
                        TamePastTargets ? null : targetDifference,
                        sortedAnimals
                    )
                )
                {
                    data.AnimalsToTame.Add((animal, ageSex, countAfter, target));

                    if (++animalCounter > 0 && animalCounter % operationsPerTick == 0)
                    {
                        yield return new ResumeAfterTicks(ticksBetweenOperations);
                    }
                }
            }

            // plan removing extra designations
            if (targetDifference < 0 && !TamePastTargets)
            {
                foreach (
                    var (animal, countAfter) in Utilities_Planning.WalkRunningCount(
                        animalCount,
                        -1,
                        null,
                        PeekDesignationsToRemove(DesignationDefOf.Tame, ageSex, -targetDifference)
                    )
                )
                {
                    data.TamingsToStop.Add((animal, ageSex, countAfter, target));

                    if (++animalCounter > 0 && animalCounter % operationsPerTick == 0)
                    {
                        yield return new ResumeAfterTicks(ticksBetweenOperations);
                    }
                }
            }
        }
    }

    [CoroutineSettingsMethod]
    private Coroutine ExecuteTamingJobs(
        ManagerLog jobLog,
        LivestockWorkData data,
        Boxed<bool> workDone
    )
    {
        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            ExecuteTamingJobs
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(ExecuteTamingJobs);

        var i = 0;
        foreach (
            var (animal, ageSex, animalCountAfter, target) in Utilities_Planning.TakeEach(
                data.AnimalsToTame
            )
        )
        {
            // The execute phase is gated behind ~95% of the job's work timer, so the animal
            // planned for taming during gather may have died, fled, been tamed, or already been
            // designated by the time we get here.
            if (
                animal is { Destroyed: false, Spawned: true, Faction: null }
                && animal.Map == Manager.map
                && Manager.map.designationManager.DesignationOn(animal) == null
            )
            {
                AddDesignation(new(animal, DesignationDefOf.Tame));
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.AddDesignation(
                        DesignationDefOf.Tame.ActionText(),
                        ageSex.GetLabel(),
                        animal.Label,
                        animalCountAfter,
                        target
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        foreach (
            var (animal, ageSex, animalCountAfter, target) in Utilities_Planning.TakeEach(
                data.TamingsToStop
            )
        )
        {
            if (!animal.DestroyedOrNull() && RemoveDesignationOn(animal, DesignationDefOf.Tame))
            {
                jobLog.AddDetail(
                    LanguageData.Livestock.Logs.RemoveDesignation(
                        DesignationDefOf.Tame.ActionText(),
                        ageSex.GetLabel(),
                        animal.Label,
                        animalCountAfter,
                        target
                    ),
                    animal
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    public enum SortingKind
    {
        Taming,
        Culling,
    }

    public Func<Pawn, float, float> TamingPawnSortScore;

    private float DefaultTamingPawnSortScore(Pawn pawn, float distance) =>
        pawn.ageTracker.AgeBiologicalTicks / distance;

    public Func<AgeAndSex, IEnumerable<Pawn>, IEnumerable<Pawn>> CullingPawnSorter;

    private IEnumerable<Pawn> DefaultCullingPawnSorter(
        AgeAndSex ageAndSex,
        IEnumerable<Pawn> pawns
    ) =>
        // should cull oldest adults, youngest juveniles.
        OrderForCulling(
            ageAndSex.IsAdult(),
            pawns,
            p => p.training.learned.Count(l => l.Value),
            p => p.ageTracker.AgeBiologicalTicks
        );

    /// <summary>
    /// Orders <paramref name="items"/> least-trained-first, then by age (oldest first if
    /// <paramref name="oldestFirst"/>, youngest first otherwise). Generic over the item type and
    /// key selectors, kept separate from <see cref="DefaultCullingPawnSorter"/> so this ordering
    /// is unit-testable without constructing live <see cref="Pawn"/>s.
    /// </summary>
    internal static IEnumerable<T> OrderForCulling<T>(
        bool oldestFirst,
        IEnumerable<T> items,
        Func<T, int> learnedTraitCount,
        Func<T, long> ageBiologicalTicks
    ) =>
        items
            .OrderBy(learnedTraitCount)
            .ThenBy(p => (oldestFirst ? -1 : 1) * ageBiologicalTicks(p));

    private bool RoughlyEquallyDistributed(List<Pawn> masters)
    {
        if (TriggerPawnKind.pawnKind == null)
        {
            return true;
        }

        var followerCounts = masters.Select(p =>
            p.GetFollowers(TriggerPawnKind.pawnKind).EnumerableCount()
        );
        return IsRoughlyEquallyDistributed(followerCounts);
    }

    internal static bool IsRoughlyEquallyDistributed(IEnumerable<int> followerCounts)
    {
        var counts = followerCounts.ToArray();
        return counts.Max() - counts.Min() <= 1;
    }

    // Positive means excess (cull more), negative means deficit (stop culling some
    // already-marked animals).
    internal static int CalculateCullingTargetDifference(
        int animalCount,
        int alreadyCulling,
        int target
    ) => animalCount - alreadyCulling - target;

    /// <summary>
    /// Whether another animal of an age/sex group should be culled, given how many are left
    /// once the ones already being culled are gone (<paramref name="remaining"/>) and the meat
    /// counted so far.
    /// </summary>
    internal static bool ShouldCullAnother(
        int remaining,
        int target,
        int minimum,
        LivestockMeatMode meatMode,
        int meatCount,
        int meatTarget
    )
    {
        var lowOnMeat = meatCount < meatTarget;
        return meatMode switch
        {
            LivestockMeatMode.OnlyWhenLowOnMeat => remaining > target && lowOnMeat,
            LivestockMeatMode.AlsoSlaughterForMeat => remaining > target
                || (remaining > minimum && lowOnMeat),
            LivestockMeatMode.Off => remaining > target,
            _ => throw new NotImplementedException($"{meatMode} not handled"),
        };
    }

    /// <summary>
    /// Picks the animals of one age/sex group to cull from <paramref name="candidates"/>, in
    /// order, while <see cref="ShouldCullAnother"/> holds. Each pick adds its
    /// <paramref name="meatYield"/> to the meat count (not read with
    /// <see cref="LivestockMeatMode.Off"/>).
    /// </summary>
    /// <returns>
    /// The picks, each with the group's count after it (counting down from
    /// <paramref name="animalCount"/>), and the meat count after all of them.
    /// </returns>
    internal static (List<(T Item, int CountAfter)> Culls, int MeatCount) PlanCulls<T>(
        IEnumerable<T> candidates,
        int animalCount,
        int alreadyCulling,
        int target,
        int minimum,
        LivestockMeatMode meatMode,
        int meatCount,
        int meatTarget,
        Func<T, int> meatYield
    )
    {
        List<(T Item, int CountAfter)> culls = [];
        var remaining = animalCount - alreadyCulling;
        foreach (var candidate in candidates)
        {
            if (!ShouldCullAnother(remaining, target, minimum, meatMode, meatCount, meatTarget))
            {
                break;
            }
            remaining--;
            if (meatMode != LivestockMeatMode.Off)
            {
                meatCount += meatYield(candidate);
            }
            culls.Add((candidate, animalCount - culls.Count - 1));
        }
        return (culls, meatCount);
    }

    /// <summary>
    /// The count of an age/sex group below which culling already under way is stopped: its
    /// minimum while <see cref="LivestockMeatMode.AlsoSlaughterForMeat"/> is short of meat
    /// without counting the animals already marked for slaughter, its target otherwise.
    /// </summary>
    internal static int CullingStopBound(
        int target,
        int minimum,
        LivestockMeatMode meatMode,
        bool storedMeatBelowTarget
    ) =>
        meatMode == LivestockMeatMode.AlsoSlaughterForMeat && storedMeatBelowTarget
            ? Math.Min(target, minimum)
            : target;

    // Positive means we need to tame more animals to reach the target.
    internal static int CalculateTamingTargetDifference(
        int target,
        int animalCount,
        int alreadyTaming
    ) => target - animalCount - alreadyTaming;

    internal static bool IsEligibleForCulling(
        bool alreadyCulling,
        bool alreadyCulled,
        bool cullTrained,
        bool isTrained,
        bool cullPregnant,
        bool isPregnant,
        bool cullBonded,
        bool isBonded,
        bool avoidMilkable,
        float milkFullness,
        float milkThreshold,
        bool avoidShearable,
        float woolFullness,
        float woolThreshold,
        bool avoidNamed,
        bool isNamed
    ) =>
        !alreadyCulling
        && !alreadyCulled
        && (cullTrained || !isTrained)
        && (cullPregnant || !isPregnant)
        && (cullBonded || !isBonded)
        && (!avoidMilkable || milkFullness < milkThreshold)
        && (!avoidShearable || woolFullness < woolThreshold)
        && (!avoidNamed || !isNamed);

    /// <summary>
    /// Decides which up to <paramref name="count"/> animals currently designated with
    /// <paramref name="def"/> for <paramref name="ageSex"/> would be picked by
    /// <see cref="RemoveDesignationOn"/>, without touching the game. Picks from the end of the
    /// tracked list first (last-in-first-out).
    /// </summary>
    private List<Pawn> PeekDesignationsToRemove(DesignationDef def, AgeAndSex ageSex, int count)
    {
        using var _disposeDesignations = new DoOnDispose(_tmpDesignations.Clear);
        DesignationsOfOn(def, ageSex, _tmpDesignations);

        return [.. TakeLastReversed(_tmpDesignations, count, d => (Pawn)d.target.Thing)];
    }

    /// <summary>
    /// Returns up to <paramref name="count"/> items from the end of <paramref name="items"/>,
    /// most-recently-added first (i.e. <c>items[^1]</c>, then <c>items[^2]</c>, ...). Kept generic and side-effect-free so the selection order is
    /// unit-testable without live <see cref="Designation"/>/<see cref="Pawn"/> objects.
    /// </summary>
    internal static List<TResult> TakeLastReversed<TItem, TResult>(
        IReadOnlyList<TItem> items,
        int count,
        Func<TItem, TResult> selector
    )
    {
        List<TResult> result = new(Math.Min(count, items.Count));
        for (var i = items.Count - 1; i >= 0 && result.Count < count; i--)
        {
            result.Add(selector(items[i]));
        }
        return result;
    }

    /// <summary>
    /// Removes the <paramref name="def"/> designation on <paramref name="animal"/>, both from
    /// the game and from this job's own tracking list. Does nothing and returns false if the
    /// designation is already gone by the time this runs (e.g. the animal died between gather and
    /// execute).
    /// </summary>
    private bool RemoveDesignationOn(Pawn animal, DesignationDef def)
    {
        var designation = Manager.map.designationManager.DesignationOn(animal, def);
        if (designation == null)
        {
            return false;
        }
        _ = _designations.Remove(designation);
        designation.Delete();
        return true;
    }

    internal sealed class TrainingTracker : IExposable
    {
        public DefMap<TrainableDef, bool> TrainingTargets = new();
        public bool TrainYoung;
        public bool UnassignTraining;
        public bool LimitAnimals;
        public int AnimalLimit = 3;
        public TrainingPriority Priority;
        public bool PrioritizeNamed;
        public bool PrioritizeBonded;
        public bool IgnoreNearingEndOfLife;
        public float EndOfLifeThreshold = 0.8f;

        /// <summary>The names of the enabled targets left out on load because they aren't loaded.</summary>
        public IReadOnlyList<string> MissingTargets { get; private set; } = [];

        public bool AnyEnabled
        {
            get
            {
                foreach (var def in TrainableDefs)
                {
                    if (TrainingTargets[def])
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public int Count => TrainingTargets.Count;

        public static List<TrainableDef> TrainableDefs =>
            DefDatabase<TrainableDef>.AllDefsListForReading;

        public bool this[TrainableDef index]
        {
            get => TrainingTargets[index];
            set => SetWantedRecursive(index, value);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref TrainYoung, "trainYoung");
            Scribe_Values.Look(ref UnassignTraining, "unassignTraining");
            Scribe_Values.Look(ref LimitAnimals, "limitAnimals");
            Scribe_Values.Look(ref AnimalLimit, "animalLimit", 3);
            Scribe_Values.Look(ref Priority, "priority");
            Scribe_Values.Look(ref PrioritizeNamed, "prioritizeNamed");
            Scribe_Values.Look(ref PrioritizeBonded, "prioritizeBonded");
            Scribe_Values.Look(ref IgnoreNearingEndOfLife, "ignoreNearingEndOfLife");
            Scribe_Values.Look(ref EndOfLifeThreshold, "endOfLifeThreshold", 0.8f);
            ExposeTrainingTargets();
        }

        /// <summary>
        /// Saves the enabled targets by def name, since a <see cref="DefMap{D, V}"/> saves its
        /// values by position, which differs between games with different mods.
        /// </summary>
        private void ExposeTrainingTargets()
        {
            List<TrainableDef>? enabledTargets =
                Scribe.mode == LoadSaveMode.Saving
                    ? [.. TrainableDefs.Where(def => TrainingTargets[def])]
                    : null;
            ScribeMissingUtility.LookLoadedDefs(
                ref enabledTargets!,
                "enabledTargets",
                missing => MissingTargets = missing
            );

            if (Scribe.mode != LoadSaveMode.LoadingVars)
            {
                return;
            }

            if (enabledTargets == null)
            {
                // Saves from 0.28.0 and earlier have the targets by position.
                Scribe_Deep.Look(ref TrainingTargets, "trainingTargets");
                TrainingTargets ??= new();
                return;
            }

            TrainingTargets = new();
            foreach (var def in enabledTargets)
            {
                TrainingTargets[def] = true;
            }
        }

        private void SetWantedRecursive(TrainableDef td, bool wanted)
        {
            // cop out if nothing changed
            if (TrainingTargets[td] == wanted)
            {
                return;
            }

            // make changes
            TrainingTargets[td] = wanted;
            if (wanted)
            {
                SoundDefOf.Checkbox_TurnedOn.PlayOneShotOnCamera();
                if (td.prerequisites != null)
                {
                    foreach (var trainable in td.prerequisites)
                    {
                        SetWantedRecursive(trainable, true);
                    }
                }
            }
            else
            {
                SoundDefOf.Checkbox_TurnedOff.PlayOneShotOnCamera();
                var enumerable =
                    from t in DefDatabase<TrainableDef>.AllDefsListForReading
                    where t.prerequisites != null && t.prerequisites.Contains(td)
                    select t;
                foreach (var current in enumerable)
                {
                    SetWantedRecursive(current, false);
                }
            }
        }
    }

    protected override void Notify_AreaRemoved(Area area)
    {
        if (MilkArea == area)
        {
            MilkArea = null;
        }
        if (ShearArea == area)
        {
            ShearArea = null;
        }
        if (CullingArea == area)
        {
            CullingArea = null;
        }
        if (TameArea == area)
        {
            TameArea = null;
        }
        if (TrainingArea == area)
        {
            TrainingArea = null;
        }
        if (TrainedArea == area)
        {
            TrainedArea = null;
        }
        for (var i = 0; i < RestrictArea.Length; i++)
        {
            if (RestrictArea[i] == area)
            {
                RestrictArea[i] = null;
            }
        }
    }
}
