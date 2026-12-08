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
            "ColonyManagerRedux.Threshold".Translate()
        );
        DrawSection(
            ForagingOptions,
            "ForagingArea",
            ref position,
            width,
            DrawAreaRestriction,
            "ColonyManagerRedux.Foraging.ForagingArea".Translate()
        );
        DrawSection(ForagingOptions, "MaturePlants", ref position, width, DrawMaturePlants);
        Widgets_Section.EndSectionColumn(ForagingOptions, position);

        Widgets_Section.BeginSectionColumn(
            plantsColumnRect,
            "Foraging.Plants",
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
            SelectedForagingJob.RefreshAllPlants();
        }

        var padlockRect = new Rect(
            refreshRect.x - (SmallIconSize + 1) - (2 * Margin),
            position.y + Margin,
            SmallIconSize + 1,
            SmallIconSize
        );
        if (
            Widgets.ButtonImage(
                padlockRect,
                SelectedForagingJob.PlantsLockedToMap
                    ? Resources.PadlockClosed
                    : Resources.PadlockOpen,
                Color.grey
            )
        )
        {
            SelectedForagingJob.PlantsLockedToMap = !SelectedForagingJob.PlantsLockedToMap;
        }

        Widgets_Section.Section(
            ref position,
            width,
            DrawPlantShortcuts,
            "ColonyManagerRedux.Foraging.Plants".Translate()
        );
        Widgets_Section.Section(ref position, width, DrawPlantList);
        Widgets_Section.EndSectionColumn("Foraging.Plants", position);

        // do the button
        if (!SelectedForagingJob.IsManaged)
        {
            if (Widgets.ButtonText(buttonRect, "ColonyManagerRedux.Common.Manage".Translate()))
            {
                // activate job, add it to the stack
                SelectedForagingJob.IsManaged = true;
                Manager.JobTracker.Add(SelectedForagingJob);

                // refresh source list
                Refresh();
            }
        }
        else
        {
            if (Widgets.ButtonText(buttonRect, "ColonyManagerRedux.Common.Delete".Translate()))
            {
                // inactivate job, remove from the stack.
                Manager.JobTracker.Delete(SelectedForagingJob);

                // remove content from UI
                Selected = MakeNewJob();

                // refresh source list
                Refresh();
            }
        }
    }

    public float DrawAreaRestriction(ManagerJob_Foraging job, Vector2 pos, float width) =>
        AreaAllowedGUI.DoAllowedAreaSelectorsWithInvert(
            ref pos,
            width,
            ref job.ForagingArea,
            ref job.InvertForagingArea,
            5,
            Manager
        );

    public float DrawMaturePlants(ManagerJob_Foraging job, Vector2 pos, float width)
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            rowRect,
            "ColonyManagerRedux.Foraging.ForceFullyMature".Translate(),
            "ColonyManagerRedux.Foraging.ForceFullyMature.Tip".Translate(),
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
            (rect, plantDef) => Widgets.InfoCardButton(rect, plantDef)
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
            "ColonyManagerRedux.Foraging.Edible",
            "ColonyManagerRedux.Foraging.Edible.Tip",
            IsEdible
        ),
        new(
            "ColonyManagerRedux.Foraging.Mushrooms",
            "ColonyManagerRedux.Foraging.Mushrooms.Tip",
            IsMushroom
        ),
        new(
            "ColonyManagerRedux.Foraging.Medicinal",
            "ColonyManagerRedux.Foraging.Medicinal.Tip",
            IsMedicinal
        ),
        new(
            "ColonyManagerRedux.Foraging.Drugs",
            "ColonyManagerRedux.Foraging.Drugs.Tip",
            IsDrugPlant
        ),
        new(
            "ColonyManagerRedux.Foraging.Textile",
            "ColonyManagerRedux.Foraging.Textile.Tip",
            IsTextile
        ),
        new(
            "ColonyManagerRedux.Foraging.NonEdible",
            "ColonyManagerRedux.Foraging.NonEdible.Tip",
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
        var start = pos;

        job.TriggerThreshold.DrawTriggerConfig(
            ref pos,
            width,
            ListEntryHeight,
            "ColonyManagerRedux.Foraging.TargetCount".Translate(
                currentCount,
                designatedCount,
                targetLabel
            ),
            "ColonyManagerRedux.Foraging.TargetCountTooltip".Translate(
                currentCount,
                designatedCount,
                targetLabel
            ),
            job.Designations,
            () => job.Sync = Utilities.SyncDirection.FilterToAllowed,
            job.DesignationLabel
        );

        Utilities.DrawToggle(
            ref pos,
            width,
            "ColonyManagerRedux.SyncFilterAndAllowed".Translate(),
            "ColonyManagerRedux.Foraging.SyncFilterAndAllowed.Tip".Translate(),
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
