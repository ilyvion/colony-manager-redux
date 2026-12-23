// ManagerDefaultSettings_Forestry.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Forestry : ManagerDefaultSettings
{
    public bool DefaultSyncFilterAndAllowed = true;
    public ManagerJob_Forestry.ForestryJobType DefaultForestryJobType = ManagerJob_Forestry
        .ForestryJobType
        .Logging;
    public bool DefaultAllowSaplings;

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Forestry.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawJobType,
            LanguageData.Forestry.ManagerSettings.DefaultJobType
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawSyncFilterAndAllowed,
            LanguageData.ManagerSettings.DefaultThresholdSettings
        );
        Widgets_Section.Section(ref position, width, DrawAllowSaplings);
        DoCompDefaultSettings(ref position, width);
        Widgets_Section.EndSectionColumn("Forestry.Settings", position);
    }

    public float DrawSyncFilterAndAllowed(Vector2 pos, float width)
    {
        var targetHeight = DrawTargetOverride(pos, width);
        pos.y += targetHeight;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        Utilities.DrawToggle(
            rowRect,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Forestry.SyncFilterAndAllowed.Tip,
            ref DefaultSyncFilterAndAllowed
        );

        return targetHeight + ListEntryHeight;
    }

    public float DrawJobType(Vector2 pos, float width)
    {
        // type of job;
        // clear clear area | logging
        var types = Enum.GetValues<ManagerJob_Forestry.ForestryJobType>();

        var cellWidth = width / types.Length;

        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var type in types)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Forestry.JobType.Of(type),
                LanguageData.Forestry.JobType.Tip(type),
                DefaultForestryJobType == type,
                () => DefaultForestryJobType = type,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        return ListEntryHeight;
    }

    public float DrawAllowSaplings(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        // NOTE: AllowSaplings logic is the reverse from the label that is shown to the user.
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Forestry.AllowSaplings.Self,
            LanguageData.Forestry.AllowSaplings.Tip,
            !DefaultAllowSaplings,
            () => DefaultAllowSaplings = false,
            () => DefaultAllowSaplings = true
        );
        return ListEntryHeight;
    }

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

    public override bool MigrateFrom(ManagerSettings legacy)
    {
        if (legacy is not ManagerSettings_Forestry old)
        {
            return false;
        }

        DefaultSyncFilterAndAllowed = old.DefaultSyncFilterAndAllowed;
        DefaultForestryJobType = old.DefaultForestryJobType;
        DefaultAllowSaplings = old.DefaultAllowSaplings;
        return true;
    }
}
