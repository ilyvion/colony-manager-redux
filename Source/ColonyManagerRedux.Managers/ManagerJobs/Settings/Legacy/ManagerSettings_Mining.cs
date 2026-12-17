// ManagerSettings_Mining.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using Task = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Not referenced by any <see cref="ManagerDef.managerSettingsClass"/> any more; kept only so
/// Scribe can still deserialize this type by name out of a save written before default job
/// values moved to <see cref="ManagerDefaultSettings_Mining"/>, for
/// <see cref="ManagerDefaultSettings_Mining.MigrateFrom"/> to read from.
/// </summary>
[HotSwappable]
internal sealed class ManagerSettings_Mining : ManagerSettings
{
    public bool DefaultSyncFilterAndAllowed = true;

    public bool DefaultDeconstructBuildings;
    public bool DefaultDeconstructAncientDangerWhenFogged;

    public bool DefaultAllowMining = true;
    public bool DefaultTakeOwnershipOfMiningJobs;
    public bool DefaultControlDeepDrills;

    public bool DefaultHaulMapChunks = true;
    public bool DefaultHaulMinedChunks = true;

    public bool DefaultMineThickRoofs = true;
    public bool DefaultCheckRoofSupport = true;
    public bool DefaultCheckRoofSupportAdvanced;
    public bool DefaultCheckRoomDivision = true;

    public List<Task> DefaultTaskPriorityOrder =
    [
        Task.HaulChunks,
        Task.DeconstructBuildings,
        Task.Mine,
    ];

    public override void DoTabContents(Rect rect) { }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);

        Scribe_Values.Look(ref DefaultDeconstructBuildings, "defaultDeconstructBuildings", false);
        Scribe_Values.Look(
            ref DefaultDeconstructAncientDangerWhenFogged,
            "defaultDeconstructAncientDangerWhenFogged",
            false
        );

        Scribe_Values.Look(
            ref DefaultTakeOwnershipOfMiningJobs,
            "defaultTakeOwnershipOfMiningJobs",
            false
        );
        Scribe_Values.Look(ref DefaultHaulMapChunks, "defaultHaulMapChunks", true);
        Scribe_Values.Look(ref DefaultHaulMinedChunks, "defaultHaulMinedChunks", true);
        Scribe_Values.Look(ref DefaultControlDeepDrills, "defaultControlDeepDrills", false);

        Scribe_Values.Look(ref DefaultMineThickRoofs, "defaultMineThickRoofs", true);
        Scribe_Values.Look(ref DefaultCheckRoofSupport, "defaultCheckRoofSupport", true);
        Scribe_Values.Look(
            ref DefaultCheckRoofSupportAdvanced,
            "defaultCheckRoofSupportAdvanced",
            false
        );
        Scribe_Values.Look(ref DefaultCheckRoomDivision, "defaultCheckRoomDivision", true);
        Scribe_Collections.Look(
            ref DefaultTaskPriorityOrder,
            "defaultTaskPriorityOrder",
            LookMode.Value
        );

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            DefaultTaskPriorityOrder = Utilities_Mining.EnsureAllEnumValuesPresent(
                DefaultTaskPriorityOrder,
                [.. Enum.GetValues<Task>()]
            );
        }
    }
}
