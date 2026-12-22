// ManagerJobProductionTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Production;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerJobProductionTests
{
    // RecipeDef.ingredientValueGetterClass is private (normally populated from XML/PostLoad) -
    // these tests need to control which IngredientValueGetter a fake recipe uses to exercise
    // both the item-count (Volume) and nutrition-conversion (Nutrition) code paths.
    private static void SetIngredientValueGetterClass(RecipeDef recipe, Type type) =>
        recipe.ingredientValueGetterClass = type;

    // IngredientValueGetter_Nutrition.ValuePerUnitOf returns 0 unless
    // ThingDef.IsNutritionGivingIngestible is true, which needs a non-null `ingestible` with its
    // `parent` back-reference set (normally wired up by ThingDef.PostLoad, which a bare
    // test-constructed def never goes through).
    private static ThingDef NutritionGivingThingDef(string defName, float nutrition)
    {
        var thingDef = new ThingDef
        {
            defName = defName,
            statBases = [new StatModifier { stat = StatDefOf.Nutrition, value = nutrition }],
            ingestible = new IngestibleProperties(),
        };
        thingDef.ingestible.parent = thingDef;
        return thingDef;
    }

    [Test]
    public static void NoManagedBillAndInactiveTriggerDoesNothing() =>
        Expect.AreEqual(
            ProductionBillDecision.None,
            DecideBillAction(
                hasManagedBill: false,
                managedBillSuspended: false,
                triggerActive: false
            )
        );

    [Test]
    public static void NoManagedBillAndActiveTriggerCreatesNewBill() =>
        Expect.AreEqual(
            ProductionBillDecision.CreateNew,
            DecideBillAction(
                hasManagedBill: false,
                managedBillSuspended: false,
                triggerActive: true
            )
        );

    [Test]
    public static void SuspendedManagedBillWithActiveTriggerIsActivated() =>
        Expect.AreEqual(
            ProductionBillDecision.Activate,
            DecideBillAction(hasManagedBill: true, managedBillSuspended: true, triggerActive: true)
        );

    [Test]
    public static void ActiveManagedBillWithActiveTriggerIsLeftAlone() =>
        Expect.AreEqual(
            ProductionBillDecision.None,
            DecideBillAction(hasManagedBill: true, managedBillSuspended: false, triggerActive: true)
        );

    [Test]
    public static void ActiveManagedBillWithInactiveTriggerIsSuspended() =>
        Expect.AreEqual(
            ProductionBillDecision.Suspend,
            DecideBillAction(
                hasManagedBill: true,
                managedBillSuspended: false,
                triggerActive: false
            )
        );

    [Test]
    public static void SuspendedManagedBillWithInactiveTriggerIsLeftAlone() =>
        Expect.AreEqual(
            ProductionBillDecision.None,
            DecideBillAction(hasManagedBill: true, managedBillSuspended: true, triggerActive: false)
        );

    [Test]
    public static void AllModeIsAlwaysInScope() =>
        Expect.IsTrue(
            IsWorkTableInScope(
                WorkbenchAssignmentMode.All,
                inArea: false,
                isSpecificallySelected: false
            )
        );

    [Test]
    public static void AreaModeFollowsAreaMembership()
    {
        Expect.IsTrue(
            IsWorkTableInScope(
                WorkbenchAssignmentMode.Area,
                inArea: true,
                isSpecificallySelected: false
            )
        );
        Expect.IsFalse(
            IsWorkTableInScope(
                WorkbenchAssignmentMode.Area,
                inArea: false,
                isSpecificallySelected: true
            )
        );
    }

    [Test]
    public static void SpecificModeFollowsExplicitSelection()
    {
        Expect.IsFalse(
            IsWorkTableInScope(
                WorkbenchAssignmentMode.Specific,
                inArea: true,
                isSpecificallySelected: false
            )
        );
        Expect.IsTrue(
            IsWorkTableInScope(
                WorkbenchAssignmentMode.Specific,
                inArea: false,
                isSpecificallySelected: true
            )
        );
    }

    [Test]
    public static void MatchingSkillRangeNeedsNoUpdate() =>
        Expect.IsFalse(BillNeedsSkillRangeUpdate(new IntRange(0, 20), new IntRange(0, 20)));

    [Test]
    public static void MismatchedSkillRangeNeedsUpdate() =>
        Expect.IsTrue(BillNeedsSkillRangeUpdate(new IntRange(0, 20), new IntRange(5, 15)));

    [Test]
    public static void SkillRangeAtOldCapIsRaisedToNewCap() =>
        Expect.AreEqual(new IntRange(5, 120), RaiseSkillRangeCap(new IntRange(5, 100), 100, 120));

    [Test]
    public static void SkillRangeBelowOldCapIsLeftAlone() =>
        Expect.AreEqual(new IntRange(5, 50), RaiseSkillRangeCap(new IntRange(5, 50), 100, 120));

    [Test]
    public static void MatchingIngredientRadiusNeedsNoUpdate() =>
        Expect.IsFalse(BillNeedsIngredientRadiusUpdate(999f, 999f));

    [Test]
    public static void MismatchedIngredientRadiusNeedsUpdate() =>
        Expect.IsTrue(BillNeedsIngredientRadiusUpdate(999f, 12f));

    [Test]
    public static void MatchingStoreModeNeedsNoUpdate() =>
        Expect.IsFalse(
            BillNeedsStoreModeUpdate(
                BillStoreModeDefOf.BestStockpile,
                BillStoreModeDefOf.BestStockpile
            )
        );

    [Test]
    public static void MismatchedStoreModeNeedsUpdate() =>
        Expect.IsTrue(
            BillNeedsStoreModeUpdate(
                BillStoreModeDefOf.DropOnFloor,
                BillStoreModeDefOf.BestStockpile
            )
        );

    [Test]
    public static void MaintainStockModeOnlySupportsAccumulationOps() =>
        Expect.IsFalse(
            SupportedOpsForMode(ProductionMode.MaintainStock)
                .Contains(Trigger_Threshold.Ops.HigherThan)
        );

    [Test]
    public static void ConsumeSurplusModeSupportsAllOps() =>
        Expect.IsTrue(
            SupportedOpsForMode(ProductionMode.ConsumeSurplus)
                .Contains(Trigger_Threshold.Ops.HigherThan)
        );

    [Test]
    public static void EnteringMaintainStockClearsConsumeSurplusFilterInitialized() =>
        Expect.AreEqual(false, NextConsumeSurplusFilterInitialized(ProductionMode.MaintainStock));

    [Test]
    public static void EnteringConsumeSurplusSetsConsumeSurplusFilterInitialized() =>
        Expect.AreEqual(true, NextConsumeSurplusFilterInitialized(ProductionMode.ConsumeSurplus));

    // Regression test: toggling MaintainStock -> ConsumeSurplus -> MaintainStock ->
    // ConsumeSurplus used to leave the second ConsumeSurplus entry believing its ingredient
    // filter was already seeded (stale from the first entry), so it kept showing MaintainStock's
    // output filter instead of re-deriving from the recipe's ingredients.
    [Test]
    public static void ConsumeSurplusFilterReseedsOnEverySeparateEntryAfterMaintainStock()
    {
        var initialized = NextConsumeSurplusFilterInitialized(ProductionMode.ConsumeSurplus);
        Expect.AreEqual(true, initialized);

        initialized = NextConsumeSurplusFilterInitialized(ProductionMode.MaintainStock);
        Expect.AreEqual(false, initialized);

        initialized = NextConsumeSurplusFilterInitialized(ProductionMode.ConsumeSurplus);
        Expect.AreEqual(true, initialized);
    }

    private static void AssertShares(int[] actual, params int[] expected)
    {
        Expect.AreEqual(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Expect.AreEqual(expected[i], actual[i]);
        }
    }

    [Test]
    public static void SplitShortfallDividesEvenlyWithNoRemainder() =>
        AssertShares(SplitShortfall(15, 3), 5, 5, 5);

    [Test]
    public static void SplitShortfallDistributesRemainderToFirstTables() =>
        AssertShares(SplitShortfall(16, 3), 6, 5, 5);

    [Test]
    public static void SplitShortfallWithZeroTablesIsEmpty() =>
        Expect.IsEmpty(SplitShortfall(15, 0));

    [Test]
    public static void SplitShortfallWithZeroOrNegativeShortfallIsAllZero()
    {
        AssertShares(SplitShortfall(0, 3), 0, 0, 0);
        AssertShares(SplitShortfall(-5, 3), 0, 0, 0);
    }

    [Test]
    public static void SplitShortfallWithSingleTableGetsWholeShortfall() =>
        AssertShares(SplitShortfall(15, 1), 15);

    [Test]
    public static void SplitShortfallSmallerThanTableCountGivesEarlyTablesOneEach() =>
        AssertShares(SplitShortfall(2, 5), 1, 1, 0, 0, 0);

    [Test]
    public static void SharesToIterationsDividesExactly() =>
        Expect.AreEqual(2, SharesToIterations(10, 5));

    [Test]
    public static void SharesToIterationsRoundsRemainderUp() =>
        Expect.AreEqual(3, SharesToIterations(11, 5));

    [Test]
    public static void SharesToIterationsWithZeroShareIsZero() =>
        Expect.AreEqual(0, SharesToIterations(0, 5));

    [Test]
    public static void SharesToIterationsWithNonPositiveYieldFallsBackToOne() =>
        Expect.AreEqual(3, SharesToIterations(3, 0));

    [Test]
    public static void MatchingRepeatCountAndModeNeedsNoUpdate() =>
        Expect.IsFalse(BillNeedsRepeatCountUpdate(BillRepeatModeDefOf.RepeatCount, 4, 4));

    [Test]
    public static void MismatchedRepeatCountNeedsUpdate() =>
        Expect.IsTrue(BillNeedsRepeatCountUpdate(BillRepeatModeDefOf.RepeatCount, 4, 7));

    [Test]
    public static void ForeverModeAlwaysNeedsMigrationToRepeatCount() =>
        Expect.IsTrue(BillNeedsRepeatCountUpdate(BillRepeatModeDefOf.Forever, 0, 0));

    [Test]
    public static void YieldPerIterationUsesProductCountForSingleProductRecipe()
    {
        var thingDef = new ThingDef { defName = "CMR_TestYieldProduct" };
        var recipe = new RecipeDef { products = [new ThingDefCountClass(thingDef, 4)] };

        Expect.AreEqual(4, YieldPerIteration(recipe));
    }

    [Test]
    public static void YieldPerIterationFallsBackToOneForVariableYieldRecipe() =>
        Expect.AreEqual(
            1,
            YieldPerIteration(new RecipeDef { specialProducts = [SpecialProductType.Smelted] })
        );

    [Test]
    public static void ExpectedYieldFromBillsSumsRepeatCountModeBillsTimesYieldPerIteration() =>
        Expect.AreEqual(
            20,
            ExpectedYieldFromBills(
                [(BillRepeatModeDefOf.RepeatCount, 3), (BillRepeatModeDefOf.RepeatCount, 2)],
                yieldPerIteration: 4
            )
        );

    [Test]
    public static void ExpectedYieldFromBillsIgnoresForeverModeBills() =>
        Expect.AreEqual(
            12,
            ExpectedYieldFromBills(
                [(BillRepeatModeDefOf.RepeatCount, 3), (BillRepeatModeDefOf.Forever, 100)],
                yieldPerIteration: 4
            )
        );

    [Test]
    public static void ExpectedYieldFromBillsWithNoBillsIsZero() =>
        Expect.AreEqual(0, ExpectedYieldFromBills([], yieldPerIteration: 4));

    // A recipe's fixedIngredientFilter is never null: one without a <fixedIngredientFilter> tag
    // has an empty, allow-nothing filter, so a test recipe with a multi-def slot lists that
    // slot's defs here, as a real recipe does.
    private static ThingFilter FilterAllowing(params ThingDef[] defs)
    {
        var filter = new ThingFilter();
        foreach (var def in defs)
        {
            filter.SetAllow(def, true);
        }
        return filter;
    }

    [Test]
    public static void ConfigureIngredientFilterAllowsEachIngredientOptionNotTheProduct()
    {
        var cotton = new ThingDef { defName = "CMR_TestCotton" };
        var duster = new ThingDef { defName = "CMR_TestDuster" };
        var ingredientFilter = new ThingFilter();
        ingredientFilter.SetAllow(cotton, true);
        var recipe = new RecipeDef
        {
            ingredients = [new IngredientCount { filter = ingredientFilter }],
            products = [new ThingDefCountClass(duster, 1)],
        };
        var filter = new ThingFilter();

        ConfigureIngredientFilter(recipe, filter);

        Expect.IsTrue(filter.Allows(cotton));
        Expect.IsFalse(filter.Allows(duster));
    }

    [Test]
    public static void ConfigureIngredientFilterAllowsFixedIngredient()
    {
        var wood = new ThingDef { defName = "CMR_TestFixedWood" };
        var fixedFilter = new ThingFilter();
        fixedFilter.SetAllow(wood, true);
        var recipe = new RecipeDef { ingredients = [new IngredientCount { filter = fixedFilter }] };
        var filter = new ThingFilter();

        ConfigureIngredientFilter(recipe, filter);

        Expect.IsTrue(filter.Allows(wood));
    }

    [Test]
    public static void ConfigureIngredientFilterUnionsMultipleIngredientSlots()
    {
        var cotton = new ThingDef { defName = "CMR_TestCotton2" };
        var leather = new ThingDef { defName = "CMR_TestLeather" };
        var cottonFilter = new ThingFilter();
        cottonFilter.SetAllow(cotton, true);
        var leatherFilter = new ThingFilter();
        leatherFilter.SetAllow(leather, true);
        var recipe = new RecipeDef
        {
            ingredients =
            [
                new IngredientCount { filter = cottonFilter },
                new IngredientCount { filter = leatherFilter },
            ],
        };
        var filter = new ThingFilter();

        ConfigureIngredientFilter(recipe, filter);

        Expect.IsTrue(filter.Allows(cotton));
        Expect.IsTrue(filter.Allows(leather));
    }

    [Test]
    public static void AllRecipeIngredientOptionsUnionsAndDeduplicatesAcrossSlots()
    {
        var cotton = new ThingDef { defName = "CMR_TestCotton3" };
        var leather = new ThingDef { defName = "CMR_TestLeather2" };
        var slot1Filter = new ThingFilter();
        slot1Filter.SetAllow(cotton, true);
        slot1Filter.SetAllow(leather, true);
        var slot2Filter = new ThingFilter();
        slot2Filter.SetAllow(cotton, true);
        var recipe = new RecipeDef
        {
            ingredients =
            [
                new IngredientCount { filter = slot1Filter },
                new IngredientCount { filter = slot2Filter },
            ],
            fixedIngredientFilter = FilterAllowing(cotton, leather),
        };

        var options = AllRecipeIngredientOptions(recipe).ToList();

        Expect.AreEqual(2, options.Count);
        Expect.IsTrue(options.Contains(cotton));
        Expect.IsTrue(options.Contains(leather));
    }

    // Regression test: "butcher creature"'s single ingredient slot only filters on the broad
    // "Corpses" category, so before this fix AllRecipeIngredientOptions offered mechanoid corpses
    // as a valid ingredient even though the recipe's fixedIngredientFilter explicitly disallows
    // them (mechanoid/drone corpses are butchered by a separate recipe). Any def excluded by
    // fixedIngredientFilter must not appear in the options, regardless of the slot's own filter.
    [Test]
    public static void AllRecipeIngredientOptionsExcludesDefsDisallowedByFixedIngredientFilter()
    {
        var fleshCorpse = new ThingDef { defName = "CMR_TestFleshCorpse" };
        var mechanoidCorpse = new ThingDef { defName = "CMR_TestMechanoidCorpse" };
        var slotFilter = new ThingFilter();
        slotFilter.SetAllow(fleshCorpse, true);
        slotFilter.SetAllow(mechanoidCorpse, true);
        var fixedFilter = new ThingFilter();
        fixedFilter.SetAllow(fleshCorpse, true);
        var recipe = new RecipeDef
        {
            ingredients = [new IngredientCount { filter = slotFilter }],
            fixedIngredientFilter = fixedFilter,
        };

        var options = AllRecipeIngredientOptions(recipe).ToList();

        Expect.IsTrue(options.Contains(fleshCorpse));
        Expect.IsFalse(options.Contains(mechanoidCorpse));
    }

    // Regression test: RecipeDefGenerator only ever populates fixedIngredientFilter for a
    // stuff-based ingredient slot (see ThingDef.MadeFromStuff); a plain cost-list recipe like a
    // weapon's steel/component cost (e.g. Gun_SniperRifle's generated "Make_Gun_SniperRifle")
    // leaves it as its default, allow-nothing ThingFilter. Before this fix, AllRecipeIngredientOptions
    // consulted that empty filter for every slot regardless, so a recipe like this ended up with
    // zero ingredient options at all, even though its own ingredient slots require exactly one
    // real, always-required ThingDef each. A slot whose own filter allows exactly one def
    // (IngredientCount.IsFixedIngredient) must bypass fixedIngredientFilter entirely, exactly as
    // vanilla's own ingredient-matching logic does.
    // Only another mod can leave fixedIngredientFilter null; that must not throw from the
    // Production tab, and imposes no restriction.
    [Test]
    public static void AllRecipeIngredientOptionsTreatsNullFixedIngredientFilterAsNoRestriction()
    {
        var cotton = new ThingDef { defName = "CMR_TestNullFilterCotton" };
        var leather = new ThingDef { defName = "CMR_TestNullFilterLeather" };
        var recipe = new RecipeDef
        {
            ingredients = [new IngredientCount { filter = FilterAllowing(cotton, leather) }],
            fixedIngredientFilter = null,
        };

        var options = AllRecipeIngredientOptions(recipe).ToList();

        Expect.AreEqual(2, options.Count);
        Expect.IsTrue(options.Contains(cotton));
        Expect.IsTrue(options.Contains(leather));
    }

    [Test]
    public static void AllRecipeIngredientOptionsIncludesFixedIngredientsEvenWithEmptyFixedIngredientFilter()
    {
        var steel = new ThingDef { defName = "CMR_TestSteel" };
        var component = new ThingDef { defName = "CMR_TestComponent" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var componentFilter = new ThingFilter();
        componentFilter.SetAllow(component, true);
        var recipe = new RecipeDef
        {
            ingredients =
            [
                new IngredientCount { filter = steelFilter },
                new IngredientCount { filter = componentFilter },
            ],
            fixedIngredientFilter = new ThingFilter(),
        };

        var options = AllRecipeIngredientOptions(recipe).ToList();

        Expect.AreEqual(2, options.Count);
        Expect.IsTrue(options.Contains(steel));
        Expect.IsTrue(options.Contains(component));
    }

    // Regression test: a fixed ingredient (e.g. a weapon's steel/component cost) is always
    // required, so it shouldn't appear as something a player can opt in or out of alongside a
    // recipe's genuinely optional ingredients (e.g. butchery's choice of animal).
    [Test]
    public static void OptionalRecipeIngredientOptionsExcludesFixedIngredients()
    {
        var steel = new ThingDef { defName = "CMR_TestSteel" };
        var bearMeat = new ThingDef { defName = "CMR_TestBearMeat" };
        var muffaloMeat = new ThingDef { defName = "CMR_TestMuffaloMeat" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var meatFilter = new ThingFilter();
        meatFilter.SetAllow(bearMeat, true);
        meatFilter.SetAllow(muffaloMeat, true);
        var recipe = new RecipeDef
        {
            ingredients =
            [
                new IngredientCount { filter = steelFilter },
                new IngredientCount { filter = meatFilter },
            ],
            fixedIngredientFilter = FilterAllowing(bearMeat, muffaloMeat),
        };

        var options = OptionalRecipeIngredientOptions(recipe).ToList();

        Expect.AreEqual(2, options.Count);
        Expect.IsTrue(options.Contains(bearMeat));
        Expect.IsTrue(options.Contains(muffaloMeat));
        Expect.IsFalse(options.Contains(steel));
    }

    // Plain fakes, not real Bill_Production/ManagerJob_Production: constructing a real
    // Bill_Production requires a loaded game (Bill.InitializeAfterClone calls
    // Find.UniqueIDsManager), which isn't available to this test suite.
    private sealed class FakeJob(List<object> managedItems)
    {
        public List<object> ManagedItems { get; } = managedItems;
    }

    [Test]
    public static void FindOwningJobFindsJobThatManagesTheItem()
    {
        var item = new object();
        var job = new FakeJob([item]);

        var found = FindOwningJob([job], j => j.ManagedItems, item);

        Expect.IsTrue(ReferenceEquals(found, job));
    }

    [Test]
    public static void FindOwningJobReturnsNullWhenNoJobManagesTheItem()
    {
        var managedItem = new object();
        var unmanagedItem = new object();
        var job = new FakeJob([managedItem]);

        var found = FindOwningJob([job], j => j.ManagedItems, unmanagedItem);

        Expect.IsTrue(found is null);
    }

    [Test]
    public static void FindOwningJobReturnsTheCorrectJobAmongMultiple()
    {
        var item = new object();
        var otherJob = new FakeJob([new object()]);
        var owningJob = new FakeJob([item]);

        var found = FindOwningJob([otherJob, owningJob], j => j.ManagedItems, item);

        Expect.IsTrue(ReferenceEquals(found, owningJob));
    }

    [Test]
    public static void BillNeedsIngredientFilterUpdateWithMatchingSetsNeedsNoUpdate()
    {
        var cotton = new ThingDef { defName = "CMR_TestCotton4" };
        var leather = new ThingDef { defName = "CMR_TestLeather3" };
        var recipe = new RecipeDef { fixedIngredientFilter = FilterAllowing(cotton, leather) };

        Expect.IsFalse(
            BillNeedsIngredientFilterUpdate(recipe, [cotton, leather], [cotton, leather])
        );
    }

    [Test]
    public static void BillNeedsIngredientFilterUpdateWithMismatchedSetsNeedsUpdate()
    {
        var cotton = new ThingDef { defName = "CMR_TestCotton5" };
        var leather = new ThingDef { defName = "CMR_TestLeather4" };
        var recipe = new RecipeDef { fixedIngredientFilter = FilterAllowing(cotton, leather) };

        Expect.IsTrue(BillNeedsIngredientFilterUpdate(recipe, [cotton], [cotton, leather]));
        Expect.IsTrue(BillNeedsIngredientFilterUpdate(recipe, [cotton, leather], [cotton]));
    }

    [Test]
    public static void BillNeedsIngredientFilterUpdateIgnoresOnlyDefsTheFixedIngredientFilterDisallows()
    {
        var component = new ThingDef { defName = "CMR_TestComponent2" };
        var steel = new ThingDef { defName = "CMR_TestSteel2" };
        var plasteel = new ThingDef { defName = "CMR_TestPlasteel" };
        // Steel fills both a fixed slot and the slot that takes either metal.
        var recipe = new RecipeDef
        {
            ingredients =
            [
                new IngredientCount { filter = FilterAllowing(component) },
                new IngredientCount { filter = FilterAllowing(steel) },
                new IngredientCount { filter = FilterAllowing(steel, plasteel) },
            ],
            fixedIngredientFilter = FilterAllowing(steel, plasteel),
        };

        Expect.IsFalse(
            BillNeedsIngredientFilterUpdate(
                recipe,
                [steel, plasteel],
                [component, steel, plasteel]
            ),
            "Only the component differs"
        );
        Expect.IsTrue(
            BillNeedsIngredientFilterUpdate(recipe, [steel, plasteel], [component, plasteel]),
            "Steel differs"
        );
    }

    [Test]
    public static void BillNeedsIngredientFilterUpdateComparesEveryDefWithoutAFixedIngredientFilter()
    {
        var cotton = new ThingDef { defName = "CMR_TestNullFilterCotton2" };
        var leather = new ThingDef { defName = "CMR_TestNullFilterLeather2" };
        var recipe = new RecipeDef { fixedIngredientFilter = null };

        Expect.IsTrue(BillNeedsIngredientFilterUpdate(recipe, [cotton], [cotton, leather]));
        Expect.IsFalse(BillNeedsIngredientFilterUpdate(recipe, [cotton], [cotton]));
    }

    [Test]
    public static void GroupIngredientsByCategoryGroupsByDirectCategory()
    {
        var meat = new ThingCategoryDef { defName = "CMR_TestMeat" };
        var vegetarian = new ThingCategoryDef { defName = "CMR_TestVegetarian" };
        var bearMeat = new ThingDef { defName = "CMR_TestBearMeat", thingCategories = [meat] };
        var twistedMeat = new ThingDef
        {
            defName = "CMR_TestTwistedMeat",
            thingCategories = [meat],
        };
        var berries = new ThingDef { defName = "CMR_TestBerries", thingCategories = [vegetarian] };
        var uncategorized = new ThingDef { defName = "CMR_TestUncategorized" };

        var groups = GroupIngredientsByCategory([bearMeat, twistedMeat, berries, uncategorized]);

        Expect.AreEqual(2, groups[meat].Count());
        Expect.IsTrue(groups[meat].Contains(bearMeat));
        Expect.IsTrue(groups[meat].Contains(twistedMeat));
        Expect.AreEqual(1, groups[vegetarian].Count());
        Expect.IsTrue(groups[vegetarian].Contains(berries));
        Expect.IsFalse(groups.SelectMany(g => g).Contains(uncategorized));
    }

    [Test]
    public static void GroupIngredientsByCategoryUsesOnlyFirstCategoryForMultiCategoryItems()
    {
        var meat = new ThingCategoryDef { defName = "CMR_TestMeat2" };
        var animalProducts = new ThingCategoryDef { defName = "CMR_TestAnimalProducts" };
        var eggs = new ThingDef
        {
            defName = "CMR_TestEggs",
            thingCategories = [animalProducts, meat],
        };

        var groups = GroupIngredientsByCategory([eggs]);

        Expect.AreEqual(1, groups[animalProducts].Count());
        Expect.AreEqual(0, groups[meat].Count());
    }

    private static ThingDef QualityThingDef(string defName) =>
        new()
        {
            defName = defName,
            comps = [new CompProperties { compClass = typeof(CompQuality) }],
        };

    [Test]
    public static void AnyHasQualityIsTrueWhenATrackedDefHasQuality() =>
        Expect.IsTrue(
            AnyHasQuality([
                new ThingDef { defName = "CMR_TestNoQuality" },
                QualityThingDef("CMR_TestQuality"),
            ])
        );

    [Test]
    public static void AnyHasQualityIsFalseWhenNoTrackedDefHasQuality() =>
        Expect.IsFalse(AnyHasQuality([new ThingDef { defName = "CMR_TestNoQuality2" }]));

    [Test]
    public static void AnyHasQualityIsFalseWithNoTrackedDefs() => Expect.IsFalse(AnyHasQuality([]));

    [Test]
    public static void RecipeSharesOutputWithOverlappingSetsReturnsTrue()
    {
        var steel = new ThingDef { defName = "CMR_TestSteel" };
        var plasteel = new ThingDef { defName = "CMR_TestPlasteel" };

        Expect.IsTrue(RecipeSharesOutput([steel], [steel, plasteel]));
    }

    [Test]
    public static void RecipeSharesOutputWithDisjointSetsReturnsFalse()
    {
        var steel = new ThingDef { defName = "CMR_TestSteel2" };
        var meat = new ThingDef { defName = "CMR_TestMeat3" };

        Expect.IsFalse(RecipeSharesOutput([steel], [meat]));
    }

    [Test]
    public static void RecipeSharesOutputWithEmptyCandidateOutputsReturnsFalse()
    {
        var steel = new ThingDef { defName = "CMR_TestSteel3" };

        Expect.IsFalse(RecipeSharesOutput([], [steel]));
    }

    [Test]
    public static void IngredientCountPerIterationSumsMatchingSlotsOnly()
    {
        var steel = new ThingDef { defName = "CMR_TestLinkSteel" };
        var wood = new ThingDef { defName = "CMR_TestLinkWood" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var woodFilter = new ThingFilter();
        woodFilter.SetAllow(wood, true);
        var steelSlot1 = new IngredientCount { filter = steelFilter };
        steelSlot1.SetBaseCount(10);
        var steelSlot2 = new IngredientCount { filter = steelFilter };
        steelSlot2.SetBaseCount(5);
        var woodSlot = new IngredientCount { filter = woodFilter };
        woodSlot.SetBaseCount(20);
        var recipe = new RecipeDef { ingredients = [steelSlot1, steelSlot2, woodSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        // Neither def is IsStuff, so IngredientValueGetter_Volume.ValuePerUnitOf is 1 for both -
        // CountRequiredOfFor reduces to the slot's raw base count, same as plain item-count
        // recipes (e.g. steel/component builds) behave.
        Expect.AreEqual(15, IngredientCountPerIteration(recipe, [steel]));
    }

    [Test]
    public static void IngredientCountPerIterationWithNoMatchingSlotIsZero()
    {
        var steel = new ThingDef { defName = "CMR_TestLinkSteel2" };
        var wood = new ThingDef { defName = "CMR_TestLinkWood2" };
        var woodFilter = new ThingFilter();
        woodFilter.SetAllow(wood, true);
        var woodSlot = new IngredientCount { filter = woodFilter };
        woodSlot.SetBaseCount(20);
        var recipe = new RecipeDef { ingredients = [woodSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        Expect.AreEqual(0, IngredientCountPerIteration(recipe, [steel]));
    }

    // Regression test: this recipe's slot count (0.5) is a nutrition value, not an item count -
    // treating it as one (the old `(int)ic.GetBaseCount()` behavior) truncated to 0, so a linked
    // butcher job's target silently got set to 0 (see the bug this guards against: a "cook
    // simple meal" job linked to "butcher creature" set the producer's target to 0 instead of
    // the correct 10 raw meat, because 0.5 nutrition needed / 0.05 nutrition-per-meat was never
    // computed - only the raw 0.5 was truncated to an int).
    [Test]
    public static void IngredientCountPerIterationConvertsNutritionToItemCount()
    {
        var meat = NutritionGivingThingDef("CMR_TestLinkMeat", 0.05f);
        var rawFoodFilter = new ThingFilter();
        rawFoodFilter.SetAllow(meat, true);
        var rawFoodSlot = new IngredientCount { filter = rawFoodFilter };
        rawFoodSlot.SetBaseCount(0.5f);
        var recipe = new RecipeDef { ingredients = [rawFoodSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Nutrition));

        // 0.5 nutrition needed / 0.05 nutrition per meat = 10 meat.
        Expect.AreEqual(10, IngredientCountPerIteration(recipe, [meat]));
    }

    // A slot is satisfied by any one matching def, not all of them at once - if two defs with
    // different nutrition values both cover the same slot, demand must be based on whichever
    // needs the most raw items (the conservative "enough regardless of which one is actually
    // used" amount), not the sum of each def's own requirement (which would multiply demand by
    // however many defs happen to be allowed).
    [Test]
    public static void IngredientCountPerIterationTakesWorstCaseAcrossCandidates()
    {
        var denseMeat = NutritionGivingThingDef("CMR_TestLinkDenseMeat", 0.1f);
        var sparseMeat = NutritionGivingThingDef("CMR_TestLinkSparseMeat", 0.05f);
        var rawFoodFilter = new ThingFilter();
        rawFoodFilter.SetAllow(denseMeat, true);
        rawFoodFilter.SetAllow(sparseMeat, true);
        var rawFoodSlot = new IngredientCount { filter = rawFoodFilter };
        rawFoodSlot.SetBaseCount(0.5f);
        var recipe = new RecipeDef { ingredients = [rawFoodSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Nutrition));

        // 0.5 / 0.1 = 5 for denseMeat, 0.5 / 0.05 = 10 for sparseMeat - take the worst case (10),
        // not the sum (15).
        Expect.AreEqual(10, IngredientCountPerIteration(recipe, [denseMeat, sparseMeat]));
    }

    [Test]
    public static void MaxIterationsWithinReserveIsUnboundedWhenReserveIsNotSet()
    {
        var steel = new ThingDef { defName = "CMR_TestReserveSteel1" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var steelSlot = new IngredientCount { filter = steelFilter };
        steelSlot.SetBaseCount(10);
        var recipe = new RecipeDef { ingredients = [steelSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        Expect.AreEqual(
            int.MaxValue,
            MaxIterationsWithinReserve(recipe, steel, 100, reservedAmount: 0)
        );
    }

    [Test]
    public static void MaxIterationsWithinReserveIsUnboundedWhenRecipeDoesNotConsumeIngredient()
    {
        var steel = new ThingDef { defName = "CMR_TestReserveSteel2" };
        var wood = new ThingDef { defName = "CMR_TestReserveWood2" };
        var woodFilter = new ThingFilter();
        woodFilter.SetAllow(wood, true);
        var woodSlot = new IngredientCount { filter = woodFilter };
        woodSlot.SetBaseCount(10);
        var recipe = new RecipeDef { ingredients = [woodSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        Expect.AreEqual(
            int.MaxValue,
            MaxIterationsWithinReserve(recipe, steel, 100, reservedAmount: 50)
        );
    }

    [Test]
    public static void MaxIterationsWithinReserveDividesUsableStockByPerIterationCost()
    {
        var steel = new ThingDef { defName = "CMR_TestReserveSteel3" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var steelSlot = new IngredientCount { filter = steelFilter };
        steelSlot.SetBaseCount(10);
        var recipe = new RecipeDef { ingredients = [steelSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        // 600 in stock, 500 reserved -> 100 usable / 10 per iteration = 10 iterations.
        Expect.AreEqual(10, MaxIterationsWithinReserve(recipe, steel, 600, reservedAmount: 500));
    }

    [Test]
    public static void MaxIterationsWithinReserveIsZeroWhenStockIsAtOrBelowReserve()
    {
        var steel = new ThingDef { defName = "CMR_TestReserveSteel4" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var steelSlot = new IngredientCount { filter = steelFilter };
        steelSlot.SetBaseCount(10);
        var recipe = new RecipeDef { ingredients = [steelSlot] };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        Expect.AreEqual(0, MaxIterationsWithinReserve(recipe, steel, 500, reservedAmount: 500));
        Expect.AreEqual(0, MaxIterationsWithinReserve(recipe, steel, 400, reservedAmount: 500));
    }

    [Test]
    public static void ComputeIngredientDemandScalesWithConsumerTarget()
    {
        var steel = new ThingDef { defName = "CMR_TestLinkSteel3" };
        var component = new ThingDef { defName = "CMR_TestLinkComponent" };
        var steelFilter = new ThingFilter();
        steelFilter.SetAllow(steel, true);
        var steelSlot = new IngredientCount { filter = steelFilter };
        steelSlot.SetBaseCount(10);
        var recipe = new RecipeDef
        {
            ingredients = [steelSlot],
            products = [new ThingDefCountClass(component, 1)],
        };
        SetIngredientValueGetterClass(recipe, typeof(IngredientValueGetter_Volume));

        // 4 components needed, 1 produced per iteration -> 4 iterations -> 4 * 10 steel.
        Expect.AreEqual(40, ComputeIngredientDemand(recipe, 4, [steel]));
    }

    // Regression test: a linked producer's target was being sized to fully refill a consumer's
    // *entire* target from empty (e.g. keeping enough raw meat in stock to cook 500 meals from
    // scratch), which is a wildly oversized buffer for the common case - only the number of
    // iterations configured via LinkedDemandBufferCount should count, capped down (never up) by
    // however large the consumer's own target actually is.
    [Test]
    public static void EffectiveLinkedDemandBufferCountCapsToTargetButNeverExceedsIt()
    {
        Expect.AreEqual(5, EffectiveLinkedDemandBufferCount(5, 500));
        Expect.AreEqual(3, EffectiveLinkedDemandBufferCount(5, 3));
        Expect.AreEqual(0, EffectiveLinkedDemandBufferCount(5, 0));
    }

    // Regression test: changing LinkedDemandBufferCount on a consumer had no visible effect on a
    // linked producer's computed target until that producer's own UpdateInterval next elapsed
    // (a full in-game day by default), since nothing told the producer its demand might have
    // changed. LinkedDemandBufferCount's setter now touches every linked producer when the value
    // actually changes, so it recomputes on the very next gather pass instead.
    [Test]
    public static void ProducersNeedingTouchOnBufferCountChangeReturnsProducersOnRealChange()
    {
        var producer = new FakeLinkedJob();

        var result = ProducersNeedingTouchOnBufferCountChange(5, 20, [producer]).ToList();

        Expect.AreEqual(1, result.Count);
        Expect.IsTrue(result.Contains(producer));
    }

    [Test]
    public static void ProducersNeedingTouchOnBufferCountChangeReturnsNothingWhenUnchanged()
    {
        var producer = new FakeLinkedJob();

        var result = ProducersNeedingTouchOnBufferCountChange(5, 5, [producer]);

        Expect.IsEmpty(result);
    }

    [Test]
    public static void AggregateLinkedDemandSumsByDefault() =>
        Expect.AreEqual(120, AggregateLinkedDemand([20, 40, 60], LinkedDemandAggregation.Sum));

    [Test]
    public static void AggregateLinkedDemandTakesHighestForMaxOfConsumers() =>
        Expect.AreEqual(
            60,
            AggregateLinkedDemand([20, 40, 60], LinkedDemandAggregation.MaxOfConsumers)
        );

    [Test]
    public static void AggregateLinkedDemandWithNoConsumersIsZero()
    {
        Expect.AreEqual(0, AggregateLinkedDemand([], LinkedDemandAggregation.Sum));
        Expect.AreEqual(0, AggregateLinkedDemand([], LinkedDemandAggregation.MaxOfConsumers));
    }

    // Regression test: a linked producer restricted to what its consumers actually need should
    // keep only the ingredients whose mapped output at least one consumer wants, not every
    // ingredient the recipe could otherwise accept (e.g. "butcher creature" shouldn't keep
    // accepting boar corpses just because it's still linked, if no linked consumer allows boar
    // meat).
    [Test]
    public static void FilterIngredientsProducingDesiredOutputsKeepsOnlyMatchingIngredients()
    {
        var bearCorpse = new ThingDef { defName = "Corpse_Bear" };
        var muffaloCorpse = new ThingDef { defName = "Corpse_Muffalo" };
        var boarCorpse = new ThingDef { defName = "Corpse_Boar" };
        var bearMeat = new ThingDef { defName = "Meat_Bear" };
        var muffaloMeat = new ThingDef { defName = "Meat_Muffalo" };
        var boarMeat = new ThingDef { defName = "Meat_Boar" };
        var ingredientToOutput = new Dictionary<ThingDef, ThingDef>
        {
            [bearCorpse] = bearMeat,
            [muffaloCorpse] = muffaloMeat,
            [boarCorpse] = boarMeat,
        };

        var result = FilterIngredientsProducingDesiredOutputs(
                [bearCorpse, muffaloCorpse, boarCorpse],
                ingredientToOutput,
                [bearMeat, muffaloMeat]
            )
            .ToList();

        Expect.AreEqual(2, result.Count);
        Expect.IsTrue(result.Contains(bearCorpse));
        Expect.IsTrue(result.Contains(muffaloCorpse));
    }

    [Test]
    public static void FilterIngredientsProducingDesiredOutputsExcludesUnmappedIngredients()
    {
        var fish = new ThingDef { defName = "Fish_Salmon" };
        var bearMeat = new ThingDef { defName = "Meat_Bear" };
        var ingredientToOutput = new Dictionary<ThingDef, ThingDef>();

        var result = FilterIngredientsProducingDesiredOutputs(
            [fish],
            ingredientToOutput,
            [bearMeat]
        );

        Expect.IsEmpty(result);
    }

    // Plain fakes, not real ManagerJob_Production instances: constructing one requires a live
    // Manager/Map, which isn't available to this test suite. WouldCreateCycle is generic over
    // the linked-sources selector for exactly this reason (same trick FindOwningJob uses).
    private sealed class FakeLinkedJob
    {
        public List<FakeLinkedJob> LinkedSources { get; } = [];
    }

    [Test]
    public static void WouldCreateCycleDetectsDirectCycle()
    {
        var consumer = new FakeLinkedJob();
        var producer = new FakeLinkedJob();
        producer.LinkedSources.Add(consumer);

        Expect.IsTrue(WouldCreateCycle(consumer, producer, j => j.LinkedSources));
    }

    [Test]
    public static void WouldCreateCycleDetectsTransitiveCycleThroughAChain()
    {
        var consumer = new FakeLinkedJob();
        var middle = new FakeLinkedJob();
        var producer = new FakeLinkedJob();
        middle.LinkedSources.Add(consumer);
        producer.LinkedSources.Add(middle);

        Expect.IsTrue(WouldCreateCycle(consumer, producer, j => j.LinkedSources));
    }

    [Test]
    public static void WouldCreateCycleAllowsALegitimateNonCyclicChain()
    {
        var consumer = new FakeLinkedJob();
        var producer = new FakeLinkedJob();
        var unrelatedUpstream = new FakeLinkedJob();
        producer.LinkedSources.Add(unrelatedUpstream);

        Expect.IsFalse(WouldCreateCycle(consumer, producer, j => j.LinkedSources));
    }

    [Test]
    public static void WouldCreateCycleRejectsLinkingAJobToItself()
    {
        var job = new FakeLinkedJob();

        Expect.IsTrue(WouldCreateCycle(job, job, j => j.LinkedSources));
    }

    // Counts ConfigureLinkableProductFilter calls so tests can assert on memoization instead of
    // just the returned defs - a real resolver like RecipeProductResolver_ButcherAnimals does a
    // full DefDatabase<ThingDef> scan in that method, which is exactly what shouldn't happen on
    // every call once ResolvedOutputDefsFor has cached a recipe's result.
    private sealed class CountingResolver(ThingDef output) : RecipeProductResolver
    {
        public int ConfigureLinkableProductFilterCallCount { get; private set; }
        private readonly ThingDef _output = output;

        public override bool CanResolve(RecipeDef recipe) => true;

        public override void ConfigureFilter(RecipeDef recipe, ThingFilter filter) =>
            filter.SetAllow(_output, true);

        public override void ConfigureLinkableProductFilter(RecipeDef recipe, ThingFilter filter)
        {
            ConfigureLinkableProductFilterCallCount++;
            filter.SetAllow(_output, true);
        }
    }

    [Test]
    public static void ResolvedOutputDefsForReturnsResolverOutput()
    {
        var meat = new ThingDef { defName = "CMR_TestResolvedOutputMeat" };
        var recipe = new RecipeDef { defName = "CMR_TestResolvedOutputRecipe" };
        var resolver = new CountingResolver(meat);

        var result = ResolvedOutputDefsFor(resolver, recipe);

        Expect.IsTrue(result.Contains(meat));
    }

    [Test]
    public static void ResolvedOutputDefsForWithNoResolverReturnsEmpty()
    {
        var recipe = new RecipeDef { defName = "CMR_TestResolvedOutputNoResolverRecipe" };

        var result = ResolvedOutputDefsFor(null, recipe);

        Expect.IsEmpty(result);
    }

    [Test]
    public static void ResolvedOutputDefsForOnlyResolvesOnceThenServesFromCache()
    {
        var meat = new ThingDef { defName = "CMR_TestResolvedOutputMemoMeat" };
        var recipe = new RecipeDef { defName = "CMR_TestResolvedOutputMemoRecipe" };
        var resolver = new CountingResolver(meat);

        var first = ResolvedOutputDefsFor(resolver, recipe).ToList();
        var second = ResolvedOutputDefsFor(resolver, recipe).ToList();

        Expect.AreEqual(1, resolver.ConfigureLinkableProductFilterCallCount);
        Expect.IsTrue(first.Contains(meat));
        Expect.IsTrue(second.Contains(meat));
    }

    [Test]
    public static void ResolvedOutputDefsReturnsTheProductOfASimpleRecipe()
    {
        var recipe = DefDatabase<RecipeDef>.GetNamed("Make_ComponentIndustrial");

        var result = ResolvedOutputDefs(recipe).ToList();

        Expect.AreEqual(1, result.Count);
        Expect.IsTrue(result.Contains(ThingDefOf.ComponentIndustrial));
    }

    [Test]
    public static void ResolvedOutputDefsReturnsEveryProductOfACategoryBasedRecipe()
    {
        var recipe = DefDatabase<RecipeDef>.GetNamed("ButcherCorpseFlesh");

        var result = ResolvedOutputDefs(recipe).ToList();

        Expect.IsNotEmpty(result);
        Expect.IsTrue(result.Contains(ThingDefOf.Meat_Human));
    }

    [Test]
    public static void ResolvedOutputDefsIsEmptyForARecipeWithoutAResolver()
    {
        var recipe = DefDatabase<RecipeDef>.GetNamed("Anesthetize");

        Expect.IsNull(RecipeProductResolvers.ResolverFor(recipe));
        Expect.IsEmpty(ResolvedOutputDefs(recipe));
    }

    [Test]
    public static void ThresholdIngredientSlotsKeepsSlotsSeparateAndDropsUnfilteredOnes()
    {
        var copper = new ThingDef { defName = "CMR_TestSlotCopper" };
        var tin = new ThingDef { defName = "CMR_TestSlotTin" };
        var wood = new ThingDef { defName = "CMR_TestSlotWood" };
        static IngredientCount Slot(params ThingDef[] defs)
        {
            var filter = new ThingFilter();
            foreach (var def in defs)
            {
                filter.SetAllow(def, true);
            }
            return new IngredientCount { filter = filter };
        }
        var recipe = new RecipeDef
        {
            ingredients = [Slot(copper), Slot(tin, wood)],
            fixedIngredientFilter = FilterAllowing(tin, wood),
        };
        var thresholdFilter = new ThingFilter();
        thresholdFilter.SetAllow(copper, true);
        thresholdFilter.SetAllow(tin, true);

        var slots = ThresholdIngredientSlots(recipe, thresholdFilter);

        Expect.AreEqual(2, slots.Count);
        Expect.AreEqual(1, slots[0].Count);
        Expect.IsTrue(slots[0].Contains(copper));
        Expect.AreEqual(1, slots[1].Count);
        Expect.IsTrue(slots[1].Contains(tin));

        thresholdFilter.SetAllow(copper, false);
        Expect.AreEqual(1, ThresholdIngredientSlots(recipe, thresholdFilter).Count);
    }

    [Test]
    public static void AllSlotsActiveRequiresEverySlot()
    {
        // 'active if more than 400': combined 500 would be active, but copper's 100 is not.
        Expect.IsFalse(AllSlotsActive([100, 400], c => c > 400));
        Expect.IsTrue(AllSlotsActive([500, 450], c => c > 400));
    }
}
