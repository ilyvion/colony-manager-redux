// ManagerTab_Foraging.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Text;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerTab_Foraging(Manager manager)
    : ManagerTab<ManagerJob_Foraging>(manager)
{
    public ManagerJob_Foraging SelectedForagingJob => SelectedJob!;

    private const string ForagingOptions = "Foraging.Options";

    private readonly QuickSearchWidget _plantSearch = new();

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
        var plantsColumnRect = new Rect(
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
            ForagingOptions,
            out var position,
            out var width
        );
        DrawSection(
            ForagingOptions,
            "Threshold",
            ref position,
            width,
            DrawThreshold,
            LanguageData.Threshold.Self
        );
        DrawSection(
            ForagingOptions,
            "ForagingArea",
            ref position,
            width,
            DrawAreaRestriction,
            LanguageData.Foraging.ForagingArea
        );
        DrawSection(ForagingOptions, "MaturePlants", ref position, width, DrawMaturePlants);
        Widgets_Section.EndSectionColumn(ForagingOptions, position);

        Widgets_Section.BeginSectionColumn(
            plantsColumnRect,
            "Foraging.Plants",
            out position,
            out width
        );
        var (refresh, toggleLock) = Utilities_TargetList.DrawHeaderButtons(
            position,
            width,
            SelectedForagingJob.PlantsLockedToMap
        );
        if (refresh)
        {
            SelectedForagingJob.RefreshAllPlants();
        }
        if (toggleLock)
        {
            SelectedForagingJob.PlantsLockedToMap = !SelectedForagingJob.PlantsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawPlantShortcuts,
            LanguageData.Foraging.Plants
        );
        Widgets_Section.Section(ref position, width, DrawPlantList);
        Widgets_Section.EndSectionColumn("Foraging.Plants", position);

        DrawManageDeleteButton(buttonRect);
    }

    public float DrawAreaRestriction(ManagerJob_Foraging job, Vector2 pos, float width) =>
        AreaAllowedGUI.DoAllowedAreaSelectorsWithInvert(
            ref pos,
            width,
            ref job.ForagingArea,
            ref job.InvertForagingArea,
            AreaPurpose.Colonists,
            5,
            Manager
        );

    public float DrawMaturePlants(ManagerJob_Foraging job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            LanguageData.Foraging.ForceFullyMature.Self,
            LanguageData.Foraging.ForceFullyMature.Tip,
            ref job.ForceFullyMature
        );

        return ListEntryHeight;
    }

    public float DrawPlantList(Vector2 pos, float width)
    {
        var allowedPlants = SelectedForagingJob.AllowedPlants;

        return Utilities.DrawToggleDefList(
            pos,
            width,
            SelectedForagingJob.AllPlants,
            allowedPlants.Contains,
            (plantDef, allow) => SelectedForagingJob.SetPlantAllowed(plantDef, allow),
            plantDef => plantDef.LabelCap,
            plantDef => new TipSignal(() => GetPlantTooltip(plantDef), plantDef.GetHashCode()),
            (rect, plantDef) => Widgets.InfoCardButton(rect, plantDef),
            search: _plantSearch
        );
    }

    public static string GetPlantTooltip(ThingDef plant)
    {
        var sb = new StringBuilder();
        _ = sb.Append(plant.description);
        if (
            plant.plant != null
            && plant.plant.harvestYield >= 1f
            && plant.plant.harvestedThingDef != null
        )
        {
            _ = sb.Append("\n\n");
            _ = plant.TrySpecialYieldTooltip(out var tooltip)
                ? sb.Append(tooltip)
                : sb.Append(I18n.YieldOne(plant.plant.harvestYield, plant.plant.harvestedThingDef));
        }
        return sb.ToString();
    }

    internal static bool IsEdible(ThingDef plant) =>
        plant.plant?.harvestedThingDef is { IsNutritionGivingIngestible: true } harvested
        && harvested.ingestible.HumanEdible;

    internal static bool IsNonEdible(ThingDef plant) => !IsEdible(plant);

    internal static bool IsMedicinal(ThingDef plant) =>
        plant.plant?.harvestedThingDef?.IsMedicine ?? false;

    private static readonly Dictionary<ThingDef, bool> _drugIngredientCache = [];

    internal static bool IsDrugPlant(ThingDef plant)
    {
        var harvested = plant.plant?.harvestedThingDef;
        if (harvested == null)
        {
            return false;
        }
        if (harvested.IsDrug)
        {
            return true;
        }
        if (!_drugIngredientCache.TryGetValue(harvested, out var isDrugIngredient))
        {
            isDrugIngredient = DefDatabase<RecipeDef>.AllDefsListForReading.Any(recipe =>
                (recipe.products?.Any(product => product.thingDef.IsDrug) ?? false)
                && recipe.ingredients.Any(ingredient => ingredient.filter.Allows(harvested))
            );
            _drugIngredientCache[harvested] = isDrugIngredient;
        }
        return isDrugIngredient;
    }

    internal static bool IsTextile(ThingDef plant) =>
        plant.plant?.harvestedThingDef?.stuffProps?.categories?.Contains(StuffCategoryDefOf.Fabric)
        ?? false;

    internal static bool IsMushroom(ThingDef plant) => plant.plant?.cavePlant ?? false;

    internal static readonly ShortcutCategory<ThingDef>[] _plantShortcuts =
    [
        new(
            LanguageData.Keys.Foraging.Edible.Self,
            LanguageData.Keys.Foraging.Edible.Tip,
            IsEdible
        ),
        new(
            LanguageData.Keys.Foraging.Mushrooms.Self,
            LanguageData.Keys.Foraging.Mushrooms.Tip,
            IsMushroom
        ),
        new(
            LanguageData.Keys.Foraging.Medicinal.Self,
            LanguageData.Keys.Foraging.Medicinal.Tip,
            IsMedicinal
        ),
        new(
            LanguageData.Keys.Foraging.Drugs.Self,
            LanguageData.Keys.Foraging.Drugs.Tip,
            IsDrugPlant
        ),
        new(
            LanguageData.Keys.Foraging.Textile.Self,
            LanguageData.Keys.Foraging.Textile.Tip,
            IsTextile
        ),
        new(
            LanguageData.Keys.Foraging.NonEdible.Self,
            LanguageData.Keys.Foraging.NonEdible.Tip,
            IsNonEdible
        ),
    ];

    public float DrawPlantShortcuts(Vector2 pos, float width) =>
        DrawShortcutRows(
            pos,
            width,
            SelectedForagingJob.AllPlants,
            SelectedForagingJob.AllowedPlants,
            (p, v) => SelectedForagingJob.SetPlantAllowed(p, v),
            _plantShortcuts
        );

    public float DrawThreshold(ManagerJob_Foraging job, Vector2 pos, float width)
    {
        var currentCount = job.TriggerThreshold.CurrentCountLabel;
        _ = job.CachedCurrentDesignatedCount.DoUpdateIfNeeded();
        var designatedCount = job.CachedCurrentDesignatedCount.CountLabel();
        var targetLabel = job.TriggerThreshold.TargetLabel;
        var shortTargetLabel = job.TriggerThreshold.ShortTargetLabel;
        var start = pos;

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            LanguageData.Foraging.TargetCount(currentCount, designatedCount, targetLabel),
            LanguageData.Foraging.TargetCountTooltip(
                currentCount,
                designatedCount,
                shortTargetLabel
            ),
            job.Designations,
            () => job.Sync = Utilities.SyncDirection.FilterToAllowed,
            job.DesignationLabel
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.SyncFilterAndAllowed,
            LanguageData.Foraging.SyncFilterAndAllowed.Tip,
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

    public override void PreOpen() => Refresh();

    protected override void Refresh()
    {
        // update plant options
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Foraging>())
        {
            job.RefreshAllPlants();
        }

        // update selected ( also update thingfilter _only_ if the job is not managed yet )
        SelectedForagingJob?.RefreshAllPlants();
    }
}
