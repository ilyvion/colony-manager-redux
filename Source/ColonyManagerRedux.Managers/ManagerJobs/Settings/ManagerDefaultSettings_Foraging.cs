// ManagerDefaultSettings_Foraging.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Foraging : ManagerDefaultSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public bool DefaultForceFullyMature;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Foraging.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawSyncFilterAndAllowed,
            LanguageData.ManagerSettings.DefaultThresholdSettings
        );
        Widgets_Section.Section(ref position, width, DrawForceFullyMature);
        DoCompDefaultSettings(ref position, width);
        Widgets_Section.EndSectionColumn("Foraging.Settings", position);
    }

    public float DrawSyncFilterAndAllowed(Vector2 pos, float width)
    {
        var targetHeight = DrawTargetOverride(pos, width);
        pos.y += targetHeight;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        Utilities.DrawToggle(
            rowRect,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Foraging.SyncFilterAndAllowed.Tip,
            ref DefaultSyncFilterAndAllowed
        );

        return targetHeight + ListEntryHeight;
    }

    public float DrawForceFullyMature(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Foraging.ForceFullyMature.Self,
            LanguageData.Foraging.ForceFullyMature.Tip,
            ref DefaultForceFullyMature
        );

        return ListEntryHeight;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref DefaultSyncFilterAndAllowed, "defaultSyncFilterAndAllowed", true);
        Scribe_Values.Look(ref DefaultForceFullyMature, "defaultForceFullyMature", false);
    }

    public override bool MigrateFrom(ManagerSettings legacy)
    {
        if (legacy is not ManagerSettings_Foraging old)
        {
            return false;
        }

        DefaultSyncFilterAndAllowed = old.DefaultSyncFilterAndAllowed;
        DefaultForceFullyMature = old.DefaultForceFullyMature;
        return true;
    }
}
