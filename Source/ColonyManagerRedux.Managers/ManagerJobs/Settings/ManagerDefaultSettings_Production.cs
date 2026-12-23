// ManagerDefaultSettings_Production.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;
using TabRecord = Verse.TabRecord;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class ManagerDefaultSettings_Production : ManagerDefaultSettings
{
    /// <summary>
    /// The target a new job starts with when it's given its first recipe, for each recipe that
    /// has one. A job whose first recipe isn't listed keeps the job type's target.
    /// </summary>
    public Dictionary<RecipeDef, DefaultTarget> RecipeTargets = [];
    private readonly MissingDefEntries _missingRecipeTargets = new();

    private readonly Dictionary<RecipeDef, ScaledTargetFields> _recipeTargetFields = [];
    private readonly List<TabRecord> _tmpTabRecords = [];
    private RecipeDef? _selectedRecipe;

    /// <summary>
    /// The recipes a production job can be made for, the ones offered when adding a recipe's
    /// default target.
    /// </summary>
    private static List<RecipeDef> ProducibleRecipes =>
        field ??= [
            .. DefDatabase<RecipeDef>
                .AllDefsListForReading.Where(r =>
                    RecipeProductResolvers.ResolverFor(r) != null && r.AllRecipeUsers.Any()
                )
                .OrderBy(r => r.LabelCap.ToString(), StringComparer.OrdinalIgnoreCase),
        ];

    /// <summary>
    /// Gets the target a new job given <paramref name="recipe"/> as its first recipe starts with,
    /// or null if that recipe has none of its own.
    /// </summary>
    public DefaultTarget? RecipeTargetFor(RecipeDef recipe) =>
        RecipeTargets.TryGetValue(recipe, out var target) ? target : null;

    /// <summary>
    /// Gives <paramref name="recipe"/> a default target of its own, starting from the one new
    /// jobs of this type get, and selects its tab. Does nothing if it already has one.
    /// </summary>
    internal void AddRecipeTarget(RecipeDef recipe)
    {
        if (!RecipeTargets.ContainsKey(recipe))
        {
            RecipeTargets.Add(recipe, DefaultTarget.Copy());
        }
        _selectedRecipe = recipe;
    }

    /// <summary>
    /// Removes <paramref name="recipe"/>'s default target, so new jobs given it get the job
    /// type's target again.
    /// </summary>
    internal void RemoveRecipeTarget(RecipeDef recipe)
    {
        _ = RecipeTargets.Remove(recipe);
        _ = _recipeTargetFields.Remove(recipe);
        if (_selectedRecipe == recipe)
        {
            _selectedRecipe = null;
        }
    }

    public override void DoTabContents(Rect rect)
    {
        if (_selectedRecipe != null && !RecipeTargets.ContainsKey(_selectedRecipe))
        {
            _selectedRecipe = null;
        }

        _tmpTabRecords.Add(
            new TabRecord(
                LanguageData.Production.DefaultSettings.Defaults,
                () => _selectedRecipe = null,
                _selectedRecipe == null
            )
        );
        foreach (
            var recipe in RecipeTargets.Keys.OrderBy(
                r => r.LabelCap.ToString(),
                StringComparer.OrdinalIgnoreCase
            )
        )
        {
            var recipeLocal = recipe;
            _tmpTabRecords.Add(
                new TabRecord(
                    recipe.LabelCap,
                    () => _selectedRecipe = recipeLocal,
                    _selectedRecipe == recipe
                )
            );
        }
        _tmpTabRecords.Add(
            new TabRecordWithTip(
                "+",
                LanguageData.Production.DefaultSettings.AddRecipeTarget,
                () => Find.WindowStack.Add(new FloatMenu(BuildAddRecipeTargetOptions())),
                false
            )
        );
        using var _clear = new DoOnDispose(_tmpTabRecords.Clear);

        var rowCount = (int)Math.Ceiling((double)_tmpTabRecords.Count / 5);
        rect.yMin += (rowCount * SectionHeaderHeight) + (rowCount * Margin);
        rect = rect.ContractedBy(Margin);
        Widgets.DrawMenuSection(rect);
        _ = TabDrawer.DrawTabs(rect, _tmpTabRecords, rowCount, null);

        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);
        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Production.DefaultSettings",
            out var position,
            out var width
        );
        if (_selectedRecipe is { } selected)
        {
            Widgets_Section.Section(
                selected,
                ref position,
                width,
                DrawRecipeTarget,
                LanguageData.Production.DefaultSettings.RecipeTarget.Self(selected.label),
                HashCode.Combine(Def, selected)
            );
            Widgets_Section.Section(selected, ref position, width, DrawDeleteRecipeTarget);
        }
        else
        {
            Widgets_Section.Section(
                ref position,
                width,
                DrawTargetOverride,
                LanguageData.ManagerSettings.DefaultThresholdSettings
            );
            DoCompDefaultSettings(ref position, width);
        }
        Widgets_Section.EndSectionColumn("Production.DefaultSettings", position);
    }

    private List<FloatMenuOption> BuildAddRecipeTargetOptions() =>
        [
            .. ProducibleRecipes
                .Where(r => !RecipeTargets.ContainsKey(r))
                .Select(r => new FloatMenuOption(r.LabelCap, () => AddRecipeTarget(r))),
        ];

    private float DrawRecipeTarget(RecipeDef recipe, Vector2 pos, float width)
    {
        var start = pos;

        var tip = LanguageData.Production.DefaultSettings.RecipeTarget.Tip;
        var tipHeight = Text.CalcHeight(tip, width);
        Widgets.Label(new Rect(pos.x, pos.y, width, tipHeight), tip);
        pos.y += tipHeight + Margin;

        if (!_recipeTargetFields.TryGetValue(recipe, out var fields))
        {
            fields = new($"{Def.defName}_RecipeTarget_{recipe.defName}");
            _recipeTargetFields.Add(recipe, fields);
        }
        pos.y += RecipeTargets[recipe].Draw(pos, width, fields);

        return pos.y - start.y;
    }

    private float DrawDeleteRecipeTarget(RecipeDef recipe, Vector2 pos, float width)
    {
        var buttonRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        if (
            Widgets.ButtonText(
                buttonRect,
                LanguageData.Production.DefaultSettings.DeleteRecipeTarget(recipe.label)
            )
        )
        {
            RemoveRecipeTarget(recipe);
        }

        return ListEntryHeight;
    }

    public override void ExposeData()
    {
        base.ExposeData();

        _missingRecipeTargets.LookSettings(ref RecipeTargets, "recipeTargets", LookMode.Deep);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            RecipeTargets ??= [];
        }
    }
}
