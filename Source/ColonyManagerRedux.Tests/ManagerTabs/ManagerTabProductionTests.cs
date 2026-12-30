// ManagerTabProductionTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerTab_Production;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerTabProductionTests
{
    private sealed class FakeResolver(ThingDef output) : RecipeProductResolver
    {
        public override bool CanResolve(RecipeDef recipe) => true;

        public override void ConfigureFilter(RecipeDef recipe, ThingFilter filter) =>
            filter.SetAllow(output, true);
    }

    // Regression guard: CanPossiblyStore used to check TriggerThreshold.ThresholdFilter instead
    // of the resolver's output filter whenever the job wasn't MaintainStock - but that filter is
    // seeded from the recipe's raw ingredients in ConsumeSurplus mode, not its product, so it
    // wrongly greyed out stockpiles that accept the bill's real output and wrongly permitted
    // ones that only accept the input material. The fix (and this test) drops the mode check
    // entirely: storage compatibility is always about the recipe's actual output.
    [Test]
    public static void CanPossiblyStoreAllowsSlotThatAcceptsResolverOutput()
    {
        var meal = new ThingDef { defName = "CMR_TestCanStoreMeal" };
        var recipe = new RecipeDef { defName = "CMR_TestCanStoreRecipe" };
        var resolver = new FakeResolver(meal);

        Expect.IsTrue(CanPossiblyStore(resolver, recipe, def => def == meal));
    }

    [Test]
    public static void CanPossiblyStoreRejectsSlotThatOnlyAcceptsIngredient()
    {
        var meal = new ThingDef { defName = "CMR_TestCanStoreMeal2" };
        var rawFood = new ThingDef { defName = "CMR_TestCanStoreRawFood" };
        var recipe = new RecipeDef { defName = "CMR_TestCanStoreRecipe2" };
        var resolver = new FakeResolver(meal);

        Expect.IsFalse(CanPossiblyStore(resolver, recipe, def => def == rawFood));
    }

    [Test]
    public static void CanPossiblyStoreWithNoResolverIsAlwaysCompatible()
    {
        var recipe = new RecipeDef { defName = "CMR_TestCanStoreRecipeNoResolver" };

        Expect.IsTrue(CanPossiblyStore(null, recipe, _ => false));
    }

    [Test]
    public static void GroupRecipesByWorkbenchCrossListsARecipeUsableAtMultipleWorkbenches()
    {
        var tableA = new ThingDef { defName = "CMR_TestWorkbenchA", label = "table a" };
        var tableB = new ThingDef { defName = "CMR_TestWorkbenchB", label = "table b" };
        var recipe = new RecipeDef
        {
            defName = "CMR_TestGroupRecipe",
            recipeUsers = [tableA, tableB],
        };

        var groups = GroupRecipesByWorkbench([recipe], [tableA, tableB]);

        Expect.AreEqual(2, groups.Count);
        Expect.IsTrue(groups.All(g => g.Recipes.Contains(recipe)));
    }

    [Test]
    public static void GroupRecipesByWorkbenchExcludesWorkbenchesThatArentBuilt()
    {
        var built = new ThingDef { defName = "CMR_TestWorkbenchBuilt", label = "built table" };
        var notBuilt = new ThingDef
        {
            defName = "CMR_TestWorkbenchNotBuilt",
            label = "unbuilt table",
        };
        var recipe = new RecipeDef
        {
            defName = "CMR_TestGroupRecipeUnbuilt",
            recipeUsers = [built, notBuilt],
        };

        var groups = GroupRecipesByWorkbench([recipe], [built]);

        Expect.AreEqual(1, groups.Count);
        Expect.IsTrue(groups[0].Workbench == built);
    }

    [Test]
    public static void GroupRecipesByWorkbenchOrdersGroupsByWorkbenchLabel()
    {
        var tableB = new ThingDef { defName = "CMR_TestWorkbenchOrderB", label = "b table" };
        var tableA = new ThingDef { defName = "CMR_TestWorkbenchOrderA", label = "a table" };
        var recipeB = new RecipeDef
        {
            defName = "CMR_TestGroupRecipeOrderB",
            recipeUsers = [tableB],
        };
        var recipeA = new RecipeDef
        {
            defName = "CMR_TestGroupRecipeOrderA",
            recipeUsers = [tableA],
        };

        var groups = GroupRecipesByWorkbench([recipeB, recipeA], [tableA, tableB]);

        Expect.AreEqual(2, groups.Count);
        Expect.IsTrue(groups[0].Workbench == tableA);
        Expect.IsTrue(groups[1].Workbench == tableB);
    }

    // Regression guard: DrawRecipeRow used to reserve a fixed row height regardless of how many
    // workbenches this label listed, so a recipe usable at many workbenches would wrap onto more
    // lines than the row had room for and spill into the row below it. The row height is now
    // measured from this same label text (see DrawRecipeRow's use of Text.CalcHeight), so the
    // wiring between BuildRecipeRowLabel and what actually gets measured/drawn matters.
    [Test]
    public static void BuildRecipeRowLabelListsWorkbenchesInAllRecipeUsersOrder()
    {
        var tableA = new ThingDef { defName = "CMR_TestLabelWorkbenchA", label = "Table A" };
        var tableB = new ThingDef { defName = "CMR_TestLabelWorkbenchB", label = "Table B" };
        var recipe = new RecipeDef
        {
            defName = "CMR_TestLabelRecipe",
            label = "Test Recipe",
            recipeUsers = [tableA, tableB],
        };

        var label = BuildRecipeRowLabel(recipe);

        Expect.AreEqual("Test Recipe\n<i>Table A, Table B</i>", label);
    }

    // A def's own recipeUsers are added to the ones it inherits, so the game's list can hold the
    // same workbench more than once, as tribalwear's does with the tailor benches.
    private static RecipeDef RecipeListingAWorkbenchTwice(ThingDef twice, ThingDef once) =>
        new()
        {
            defName = "CMR_TestRepeatedWorkbenchRecipe",
            label = "Test Recipe",
            recipeUsers = [twice, twice, once],
        };

    [Test]
    public static void BuildRecipeRowLabelNamesARepeatedWorkbenchOnce()
    {
        var tableA = new ThingDef { defName = "CMR_TestRepeatedLabelA", label = "Table A" };
        var tableB = new ThingDef { defName = "CMR_TestRepeatedLabelB", label = "Table B" };

        var label = BuildRecipeRowLabel(RecipeListingAWorkbenchTwice(tableA, tableB));

        Expect.AreEqual("Test Recipe\n<i>Table A, Table B</i>", label);
    }

    [Test]
    public static void BuildRecipeSwapOptionsNamesARepeatedWorkbenchOnce()
    {
        var tableA = new ThingDef { defName = "CMR_TestRepeatedSwapA", label = "Table A" };
        var tableB = new ThingDef { defName = "CMR_TestRepeatedSwapB", label = "Table B" };

        // The job is only used when an option is chosen.
        var options = BuildRecipeSwapOptions(null!, [RecipeListingAWorkbenchTwice(tableA, tableB)]);

        Expect.AreEqual("Test Recipe (Table A, Table B)", options.Single().Label);
    }

    [Test]
    public static void GroupRecipesByWorkbenchListsARecipeOnceUnderARepeatedWorkbench()
    {
        var tableA = new ThingDef { defName = "CMR_TestRepeatedGroupA", label = "Table A" };
        var tableB = new ThingDef { defName = "CMR_TestRepeatedGroupB", label = "Table B" };

        var groups = GroupRecipesByWorkbench(
            [RecipeListingAWorkbenchTwice(tableA, tableB)],
            [tableA, tableB]
        );

        Expect.AreEqual(2, groups.Count);
        Expect.AreEqual(1, groups[0].Recipes.Count);
        Expect.AreEqual(1, groups[1].Recipes.Count);
    }

    private static ThingFilter FilterAllowing(params ThingDef[] defs)
    {
        var filter = new ThingFilter();
        foreach (var def in defs)
        {
            filter.SetAllow(def, true);
        }
        return filter;
    }

    // The Ingredients column draws its ingredient list only when this is true, and a note in
    // its place otherwise.
    [Test]
    public static void HasIngredientChoicesIsFalseWhenEveryIngredientIsFixed()
    {
        var steel = new ThingDef { defName = "CMR_TestChoicesSteel" };
        var component = new ThingDef { defName = "CMR_TestChoicesComponent" };
        var recipe = new RecipeDef
        {
            defName = "CMR_TestChoicesFixedRecipe",
            ingredients =
            [
                new IngredientCount { filter = FilterAllowing(steel) },
                new IngredientCount { filter = FilterAllowing(component) },
            ],
        };

        Expect.IsFalse(HasIngredientChoices(recipe));
    }

    [Test]
    public static void HasIngredientChoicesIsTrueWhenAnIngredientIsOptional()
    {
        var steel = new ThingDef { defName = "CMR_TestChoicesSteel2" };
        var rice = new ThingDef { defName = "CMR_TestChoicesRice" };
        var corn = new ThingDef { defName = "CMR_TestChoicesCorn" };
        var recipe = new RecipeDef
        {
            defName = "CMR_TestChoicesOptionalRecipe",
            ingredients =
            [
                new IngredientCount { filter = FilterAllowing(steel) },
                new IngredientCount { filter = FilterAllowing(rice, corn) },
            ],
            fixedIngredientFilter = FilterAllowing(rice, corn),
        };

        Expect.IsTrue(HasIngredientChoices(recipe));
    }
}
