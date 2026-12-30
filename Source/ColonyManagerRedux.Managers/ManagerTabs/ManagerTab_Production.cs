// ManagerTab_Production.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using System.Text;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using Verse.Sound;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

internal sealed class ManagerTab_Production(Manager manager)
    : ManagerTab<ManagerJob_Production>(manager)
{
    private const string ProductionOptions = "Production.Options";
    private const string ProductionIngredients = "Production.Ingredients";
    private const float RecipeRowHeight = 42f;
    private const string TargetCountControlName = "ManagerTab_Production_TargetCount";
    private const int QualityRangeControlId = 1_394_727_311;

    public ManagerJob_Production SelectedProductionJob => SelectedJob!;

    protected override bool CreateNewSelectedJobOnMake => false;
    protected override bool ShouldHaveNewJobButton => false;

    private readonly List<RecipeDef> _availableRecipes = [];
    private HashSet<ThingDef> _builtWorkTableDefs = [];
    private readonly QuickSearchWidget _quickSearchWidget = new();
    private List<RecipeDef> _visibleRecipes = [];
    private readonly ScrollViewStatus _availableScrollViewStatus = new();
    private string _targetCountInput = "";
    private readonly ScaledTargetFields _scaledFields = new("ManagerTab_Production");
    private bool _groupByWorkbench;
    private readonly HashSet<ThingDef> _collapsedWorkbenchGroups = [];

    // GroupRecipesByWorkbench is too expensive to run every GUI event (RecipeDef.AllRecipeUsers
    // scans every ThingDef), so it's only rebuilt when _visibleRecipes or _builtWorkTableDefs
    // change, both of which go through UpdateVisibleRecipes.
    [AllowNull]
    internal List<RecipeWorkbenchGroup> WorkbenchGroups
    {
        get => field ??= GroupRecipesByWorkbench(_visibleRecipes, _builtWorkTableDefs);
        private set;
    }

    // A recipe's row height depends on how many lines its workbench list wraps onto, so it can
    // only be measured by actually drawing it. Cache the last measured height per recipe the
    // same way DoJobList's _jobRowHeights does.
    private readonly Dictionary<RecipeDef, float> _recipeRowHeights = [];

    public override void PreOpen() => Refresh();

    protected override void Refresh()
    {
        // Only offer recipes that can actually be worked right now; a recipe whose work table
        // hasn't been built yet would just sit idle. Jobs for such recipes can still be set up
        // via job import (e.g. from a template), which bypasses this picker entirely.
        //
        // A recipe already claimed by a job is still offered: a job's Mode/threshold give it a
        // distinct purpose (e.g. one MaintainStock job keeping steel knives topped up alongside a
        // separate ConsumeSurplus job turning excess cotton into dusters from the same recipe),
        // and bill ownership/reconciliation is fully job-scoped (see ManagerJob_Production's
        // _managedBills), so nothing here depends on recipes being claimed by at most one job.
        _builtWorkTableDefs =
        [
            .. Manager
                .map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
                .Select(wt => wt.def),
        ];

        _availableRecipes.Clear();
        _availableRecipes.AddRange(
            DefDatabase<RecipeDef>
                .AllDefsListForReading.Where(r =>
                    RecipeProductResolvers.ResolverFor(r) != null
                    && r.AllRecipeUsers.Any(_builtWorkTableDefs.Contains)
                    // Same gate work tables themselves use (research/ideology/faction
                    // prerequisites) - a recipe that isn't actually addable as a bill yet
                    // shouldn't be offered here either.
                    && r.AvailableNow
                )
                .OrderBy(r => r.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
        );
        UpdateVisibleRecipes();
    }

    // Multiple jobs can now target the same recipe (see Refresh's picker filter above), so the
    // default recipe-only sub-label (job.TargetsLabel) is no longer enough to tell them apart in
    // the job list. Append the job's mode and target count (just the number, matching the
    // "no numbers" at-a-glance level of detail other job types' sub-labels use).
    public override string GetSubLabel(ManagerJob job)
    {
        var productionJob = (ManagerJob_Production)job;
        var subLabel = base.GetSubLabel(job);
        var trigger = productionJob.TriggerThreshold;
        var target =
            productionJob.Mode == ManagerJob_Production.ProductionMode.MaintainStock
            || !trigger.HasThreshold
                ? trigger.TargetCountLabel
                : trigger.ShortTargetLabel;
        return $"{subLabel} | {LanguageData.Production.Mode.Of(productionJob.Mode)} ({target})";
    }

    protected override void PostSelect()
    {
        if (Selected != null)
        {
            Tabs.ShowJobList();
        }
    }

    private AvailableAndJobListTabs Tabs => field ??= new(DrawAvailableRecipeList, base.DoJobList);

    /// <summary>Shows the job list, in place of the available recipes.</summary>
    internal void ShowJobList() => Tabs.ShowJobList();

    protected override void DoJobList(Rect rect) => Tabs.Draw(rect);

    private void UpdateVisibleRecipes()
    {
        _visibleRecipes = _quickSearchWidget.filter.Active
            ?
            [
                .. _availableRecipes.Where(r =>
                    _quickSearchWidget.filter.Matches(r.LabelCap.ToString())
                ),
            ]
            : _availableRecipes;
        WorkbenchGroups = null;
    }

    // Bundles a workbench and the (possibly cross-listed, see GroupRecipesByWorkbench) recipes
    // available at it. Kept generic-free and free of GUI/game-state dependencies so
    // GroupRecipesByWorkbench can be unit tested directly.
    internal readonly record struct RecipeWorkbenchGroup(
        ThingDef Workbench,
        List<RecipeDef> Recipes
    );

    // A recipe usable at multiple built workbench types (recipe.AllRecipeUsers) is listed under
    // every one of them rather than just its first, so it's findable regardless of which
    // workbench a player is thinking of.
    internal static List<RecipeWorkbenchGroup> GroupRecipesByWorkbench(
        List<RecipeDef> recipes,
        HashSet<ThingDef> builtWorkTableDefs
    ) =>
        [
            .. recipes
                .SelectMany(recipe =>
                    WorkbenchesFor(recipe)
                        .Where(builtWorkTableDefs.Contains)
                        .Select(workbench => (Workbench: workbench, Recipe: recipe))
                )
                .GroupBy(pair => pair.Workbench)
                .OrderBy(g => g.Key.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new RecipeWorkbenchGroup(g.Key, [.. g.Select(pair => pair.Recipe)])),
        ];

    private void DrawGroupByWorkbenchButton(Rect rect)
    {
        if (_groupByWorkbench)
        {
            Widgets.DrawHighlightSelected(rect);
        }
        Widgets.DrawHighlightIfMouseover(rect);
        using (GUIScope.TextAnchor(TextAnchor.MiddleCenter))
        {
            Widgets.Label(rect, LanguageData.Production.GroupByWorkbench.Self);
        }
        TooltipHandler.TipRegion(rect, LanguageData.Production.GroupByWorkbench.Tip);

        if (Widgets.ButtonInvisible(rect))
        {
            _groupByWorkbench = !_groupByWorkbench;
        }
    }

    private void DrawWorkbenchGroupHeader(
        ScrollViewScope scrollView,
        ref Vector2 cur,
        RecipeWorkbenchGroup group
    )
    {
        var headerRect = new Rect(0f, cur.y, scrollView.ViewRect.width, ListEntryHeight);

        if (!scrollView.CanCull(headerRect.height, headerRect.y))
        {
            var collapsed = _collapsedWorkbenchGroups.Contains(group.Workbench);

            GUI.DrawTexture(headerRect, Resources.SlightlyDarkBackground);
            Widgets.DrawHighlightIfMouseover(headerRect);

            using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
            {
                Widgets.Label(
                    headerRect.TrimLeft(Margin).TrimRight(Margin),
                    (collapsed ? "▶ " : "▼ ")
                        + group.Workbench.LabelCap
                        + $" ({group.Recipes.Count})"
                );
            }

            if (Widgets.ButtonInvisible(headerRect))
            {
                _ = collapsed
                    ? _collapsedWorkbenchGroups.Remove(group.Workbench)
                    : _collapsedWorkbenchGroups.Add(group.Workbench);
            }
        }

        cur.y += headerRect.height;
    }

    // AllRecipeUsers repeats a workbench that a def both inherits and lists itself in recipeUsers.
    private static IEnumerable<ThingDef> WorkbenchesFor(RecipeDef recipe) =>
        recipe.AllRecipeUsers.Distinct();

    private static string WorkbenchNames(RecipeDef recipe) =>
        WorkbenchesFor(recipe).Select(td => td.LabelCap.ToString()).ToCommaList();

    // Kept generic-free and free of GUI/game-state dependencies so it can be unit tested
    // directly, same as GroupRecipesByWorkbench above.
    internal static string BuildRecipeRowLabel(RecipeDef recipe) =>
        $"{recipe.LabelCap}\n<i>{WorkbenchNames(recipe)}</i>";

    // RecipeProductResolvers.RepresentativeThingDef fills a new ThingFilter on every call, which is
    // too expensive to do for each recipe row on every GUI event.
    private readonly Dictionary<RecipeDef, Def?> _recipeIconDefs = [];

    private Def? IconDefFor(RecipeDef recipe)
    {
        if (!_recipeIconDefs.TryGetValue(recipe, out var iconDef))
        {
            iconDef = PickIconDef(recipe);
            _recipeIconDefs[recipe] = iconDef;
        }
        return iconDef;
    }

    // Mirrors the icon pick of vanilla's 'Add bill' menu and Dialog_BillConfig
    // (RecipeDef.UIIconThing/UIIcon), so a recipe has the same icon here as there; e.g. butchery
    // recipes set uiIconThing explicitly (to a nice cut of meat), since their ProducedThingDef is
    // null. Only recipes with neither (mostly other category-based resolvers, like
    // stonecutting/smelting) fall back to the resolver's own representative def.
    internal static Def? PickIconDef(RecipeDef recipe) =>
        recipe.UIIconThing != null || recipe.UIIcon != null
            ? recipe
            : RecipeProductResolvers.RepresentativeThingDef(recipe);

    private void DrawRecipeRow(
        ScrollViewScope scrollView,
        RecipeDef recipe,
        ref Vector2 cur,
        int index
    )
    {
        var row = CullingScrollList.DrawRow(
            scrollView,
            ref cur,
            _recipeRowHeights,
            recipe,
            recipe,
            (r, ref c, width) =>
            {
                var labelText = BuildRecipeRowLabel(r);
                // Reserved even for a recipe without an icon, so that all labels line up.
                const float iconSpace = LargeIconSize + Margin;
                var labelWidth = width - (2 * Margin) - iconSpace;
                var labelHeight = Mathf.Max(
                    RecipeRowHeight,
                    Text.CalcHeight(labelText, labelWidth)
                );
                if (IconDefFor(r) is { } iconDef)
                {
                    var iconRect = new Rect(
                        c.x + Margin,
                        c.y + ((labelHeight - LargeIconSize) / 2f),
                        LargeIconSize,
                        LargeIconSize
                    );
                    Widgets.DefIcon(iconRect, iconDef);
                }
                var labelRect = new Rect(c.x + Margin + iconSpace, c.y, labelWidth, labelHeight);
                IlyvionWidgets.Label(labelRect, labelText, TextAnchor.MiddleLeft);
                c.y += labelHeight;
            }
        );

        if (row is { } drawnRow)
        {
            if (index % 2 == 0)
            {
                Widgets.DrawAltRect(drawnRow);
            }
            Widgets.DrawHighlightIfMouseover(drawnRow);

            if (Widgets.ButtonInvisible(drawnRow))
            {
                var job = (ManagerJob_Production)MakeNewJob()!;
                job.Recipe = recipe;
                Selected = job;
            }
        }
    }

    private void DrawAvailableRecipeList(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        const float groupByButtonWidth = 160f;

        var searchRect = new Rect(
            Margin,
            Margin,
            rect.width - (3 * Margin) - groupByButtonWidth,
            QuickSearchWidget.WidgetHeight
        );
        _quickSearchWidget.OnGUI(searchRect, UpdateVisibleRecipes);

        var groupByRect = new Rect(
            searchRect.xMax + Margin,
            Margin,
            groupByButtonWidth,
            QuickSearchWidget.WidgetHeight
        );
        DrawGroupByWorkbenchButton(groupByRect);

        var listRect = new Rect(
            0f,
            searchRect.yMax + Margin,
            rect.width,
            rect.height - searchRect.yMax - Margin
        );

        using var scrollView = GUIScope.ScrollView(listRect, _availableScrollViewStatus);
        var cur = Vector2.zero;

        if (_groupByWorkbench)
        {
            foreach (var group in WorkbenchGroups)
            {
                DrawWorkbenchGroupHeader(scrollView, ref cur, group);
                if (_collapsedWorkbenchGroups.Contains(group.Workbench))
                {
                    continue;
                }

                for (var i = 0; i < group.Recipes.Count; i++)
                {
                    DrawRecipeRow(scrollView, group.Recipes[i], ref cur, i);
                }
            }
        }
        else
        {
            for (var i = 0; i < _visibleRecipes.Count; i++)
            {
                DrawRecipeRow(scrollView, _visibleRecipes[i], ref cur, i);
            }
        }

        if (_visibleRecipes.Count == 0)
        {
            Widgets.Label(
                new Rect(Margin, cur.y, scrollView.ViewRect.width - (2 * Margin), RecipeRowHeight),
                LanguageData.Production.NoRecipesFound
            );
            cur.y += RecipeRowHeight;
        }

        if (Event.current.type == EventType.Layout)
        {
            scrollView.Height = cur.y;
        }
    }

    protected override void DoMainContent(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        var optionsColumnRect = new Rect(
            rect.xMin,
            rect.yMin,
            rect.width * 3 / 5f,
            rect.height - Margin - ButtonSize.y
        );
        var ingredientsColumnRect = new Rect(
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
            ProductionOptions,
            out var position,
            out var width
        );
        DrawSection(
            ProductionOptions,
            "Recipe",
            ref position,
            width,
            DrawRecipeInfo,
            LanguageData.Production.Recipe
        );
        DrawSection(
            ProductionOptions,
            "Mode",
            ref position,
            width,
            DrawModeSelector,
            LanguageData.Production.Mode.Self
        );
        DrawSection(
            ProductionOptions,
            "Threshold",
            ref position,
            width,
            DrawThreshold,
            LanguageData.Threshold.Self
        );
        // Only added when there's actually a link to show, avoiding an empty section otherwise.
        if (
            SelectedProductionJob.LinkedProducers.Count > 0
            || SelectedProductionJob.AutoTargetFromLinks
            || ComputeLinkedConsumerDemands(SelectedProductionJob).Count > 0
        )
        {
            DrawSection(
                ProductionOptions,
                "LinkedJobs",
                ref position,
                width,
                DrawLinkedJobs,
                LanguageData.Production.LinkedJobs
            );
        }
        DrawSection(
            ProductionOptions,
            "WorkbenchScope",
            ref position,
            width,
            DrawWorkbenchScope,
            LanguageData.Production.WorkbenchScope.Self
        );
        DrawSection(
            ProductionOptions,
            "JobSettings",
            ref position,
            width,
            DrawJobSettings,
            LanguageData.Production.JobSettings
        );
        DrawSection(
            ProductionOptions,
            "ReservedStock",
            ref position,
            width,
            DrawReservedStock,
            LanguageData.Production.ReservedStock.Self
        );
        DrawSection(ProductionOptions, "Status", ref position, width, DrawStatus);
        Widgets_Section.EndSectionColumn(ProductionOptions, position);

        Widgets_Section.BeginSectionColumn(
            ingredientsColumnRect,
            ProductionIngredients,
            out var ingredientsPosition,
            out var ingredientsWidth
        );
        DrawSection(
            ProductionIngredients,
            "Ingredients",
            ref ingredientsPosition,
            ingredientsWidth,
            DrawIngredientShortcuts,
            LanguageData.Production.Ingredients
        );
        // DrawIngredientShortcuts draws a note in its place when there's nothing to choose.
        if (HasIngredientChoices(SelectedProductionJob.Recipe!))
        {
            DrawSection(
                ProductionIngredients,
                "IngredientsList",
                ref ingredientsPosition,
                ingredientsWidth,
                DrawIngredientList
            );
        }
        Widgets_Section.EndSectionColumn(ProductionIngredients, ingredientsPosition);

        DrawManageDeleteButton(buttonRect);
    }

    protected override void PostDeleteSelectedJob()
    {
        Selected = null;
        Tabs.ShowAvailable();
    }

    // Mirrors the level of detail vanilla's own Dialog_BillConfig shows for a recipe (icon,
    // description, work amount, ingredient requirements) — the plain recipe-name label this used
    // to be gave no way to tell recipes apart or judge them without leaving the tab.
    private float DrawRecipeInfo(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;
        var recipe = job.Recipe!;

        var iconDef = IconDefFor(recipe);
        if (iconDef != null)
        {
            var iconRect = new Rect(pos.x, pos.y, RecipeRowHeight, RecipeRowHeight);
            Widgets.DefIcon(iconRect, iconDef);
            if (
                ((iconDef as RecipeDef)?.UIIconThing ?? iconDef as ThingDef) is { } infoCardDef
                && ColonyManagerReduxMod.Settings.ShowInfoCardButtonsWherePossible
            )
            {
                var infoRect = new Rect(
                    iconRect.xMax - SmallIconSize,
                    iconRect.yMax - SmallIconSize,
                    SmallIconSize,
                    SmallIconSize
                );
                _ = Widgets.InfoCardButton(infoRect, infoCardDef);
            }
        }

        var labelRect = new Rect(
            pos.x + RecipeRowHeight + Margin,
            pos.y,
            width - RecipeRowHeight - Margin,
            RecipeRowHeight
        );
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(labelRect, recipe.LabelCap);
        Text.Anchor = TextAnchor.UpperLeft;
        pos.y += RecipeRowHeight + Margin;

        // Built as a single StringBuilder and drawn with one Label call, same as
        // Dialog_BillConfig does, so line spacing matches the bill dialog instead of leaving
        // large gaps from separately-positioned Label calls at ListEntryHeight.
        var text = new StringBuilder();
        if (!recipe.description.NullOrEmpty())
        {
            _ = text.AppendLine(recipe.description);
            _ = text.AppendLine();
        }

        _ = text.AppendLine(
            "WorkAmount".Translate() + ": " + recipe.WorkAmountTotal(null).ToStringWorkAmount()
        );
        _ = text.AppendLine("BillRequires".Translate() + ":");
        foreach (var ingredientCount in recipe.ingredients)
        {
            if (ingredientCount.filter.Summary.NullOrEmpty())
            {
                continue;
            }

            _ = text.AppendLine(
                " - "
                    + recipe.IngredientValueGetter.BillRequirementsDescription(
                        recipe,
                        ingredientCount
                    )
            );
        }

        var textString = text.ToString().TrimEnd();
        var textHeight = Text.CalcHeight(textString, width);
        Widgets.Label(new Rect(pos.x, pos.y, width, textHeight), textString);
        pos.y += textHeight;

        // Recipe swap: only meaningful in MaintainStock mode, where the trigger tracks the
        // recipe's own output — in ConsumeSurplus mode trigger and output are deliberately
        // unrelated, so "another recipe with the same output" isn't a meaningful notion there.
        if (job.Mode == ManagerJob_Production.ProductionMode.MaintainStock)
        {
            var swapCandidates = ComputeRecipeSwapCandidates(job);
            if (swapCandidates.Count > 0)
            {
                var swapRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                if (
                    Widgets.ButtonText(swapRect, LanguageData.Production.OtherRecipesAvailable.Self)
                )
                {
                    Find.WindowStack.Add(
                        new FloatMenu(BuildRecipeSwapOptions(job, swapCandidates))
                    );
                }
                TooltipHandler.TipRegion(
                    swapRect,
                    LanguageData.Production.OtherRecipesAvailable.Tip
                );
                pos.y += ListEntryHeight;
            }
        }

        return pos.y - start.y;
    }

    // Candidate pool: recipes already offered in the Available tab (built, recipe-compatible
    // work table on the map, see Refresh()) whose resolver-derived output overlaps what this
    // job is currently tracking. Reuses that pool instead of a fresh DefDatabase scan.
    private List<RecipeDef> ComputeRecipeSwapCandidates(ManagerJob_Production job)
    {
        var currentOutputs = job.TriggerThreshold.ThresholdFilter.AllowedThingDefs;
        var candidates = new List<RecipeDef>();
        foreach (var candidate in _availableRecipes)
        {
            if (candidate == job.Recipe)
            {
                continue;
            }
            if (RecipeProductResolvers.ResolverFor(candidate) is not { } resolver)
            {
                continue;
            }

            var filter = new ThingFilter();
            resolver.ConfigureFilter(candidate, filter);
            if (ManagerJob_Production.RecipeSharesOutput(filter.AllowedThingDefs, currentOutputs))
            {
                candidates.Add(candidate);
            }
        }
        return candidates;
    }

    // Selecting an option is just job.Recipe = candidate — the setter already tears down and
    // reseeds everything recipe-derived (see ManagerJob_Production.Recipe's setter), leaving
    // the trigger's identity/history and all bill-config settings untouched.
    internal static List<FloatMenuOption> BuildRecipeSwapOptions(
        ManagerJob_Production job,
        List<RecipeDef> candidates
    )
    {
        var opts = new List<FloatMenuOption>();
        foreach (
            var candidate in candidates.OrderBy(
                r => r.LabelCap.ToString(),
                StringComparer.OrdinalIgnoreCase
            )
        )
        {
            var candidateLocal = candidate;
            opts.Add(
                new FloatMenuOption(
                    $"{candidateLocal.LabelCap} ({WorkbenchNames(candidateLocal)})",
                    () => job.Recipe = candidateLocal
                )
            );
        }
        return opts;
    }

    // Same layout/widget as DrawAssignmentModeSelector: one DrawToggle cell per enum value, in a
    // single row.
    private static float DrawModeSelector(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        var modes = Enum.GetValues<ManagerJob_Production.ProductionMode>();
        var cellWidth = width / modes.Length;
        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var mode in modes)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Production.Mode.Of(mode),
                LanguageData.Production.Mode.Tip(mode),
                job.Mode == mode,
                () => job.Mode = mode,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        pos.y += ListEntryHeight;
        return pos.y - start.y;
    }

    private float DrawThreshold(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        if (job.Mode == ManagerJob_Production.ProductionMode.MaintainStock)
        {
            DrawThresholdReadOnly(job, ref pos, width);
        }
        else
        {
            job.TriggerThreshold.DrawTriggerConfig(ref pos, width, ListEntryHeight, targets: []);
        }

        return pos.y - start.y;
    }

    /// <summary>
    /// The tooltip of <see cref="DrawThresholdReadOnly"/>'s label, which isn't clickable.
    /// </summary>
    internal static string ReadOnlyThresholdTooltip(Trigger_Threshold trigger) =>
        trigger.WithCountFailureNote(
            trigger.HasThreshold
                ? LanguageData.Thresholds.ThresholdCountReadOnlyTooltip(
                    trigger.CurrentCountLabel,
                    trigger.TargetLabel
                )
                : LanguageData.Threshold.NoThreshold.Tip
        );

    // MaintainStock mode auto-derives the trigger filter from the recipe (see
    // ConfigureThresholdTriggerFilter), so unlike the full DrawTriggerConfig widget used in
    // ConsumeSurplus mode, this doesn't expose the cog icon that would let a player override
    // that auto-derived filter directly, nor the now-irrelevant "allow any threshold" toggle —
    // only the parts that stay meaningful when trigger == output: the current/target readout,
    // the target-count slider plus an exact-value text field, and the no-threshold and
    // count-all-on-map toggles.
    private void DrawThresholdReadOnly(ManagerJob_Production job, ref Vector2 pos, float width)
    {
        var trigger = job.TriggerThreshold;

        // The slider alone can only land on values a whole pixel apart, which is too coarse to
        // reliably hit an exact target — pair it with a click-to-type field, mirroring the
        // exact-count text field in WindowTriggerThresholdDetails (same re-sync-when-unfocused /
        // red-on-invalid-parse pattern). Placed where that dialog's cog icon would otherwise sit,
        // since that icon (and the dialog it opens) isn't available in MaintainStock mode.
        const float TargetCountFieldWidth = 60f;
        var labelRect = new Rect(
            pos.x,
            pos.y,
            width - TargetCountFieldWidth - Margin,
            ListEntryHeight
        );
        var targetCountFieldRect = new Rect(
            labelRect.xMax + Margin,
            pos.y,
            TargetCountFieldWidth,
            ListEntryHeight
        );
        // StatusTooltip already folds in "(+ N expected)" from ExpectedAdditionalCount when
        // there's a shortfall being worked on (see ManagerJob_Production.ExpectedAdditionalCount),
        // matching how Foraging/Mining/Forestry/Hunting surface expected yield in their own
        // custom labels.
        var label = trigger.StatusTooltip;
        IlyvionWidgets.Label(
            labelRect,
            label,
            ReadOnlyThresholdTooltip(trigger),
            TextAnchor.MiddleLeft
        );
        pos.y += ListEntryHeight;

        // While AutoTargetFromLinks is on, the target is recomputed from linked jobs' demand
        // every gather pass (see ManagerJob_Production.GatherJobDataCoroutine) - the slider and
        // text field are hidden rather than left editable-but-overwritten, since a player
        // typing a value only to see it silently reverted a moment later reads as broken, not
        // as "this field is computed."
        if (!trigger.HasThreshold)
        {
            // There is no target to show or edit.
        }
        else if (job.AutoTargetFromLinks)
        {
            var computedRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            IlyvionWidgets.Label(
                computedRect,
                LanguageData.Production.AutoTargetFromLinks.ComputedTarget.Self(
                    trigger.TargetCount
                ),
                LanguageData.Production.AutoTargetFromLinks.ComputedTarget.Tip,
                TextAnchor.MiddleLeft
            );
            pos.y += ListEntryHeight;
        }
        else if (trigger.IsScaled)
        {
            trigger.DrawTargetSlider(new Rect(pos.x, pos.y, width, SliderHeight));
            pos.y += SliderHeight;
            _scaledFields.Draw(new Rect(pos.x, pos.y, width, ListEntryHeight), trigger);
            pos.y += ListEntryHeight;
        }
        else
        {
            var sliderRect = new Rect(pos.x, pos.y, width, SliderHeight);
            pos.y += SliderHeight;
            trigger.TargetCount = (int)
                Widgets.HorizontalSlider(
                    sliderRect,
                    trigger.TargetCount,
                    0,
                    trigger.MaxUpperThreshold
                );

            if (GUI.GetNameOfFocusedControl() != TargetCountControlName)
            {
                _targetCountInput = trigger.TargetCount.ToString(CultureInfo.InvariantCulture);
            }
            var oldColor = GUI.color;
            if (int.TryParse(_targetCountInput, out var typedTargetCount) && typedTargetCount >= 0)
            {
                trigger.TargetCount = typedTargetCount;
                if (trigger.TargetCount > trigger.MaxUpperThreshold)
                {
                    trigger.MaxUpperThreshold = trigger.TargetCount;
                }
            }
            else
            {
                GUI.color = new Color(1f, 0f, 0f);
            }
            _targetCountInput = Widgets_TextField.TextField(
                targetCountFieldRect,
                _targetCountInput,
                TargetCountControlName
            );
            GUI.color = oldColor;
        }

        var hadThreshold = trigger.HasThreshold;
        var noThreshold = !hadThreshold;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Threshold.NoThreshold.Self,
            LanguageData.Threshold.NoThreshold.Tip,
            ref noThreshold
        );
        if (noThreshold == hadThreshold)
        {
            trigger.Op = noThreshold ? Trigger_Threshold.Ops.NoThreshold : trigger.DefaultOp;
        }
        if (!job.AutoTargetFromLinks)
        {
            trigger.DrawScaledConfig(ref pos, width, ListEntryHeight);
        }

        var countAllOnMapRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        var countAllOnMap = trigger.CountAllOnMap;
        Utilities.DrawToggle(
            countAllOnMapRect,
            LanguageData.Threshold.CountAllOnMap.Self,
            LanguageData.Threshold.CountAllOnMap.Tip,
            ref countAllOnMap,
            true
        );
        trigger.CountAllOnMap = countAllOnMap;
        trigger.DrawCountInstalledBuildingsToggle(ref pos, width);

        if (ManagerJob_Production.AnyHasQuality(trigger.ThresholdFilter.AllowedThingDefs))
        {
            var qualityRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            pos.y += ListEntryHeight;
            var qualityRange = job.CountedQualityRange;
            Widgets.QualityRange(qualityRect, QualityRangeControlId, ref qualityRange);
            if (qualityRange != job.CountedQualityRange)
            {
                job.CountedQualityRange = qualityRange;
            }
            TooltipHandler.TipRegion(qualityRect, LanguageData.Production.QualityRange.Tip);
        }
    }

    // Job linking: a dedicated section so both directions of a link (a producer's "who consumes
    // me" list and a consumer's "who do I link to" list) get equal, uncramped space instead of
    // being squeezed into the Threshold section or the ingredient list, neither of which has
    // room for a multi-line row. Rendered right under Threshold since it's conceptually still
    // about "what target this job is aiming for," just broken out for space. Call site
    // (DoMainContent) only adds this section at all when there's something to show, avoiding an
    // empty section otherwise.
    private float DrawLinkedJobs(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        if (job.LinkedProducers.Count > 0)
        {
            DrawLinkedProducers(job, ref pos, width);
        }

        DrawLinkedConsumers(job, ref pos, width);

        return pos.y - start.y;
    }

    // Consumer-side: how much of this job's own target a linked producer should keep enough
    // stock buffered for, plus every producer job this job currently links an ingredient to.
    private void DrawLinkedProducers(ManagerJob_Production job, ref Vector2 pos, float width)
    {
        if (job.Mode == ManagerJob_Production.ProductionMode.MaintainStock)
        {
            DrawLinkedDemandBufferCount(job, ref pos, width);
        }

        foreach (
            var producer in job.LinkedProducers.OrderBy(
                GetSubLabel,
                StringComparer.OrdinalIgnoreCase
            )
        )
        {
            var covered =
                producer.Recipe != null
                    ? job
                        .AllowedIngredients.Where(
                            ManagerJob_Production.ResolvedOutputDefs(producer.Recipe).Contains
                        )
                        .ToList()
                    : [];
            var (summary, tooltip) = SummarizeCoveredIngredients(covered);
            pos.y += DrawLinkRow(
                pos,
                width,
                producer,
                LanguageData.Production.LinkedRow.Supplies(summary),
                tooltip
            );
        }
    }

    // How many of this job's own product a linked producer should keep enough ingredient stock
    // to build from empty (ManagerJob_Production.LinkedDemandBufferCount) — clamped to
    // [1, TargetCount], or [1, MaxUpperThreshold] without a threshold, here purely for slider
    // bounds; the field itself is clamped at read time instead (see that field's own doc
    // comment), so this doesn't need to write back a clamped value on every frame.
    private static void DrawLinkedDemandBufferCount(
        ManagerJob_Production job,
        ref Vector2 pos,
        float width
    )
    {
        var trigger = job.TriggerThreshold;
        var maxCount = Math.Max(
            1,
            trigger.HasThreshold ? trigger.TargetCount : trigger.MaxUpperThreshold
        );
        var bufferCount = Math.Min(Math.Max(1, job.LinkedDemandBufferCount), maxCount);

        var labelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        IlyvionWidgets.Label(
            labelRect,
            LanguageData.Production.LinkedDemandBufferCount.Self(bufferCount),
            LanguageData.Production.LinkedDemandBufferCount.Tip,
            TextAnchor.MiddleLeft
        );
        pos.y += ListEntryHeight;

        var sliderRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        job.LinkedDemandBufferCount = (int)
            Widgets.HorizontalSlider(sliderRect, bufferCount, 1, maxCount);
        pos.y += ListEntryHeight;
    }

    // Names beyond this many are collapsed into "and N more" inline, with the full list moved
    // to the row's tooltip instead — a covered-ingredient list is very often "every allowed meat
    // type" or similar, and spelling all of them out inline was the single biggest source of the
    // section reading as an unreadable wall of text.
    private const int MaxLinkedIngredientNamesShown = 3;

    private static (string Summary, string? Tooltip) SummarizeCoveredIngredients(
        List<ThingDef> covered
    )
    {
        var names = covered.Select(t => t.LabelCap.ToString()).ToList();
        if (names.Count <= MaxLinkedIngredientNamesShown)
        {
            return (names.ToCommaList(), null);
        }

        var shown = names.Take(MaxLinkedIngredientNamesShown).ToCommaList();
        var summary = LanguageData.Production.LinkedRow.SuppliesMore(
            shown,
            names.Count - MaxLinkedIngredientNamesShown
        );
        return (summary, names.ToCommaList());
    }

    // Producer-side: the auto-target toggle/aggregation choice, plus every job currently linked
    // to consume this job's output, each paired with the demand it's contributing.
    private void DrawLinkedConsumers(ManagerJob_Production job, ref Vector2 pos, float width)
    {
        var consumerDemands = ComputeLinkedConsumerDemands(job);
        // Kept visible even with zero current consumers as long as AutoTargetFromLinks is
        // already on, so a job that lost all its linked consumers (e.g. they were deleted)
        // still has a way to turn the toggle back off instead of getting stuck silently
        // targeting zero with no UI to fix it.
        if (consumerDemands.Count == 0 && !job.AutoTargetFromLinks)
        {
            return;
        }

        var toggleRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            toggleRect,
            LanguageData.Production.AutoTargetFromLinks.Self,
            LanguageData.Production.AutoTargetFromLinks.Tip,
            ref job.AutoTargetFromLinks
        );
        pos.y += ListEntryHeight;

        var restrictToggleRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Utilities.DrawToggle(
            restrictToggleRect,
            LanguageData.Production.AutoRestrictIngredientsFromLinks.Self,
            LanguageData.Production.AutoRestrictIngredientsFromLinks.Tip,
            ref job.AutoRestrictIngredientsFromLinks
        );
        pos.y += ListEntryHeight;

        if (job.AutoTargetFromLinks)
        {
            var modes = Enum.GetValues<ManagerJob_Production.LinkedDemandAggregation>();
            var cellWidth = width / modes.Length;
            var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);
            foreach (var mode in modes)
            {
                Utilities.DrawToggle(
                    cellRect,
                    LanguageData.Production.DemandAggregation.Self(mode),
                    LanguageData.Production.DemandAggregation.Tip(mode),
                    job.DemandAggregation == mode,
                    () => job.DemandAggregation = mode,
                    () => { },
                    wrap: false
                );
                cellRect.x += cellWidth;
            }
            pos.y += ListEntryHeight;
        }

        foreach (var (consumer, coveredIngredients, demand) in consumerDemands)
        {
            var (summary, tooltip) = SummarizeCoveredIngredients(coveredIngredients);
            pos.y += DrawLinkRow(
                pos,
                width,
                consumer,
                LanguageData.Production.LinkedRow.SuppliesWithDemand(summary, demand),
                tooltip
            );
        }
    }

    // Two-line row (job sub-label + italic detail) mirroring DrawAvailableRecipeList's own row
    // style, shared by both directions of a job link so they read as one visual idiom instead of
    // two competing single-line summaries. An optional tooltip carries the full, untruncated
    // ingredient list when SummarizeCoveredIngredients has collapsed it for the inline detail.
    private float DrawLinkRow(
        Vector2 pos,
        float width,
        ManagerJob target,
        string detail,
        string? tooltip = null
    )
    {
        var text = $"{GetSubLabel(target)}\n<i>{detail}</i>";
        var height = Text.CalcHeight(text, width);
        var rowRect = new Rect(pos.x, pos.y, width, height);
        Widgets.DrawHighlightIfMouseover(rowRect);
        if (tooltip != null)
        {
            TooltipHandler.TipRegion(rowRect, tooltip);
        }
        if (Widgets.ButtonInvisible(rowRect))
        {
            Selected = target;
        }
        IlyvionWidgets.Label(rowRect, text, TextAnchor.UpperLeft);
        return height;
    }

    // Which raw materials managed bills are actually allowed to consume (Bill.ingredientFilter),
    // as opposed to DrawThreshold's filter (what's counted toward the trigger). The sync toggle
    // is only shown in ConsumeSurplus mode: in MaintainStock the threshold filter is output-typed
    // and has no relationship to ingredients at all, so syncing wouldn't mean anything there.
    // Kept in its own section, separate from DrawIngredientList, matching Foraging's
    // DrawPlantShortcuts/DrawPlantList split.
    private static float DrawIngredientShortcuts(
        ManagerJob_Production job,
        Vector2 pos,
        float width
    )
    {
        var start = pos;

        if (job.Mode == ManagerJob_Production.ProductionMode.ConsumeSurplus)
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.SyncFilterAndAllowed,
                LanguageData.Production.SyncFilterAndAllowed.Tip,
                ref job.SyncFilterAndAllowed
            );
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Production.ConsumeSurplusPerIngredient.Self,
                LanguageData.Production.ConsumeSurplusPerIngredient.Tip,
                ref job.ConsumeSurplusPerIngredient
            );
        }

        var allIngredients = ManagerJob_Production
            .OptionalRecipeIngredientOptions(job.Recipe!)
            .ToList();

        if (allIngredients.Count == 0)
        {
            var note = LanguageData.Production.NoIngredientChoices;
            var noteHeight = Mathf.Max(ListEntryHeight, Text.CalcHeight(note, width));
            Widgets.Label(new Rect(pos.x, pos.y, width, noteHeight), note);
            pos.y += noteHeight;
            return pos.y - start.y;
        }

        void SetAllowed(ThingDef thingDef, bool allow)
        {
            job.SetIngredientAllowed(thingDef, allow);
        }

        pos.y += DrawShortcutRows(
            pos,
            width,
            allIngredients,
            job.AllowedIngredients,
            SetAllowed,
            []
        );

        foreach (
            var category in ManagerJob_Production
                .GroupIngredientsByCategory(allIngredients)
                .OrderBy(g => g.Key.LabelCap.Resolve(), StringComparer.OrdinalIgnoreCase)
        )
        {
            DrawShortcutRow(
                ref pos.y,
                pos.x,
                width,
                [.. category],
                allIngredients,
                job.AllowedIngredients,
                SetAllowed,
                category.Key.LabelCap,
                LanguageData.Production.IngredientCategory.Tip(category.Key.label)
            );
        }

        return pos.y - start.y;
    }

    // Candidate recipes that could supply the given ingredient, reusing _availableRecipes
    // (already "has a resolver and a built work table", see Refresh()) the same way
    // ComputeRecipeSwapCandidates does — just checking a single ThingDef instead of
    // set-intersecting two filters.
    private List<RecipeDef> ComputeIngredientSourceCandidates(ThingDef ingredient)
    {
        var candidates = new List<RecipeDef>();
        foreach (var candidate in _availableRecipes)
        {
            if (ManagerJob_Production.ResolvedOutputDefs(candidate).Contains(ingredient))
            {
                candidates.Add(candidate);
            }
        }
        return candidates;
    }

    // Existing MaintainStock jobs (other than the consumer itself, and excluding any already
    // linked - those are offered as "unlink" instead) whose resolved output includes the given
    // ingredient and wouldn't create a cycle if linked to.
    private List<ManagerJob_Production> ComputeExistingProducerCandidates(
        ManagerJob_Production consumer,
        ThingDef ingredient
    )
    {
        var candidates = new List<ManagerJob_Production>();
        foreach (var job in Manager.JobTracker.JobsOfType<ManagerJob_Production>())
        {
            if (
                job == consumer
                || job.Mode != ManagerJob_Production.ProductionMode.MaintainStock
                || job.Recipe == null
                || consumer.LinkedProducers.Contains(job)
                || !ManagerJob_Production.ResolvedOutputDefs(job.Recipe).Contains(ingredient)
            )
            {
                continue;
            }

            if (ManagerJob_Production.WouldCreateCycle(consumer, job, j => j.LinkedProducers))
            {
                continue;
            }

            candidates.Add(job);
        }
        return candidates;
    }

    // FloatMenu idiom, same shape as BuildRecipeSwapOptions/BuildStoreModeOptions: unlink any
    // currently-linked producer that covers this ingredient, link to an existing eligible job
    // (job-level - covers every currently-allowed ingredient that job produces, not just this
    // one row), or create a new one.
    private List<FloatMenuOption> BuildIngredientLinkOptions(
        ManagerJob_Production job,
        ThingDef ingredient
    )
    {
        var opts = new List<FloatMenuOption>();

        foreach (
            var linked in job
                .LinkedProducers.Where(p =>
                    p.Recipe != null
                    && ManagerJob_Production.ResolvedOutputDefs(p.Recipe).Contains(ingredient)
                )
                .OrderBy(GetSubLabel, StringComparer.OrdinalIgnoreCase)
        )
        {
            var linkedLocal = linked;
            opts.Add(
                new FloatMenuOption(
                    LanguageData.Production.Unlink(GetSubLabel(linkedLocal)),
                    () => job.LinkedProducers.Remove(linkedLocal)
                )
            );
        }

        foreach (
            var producer in ComputeExistingProducerCandidates(job, ingredient)
                .OrderBy(GetSubLabel, StringComparer.OrdinalIgnoreCase)
        )
        {
            var producerLocal = producer;
            opts.Add(
                new FloatMenuOption(
                    LanguageData.Production.LinkToExisting(GetSubLabel(producerLocal)),
                    () => job.LinkedProducers.Add(producerLocal)
                )
            );
        }

        foreach (
            var recipe in ComputeIngredientSourceCandidates(ingredient)
                .OrderBy(r => r.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
        )
        {
            var recipeLocal = recipe;
            opts.Add(
                new FloatMenuOption(
                    LanguageData.Production.CreateLinkedJob(recipeLocal.LabelCap),
                    () => CreateLinkedProducerJob(job, recipeLocal)
                )
            );
        }

        return opts;
    }

    // The new job defaults both AutoTargetFromLinks and AutoRestrictIngredientsFromLinks to
    // true: that's the entire point of choosing "create new job" from a link menu, so requiring
    // manual steps to enable them would be poor UX. Immediately managed (not left in the
    // Available-tab-style unmanaged state) so it starts working right away, same as clicking a
    // row in the Available tab followed by "Manage" would.
    private void CreateLinkedProducerJob(ManagerJob_Production consumer, RecipeDef recipe)
    {
        var producer = (ManagerJob_Production)MakeNewJob()!;
        producer.Recipe = recipe;
        producer.AutoTargetFromLinks = true;
        producer.AutoRestrictIngredientsFromLinks = true;
        producer.IsManaged = true;
        Manager.JobTracker.Add(producer);
        _ = consumer.LinkedProducers.Add(producer);
        Refresh();
    }

    // Every job (of any mode — a ConsumeSurplus consumer can still link a producer for
    // documentation/traceability, it just never contributes a demand number) currently linking
    // to this producer, paired with which of its currently-allowed ingredients this producer
    // actually covers and the resulting combined demand (0 for a ConsumeSurplus consumer, which
    // has no bounded demand to compute).
    private List<(
        ManagerJob_Production Consumer,
        List<ThingDef> CoveredIngredients,
        int Demand
    )> ComputeLinkedConsumerDemands(ManagerJob_Production producer)
    {
        if (producer.Recipe == null)
        {
            return [];
        }

        var myOutputs = ManagerJob_Production.ResolvedOutputDefs(producer.Recipe).ToHashSet();
        var result = new List<(ManagerJob_Production, List<ThingDef>, int)>();
        foreach (var consumer in Manager.JobTracker.JobsOfType<ManagerJob_Production>())
        {
            if (!consumer.LinkedProducers.Contains(producer))
            {
                continue;
            }

            var covered = consumer.AllowedIngredients.Where(myOutputs.Contains).ToList();
            var demand =
                consumer.Mode == ManagerJob_Production.ProductionMode.MaintainStock
                && consumer.Recipe != null
                    ? ManagerJob_Production.ComputeIngredientDemand(
                        consumer.Recipe,
                        consumer.LinkedDemandCount,
                        covered
                    )
                    : 0;
            result.Add((consumer, covered, demand));
        }
        return result;
    }

    /// <summary>
    /// Whether <paramref name="recipe"/> has any ingredient the player can allow or disallow,
    /// i.e. any <see cref="ManagerJob_Production.OptionalRecipeIngredientOptions"/>.
    /// </summary>
    internal static bool HasIngredientChoices(RecipeDef recipe) =>
        ManagerJob_Production.OptionalRecipeIngredientOptions(recipe).Any();

    private float DrawIngredientList(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        pos.y += Utilities.DrawToggleDefList(
            pos,
            width,
            ManagerJob_Production.OptionalRecipeIngredientOptions(job.Recipe!),
            job.AllowedIngredients.Contains,
            (thingDef, allow) => job.SetIngredientAllowed(thingDef, allow),
            thingDef => thingDef.LabelCap,
            thingDef => (TipSignal)thingDef.LabelCap,
            (rect, thingDef) => Widgets.InfoCardButton(rect, thingDef),
            (rect, thingDef, _) => DrawIngredientLinkIcon(job, rect, thingDef)
        );

        return pos.y - start.y;
    }

    // Drawn to the left of DrawToggleDefList's own checkbox icon (one SmallIconSize+Margin slot
    // further left, the same slot DrawToggle's "expensive" icon would occupy) — filled when a
    // currently-linked producer covers this ingredient, outlined when linkable but not covered
    // by any current link, absent entirely when no producing recipe exists for this def at all.
    // Linking is job-level (see ManagerJob_Production.LinkedProducers): the icon reflects
    // whether *any* linked producer happens to cover this specific row, not a per-row link of
    // its own.
    private float DrawIngredientLinkIcon(ManagerJob_Production job, Rect rowRect, ThingDef thingDef)
    {
        // Linking only makes sense once this job actually exists as a manageable job - an
        // unmanaged job (still being set up from the Available tab) has no stable identity for
        // another job's LinkedProducers to point at yet.
        if (!job.IsManaged)
        {
            return rowRect.xMax;
        }

        var coveringProducers = job
            .LinkedProducers.Where(p =>
                p.Recipe != null
                && ManagerJob_Production.ResolvedOutputDefs(p.Recipe).Contains(thingDef)
            )
            .ToList();
        var linked = coveringProducers.Count > 0;
        if (!linked && ComputeIngredientSourceCandidates(thingDef).Count == 0)
        {
            return rowRect.xMax;
        }

        var iconRect = new Rect(
            rowRect.xMax - (2 * (SmallIconSize + Margin)),
            0f,
            SmallIconSize,
            SmallIconSize
        ).CenteredOnYIn(rowRect);

        GUI.DrawTexture(iconRect, linked ? Resources.LinkLinked : Resources.LinkUnlinked);
        TooltipHandler.TipRegion(
            iconRect,
            linked
                ? LanguageData.Production.IngredientLinked.Tip(
                    coveringProducers.Select(GetSubLabel).ToCommaList()
                )
                : LanguageData.Production.IngredientNotLinked.Tip
        );
        Widgets.DrawHighlightIfMouseover(iconRect);
        if (Widgets.ButtonInvisible(iconRect))
        {
            Find.WindowStack.Add(new FloatMenu(BuildIngredientLinkOptions(job, thingDef)));
        }

        return iconRect.xMin;
    }

    // Combines skill range, ingredient radius and store mode into a single section instead of
    // one section per setting; each sub-widget already carries its own inline label, so a
    // section header per setting was just wasted vertical space.
    private static float DrawJobSettings(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        if (job.Recipe?.workSkill != null)
        {
            pos.y += DrawSkillRange(job, pos, width);
        }
        pos.y += DrawIngredientRadius(job, pos, width);
        pos.y += DrawStoreMode(job, pos, width);

        return pos.y - start.y;
    }

    // Every ingredient this job could actually consume that also has a configured reserve
    // (global default or job-level override) — the set worth showing an editable row for. An
    // ingredient with neither can still be given a job-only reserve via DrawReservedStock's
    // "Add reserved resource" button, at which point it starts showing up here too.
    private static List<ThingDef> ComputeRelevantReservedIngredients(ManagerJob_Production job) =>
        job.Recipe == null
            ? []
            :
            [
                .. ManagerJob_Production
                    .AllRecipeIngredientOptions(job.Recipe)
                    .Where(td =>
                        job.ReservedStockOverrides.ContainsKey(td)
                        || job.ManagerSettings.ReservedStock.ContainsKey(td)
                    )
                    .OrderBy(td => td.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase),
            ];

    private readonly Dictionary<ThingDef, string> _reservedStockInputBuffers = [];

    private float DrawReservedStock(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        foreach (var ingredientDef in ComputeRelevantReservedIngredients(job))
        {
            pos.y += DrawReservedStockRow(job, ingredientDef, pos, width);
        }

        var addRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        if (Widgets.ButtonText(addRect, LanguageData.Production.AddReservedStock))
        {
            Find.WindowStack.Add(new FloatMenu(BuildAddJobReservedStockOptions(job)));
        }
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    // Lets a job reserve stock of one of its own ingredients even when that ingredient has no
    // mod-wide default reserve set at all — only ingredients not already shown as a row (no
    // override and no global default) are offered here.
    private static List<FloatMenuOption> BuildAddJobReservedStockOptions(ManagerJob_Production job)
    {
        var opts = new List<FloatMenuOption>();
        var relevant = ComputeRelevantReservedIngredients(job).ToHashSet();
        foreach (
            var ingredientDef in ManagerJob_Production
                .AllRecipeIngredientOptions(job.Recipe!)
                .Where(td => !relevant.Contains(td))
                .OrderBy(td => td.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase)
        )
        {
            var ingredientDefLocal = ingredientDef;
            opts.Add(
                new FloatMenuOption(
                    ingredientDefLocal.LabelCap,
                    () => job.ReservedStockOverrides[ingredientDefLocal] = 0
                )
            );
        }
        return opts;
    }

    private float DrawReservedStockRow(
        ManagerJob_Production job,
        ThingDef ingredientDef,
        Vector2 pos,
        float width
    )
    {
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        var isOverridden = job.ReservedStockOverrides.ContainsKey(ingredientDef);
        var resetRect = new Rect(
            rowRect.xMax - ListEntryHeight,
            rowRect.y,
            ListEntryHeight,
            ListEntryHeight
        );
        var fieldRect = new Rect(resetRect.xMin - 60f - Margin, rowRect.y, 60f, ListEntryHeight);
        var iconRect = new Rect(rowRect.x, rowRect.y, ListEntryHeight, ListEntryHeight);
        var labelRect = new Rect(
            iconRect.xMax + Margin,
            rowRect.y,
            fieldRect.xMin - iconRect.xMax - (2 * Margin),
            ListEntryHeight
        );

        Widgets.DefIcon(iconRect, ingredientDef);
        IlyvionWidgets.Label(labelRect, ingredientDef.LabelCap, TextAnchor.MiddleLeft);

        if (!_reservedStockInputBuffers.TryGetValue(ingredientDef, out var buffer))
        {
            buffer = job.GetEffectiveReservedStock(ingredientDef)
                .ToString(CultureInfo.InvariantCulture);
        }
        var oldColor = GUI.color;
        if (!isOverridden)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
        }
        buffer = Widgets_TextField.TextField(
            fieldRect,
            buffer,
            $"ReservedStockOverride_{job.GetUniqueLoadID()}_{ingredientDef.defName}"
        );
        GUI.color = oldColor;
        var hasGlobalDefault = job.ManagerSettings.ReservedStock.ContainsKey(ingredientDef);
        if (int.TryParse(buffer, out var parsed) && parsed >= 0)
        {
            // Only actually record an override once it differs from the global default (or one
            // already exists) — otherwise the mere act of drawing this row (which seeds the
            // buffer from the effective/global value) would silently create a no-op override on
            // the very first frame, permanently hiding the "not yet overridden" grey styling. A
            // row with no global default at all (added via "Add reserved resource") has nothing
            // to compare against, so any parsed value is recorded as an override.
            var globalDefault = job.ManagerSettings.ReservedStock.GetValueOrDefault(
                ingredientDef,
                0
            );
            if (isOverridden || !hasGlobalDefault || parsed != globalDefault)
            {
                job.ReservedStockOverrides[ingredientDef] = parsed;
                isOverridden = true;
            }
        }
        _reservedStockInputBuffers[ingredientDef] = buffer;

        TooltipHandler.TipRegion(fieldRect, LanguageData.Production.ReservedStock.JobOverride.Tip);

        if (isOverridden)
        {
            if (
                Widgets.ButtonImage(
                    resetRect,
                    TexButton.Delete,
                    Color.white,
                    GenUI.SubtleMouseoverColor
                )
            )
            {
                _ = job.ReservedStockOverrides.Remove(ingredientDef);
                _ = _reservedStockInputBuffers.Remove(ingredientDef);
                SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            }
            TooltipHandler.TipRegion(
                resetRect,
                (
                    hasGlobalDefault
                        ? LanguageData.Keys.Production.ReservedStock.ResetToGlobal
                        : LanguageData.Keys.Production.ReservedStock.Remove
                ).Translate()
            );
        }

        return ListEntryHeight;
    }

    private static float DrawSkillRange(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;
        var workSkill = job.Recipe!.workSkill!;

        var labelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Widgets.Label(labelRect, LanguageData.Production.SkillRange.Label(workSkill.LabelCap));
        pos.y += ListEntryHeight;

        var rangeRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Widgets.IntRange(
            rangeRect,
            job.GetHashCode(),
            ref job.AllowedSkillRange,
            0,
            ManagerJob_Production.MaxAllowedSkillLevel()
        );
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    // Mirrors vanilla Dialog_BillConfig.DoIngredientConfigPane's radius sub-widget: a label
    // showing the current radius (or "Unlimited" once it hits 999) above a 3-100 slider that
    // snaps to unlimited at its top end.
    private static float DrawIngredientRadius(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        var labelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        var valueLabel =
            job.IngredientSearchRadius >= 999f
                ? "Unlimited".Translate().ToString()
                : job.IngredientSearchRadius.ToString("F0", CultureInfo.InvariantCulture);
        Widgets.Label(labelRect, "IngredientSearchRadius".Translate() + ": " + valueLabel);
        pos.y += ListEntryHeight;

        var sliderRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        var displayedRadius = job.IngredientSearchRadius > 100f ? 100f : job.IngredientSearchRadius;
        var newRadius = Widgets.HorizontalSlider(sliderRect, displayedRadius, 3f, 100f);
        job.IngredientSearchRadius = newRadius >= 100f ? 999f : newRadius;
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    // Mirrors vanilla Dialog_BillConfig.DoWindowContents' store-mode button + FloatMenu, and
    // FillOutputDropdownOptions/FillSlotGroupOptions/ShouldCollapseGroup for populating it with
    // every stockpile zone/storage building/storage group on the map.
    private static float DrawStoreMode(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        var buttonRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        if (Widgets.ButtonText(buttonRect, job.StoreModeLabel))
        {
            Find.WindowStack.Add(new FloatMenu(BuildStoreModeOptions(job)));
        }
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    private static List<FloatMenuOption> BuildStoreModeOptions(ManagerJob_Production job)
    {
        var opts = new List<FloatMenuOption>();
        foreach (
            var storeModeDef in DefDatabase<BillStoreModeDef>.AllDefsListForReading.OrderBy(sm =>
                sm.listOrder
            )
        )
        {
            if (storeModeDef == BillStoreModeDefOf.SpecificStockpile)
            {
                FillSpecificStockpileOptions(job, opts);
                continue;
            }

            var storeModeDefLocal = storeModeDef;
            opts.Add(
                new FloatMenuOption(
                    storeModeDefLocal.LabelCap,
                    () =>
                    {
                        job.StoreMode = storeModeDefLocal;
                        job.StoreGroup = null;
                    }
                )
            );
        }
        return opts;
    }

    private static void FillSpecificStockpileOptions(
        ManagerJob_Production job,
        List<FloatMenuOption> opts
    )
    {
        var prefix = BillStoreModeDefOf.SpecificStockpile.LabelCap;
        var groupsByLabel = new Dictionary<string, List<ISlotGroup>>();
        foreach (
            var slotGroup in job.Manager.map.haulDestinationManager.AllGroupsListInPriorityOrder
        )
        {
            if (slotGroup.StorageGroup != null)
            {
                var storageGroup = slotGroup.StorageGroup;
                if (!groupsByLabel.TryGetValue(storageGroup.GroupingLabel, out var list))
                {
                    groupsByLabel[storageGroup.GroupingLabel] = list = [];
                }
                if (!list.Contains(storageGroup))
                {
                    list.Add(storageGroup);
                }
            }
            else if (slotGroup.parent is not Building_Storage or IRenameable)
            {
                if (!groupsByLabel.TryGetValue(slotGroup.GroupingLabel, out var list))
                {
                    groupsByLabel[slotGroup.GroupingLabel] = list = [];
                }
                list.Add(slotGroup);
            }
        }

        var orderedGroups = groupsByLabel
            .OrderBy(kvp => kvp.Value.Count > 0 ? kvp.Value[0].GroupingOrder : 0)
            .ToList();
        foreach (var (label, groups) in orderedGroups)
        {
            var collapse =
                groups.Count > 2
                && groupsByLabel.Any(kvp => kvp.Key != label && kvp.Value.Count > 0);
            if (collapse)
            {
                opts.Add(
                    new FloatMenuOption(
                        label,
                        () =>
                            Find.WindowStack.Add(
                                new FloatMenu(FillSlotGroupOptions(job, groups, prefix))
                            )
                    )
                );
            }
        }
        foreach (var (label, groups) in orderedGroups)
        {
            var collapse =
                groups.Count > 2
                && groupsByLabel.Any(kvp => kvp.Key != label && kvp.Value.Count > 0);
            if (!collapse)
            {
                opts.AddRange(FillSlotGroupOptions(job, groups, prefix));
            }
        }
    }

    private static List<FloatMenuOption> FillSlotGroupOptions(
        ManagerJob_Production job,
        List<ISlotGroup> groups,
        string prefix
    )
    {
        var opts = new List<FloatMenuOption>();
        foreach (var group in groups)
        {
            var groupLocal = group;
            var label = string.Format(
                CultureInfo.InvariantCulture,
                prefix,
                SlotGroup.GetGroupLabel(groupLocal)
            );

            if (!CanPossiblyStore(job, groupLocal))
            {
                opts.Add(
                    new FloatMenuOption(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} ({1})",
                            label,
                            "IncompatibleLower".Translate()
                        ),
                        null
                    )
                );
                continue;
            }

            opts.Add(
                new FloatMenuOption(
                    label,
                    () =>
                    {
                        job.StoreMode = BillStoreModeDefOf.SpecificStockpile;
                        job.StoreGroup = groupLocal;
                    }
                )
            );
        }
        return opts;
    }

    // Mirrors vanilla RecipeWorkerCounter.CanPossiblyStore: checks the slot group's storage
    // filter against whatever the recipe's registered RecipeProductResolver says the recipe
    // actually produces — a single ThingDef for simple recipes, or every def in a category for
    // e.g. butchery/stonecutting. This is always the recipe's output, regardless of job mode:
    // in ConsumeSurplus mode, TriggerThreshold.ThresholdFilter is seeded from the recipe's raw
    // ingredients (what triggers the bill), not its product, so checking it here would filter
    // stockpiles by the wrong side of the recipe. A recipe with no registered resolver at all
    // can't currently be tracked by this job, so it's treated as always compatible (matches
    // vanilla's own fallback when CanCountProducts is false).
    private static bool CanPossiblyStore(ManagerJob_Production job, ISlotGroup slotGroup) =>
        CanPossiblyStore(
            RecipeProductResolvers.ResolverFor(job.Recipe!),
            job.Recipe!,
            slotGroup.Settings.AllowedToAccept
        );

    /// <summary>
    /// Same decision as <see cref="CanPossiblyStore(ManagerJob_Production, ISlotGroup)"/>, but
    /// takes an already-resolved <paramref name="resolver"/> and a plain acceptance predicate
    /// instead of a live job/slot group — kept separate so the resolver-vs-mode logic is
    /// unit-testable without a live <see cref="DefDatabase{T}"/> or <see cref="ISlotGroup"/>.
    /// </summary>
    internal static bool CanPossiblyStore(
        RecipeProductResolver? resolver,
        RecipeDef recipe,
        Func<ThingDef, bool> canAccept
    )
    {
        if (resolver is null)
        {
            return true;
        }

        var filter = new ThingFilter();
        resolver.ConfigureFilter(recipe, filter);
        return filter.AllowedThingDefs.Any(canAccept);
    }

    private static float DrawStatus(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        var liveManagedBills = job.LiveManagedBills.ToList();
        var headerRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        Widgets.Label(headerRect, LanguageData.Production.ManagedBillCount(liveManagedBills.Count));
        pos.y += ListEntryHeight;

        // AddManagedBill only ever puts one managed bill on a given work table's billStack
        // (see the job's own liveManagedBills.Find(b => b.billStack == workTable.billStack)
        // matching elsewhere in this class), so each managed bill maps to exactly one distinct
        // work table — no grouping/counting needed here.
        foreach (var bill in liveManagedBills)
        {
            if (bill.billStack.billGiver is not Building_WorkTable workTable)
            {
                continue;
            }

            var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            if (!Widgets_Section.CanCull(rowRect.y, rowRect.height))
            {
                Widgets.DrawHighlightIfMouseover(rowRect);
                if (Widgets.ButtonInvisible(rowRect))
                {
                    CameraJumper.TryJumpAndSelect(workTable);
                    // Selecting alone only shows the "Bills" tab button, same as clicking the
                    // work table in the world would — it doesn't open the tab itself. CurTabs
                    // (what OpenTab searches) is computed live from the current selection, so
                    // this is safe to call immediately after TryJumpAndSelect.
                    _ = InspectPaneUtility.OpenTab(typeof(ITab_Bills));
                }

                var iconRect = new Rect(rowRect.x, rowRect.y, ListEntryHeight, ListEntryHeight);
                Widgets.DefIcon(iconRect, workTable.def);

                var labelRect = new Rect(
                    iconRect.xMax + Margin,
                    rowRect.y,
                    rowRect.width - iconRect.width - (2 * Margin),
                    rowRect.height
                );
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(labelRect, workTable.LabelCap);
                Text.Anchor = TextAnchor.UpperLeft;

                // Same "hover to pan/point the camera" behavior as DrawSpecificWorkbenches.
                if (Mouse.IsOver(rowRect) && !Find.CameraDriver.IsPanning())
                {
                    CameraJumper.TryJump(workTable);
                }
            }

            pos.y += ListEntryHeight;
        }

        return pos.y - start.y;
    }

    private static float DrawWorkbenchScope(ManagerJob_Production job, Vector2 pos, float width)
    {
        var start = pos;

        DrawAssignmentModeSelector(job, ref pos, width);

        switch (job.AssignmentMode)
        {
            case ManagerJob_Production.WorkbenchAssignmentMode.Area:
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref pos,
                    width,
                    ref job.WorkbenchArea,
                    AreaPurpose.Colonists,
                    5,
                    job.Manager
                );
                Utilities.DrawToggle(
                    ref pos,
                    width,
                    LanguageData.InvertArea.Self,
                    LanguageData.InvertArea.Tip,
                    ref job.InvertWorkbenchArea
                );
                break;
            case ManagerJob_Production.WorkbenchAssignmentMode.Specific:
                pos.y += DrawSpecificWorkbenches(job, pos, width);
                break;
            case ManagerJob_Production.WorkbenchAssignmentMode.All:
            default:
                break;
        }

        return pos.y - start.y;
    }

    // Same layout/widget as ManagerTab_Forestry.DrawJobType's "Clear areas | Wood logging"
    // selector: one DrawToggle cell per enum value, in a single row.
    private static void DrawAssignmentModeSelector(
        ManagerJob_Production job,
        ref Vector2 pos,
        float width
    )
    {
        var modes = Enum.GetValues<ManagerJob_Production.WorkbenchAssignmentMode>();
        var cellWidth = width / modes.Length;
        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var mode in modes)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Production.WorkbenchScope.Of(mode),
                LanguageData.Production.WorkbenchScope.Tip(mode),
                job.AssignmentMode == mode,
                () => job.AssignmentMode = mode,
                () => { },
                wrap: false
            );
            cellRect.x += cellWidth;
        }

        pos.y += ListEntryHeight;
    }

    private static float DrawSpecificWorkbenches(
        ManagerJob_Production job,
        Vector2 pos,
        float width
    )
    {
        var workTables = job.AllEligibleWorkTables.ToList();

        if (workTables.Count == 0)
        {
            var emptyRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            Widgets.Label(emptyRect, LanguageData.Production.WorkbenchScope.NoEligibleWorkbenches);
            return ListEntryHeight;
        }

        var start = pos;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        foreach (var workTable in workTables)
        {
            if (!Widgets_Section.CanCull(rowRect.y, rowRect.height))
            {
                var allowed = job.SpecificWorkbenches.Contains(workTable);
                Utilities.DrawToggle(
                    rowRect,
                    workTable.LabelCap,
                    (TipSignal)workTable.LabelCap,
                    allowed,
                    () => _ = job.SpecificWorkbenches.Add(workTable),
                    () => _ = job.SpecificWorkbenches.Remove(workTable)
                );

                // Same "hover to pan/point the camera" behavior as the trigger's target
                // search FloatMenu (Trigger_Threshold.DrawTriggerConfig's onHover), just
                // applied to a persistent list row instead of a menu option.
                if (Mouse.IsOver(rowRect) && !Find.CameraDriver.IsPanning())
                {
                    CameraJumper.TryJump(workTable);
                }
            }

            rowRect.y += ListEntryHeight;
        }

        return rowRect.y - start.y;
    }
}
