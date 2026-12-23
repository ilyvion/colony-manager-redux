// ManagerSettings_Livestock.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using static ColonyManagerRedux.Managers.ManagerJob_Livestock;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class LegacyPawnKindSettings_Livestock : IExposable
{
    private PawnKindDef? _def;

    public int[] DefaultCountTargets = [.. Utilities_Livestock.AgeSexArray.Select(_ => 5)];

    public bool DefaultTryTameMore;
    public bool DefaultTamePastTargets;

    public LivestockCullingStrategy DefaultCullingStrategy = LivestockCullingStrategy.Butcher;
    public bool DefaultCullTrained;
    public bool DefaultCullPregnant;
    public bool DefaultCullBonded;
    public bool DefaultAvoidCullingMilkable;
    public float DefaultAvoidCullingMilkableThreshold = 0.7f;
    public bool DefaultAvoidCullingShearable;
    public float DefaultAvoidCullingShearableThreshold = 0.7f;
    public bool DefaultAvoidCullingNamed;

    public bool DefaultUnassignTraining;
    public bool DefaultTrainYoung;

    public MasterMode DefaultMasterMode = MasterMode.Manual;
    public bool DefaultRespectBonds = true;
    public bool DefaultSetFollow = true;
    public bool DefaultFollowDrafted = true;
    public bool DefaultFollowFieldwork = true;
    public bool DefaultFollowTraining;
    public MasterMode DefaultTrainerMode = MasterMode.Manual;

    public HashSet<TrainableDef> EnabledTrainingTargets = [];
    internal readonly MissingDefEntries MissingTrainingTargets = new();

    public LegacyPawnKindSettings_Livestock() { }

    public LegacyPawnKindSettings_Livestock(
        PawnKindDef pawnKindDef,
        LegacyPawnKindSettings_Livestock copyFrom
    )
        : this()
    {
        _def = pawnKindDef;
        Array.Copy(copyFrom.DefaultCountTargets, DefaultCountTargets, DefaultCountTargets.Length);
        DefaultTryTameMore = copyFrom.DefaultTryTameMore;
        DefaultTamePastTargets = copyFrom.DefaultTamePastTargets;
        DefaultCullingStrategy = copyFrom.DefaultCullingStrategy;
        DefaultCullTrained = copyFrom.DefaultCullTrained;
        DefaultCullPregnant = copyFrom.DefaultCullPregnant;
        DefaultCullBonded = copyFrom.DefaultCullBonded;
        DefaultAvoidCullingMilkable = copyFrom.DefaultAvoidCullingMilkable;
        DefaultAvoidCullingMilkableThreshold = copyFrom.DefaultAvoidCullingMilkableThreshold;
        DefaultAvoidCullingShearable = copyFrom.DefaultAvoidCullingShearable;
        DefaultAvoidCullingShearableThreshold = copyFrom.DefaultAvoidCullingShearableThreshold;
        DefaultAvoidCullingNamed = copyFrom.DefaultAvoidCullingNamed;
        DefaultUnassignTraining = copyFrom.DefaultUnassignTraining;
        DefaultTrainYoung = copyFrom.DefaultTrainYoung;
        DefaultMasterMode = copyFrom.DefaultMasterMode;
        DefaultRespectBonds = copyFrom.DefaultRespectBonds;
        DefaultSetFollow = copyFrom.DefaultSetFollow;
        DefaultFollowDrafted = copyFrom.DefaultFollowDrafted;
        DefaultFollowFieldwork = copyFrom.DefaultFollowFieldwork;
        DefaultFollowTraining = copyFrom.DefaultFollowTraining;
        DefaultTrainerMode = copyFrom.DefaultTrainerMode;

        EnabledTrainingTargets = [.. copyFrom.EnabledTrainingTargets];
        MissingTrainingTargets.CopyFrom(copyFrom.MissingTrainingTargets);
    }

    public void ExposeData()
    {
        Scribe_Defs.Look(ref _def, "def");

        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            Scribe_Values.Look(
                ref DefaultCountTargets[(int)ageAndSex],
                $"{ageAndSex.ToString().UncapitalizeFirst()}DefaultTargetCount",
                5
            );
        }

        Scribe_Values.Look(ref DefaultTryTameMore, "defaultTryTameMore", false);
        Scribe_Values.Look(ref DefaultTamePastTargets, "defaultTamePastTargets", false);

        Scribe_Values.Look(
            ref DefaultCullingStrategy,
            "cullingStrategy",
            LivestockCullingStrategy.Butcher
        );
        ForwardCompatibleButcherExcess();
        Scribe_Values.Look(ref DefaultCullTrained, "defaultButcherTrained", false);
        Scribe_Values.Look(ref DefaultCullPregnant, "defaultButcherPregnant", false);
        Scribe_Values.Look(ref DefaultCullBonded, "defaultButcherBonded", false);
        Scribe_Values.Look(ref DefaultAvoidCullingMilkable, "defaultAvoidCullingMilkable", false);
        Scribe_Values.Look(
            ref DefaultAvoidCullingMilkableThreshold,
            "defaultAvoidCullingMilkableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref DefaultAvoidCullingShearable, "defaultAvoidCullingShearable", false);
        Scribe_Values.Look(
            ref DefaultAvoidCullingShearableThreshold,
            "defaultAvoidCullingShearableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref DefaultAvoidCullingNamed, "defaultAvoidCullingNamed", false);

        MissingTrainingTargets.LookSettings(ref EnabledTrainingTargets, "enabledTrainingTargets");
        Scribe_Values.Look(ref DefaultUnassignTraining, "defaultUnassignTraining", false);
        Scribe_Values.Look(ref DefaultTrainYoung, "defaultTrainYoung", false);

        Scribe_Values.Look(ref DefaultMasterMode, "defaultMasterMode", MasterMode.Manual);
        Scribe_Values.Look(ref DefaultRespectBonds, "defaultRespectBonds", true);
        Scribe_Values.Look(ref DefaultSetFollow, "defaultSetFollow", true);
        Scribe_Values.Look(ref DefaultFollowDrafted, "defaultFollowDrafted", true);
        Scribe_Values.Look(ref DefaultFollowFieldwork, "defaultFollowFieldwork", true);
        Scribe_Values.Look(ref DefaultFollowTraining, "defaultFollowTraining", false);
        Scribe_Values.Look(ref DefaultTrainerMode, "defaultTrainerMode", MasterMode.Manual);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            EnabledTrainingTargets ??= [];
        }
    }

    private bool? _oldDefaultCullExcessValue;

    private string MigrationTarget =>
        _def is null ? "animals without an override" : $"pawn kind '{_def.defName}'";

    private void ForwardCompatibleButcherExcess()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (Scribe.EnterNode("defaultButcherExcess"))
            {
                Scribe.ExitNode();
                var oldDefaultCullExcess = false;
                Scribe_Values.Look(ref oldDefaultCullExcess, "defaultButcherExcess");
                _oldDefaultCullExcessValue = oldDefaultCullExcess;

                ColonyManagerReduxMod.Instance.LogMessage(
                    "Detected old 'defaultButcherExcess' value while loading livestock default "
                        + $"settings for {MigrationTarget}. "
                        + "This setting has been replaced with a more flexible 'culling strategy' setting. "
                        + $"The old value was '{oldDefaultCullExcess}'. "
                        + "If it was 'false', culling strategy has been set to 'None'. "
                        + "If it was 'true', culling strategy didn't change."
                );
            }
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && _oldDefaultCullExcessValue.HasValue)
        {
            if (!_oldDefaultCullExcessValue.Value)
            {
                DefaultCullingStrategy = LivestockCullingStrategy.None;
            }
            _oldDefaultCullExcessValue = null;
        }
    }
}

/// <summary>
/// Not referenced by any <see cref="ManagerDef.managerSettingsClass"/> any more; kept only so
/// Scribe can still deserialize this type (and its nested
/// <see cref="LegacyPawnKindSettings_Livestock"/>) by name out of a save written before default
/// job values moved to <see cref="ManagerDefaultSettings_Livestock"/>, for
/// <see cref="ManagerDefaultSettings_Livestock.MigrateFrom"/> to read from.
/// </summary>
[HotSwappable]
internal sealed class ManagerSettings_Livestock : ManagerSettings
{
    // internal (not private): read by ManagerDefaultSettings_Livestock.MigrateFrom
    internal LegacyPawnKindSettings_Livestock defaults = new();
    internal Dictionary<PawnKindDef, LegacyPawnKindSettings_Livestock> overrides = [];
    internal readonly MissingDefEntries MissingOverrides = new();

    public override void DoTabContents(Rect rect) { }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Deep.Look(ref defaults, "default");
        MissingOverrides.LookSettings(ref overrides, "overrides", LookMode.Deep);
    }
}
