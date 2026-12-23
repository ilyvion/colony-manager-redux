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

    private readonly QuickSearchWidget _buildingSearch = new();
    private readonly QuickSearchWidget _mineralSearch = new();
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
                        + $"\n - {LanguageData.Info.ChanceToDrop(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.butcherProducts.Select(tc => tc.Label).ToCommaList()}"
                        + $"\n - {resource.smeltProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else if (!resource.butcherProducts.NullOrEmpty())
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {LanguageData.Info.ChanceToDrop(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.butcherProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else if (!resource.smeltProducts.NullOrEmpty())
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {LanguageData.Info.ChanceToDrop(mineral.building.mineableDropChance.ToStringPercent())}"
                        + $"\n - {resource.smeltProducts.Select(tc => tc.Label).ToCommaList()}";
                }
                else
                {
                    yield =
                        $"\n{resource.label}"
                        + $"\n - {LanguageData.Info.ChanceToDrop(mineral.building.mineableDropChance.ToStringPercent())}";
                }
            }
            else
            {
                yield =
                    $"{resource.label} x{mineral.building.mineableYield * Find.Storyteller.difficulty.mineYieldFactor}"
                    + $"\n - {LanguageData.Info.ChanceToDrop(mineral.building.mineableDropChance.ToStringPercent())}";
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
                        $"{y.count}x {y.def?.LabelCap.Resolve() ?? LanguageData.Info.Stuff.Resolve()}"
                    )
                );
    }

    public override string GetSubLabel(ManagerJob job)
    {
        var miningJob = (ManagerJob_Mining)job;
        var subLabel = base.GetSubLabel(job);
        if (miningJob.DeconstructBuildings && miningJob.AllowedBuildings.Count > 0)
        {
            if (subLabel == LanguageData.Common.None)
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
            },
            search: _buildingSearch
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
                LanguageData.Mining.BuildingCategory.Tip(category.Key.label)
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
            (rect, mineral) => Widgets.InfoCardButton(rect, mineral),
            search: _mineralSearch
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
        new(LanguageData.Keys.Mining.Stone.Self, LanguageData.Keys.Mining.Stone.Tip, IsStone),
        new(
            LanguageData.Keys.Mining.Metal.Self,
            LanguageData.Keys.Mining.Metal.Tip,
            IsMetalMineral
        ),
        new(
            LanguageData.Keys.Mining.Precious.Self,
            LanguageData.Keys.Mining.Precious.Tip,
            IsPreciousMineral
        ),
        new(LanguageData.Keys.Mining.Deep.Self, LanguageData.Keys.Mining.Deep.Tip, IsDeepMineral),
        new(
            LanguageData.Keys.Mining.ChunkYielding.Self,
            LanguageData.Keys.Mining.ChunkYielding.Tip,
            IsChunkYieldingMineral
        ),
        new(
            LanguageData.Keys.Mining.DirectYielding.Self,
            LanguageData.Keys.Mining.DirectYielding.Tip,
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
                LanguageData.Task.IncreasePriority,
                top,
                () => swap = (i, i - 1)
            );

            _ = Utilities.DrawReorderButton(
                downRect,
                Resources.ArrowDown,
                LanguageData.Task.DecreasePriority,
                bottom,
                () => swap = (i, i + 1)
            );

            IlyvionWidgets.Label(
                labelRect,
                $"{i + 1}. " + LanguageData.Mining.TaskPriorityOrder.Of(task),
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
            LanguageData.Mining.AllowMining.Self,
            LanguageData.Mining.AllowMining.Tip,
            ref job.AllowMining
        );

        rowRect.y += ListEntryHeight;
        if (job.AllowMining)
        {
            Utilities.DrawToggle(
                rowRect,
                LanguageData.Mining.TakeOwnershipOfMiningJobs.Self,
                LanguageData.Mining.TakeOwnershipOfMiningJobs.Tip,
                ref job.TakeOwnershipOfMiningJobs
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Mining.TakeOwnershipOfMiningJobs.Self,
                LanguageData.Mining.TakeOwnershipOfMiningJobs.Disabled.Tip,
                TextAnchor.MiddleLeft,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.ControlDeepDrills.Self,
            LanguageData.Mining.ControlDeepDrills.Tip,
            ref job.ControlDeepDrills
        );

        return rowRect.yMax - pos.y;
    }

    public float DrawChunks(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CountChunkProducts.Self,
            LanguageData.Mining.CountChunkProducts.Tip,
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
            LanguageData.Keys.Mining.HaulMapChunks.Self,
            ref job.HaulMapChunks
        );

        rowRect.y += ListEntryHeight;
        DrawHaulChunksToggle(
            rowRect,
            job.CountChunkProducts,
            LanguageData.Keys.Mining.HaulMinedChunks.Self,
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
                LanguageData.Mining.HaulChunks.Disabled.Tip,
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
            LanguageData.Mining.DeconstructBuildings.Self,
            LanguageData.Mining.DeconstructBuildings.Tip,
            job.DeconstructBuildings,
            () => job.DeconstructBuildings = !job.DeconstructBuildings
        );

        if (job.DeconstructBuildings)
        {
            var hasAncientDangerRect = Manager.AncientDangerRects.Count > 0;
            var label = LanguageData.Mining.DeconstructAncientDangerWhenFogged.Self;
            var labelHeight = Text.CalcHeight(label, width - Margin);
            rowRect.y += ListEntryHeight;
            rowRect.height = labelHeight;
            Utilities.DrawToggle(
                rowRect,
                label,
                LanguageData.Mining.DeconstructAncientDangerWhenFogged.Tip,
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
                TooltipHandler.TipRegion(iconRect, LanguageData.Mining.CannotFindAncientDanger);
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
        AreaAllowedGUI.DoAllowedAreaSelectors(
            ref pos,
            width,
            ref job.MiningArea,
            AreaPurpose.Colonists,
            5,
            Manager
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.InvertArea.Self,
            LanguageData.InvertArea.Tip,
            ref job.InvertMiningArea
        );
        return pos.y - start.y;
    }

    public float DrawRoofRoomChecks(ManagerJob_Mining job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.MineThickRoofs.Self,
            LanguageData.Mining.MineThickRoofs.Tip,
            ref job.MineThickRoofs
        );

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CheckRoofSupport.Self,
            LanguageData.Mining.CheckRoofSupport.Tip,
            ref job.CheckRoofSupport
        );

        rowRect.y += ListEntryHeight;
        if (job.CheckRoofSupport)
        {
            Utilities.DrawToggle(
                rowRect,
                LanguageData.Mining.CheckRoofSupportAdvanced.Self,
                LanguageData.Mining.CheckRoofSupportAdvanced.Tip,
                ref job.CheckRoofSupportAdvanced,
                true
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Mining.CheckRoofSupportAdvanced.Self,
                LanguageData.Mining.CheckRoofSupportAdvanced.Disabled.Tip,
                TextAnchor.MiddleLeft,
                leftMargin: Margin,
                color: Color.grey
            );
        }

        rowRect.y += ListEntryHeight;
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Mining.CheckRoomDivision.Self,
            LanguageData.Mining.CheckRoomDivision.Tip,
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
        var shortTargetLabel = job.TriggerThreshold.ShortTargetLabel;
        var chunkProductKind = job.GetChunkProductKind();

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            LanguageData.Mining.TargetCount.Self(
                currentCount,
                chunkCount,
                designatedCount,
                targetLabel
            ),
            LanguageData.Mining.TargetCount.Tip.Self(
                currentCount,
                chunkCount,
                designatedCount,
                shortTargetLabel,
                LanguageData.Mining.TargetCount.Tip.Of(chunkProductKind)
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
            LanguageData.Mining.SyncFilterAndAllowed.Tip,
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
        debugButtonRect.x -= 2 * ButtonSize.x;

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
            LanguageData.Threshold.Self
        );
        DrawSection(
            MiningOptions,
            "TaskPriorityOrder",
            ref position,
            width,
            DrawTaskPriorityOrder,
            LanguageData.Mining.TaskPriorityOrder.Self
        );
        DrawSection(
            MiningOptions,
            "Mining",
            ref position,
            width,
            DrawMining,
            LanguageData.Mining.Mining_
        );
        DrawSection(
            MiningOptions,
            "Chunks",
            ref position,
            width,
            DrawChunks,
            LanguageData.Mining.Chunks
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
            LanguageData.Mining.MiningArea
        );
        DrawSection(
            MiningOptions,
            "HealthAndSafety",
            ref position,
            width,
            DrawRoofRoomChecks,
            LanguageData.Mining.HealthAndSafety
        );
        Widgets_Section.EndSectionColumn(MiningOptions, position);

        // minerals
        Widgets_Section.BeginSectionColumn(
            mineralsColumnRect,
            "Mining.Minerals",
            out position,
            out width
        );
        var (refresh, toggleLock) = Utilities_TargetList.DrawHeaderButtons(
            position,
            width,
            SelectedMiningJob.MineralsLockedToMap
        );
        if (refresh)
        {
            SelectedMiningJob.RefreshAllBuildingsAndMinerals();
        }
        if (toggleLock)
        {
            SelectedMiningJob.MineralsLockedToMap = !SelectedMiningJob.MineralsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawAllowedMineralsShortcuts,
            LanguageData.Mining.AllowedMinerals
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
                Utilities_TargetList.DrawLockToMapButton(
                    buildingsPadlockRect,
                    SelectedMiningJob.BuildingsLockedToMap
                )
            )
            {
                SelectedMiningJob.BuildingsLockedToMap = !SelectedMiningJob.BuildingsLockedToMap;
            }

            Widgets_Section.Section(
                ref position,
                width,
                DrawAllowedBuildingsShortcuts,
                LanguageData.Mining.AllowedBuildings
            );
            Widgets_Section.Section(ref position, width, DrawAllowedBuildings);

            Widgets_Section.EndSectionColumn("Mining.Buildings", position);
        }

        if (Prefs.DevMode && Widgets.ButtonText(debugButtonRect, "DEV: Debug Options"))
        {
            Find.WindowStack.Add(new Dialog_MiningDebugOptions(SelectedMiningJob));
        }

        DrawManageDeleteButton(buttonRect);
    }
}
