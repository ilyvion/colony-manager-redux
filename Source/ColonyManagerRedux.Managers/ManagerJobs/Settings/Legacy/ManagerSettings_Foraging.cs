// ManagerSettings_Foraging.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Not referenced by any <see cref="ManagerDef.managerSettingsClass"/> any more; kept only so
/// Scribe can still deserialize this type by name out of a save written before default job
/// values moved to <see cref="ManagerDefaultSettings_Foraging"/>, for
/// <see cref="ManagerDefaultSettings_Foraging.MigrateFrom"/> to read from.
/// </summary>
[HotSwappable]
internal sealed class ManagerSettings_Foraging : ManagerSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public bool DefaultForceFullyMature;

    public override void DoTabContents(Rect rect) { }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);
        Scribe_Values.Look(ref DefaultForceFullyMature, "defaultForceFullyMature", false);
    }
}
