// TradeEntryTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TradeEntryTests
{
    // ---- IsValidThreshold: sell-over must not be lower than buy-under ----

    [Test]
    public static void BothThresholdsUnsetIsValid() =>
        Expect.IsTrue(TradeEntry.IsValidThreshold(null, null));

    [Test]
    public static void OnlySellOverSetIsValid() =>
        Expect.IsTrue(TradeEntry.IsValidThreshold(500, null));

    [Test]
    public static void OnlyBuyUnderSetIsValid() =>
        Expect.IsTrue(TradeEntry.IsValidThreshold(null, 200));

    [Test]
    public static void SellOverAtOrAboveBuyUnderIsValid()
    {
        Expect.IsTrue(TradeEntry.IsValidThreshold(500, 200));
        Expect.IsTrue(TradeEntry.IsValidThreshold(200, 200));
    }

    [Test]
    public static void SellOverBelowBuyUnderIsInvalid() =>
        Expect.IsFalse(TradeEntry.IsValidThreshold(100, 200));

    // ---- FindOverlaps: Thing/Category overlap-warning detection ----

    private static ThingCategoryDef MakeCategory(string defName, params ThingDef[] members) =>
        new()
        {
            defName = defName,
            childThingDefs = [.. members],
            childCategories = [],
        };

    [Test]
    public static void NoOverlapWhenCategoryDoesNotContainTheThing()
    {
        var thing = new ThingDef { defName = "CMR_TestOverlapA" };
        var otherThing = new ThingDef { defName = "CMR_TestOverlapB" };
        var category = MakeCategory("CMR_TestOverlapCategory1", otherThing);

        var overlaps = TradeEntry
            .FindOverlaps([
                new TradeEntry(thing, TradeDirection.Sell),
                new TradeEntry(category, TradeDirection.Sell),
            ])
            .ToList();

        Expect.IsEmpty(overlaps);
    }

    [Test]
    public static void OverlapDetectedWhenThingIsDirectCategoryMember()
    {
        var thing = new ThingDef { defName = "CMR_TestOverlapC" };
        var category = MakeCategory("CMR_TestOverlapCategory2", thing);

        var thingEntry = new TradeEntry(thing, TradeDirection.Sell);
        var categoryEntry = new TradeEntry(category, TradeDirection.Sell);

        var overlaps = TradeEntry.FindOverlaps([thingEntry, categoryEntry]).ToList();

        Expect.AreEqual(1, overlaps.Count);
        Expect.AreEqual(thing.defName, overlaps[0].ThingEntry.Thing!.defName);
        Expect.AreEqual(category.defName, overlaps[0].CategoryEntry.Category!.defName);
    }

    [Test]
    public static void OverlapDetectedThroughNestedChildCategory()
    {
        // A Thing nested under a *child* category of the entry's category still overlaps -
        // FindOverlaps must walk the whole descendant tree, not just direct members.
        var thing = new ThingDef { defName = "CMR_TestOverlapD" };
        var childCategory = MakeCategory("CMR_TestOverlapChildCategory", thing);
        var parentCategory = new ThingCategoryDef
        {
            defName = "CMR_TestOverlapParentCategory",
            childThingDefs = [],
            childCategories = [childCategory],
        };

        var overlaps = TradeEntry
            .FindOverlaps([
                new TradeEntry(thing, TradeDirection.Sell),
                new TradeEntry(parentCategory, TradeDirection.Sell),
            ])
            .ToList();

        Expect.AreEqual(1, overlaps.Count);
    }

    [Test]
    public static void OverlapDetectedBetweenASellEntryAndABuyEntry()
    {
        var thing = new ThingDef { defName = "CMR_TestOverlapG" };
        var category = MakeCategory("CMR_TestOverlapCategory3", thing);

        var overlaps = TradeEntry
            .FindOverlaps([
                new TradeEntry(thing, TradeDirection.Sell),
                new TradeEntry(category, TradeDirection.Buy),
            ])
            .ToList();

        Expect.AreEqual(1, overlaps.Count);
    }

    [Test]
    public static void NoOverlapsAmongOnlyThingEntries()
    {
        var thingA = new ThingDef { defName = "CMR_TestOverlapE" };
        var thingB = new ThingDef { defName = "CMR_TestOverlapF" };

        var overlaps = TradeEntry
            .FindOverlaps([
                new TradeEntry(thingA, TradeDirection.Sell),
                new TradeEntry(thingB, TradeDirection.Buy),
            ])
            .ToList();

        Expect.IsEmpty(overlaps);
    }

    // ---- FindCategoryOverlaps: Category/Category overlap-warning detection ----

    [Test]
    public static void CategoryOverlapDetectedBetweenACategoryAndItsSubcategory()
    {
        var thing = new ThingDef { defName = "CMR_TestCategoryOverlapA" };
        var childCategory = MakeCategory("CMR_TestCategoryOverlapChild", thing);
        var parentCategory = new ThingCategoryDef
        {
            defName = "CMR_TestCategoryOverlapParent",
            childThingDefs = [],
            childCategories = [childCategory],
        };
        var parentEntry = new TradeEntry(parentCategory, TradeDirection.Sell);
        var childEntry = new TradeEntry(childCategory, TradeDirection.Sell);

        var overlaps = TradeEntry.FindCategoryOverlaps([parentEntry, childEntry]).ToList();

        Expect.AreEqual(1, overlaps.Count);
        Expect.IsTrue(overlaps[0].First == parentEntry && overlaps[0].Second == childEntry);
    }

    [Test]
    public static void CategoryOverlapDetectedBetweenASellEntryAndABuyEntry()
    {
        var thing = new ThingDef { defName = "CMR_TestCategoryOverlapB" };
        var childCategory = MakeCategory("CMR_TestCategoryOverlapChild2", thing);
        var parentCategory = new ThingCategoryDef
        {
            defName = "CMR_TestCategoryOverlapParent2",
            childThingDefs = [],
            childCategories = [childCategory],
        };

        var overlaps = TradeEntry
            .FindCategoryOverlaps([
                new TradeEntry(childCategory, TradeDirection.Buy),
                new TradeEntry(parentCategory, TradeDirection.Sell),
            ])
            .ToList();

        Expect.AreEqual(1, overlaps.Count);
    }

    [Test]
    public static void CategoryOverlapDetectedBetweenCategoriesSharingAnItem()
    {
        var shared = new ThingDef { defName = "CMR_TestCategoryOverlapC" };
        var categoryA = MakeCategory("CMR_TestCategoryOverlapSharedA", shared);
        var categoryB = MakeCategory("CMR_TestCategoryOverlapSharedB", shared);

        var overlaps = TradeEntry
            .FindCategoryOverlaps([
                new TradeEntry(categoryA, TradeDirection.Sell),
                new TradeEntry(categoryB, TradeDirection.Sell),
            ])
            .ToList();

        Expect.AreEqual(1, overlaps.Count);
    }

    [Test]
    public static void NoCategoryOverlapBetweenDisjointCategories()
    {
        var categoryA = MakeCategory(
            "CMR_TestCategoryOverlapDisjointA",
            new ThingDef { defName = "CMR_TestCategoryOverlapD" }
        );
        var categoryB = MakeCategory(
            "CMR_TestCategoryOverlapDisjointB",
            new ThingDef { defName = "CMR_TestCategoryOverlapE" }
        );

        var overlaps = TradeEntry
            .FindCategoryOverlaps([
                new TradeEntry(categoryA, TradeDirection.Sell),
                new TradeEntry(categoryB, TradeDirection.Buy),
            ])
            .ToList();

        Expect.IsEmpty(overlaps);
    }

    [Test]
    public static void NoCategoryOverlapBetweenEntriesForTheSameCategory()
    {
        // Same-target pairs get the conflict warning or the same-target note instead.
        var category = MakeCategory(
            "CMR_TestCategoryOverlapSame",
            new ThingDef { defName = "CMR_TestCategoryOverlapF" }
        );

        var overlaps = TradeEntry
            .FindCategoryOverlaps([
                new TradeEntry(category, TradeDirection.Sell),
                new TradeEntry(category, TradeDirection.Sell),
                new TradeEntry(category, TradeDirection.Buy),
            ])
            .ToList();

        Expect.IsEmpty(overlaps);
    }

    [Test]
    public static void NoCategoryOverlapForThingEntries()
    {
        var thing = new ThingDef { defName = "CMR_TestCategoryOverlapG" };
        var category = MakeCategory("CMR_TestCategoryOverlapWithThing", thing);

        var overlaps = TradeEntry
            .FindCategoryOverlaps([
                new TradeEntry(thing, TradeDirection.Sell),
                new TradeEntry(category, TradeDirection.Sell),
            ])
            .ToList();

        Expect.IsEmpty(overlaps);
    }

    // ---- ManagerTab_Trading.OverlapWarning ----

    [Test]
    public static void OverlapWarningIsNullWithoutOverlaps()
    {
        var category = MakeCategory("CMR_TestOverlapWarningNone");
        Expect.IsNull(
            ManagerTab_Trading.OverlapWarning(
                new TradeEntry(category, TradeDirection.Sell),
                false,
                false
            )
        );
    }

    [Test]
    public static void OverlapWarningListsANestedCategoryOverlap()
    {
        var category = MakeCategory("CMR_TestOverlapWarningNested");
        var entry = new TradeEntry(category, TradeDirection.Sell);

        Expect.AreEqual(
            "ColonyManagerRedux.Trading.NestedCategoryOverlapWarning"
                .Translate(entry.Label)
                .Resolve(),
            ManagerTab_Trading.OverlapWarning(entry, false, true)
        );
    }

    [Test]
    public static void OverlapWarningListsBothKindsOfCategoryOverlap()
    {
        var category = MakeCategory("CMR_TestOverlapWarningBoth");
        var entry = new TradeEntry(category, TradeDirection.Sell);

        Expect.AreEqual(
            "ColonyManagerRedux.Trading.CategoryOverlapWarning".Translate(entry.Label).Resolve()
                + "\n"
                + "ColonyManagerRedux.Trading.NestedCategoryOverlapWarning"
                    .Translate(entry.Label)
                    .Resolve(),
            ManagerTab_Trading.OverlapWarning(entry, true, true)
        );
    }

    [Test]
    public static void CategoryPathListsAncestorsWithoutTheRootCategory()
    {
        var root = ThingCategoryDefOf.Root;
        var food = new ThingCategoryDef
        {
            defName = "CMR_TestPathFood",
            label = "food",
            parent = root,
        };
        var raw = new ThingCategoryDef
        {
            defName = "CMR_TestPathRaw",
            label = "raw food",
            parent = food,
        };
        var veg = new ThingCategoryDef
        {
            defName = "CMR_TestPathVeg",
            label = "vegetarian",
            parent = raw,
        };

        Expect.AreEqual("Food > Raw food > Vegetarian", TradeEntry.CategoryPath(veg));
        Expect.AreEqual("Food", TradeEntry.CategoryPath(food));
    }
}
