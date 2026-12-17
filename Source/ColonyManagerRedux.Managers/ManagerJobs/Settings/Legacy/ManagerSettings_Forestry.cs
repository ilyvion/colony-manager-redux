// ManagerSettings_Forestry.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Not referenced by any <see cref="ManagerDef.managerSettingsClass"/> any more; kept only so
/// Scribe can still deserialize this type by name out of a save written before default job
/// values moved to <see cref="ManagerDefaultSettings_Forestry"/>, for
/// <see cref="ManagerDefaultSettings_Forestry.MigrateFrom"/> to read from.
/// </summary>
[HotSwappable]
internal sealed class ManagerSettings_Forestry : ManagerSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public ManagerJob_Forestry.ForestryJobType DefaultForestryJobType = ManagerJob_Forestry
        .ForestryJobType
        .Logging;
    public bool DefaultAllowSaplings;

    public override void DoTabContents(Rect rect) { }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);
        Scribe_Values.Look(
            ref DefaultForestryJobType,
            "defaultForestryJobType",
            ManagerJob_Forestry.ForestryJobType.Logging
        );
        Scribe_Values.Look(ref DefaultAllowSaplings, "defaultAllowSaplings", false);
    }
}
