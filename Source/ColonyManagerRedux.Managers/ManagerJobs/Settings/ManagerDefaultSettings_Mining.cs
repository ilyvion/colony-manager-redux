// ManagerDefaultSettings_Mining.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;
using Task = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Mining : ManagerDefaultSettings
{
    public bool DefaultSyncFilterAndAllowed = true;

    public bool DefaultDeconstructBuildings;
    public bool DefaultDeconstructAncientDangerWhenFogged;

    public bool DefaultAllowMining = true;
    public bool DefaultTakeOwnershipOfMiningJobs;
    public bool DefaultControlDeepDrills;

    public bool DefaultCountChunkProducts = true;
    public bool DefaultHaulMapChunks = true;
    public bool DefaultHaulMinedChunks = true;

    public bool DefaultMineThickRoofs = true;
    public bool DefaultCheckRoofSupport = true;
    public bool DefaultCheckRoofSupportAdvanced;
    public bool DefaultCheckRoomDivision = true;

    public List<Task> DefaultTaskPriorityOrder = NewDefaultTaskPriorityOrder();

    private static List<Task> NewDefaultTaskPriorityOrder() =>
        [Task.HaulChunks, Task.DeconstructBuildings, Task.Mine];

    public override void DoTabContents(Rect rect)
    {
        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Mining.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawSyncFilterAndAllowed,
            LanguageData.ManagerSettings.DefaultThresholdSettings
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTaskPriorityOrder,
            LanguageData.ManagerSettings.DefaultTaskPriorityOrder
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawMining,
            LanguageData.Mining.ManagerSettings.DefaultMining
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawHaulChunks,
            LanguageData.Mining.ManagerSettings.DefaultChunks
        );
        Widgets_Section.Section(ref position, width, DrawDeconstructBuildings);
        Widgets_Section.Section(
            ref position,
            width,
            DrawRoofRoomChecks,
            LanguageData.Mining.ManagerSettings.DefaultHealthAndSafety
        );
        DoCompDefaultSettings(ref position, width);
        Widgets_Section.EndSectionColumn("Mining.Settings", position);
    }

    public float DrawSyncFilterAndAllowed(Vector2 pos, float width)
    {
        var targetHeight = DrawTargetOverride(pos, width);
        pos.y += targetHeight;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        Utilities.DrawToggle(
            rowRect,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Mining.SyncFilterAndAllowed.Tip,
            ref DefaultSyncFilterAndAllowed
        );

        return targetHeight + ListEntryHeight;
    }

    public float DrawTaskPriorityOrder(Vector2 pos, float width) =>
        ManagerTab_Mining.DrawTaskPriorityOrder(DefaultTaskPriorityOrder, pos, width);

    public float DrawMining(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.AllowMining.Self,
            LanguageData.Mining.AllowMining.Tip,
            ref DefaultAllowMining
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.TakeOwnershipOfMiningJobs.Self,
            LanguageData.Mining.TakeOwnershipOfMiningJobs.Tip,
            ref DefaultTakeOwnershipOfMiningJobs
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.ControlDeepDrills.Self,
            LanguageData.Mining.ControlDeepDrills.Tip,
            ref DefaultControlDeepDrills
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawHaulChunks(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CountChunkProducts.Self,
            LanguageData.Mining.CountChunkProducts.Tip,
            ref DefaultCountChunkProducts
        );

        rowRect.y += ListEntryHeight;
        ManagerTab_Mining.DrawHaulChunksToggle(
            rowRect,
            DefaultCountChunkProducts,
            LanguageData.Keys.Mining.HaulMapChunks.Self,
            ref DefaultHaulMapChunks
        );

        rowRect.y += ListEntryHeight;
        ManagerTab_Mining.DrawHaulChunksToggle(
            rowRect,
            DefaultCountChunkProducts,
            LanguageData.Keys.Mining.HaulMinedChunks.Self,
            ref DefaultHaulMinedChunks
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawDeconstructBuildings(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.DeconstructBuildings.Self,
            LanguageData.Mining.DeconstructBuildings.Tip,
            ref DefaultDeconstructBuildings
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.DeconstructAncientDangerWhenFogged.Self,
            LanguageData.Mining.DeconstructAncientDangerWhenFogged.Tip,
            ref DefaultDeconstructAncientDangerWhenFogged
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawRoofRoomChecks(Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.MineThickRoofs.Self,
            LanguageData.Mining.MineThickRoofs.Tip,
            ref DefaultMineThickRoofs
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CheckRoofSupport.Self,
            LanguageData.Mining.CheckRoofSupport.Tip,
            ref DefaultCheckRoofSupport
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CheckRoofSupportAdvanced.Self,
            LanguageData.Mining.CheckRoofSupportAdvanced.Tip,
            ref DefaultCheckRoofSupportAdvanced,
            true
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CheckRoomDivision.Self,
            LanguageData.Mining.CheckRoomDivision.Tip,
            ref DefaultCheckRoomDivision,
            true
        );

        return rowRect.yMax - pos.y;
    }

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

        Scribe_Values.Look(ref DefaultAllowMining, "defaultAllowMining", true);
        Scribe_Values.Look(
            ref DefaultTakeOwnershipOfMiningJobs,
            "defaultTakeOwnershipOfMiningJobs",
            false
        );
        Scribe_Values.Look(ref DefaultCountChunkProducts, "defaultCountChunkProducts", true);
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
                DefaultTaskPriorityOrder ?? NewDefaultTaskPriorityOrder(),
                [.. Enum.GetValues<Task>()]
            );
        }
    }

    public override bool MigrateFrom(ManagerSettings legacy)
    {
        if (legacy is not ManagerSettings_Mining old)
        {
            return false;
        }

        DefaultSyncFilterAndAllowed = old.DefaultSyncFilterAndAllowed;
        DefaultDeconstructBuildings = old.DefaultDeconstructBuildings;
        DefaultDeconstructAncientDangerWhenFogged = old.DefaultDeconstructAncientDangerWhenFogged;
        DefaultAllowMining = old.DefaultAllowMining;
        DefaultTakeOwnershipOfMiningJobs = old.DefaultTakeOwnershipOfMiningJobs;
        DefaultControlDeepDrills = old.DefaultControlDeepDrills;
        DefaultHaulMapChunks = old.DefaultHaulMapChunks;
        DefaultHaulMinedChunks = old.DefaultHaulMinedChunks;
        DefaultMineThickRoofs = old.DefaultMineThickRoofs;
        DefaultCheckRoofSupport = old.DefaultCheckRoofSupport;
        DefaultCheckRoofSupportAdvanced = old.DefaultCheckRoofSupportAdvanced;
        DefaultCheckRoomDivision = old.DefaultCheckRoomDivision;
        DefaultTaskPriorityOrder = Utilities_Mining.EnsureAllEnumValuesPresent(
            [.. old.DefaultTaskPriorityOrder],
            [.. Enum.GetValues<Task>()]
        );
        return true;
    }
}
