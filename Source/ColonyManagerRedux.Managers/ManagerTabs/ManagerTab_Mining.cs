// ManagerTab_Mining.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Text;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed partial class ManagerTab_Mining(Manager manager)
    : ManagerTab<ManagerJob_Mining>(manager)
{
    private const string MiningOptions = "Mining.Options";
    public static HashSet<ThingDef> _metals =
    [
        .. DefDatabase<ThingDef>.AllDefsListForReading.Where(td =>
            td.IsStuff && td.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic)
        ),
    ];

    public ManagerJob_Mining SelectedMiningJob => SelectedJob!;

    protected override bool CreateNewSelectedJobOnMake => false;

    public static string GetMineralTooltip(ThingDef mineral)
    {
        var sb = new StringBuilder();
        _ = sb.Append(mineral.description);

        var resource = mineral.building?.mineableThing;
        if (resource != null && mineral.building != null)
        {
            _ = sb.Append("\n\n");
            var yield = string.Empty;
#pragma warning disable IDE0045
            if (resource.IsChunk())
            {
                if (
                    !resource.butcherProducts.NullOrEmpty() && !resource.smeltProducts.NullOrEmpty()
                )
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {"ColonyManagerRedux.Info.ChanceToDrop".Translate(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.butcherProducts.Select(tc => tc.Label).ToCommaList()}"
                        + $"\n - {resource.smeltProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else if (!resource.butcherProducts.NullOrEmpty())
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {"ColonyManagerRedux.Info.ChanceToDrop".Translate(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.butcherProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else if (!resource.smeltProducts.NullOrEmpty())
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {"ColonyManagerRedux.Info.ChanceToDrop".Translate(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.smeltProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {"ColonyManagerRedux.Info.ChanceToDrop".Translate(mineral.building.mineableDropChance.ToStringPercent())}";
                }
            }
            else
            {
                yield =
                    $"{resource.label} x{mineral.building.mineableYield * Find.Storyteller.difficulty.mineYieldFactor}"
                    + $"\n - {"ColonyManagerRedux.Info.ChanceToDrop".Translate(mineral.building.mineableDropChance.ToStringPercent())}";
            }
#pragma warning restore

            _ = sb.Append(I18n.YieldOne(yield));
        }

        return sb.ToString();
    }

    /// <summary>
    /// Gets the expected deconstruction refund of <paramref name="building"/>. A null def stands
    /// for the building's (not yet known) stuff.
    /// </summary>
    internal static List<(ThingDef? def, int count)> GetBuildingYields(ThingDef building)
    {
        List<(ThingDef? def, int count)> yields = [];

        void Add(ThingDef? def, int count)
        {
            var refund = ManagerJob_Mining.ClampScaledCount(
                Mathf.RoundToInt(count * building.resourcesFractionWhenDeconstructed),
                count
            );
            if (refund > 0)
            {
                yields.Add((def, refund));
            }
        }

        if (building.MadeFromStuff)
        {
            Add(null, building.CostStuffCount);
        }
        if (!building.costList.NullOrEmpty())
        {
            foreach (var cost in building.costList)
            {
                Add(cost.thingDef, cost.count);
            }
        }

        return yields;
    }

    public static string GetBuildingTooltip(ThingDef building)
    {
        var yields = GetBuildingYields(building);
        return yields.Count == 0
            ? building.description
            : $"{building.description}\n\n"
                + I18n.YieldMany(
                    yields.Select(y =>
                        $"{y.count}x {y.def?.LabelCap.Resolve() ?? "ColonyManagerRedux.Info.Stuff".Translate().Resolve()}"
                    )
                );
    }

    public override string GetSubLabel(ManagerJob job)
    {
        var miningJob = (ManagerJob_Mining)job;
        var subLabel = base.GetSubLabel(job);
        if (miningJob.DeconstructBuildings && miningJob.AllowedBuildings.Count > 0)
        {
            if (subLabel == "ColonyManagerRedux.Common.None".Translate())
            {
                subLabel = "";
            }
            else if (!string.IsNullOrEmpty(subLabel))
            {
                subLabel += " | ";
            }
            subLabel += string.Join(
                ", ",
                miningJob.AllowedBuildings.Select(pk => pk.LabelCap.Resolve())
            );
        }
        return subLabel;
    }

    public float DrawAllowedBuildings(Vector2 pos, float width)
    {
        var allowedBuildings = SelectedMiningJob.AllowedBuildings;

        return Utilities.DrawToggleDefList(
            pos,
            width,
            SelectedMiningJob.AllDeconstructibleBuildings,
            allowedBuildings.Contains,
            (building, allow) => SelectedMiningJob.SetBuildingAllowed(building, allow),
            building => building.LabelCap,
            building => new TipSignal(() => GetBuildingTooltip(building), building.GetHashCode()),
            (rect, building) =>
            {
                if (Widgets.InfoCardButtonWorker(rect))
                {
                    var stuffDef = GenStuff.AllowedStuffsFor(building).RandomElement();
                    Find.WindowStack.Add(new Dialog_InfoCard(building, stuffDef));
                }
            }
        );
    }

    internal static IEnumerable<
        IGrouping<DesignationCategoryDef, ThingDef>
    > GroupBuildingsByDesignationCategory(IEnumerable<ThingDef> buildings) =>
        buildings.Where(b => b.designationCategory != null).GroupBy(b => b.designationCategory);

    public float DrawAllowedBuildingsShortcuts(Vector2 pos, float width)
    {
        var start = pos;
        var allBuildings = SelectedMiningJob.AllDeconstructibleBuildings;

        void SetAllowed(ThingDef building, bool allow)
        {
            SelectedMiningJob.SetBuildingAllowed(building, allow);
        }

        pos.y += DrawShortcutRows(
            pos,
            width,
            allBuildings,
            SelectedMiningJob.AllowedBuildings,
            SetAllowed,
            []
        );

        foreach (
            var category in GroupBuildingsByDesignationCategory(allBuildings)
                .OrderBy(g => g.Key.LabelCap.Resolve(), StringComparer.OrdinalIgnoreCase)
        )
        {
            DrawShortcutRow(
                ref pos.y,
                pos.x,
                width,
                [.. category],
                allBuildings,
                SelectedMiningJob.AllowedBuildings,
                SetAllowed,
                category.Key.LabelCap,
                "ColonyManagerRedux.Mining.BuildingCategory.Tip".Translate(category.Key.label)
            );
        }

        return pos.y - start.y;
    }

    public float DrawAllowedMinerals(Vector2 pos, float width)
    {
        var allowedMinerals = SelectedMiningJob.AllowedMinerals;

        return Utilities.DrawToggleDefList(
            pos,
            width,
            SelectedMiningJob.AllMinerals,
            allowedMinerals.Contains,
            (mineral, allow) => SelectedMiningJob.SetAllowMineral(mineral, allow),
            mineral => mineral.LabelCap,
            mineral => new TipSignal(() => GetMineralTooltip(mineral), mineral.GetHashCode()),
            (rect, mineral) => Widgets.InfoCardButton(rect, mineral)
        );
    }

    internal static bool IsStone(ThingDef mineral) => !mineral.building.isResourceRock;

    internal static bool IsMetalMineral(ThingDef mineral) =>
        mineral.building.isResourceRock && IsMetal(mineral.building.mineableThing);

    internal static bool IsPreciousMineral(ThingDef mineral) =>
        mineral.building.isResourceRock && (mineral.building.mineableThing?.smallVolume ?? false);

    internal static bool IsDeepMineral(ThingDef mineral) =>
        mineral.building.isResourceRock
        && (mineral.building.mineableThing?.deepCommonality ?? 0) > 0;

    internal static bool IsChunkYieldingMineral(ThingDef mineral) =>
        mineral.building.mineableThing.IsChunk();

    internal static bool IsDirectYieldingMineral(ThingDef mineral) =>
        mineral.building.mineableThing != null && !mineral.building.mineableThing.IsChunk();

    internal static readonly ShortcutCategory<ThingDef>[] _mineralShortcuts =
    [
        new("ColonyManagerRedux.Mining.Stone", "ColonyManagerRedux.Mining.Stone.Tip", IsStone),
        new(
            "ColonyManagerRedux.Mining.Metal",
            "ColonyManagerRedux.Mining.Metal.Tip",
            IsMetalMineral
        ),
        new(
            "ColonyManagerRedux.Mining.Precious",
            "ColonyManagerRedux.Mining.Precious.Tip",
            IsPreciousMineral
        ),
        new("ColonyManagerRedux.Mining.Deep", "ColonyManagerRedux.Mining.Deep.Tip", IsDeepMineral),
        new(
            "ColonyManagerRedux.Mining.ChunkYielding",
            "ColonyManagerRedux.Mining.ChunkYielding.Tip",
            IsChunkYieldingMineral
        ),
        new(
            "ColonyManagerRedux.Mining.DirectYielding",
            "ColonyManagerRedux.Mining.DirectYielding.Tip",
            IsDirectYieldingMineral
        ),
    ];

    public float DrawAllowedMineralsShortcuts(Vector2 pos, float width) =>
        DrawShortcutRows(
            pos,
            width,
            SelectedMiningJob.AllMinerals,
            SelectedMiningJob.AllowedMinerals,
            (m, v) => SelectedMiningJob.SetAllowMineral(m, v),
            _mineralShortcuts
        );

    public static float DrawTaskPriorityOrder(
        List<ManagerJob_Mining.Task> tasks,
        Vector2 pos,
        float width
    )
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        (int, int)? swap = null;

        // Draw the task order
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            var top = i == 0;
            var bottom = i == tasks.Count - 1;

            const float ButtonWidth = 22;
            const float ButtonHeight = 22;

            Rect upRect =
                    new(
                        rowRect.xMax - (2 * ButtonWidth),
                        rowRect.yMin + ((ListEntryHeight - ButtonHeight) / 2) + 1,
                        ButtonWidth,
                        ButtonHeight
                    ),
                downRect =
                    new(
                        rowRect.xMax - ButtonWidth,
                        rowRect.yMin + ((ListEntryHeight - ButtonHeight) / 2) - 1,
                        ButtonWidth,
                        ButtonHeight
                    );

            var labelRect = rowRect;
            labelRect.xMax -= (2 * ButtonWidth) + Margin;

            if (i % 2 == 1)
            {
                Widgets.DrawAltRect(rowRect);
            }

            IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
            {
                Widgets.DrawRectFast(upRect, ColorLibrary.GrassGreen.ToTransparent(.5f));
                Widgets.DrawRectFast(downRect, ColorLibrary.BrickRed.ToTransparent(.5f));
                Widgets.DrawRectFast(labelRect, ColorLibrary.SkyBlue.ToTransparent(.5f));
            });

            _ = Utilities.DrawReorderButton(
                upRect,
                Resources.ArrowUp,
                "ColonyManagerRedux.Task.IncreasePriority".Translate(),
                top,
                () => swap = (i, i - 1)
            );

            _ = Utilities.DrawReorderButton(
                downRect,
                Resources.ArrowDown,
                "ColonyManagerRedux.Task.DecreasePriority".Translate(),
                bottom,
                () => swap = (i, i + 1)
            );

            IlyvionWidgets.Label(
                labelRect,
                $"{i + 1}. " + $"ColonyManagerRedux.Mining.TaskPriorityOrder.{task}".Translate(),
                null,
                TextAnchor.MiddleLeft
            );

            rowRect.y += ListEntryHeight;
        }
        rowRect.y -= ListEntryHeight;

        if (swap != null)
        {
            tasks.Swap(swap.Value.Item1, swap.Value.Item2);
        }

        return rowRect.yMax - pos.y;
    }

    public float DrawTaskPriorityOrder(ManagerJob_Mining job, Vector2 pos, float width) =>
        DrawTaskPriorityOrder(job.TaskPriorityOrder, pos, width);

    public float DrawMining(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.AllowMining".Translate(),
            "ColonyManagerRedux.Mining.AllowMining.Tip".Translate(),
            ref job.AllowMining
        );

        rowRect.y += ListEntryHeight;
        if (job.AllowMining)
        {
            Utilities.DrawToggle(
                rowRect,
                "ColonyManagerRedux.Mining.TakeOwnershipOfMiningJobs".Translate(),
                "ColonyManagerRedux.Mining.TakeOwnershipOfMiningJobs.Tip".Translate(),
                ref job.TakeOwnershipOfMiningJobs
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                "ColonyManagerRedux.Mining.TakeOwnershipOfMiningJobs".Translate(),
                "ColonyManagerRedux.Mining.TakeOwnershipOfMiningJobs.Disabled.Tip".Translate(),
                TextAnchor.MiddleLeft,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.ControlDeepDrills".Translate(),
            "ColonyManagerRedux.Mining.ControlDeepDrills.Tip".Translate(),
            ref job.ControlDeepDrills
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawChunks(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.CountChunkProducts".Translate(),
            "ColonyManagerRedux.Mining.CountChunkProducts.Tip".Translate(),
            job.CountChunkProducts,
            () =>
            {
                job.CountChunkProducts = !job.CountChunkProducts;
                _ = job.ChunksCachedValue.ForceUpdate();
                _ = job.DesignatedCachedValue.ForceUpdate();
            }
        );

        rowRect.y += ListEntryHeight;
        DrawHaulChunksToggle(
            rowRect,
            job.CountChunkProducts,
            "ColonyManagerRedux.Mining.HaulMapChunks",
            ref job.HaulMapChunks
        );

        rowRect.y += ListEntryHeight;
        DrawHaulChunksToggle(
            rowRect,
            job.CountChunkProducts,
            "ColonyManagerRedux.Mining.HaulMinedChunks",
            ref job.HaulMinedChunks
        );

        return rowRect.yMax - pos.y;
    }

    internal static void DrawHaulChunksToggle(
        Rect rowRect,
        bool countChunkProducts,
        string key,
        ref bool checkOn
    )
    {
        if (countChunkProducts)
        {
            Utilities.DrawToggle(rowRect, key.Translate(), $"{key}.Tip".Translate(), ref checkOn);
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                key.Translate(),
                "ColonyManagerRedux.Mining.HaulChunks.Disabled.Tip".Translate(),
                TextAnchor.MiddleLeft,
                color: Color.grey,
                leftMargin: Margin
            );
        }
    }

    public float DrawDeconstructBuildings(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.DeconstructBuildings".Translate(),
            "ColonyManagerRedux.Mining.DeconstructBuildings.Tip".Translate(),
            job.DeconstructBuildings,
            () => job.DeconstructBuildings = !job.DeconstructBuildings
        );

        if (job.DeconstructBuildings)
        {
            var hasAncientDangerRect = Manager.AncientDangerRects.Count > 0;
            var label = "ColonyManagerRedux.Mining.DeconstructAncientDangerWhenFogged".Translate();
            var labelHeight = Text.CalcHeight(label, width - Margin);
            rowRect.y += ListEntryHeight;
            rowRect.height = labelHeight;
            Utilities.DrawToggle(
                rowRect,
                label,
                "ColonyManagerRedux.Mining.DeconstructAncientDangerWhenFogged.Tip".Translate(),
                ref job.DeconstructAncientDangerWhenFogged,
                leaveRoomForAdditionalIcon: !hasAncientDangerRect
            );

            if (!hasAncientDangerRect)
            {
                var iconRect = new Rect(
                    rowRect.xMax - SmallIconSize - Margin,
                    0f,
                    SmallIconSize,
                    SmallIconSize
                ).CenteredOnYIn(rowRect);
                iconRect.x -= SmallIconSize + Margin;
                TooltipHandler.TipRegion(
                    iconRect,
                    "ColonyManagerRedux.Mining.CannotFindAncientDanger".Translate()
                );
                GUI.color = job.DeconstructAncientDangerWhenFogged ? Resources.Orange : Color.grey;
                GUI.DrawTexture(iconRect, Resources.Warning);
                GUI.color = Color.white;
            }
        }

        return rowRect.yMax - pos.y;
    }

    public float DrawMiningArea(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var start = pos;
        AreaAllowedGUI.DoAllowedAreaSelectors(ref pos, width, ref job.MiningArea, 5, Manager);
        Utilities.DrawToggle(
            ref pos,
            width,
            "ColonyManagerRedux.InvertArea".Translate(),
            "ColonyManagerRedux.InvertArea.Tip".Translate(),
            ref job.InvertMiningArea
        );
        return pos.y - start.y;
    }

    public float DrawRoofRoomChecks(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.MineThickRoofs".Translate(),
            "ColonyManagerRedux.Mining.MineThickRoofs.Tip".Translate(),
            ref job.MineThickRoofs
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.CheckRoofSupport".Translate(),
            "ColonyManagerRedux.Mining.CheckRoofSupport.Tip".Translate(),
            ref job.CheckRoofSupport
        );

        rowRect.y += ListEntryHeight;
        if (job.CheckRoofSupport)
        {
            Utilities.DrawToggle(
                rowRect,
                "ColonyManagerRedux.Mining.CheckRoofSupportAdvanced".Translate(),
                "ColonyManagerRedux.Mining.CheckRoofSupportAdvanced.Tip".Translate(),
                ref job.CheckRoofSupportAdvanced,
                true
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                "ColonyManagerRedux.Mining.CheckRoofSupportAdvanced".Translate(),
                "ColonyManagerRedux.Mining.CheckRoofSupportAdvanced.Disabled.Tip".Translate(),
                TextAnchor.MiddleLeft,
                leftMargin: Margin,
                color: Color.grey
            );
        }

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Mining.CheckRoomDivision".Translate(),
            "ColonyManagerRedux.Mining.CheckRoomDivision.Tip".Translate(),
            ref job.CheckRoomDivision,
            true
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawThresholdSettings(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var start = pos;

        var currentCount = job.TriggerThreshold.CurrentCountLabel;
        _ = job.ChunksCachedValue.DoUpdateIfNeeded();
        var chunkCount = job.ChunksCachedValue.CountLabel();
        _ = job.DesignatedCachedValue.DoUpdateIfNeeded();
        var designatedCount = job.DesignatedCachedValue.CountLabel();
        var targetLabel = job.TriggerThreshold.TargetLabel;
        var chunkProductKind = job.GetChunkProductKind();

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            "ColonyManagerRedux.Mining.TargetCount".Translate(
                currentCount,
                chunkCount,
                designatedCount,
                targetLabel
            ),
            "ColonyManagerRedux.Mining.TargetCount.Tip".Translate(
                currentCount,
                chunkCount,
                designatedCount,
                targetLabel,
                $"ColonyManagerRedux.Mining.TargetCount.Tip.{chunkProductKind}".Translate()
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
            "ColonyManagerRedux.SyncFilterAndAllowed".Translate(),
            "ColonyManagerRedux.Mining.SyncFilterAndAllowed.Tip".Translate(),
            ref job.SyncFilterAndAllowed
        );
        Utilities.DrawReachabilityToggle(ref pos, width, ref job.ShouldCheckReachable);
        Utilities.DrawToggle(
            ref pos,
            width,
            "ColonyManagerRedux.Threshold.PathBasedDistance".Translate(),
            "ColonyManagerRedux.Threshold.PathBasedDistance.Tip".Translate(),
            ref job.UsePathBasedDistance,
            true
        );

        return pos.y - start.y;
    }

    public static bool IsMetal(ThingDef def) => def != null && _metals.Contains(def);

    public override void PreOpen()
    {
        Refresh();
        if (SelectedJob == null)
        {
            Selected = MakeNewJob();
        }
    }

    protected override void Refresh()
    {
        // update pawnkind options
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Mining>())
        {
            job.RefreshAllBuildingsAndMinerals();
        }

        SelectedMiningJob?.RefreshAllBuildingsAndMinerals();
    }

    protected override void DoMainContent(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        // rects
        var optionsColumnRect = new Rect(
            rect.xMin,
            rect.yMin,
            rect.width * 3 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var mineralsColumnRect = new Rect(
            optionsColumnRect.xMax,
            rect.yMin,
            rect.width * 2 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        Rect? buildingColumnRect = null;
        if (SelectedMiningJob.DeconstructBuildings)
        {
            mineralsColumnRect.height /= 2;
            mineralsColumnRect.height -= Margin / 2;

            buildingColumnRect = new Rect(
                mineralsColumnRect.x,
                mineralsColumnRect.yMax + Margin,
                mineralsColumnRect.width,
                mineralsColumnRect.height
            );
        }
        var buttonRect = new Rect(
            rect.xMax - ButtonSize.x,
            rect.yMax - ButtonSize.y,
            ButtonSize.x - Margin,
            ButtonSize.y - Margin
        );
        var debugButtonRect = new Rect(buttonRect);
        debugButtonRect.x -= ButtonSize.x + Margin;

        // options
        Widgets_Section.BeginSectionColumn(
            optionsColumnRect,
            MiningOptions,
            out var position,
            out var width
        );
        DrawSection(
            MiningOptions,
            "Threshold",
            ref position,
            width,
            DrawThresholdSettings,
            "ColonyManagerRedux.Threshold".Translate()
        );
        DrawSection(
            MiningOptions,
            "TaskPriorityOrder",
            ref position,
            width,
            DrawTaskPriorityOrder,
            "ColonyManagerRedux.Mining.TaskPriorityOrder".Translate()
        );
        DrawSection(
            MiningOptions,
            "Mining",
            ref position,
            width,
            DrawMining,
            "ColonyManagerRedux.Mining.Mining".Translate()
        );
        DrawSection(
            MiningOptions,
            "Chunks",
            ref position,
            width,
            DrawChunks,
            "ColonyManagerRedux.Mining.Chunks".Translate()
        );
        DrawSection(
            MiningOptions,
            "DeconstructBuildings",
            ref position,
            width,
            DrawDeconstructBuildings
        );
        DrawSection(
            MiningOptions,
            "MiningArea",
            ref position,
            width,
            DrawMiningArea,
            "ColonyManagerRedux.Mining.MiningArea".Translate()
        );
        DrawSection(
            MiningOptions,
            "HealthAndSafety",
            ref position,
            width,
            DrawRoofRoomChecks,
            "ColonyManagerRedux.Mining.HealthAndSafety".Translate()
        );
        Widgets_Section.EndSectionColumn(MiningOptions, position);

        // minerals
        Widgets_Section.BeginSectionColumn(
            mineralsColumnRect,
            "Mining.Minerals",
            out position,
            out width
        );
        var refreshRect = new Rect(
            position.x + width - SmallIconSize - (2 * Margin),
            position.y + Margin,
            SmallIconSize,
            SmallIconSize
        );
        if (Widgets.ButtonImage(refreshRect, Resources.Refresh, Color.grey))
        {
            SelectedMiningJob.RefreshAllBuildingsAndMinerals();
        }

        var mineralsPadlockRect = new Rect(
            refreshRect.x - (SmallIconSize + 1) - (2 * Margin),
            position.y + Margin,
            SmallIconSize + 1,
            SmallIconSize
        );
        if (
            Widgets.ButtonImage(
                mineralsPadlockRect,
                SelectedMiningJob.MineralsLockedToMap
                    ? Resources.PadlockClosed
                    : Resources.PadlockOpen,
                Color.grey
            )
        )
        {
            SelectedMiningJob.MineralsLockedToMap = !SelectedMiningJob.MineralsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawAllowedMineralsShortcuts,
            "ColonyManagerRedux.Mining.AllowedMinerals".Translate()
        );
        Widgets_Section.Section(ref position, width, DrawAllowedMinerals);
        Widgets_Section.EndSectionColumn("Mining.Minerals", position);

        if (buildingColumnRect.HasValue)
        {
            // buildings
            Widgets_Section.BeginSectionColumn(
                buildingColumnRect.Value,
                "Mining.Buildings",
                out position,
                out width
            );

            var buildingsPadlockRect = new Rect(
                position.x + width - SmallIconSize - (2 * Margin),
                position.y + Margin,
                SmallIconSize + 1,
                SmallIconSize
            );
            if (
                Widgets.ButtonImage(
                    buildingsPadlockRect,
                    SelectedMiningJob.BuildingsLockedToMap
                        ? Resources.PadlockClosed
                        : Resources.PadlockOpen,
                    Color.grey
                )
            )
            {
                SelectedMiningJob.BuildingsLockedToMap = !SelectedMiningJob.BuildingsLockedToMap;
            }

            Widgets_Section.Section(
                ref position,
                width,
                DrawAllowedBuildingsShortcuts,
                "ColonyManagerRedux.Mining.AllowedBuildings".Translate()
            );
            Widgets_Section.Section(ref position, width, DrawAllowedBuildings);

            Widgets_Section.EndSectionColumn("Mining.Buildings", position);
        }

        if (Prefs.DevMode && Widgets.ButtonText(debugButtonRect, "DEV: Debug Options"))
        {
            Find.WindowStack.Add(new Dialog_MiningDebugOptions(SelectedMiningJob));
        }

        if (!SelectedMiningJob.IsManaged)
        {
            if (Widgets.ButtonText(buttonRect, "ColonyManagerRedux.Common.Manage".Translate()))
            {
                // activate job, add it to the stack
                SelectedMiningJob.IsManaged = true;
                Manager.JobTracker.Add(SelectedMiningJob);

                // refresh source list
                Refresh();
            }
        }
        else
        {
            if (Widgets.ButtonText(buttonRect, "ColonyManagerRedux.Common.Delete".Translate()))
            {
                // inactivate job, remove from the stack.
                Manager.JobTracker.Delete(SelectedMiningJob);

                // remove content from UI
                Selected = MakeNewJob();

                // refresh source list
                Refresh();
            }
        }
    }
}
