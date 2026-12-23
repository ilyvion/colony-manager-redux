// ManagerTab_Forestry.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;
using static ColonyManagerRedux.Managers.ManagerJob_Forestry;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerTab_Forestry(Manager manager)
    : ManagerTab<ManagerJob_Forestry>(manager)
{
    public sealed class DrawOverviewListEntryWorker
        : DrawOverviewListEntryWorker<ManagerJob_Forestry>
    {
        public override void ChangeDrawListEntryParameters(
            ManagerJob_Forestry job,
            ref DrawOverviewListEntryParameters parameters
        ) => parameters.ShowProgressbar = job.Type == ForestryJobType.Logging;

        public override void DrawOverviewListEntry(
            ManagerJob_Forestry job,
            ref Vector2 position,
            float width
        ) => throw new NotImplementedException();
    }

    public ManagerJob_Forestry SelectedForestryJob => SelectedJob!;

    public static string GetTreeTooltip(ThingDef tree) => ManagerTab_Foraging.GetPlantTooltip(tree);

    private const string ForestOptions = "Forestry.Options";

    protected override void DoMainContent(Rect rect)
    {
        // layout: settings | trees
        // draw background
        Widgets.DrawMenuSection(rect);

        // rects
        var optionsColumnRect = new Rect(
            rect.xMin,
            rect.yMin,
            rect.width * 3 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var treesColumnRect = new Rect(
            optionsColumnRect.xMax,
            rect.yMin,
            rect.width * 2 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var buttonRect = new Rect(
            rect.xMax - ButtonSize.x,
            rect.yMax - ButtonSize.y,
            ButtonSize.x - Margin,
            ButtonSize.y - Margin
        );

        Widgets_Section.BeginSectionColumn(
            optionsColumnRect,
            ForestOptions,
            out var position,
            out var width
        );
        DrawSection(
            ForestOptions,
            "JobType",
            ref position,
            width,
            DrawJobType,
            LanguageData.Forestry.JobType.Self
        );

        if (SelectedForestryJob.Type == ForestryJobType.ClearArea)
        {
            DrawSection(
                ForestOptions,
                "ClearArea",
                ref position,
                width,
                DrawClearArea,
                LanguageData.Forestry.JobType.Of(ForestryJobType.ClearArea)
            );
        }

        if (SelectedForestryJob.Type == ForestryJobType.Logging)
        {
            DrawSection(
                ForestOptions,
                "Threshold",
                ref position,
                width,
                DrawThreshold,
                LanguageData.Threshold.Self
            );
            DrawSection(
                ForestOptions,
                "LoggingArea",
                ref position,
                width,
                DrawAreaRestriction,
                LanguageData.Forestry.LoggingArea
            );
            DrawSection(ForestOptions, "AllowSaplings", ref position, width, DrawAllowSaplings);
        }

        Widgets_Section.EndSectionColumn(ForestOptions, position);

        Widgets_Section.BeginSectionColumn(
            treesColumnRect,
            "Forestry.Trees",
            out position,
            out width
        );
        var (refresh, toggleLock) = Utilities_TargetList.DrawHeaderButtons(
            position,
            width,
            SelectedForestryJob.PlantsLockedToMap
        );
        if (refresh)
        {
            SelectedForestryJob.RefreshAllTrees();
        }
        if (toggleLock)
        {
            SelectedForestryJob.PlantsLockedToMap = !SelectedForestryJob.PlantsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawTreeShortcuts,
            LanguageData.Forestry.Trees.Self
        );
        Widgets_Section.Section(ref position, width, DrawTreeList);
        Widgets_Section.EndSectionColumn("Forestry.Trees", position);

        DrawManageDeleteButton(buttonRect);
    }

    public override void DrawLocalListEntry(
        ManagerJob job,
        ref Vector2 position,
        float width,
        DrawLocalListEntryParameters? parameters
    )
    {
        parameters = new()
        {
            ShowProgressbar = ((ManagerJob_Forestry)job).Type == ForestryJobType.Logging,
        };

        base.DrawLocalListEntry(job, ref position, width, parameters);
    }

    public override string GetSubLabel(ManagerJob job) =>
        ((ManagerJob_Forestry)job).Type switch
        {
            ForestryJobType.Logging => base.GetSubLabel(job),
            ForestryJobType.ClearArea => LanguageData
                .Forestry.Clear(string.Join(", ", job.Targets))
                .Resolve(),
            _ => throw new NotImplementedException(),
        };

    public float DrawAllowSaplings(ManagerJob_Forestry job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        // NOTE: AllowSaplings logic is the reverse from the label that is shown to the user.
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Forestry.AllowSaplings.Self,
            LanguageData.Forestry.AllowSaplings.Tip,
            !job.AllowSaplings,
            () => job.AllowSaplings = false,
            () => job.AllowSaplings = true
        );
        return ListEntryHeight;
    }

    public float DrawAreaRestriction(ManagerJob_Forestry job, Vector2 pos, float width) =>
        AreaAllowedGUI.DoAllowedAreaSelectorsWithInvert(
            ref pos,
            width,
            ref job.LoggingArea,
            ref job.InvertLoggingArea,
            AreaPurpose.Colonists,
            5,
            Manager
        );

    public float DrawClearArea(ManagerJob_Forestry job, Vector2 pos, float width)
    {
        var start = pos;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        AreaAllowedGUI.DoAllowedAreaSelectorsMC(
            rowRect,
            ref job.ClearAreas,
            AreaPurpose.Colonists,
            Manager
        );
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    public static float DrawEmpty(string label, Vector2 pos, float width)
    {
        var height = Mathf.Max(Text.CalcHeight(label, width), ListEntryHeight);
        var rowRect = new Rect(pos.x, pos.y, width, height);
        IlyvionWidgets.Label(rowRect, label, TextAnchor.MiddleLeft, color: Color.gray);
        return height;
    }

    public float DrawJobType(ManagerJob_Forestry job, Vector2 pos, float width)
    {
        // type of job;
        // clear clear area | logging
        var types = Enum.GetValues<ForestryJobType>();

        var cellWidth = width / types.Length;

        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var type in types)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Forestry.JobType.Of(type),
                LanguageData.Forestry.JobType.Tip(type),
                job.Type == type,
                () => job.Type = type,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        return ListEntryHeight;
    }

    public float DrawThreshold(ManagerJob_Forestry job, Vector2 pos, float width)
    {
        var start = pos;
        var currentCount = job.TriggerThreshold.CurrentCountLabel;
        _ = job.CachedCurrentDesignatedCount.DoUpdateIfNeeded();
        var designatedCount = job.CachedCurrentDesignatedCount.CountLabel();
        var targetLabel = job.TriggerThreshold.TargetLabel;
        var shortTargetLabel = job.TriggerThreshold.ShortTargetLabel;

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            LanguageData.Forestry.TargetCount(currentCount, designatedCount, targetLabel),
            LanguageData.Forestry.TargetCountTooltip(
                currentCount,
                designatedCount,
                shortTargetLabel
            ),
            job.Designations,
            delegate
            {
                job.Sync = Utilities.SyncDirection.FilterToAllowed;
            },
            job.DesignationLabel
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Forestry.SyncFilterAndAllowed.Tip,
            ref job.SyncFilterAndAllowed
        );
        Utilities.DrawReachabilityToggle(ref pos, width, ref job.ShouldCheckReachable);
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.PathBasedDistance.Self,
            LanguageData.Threshold.PathBasedDistance.Tip,
            ref job.UsePathBasedDistance,
            true
        );

        return pos.y - start.y;
    }

    public float DrawTreeList(Vector2 pos, float width)
    {
        var allowedTrees = SelectedForestryJob.AllowedTrees;

        return Utilities.DrawToggleDefList(
            pos,
            width,
            SelectedForestryJob.AllPlants,
            allowedTrees.Contains,
            (plantDef, allow) => SelectedForestryJob.SetTreeAllowed(plantDef, allow),
            plantDef => plantDef.LabelCap,
            plantDef => new TipSignal(() => GetTreeTooltip(plantDef), plantDef.GetHashCode()),
            (rect, plantDef) => Widgets.InfoCardButton(rect, plantDef),
            search: _treeSearch
        );
    }

    private readonly QuickSearchWidget _treeSearch = new();

    internal static bool IsTreeOfCategory(ThingDef plant, TreeCategory category) =>
        plant.plant?.treeCategory == category;

    // Anything that drops wood, or has the wood harvest tag.
    internal static bool IsWoodTree(ThingDef plant) =>
        plant.plant?.harvestTag == "Wood" || plant.plant?.harvestedThingDef == ThingDefOf.WoodLog;

    internal static bool IsFlammable(ThingDef plant) => plant.BaseFlammability > 0;

    internal static bool IsUgly(ThingDef plant) =>
        plant.statBases.GetStatValueFromList(StatDefOf.Beauty, 0) < 0;

    internal static bool ProvidesCover(ThingDef plant) =>
        plant.Fillage == FillCategory.Full
        || (plant.Fillage == FillCategory.Partial && plant.fillPercent > 0);

    internal static readonly ShortcutCategory<ThingDef>[] _treeShortcuts =
    [
        new(
            LanguageData.Keys.Forestry.Mini.Self,
            LanguageData.Keys.Forestry.Mini.Tip,
            p => IsTreeOfCategory(p, TreeCategory.Mini)
        ),
        new(
            LanguageData.Keys.Forestry.Full.Self,
            LanguageData.Keys.Forestry.Full.Tip,
            p => IsTreeOfCategory(p, TreeCategory.Full)
        ),
        new(
            LanguageData.Keys.Forestry.Super.Self,
            LanguageData.Keys.Forestry.Super.Tip,
            p => IsTreeOfCategory(p, TreeCategory.Super)
        ),
    ];

    internal static readonly ShortcutCategory<ThingDef>[] _clearAreaTreeShortcuts =
    [
        new(
            LanguageData.Keys.Forestry.Trees.Self,
            LanguageData.Keys.Forestry.Trees.Tip,
            IsWoodTree
        ),
        new(
            LanguageData.Keys.Forestry.Flammable.Self,
            LanguageData.Keys.Forestry.Flammable.Tip,
            IsFlammable
        ),
        new(LanguageData.Keys.Forestry.Ugly.Self, LanguageData.Keys.Forestry.Ugly.Tip, IsUgly),
        new(
            LanguageData.Keys.Forestry.ProvidesCover.Self,
            LanguageData.Keys.Forestry.ProvidesCover.Tip,
            ProvidesCover
        ),
    ];

    public float DrawTreeShortcuts(Vector2 pos, float width)
    {
        var allTrees = SelectedForestryJob.AllPlants;
        var allowedTrees = SelectedForestryJob.AllowedTrees;
        void SetAllowed(ThingDef tree, bool allow)
        {
            SelectedForestryJob.SetTreeAllowed(tree, allow);
        }

        var height = DrawShortcutRows(
            pos,
            width,
            allTrees,
            allowedTrees,
            SetAllowed,
            _treeShortcuts
        );

        if (SelectedForestryJob.Type == ForestryJobType.ClearArea)
        {
            pos.y += height;
            height += DrawShortcutRows(
                pos,
                width,
                allTrees,
                allowedTrees,
                SetAllowed,
                _clearAreaTreeShortcuts,
                includeAllRow: false
            );
        }

        return height;
    }

    public override void PostClose() => Refresh();

    public override void PreOpen() => Refresh();

    protected override void Refresh()
    {
        // makes sure the list of possible areas is up-to-date with the area in the game.
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Forestry>())
        {
            job.UpdateClearAreas();
            job.RefreshAllTrees();
        }

        // also for selected job
        SelectedForestryJob?.RefreshAllTrees();
    }
}
