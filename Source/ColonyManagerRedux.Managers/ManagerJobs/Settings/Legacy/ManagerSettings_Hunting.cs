// ManagerSettings_Hunting.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Not referenced by any <see cref="ManagerDef.managerSettingsClass"/> any more; kept only so
/// Scribe can still deserialize this type by name out of a save written before default job
/// values moved to <see cref="ManagerDefaultSettings_Hunting"/>, for
/// <see cref="ManagerDefaultSettings_Hunting.MigrateFrom"/> to read from.
/// </summary>
[HotSwappable]
internal sealed class ManagerSettings_Hunting : ManagerSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public ManagerJob_Hunting.HuntingTargetResource DefaultTargetResource = ManagerJob_Hunting
        .HuntingTargetResource
        .Meat;
    public bool DefaultAllowHumanLikeMeat;
    public bool DefaultAllowInsectMeat;
    public bool DefaultAllowTwistedMeat;
    public bool DefaultUnforbidCorpses = true;
    public bool DefaultUnforbidAllCorpses = true;
    public bool DefaultUnforbidHumanCorpses;

    public override void DoTabContents(Rect rect) { }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);
        Scribe_Values.Look(
            ref DefaultTargetResource,
            "defaultTargetResource",
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );
        Scribe_Values.Look(ref DefaultAllowHumanLikeMeat, "defaultAllowHumanLikeMeat", false);
        Scribe_Values.Look(ref DefaultAllowInsectMeat, "defaultAllowInsectMeat", false);
        Scribe_Values.Look(ref DefaultAllowTwistedMeat, "defaultAllowTwistedMeat", false);
        Scribe_Values.Look(ref DefaultUnforbidCorpses, "defaultUnforbidCorpses", true);
        Scribe_Values.Look(ref DefaultUnforbidAllCorpses, "defaultUnforbidAllCorpses", true);
        Scribe_Values.Look(ref DefaultUnforbidHumanCorpses, "defaultUnforbidHumanCorpses", false);
    }
}
