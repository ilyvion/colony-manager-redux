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
