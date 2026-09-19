// TradeEntryTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimTestRedux;

namespace ColonyManagerRedux.Tests;

[TestSuite]
internal static class TradeEntryTests
{
    // ---- IsValidThreshold: sell-over must not be lower than buy-under ----

    [Test]
    public static void BothThresholdsUnsetIsValid() =>
        Assert.That(TradeEntry.IsValidThreshold(null, null)).Is.True();

    [Test]
    public static void OnlySellOverSetIsValid() =>
        Assert.That(TradeEntry.IsValidThreshold(500, null)).Is.True();

    [Test]
    public static void OnlyBuyUnderSetIsValid() =>
        Assert.That(TradeEntry.IsValidThreshold(null, 200)).Is.True();

    [Test]
    public static void SellOverAtOrAboveBuyUnderIsValid()
    {
        Assert.That(TradeEntry.IsValidThreshold(500, 200)).Is.True();
        Assert.That(TradeEntry.IsValidThreshold(200, 200)).Is.True();
    }

    [Test]
    public static void SellOverBelowBuyUnderIsInvalid() =>
        Assert.That(TradeEntry.IsValidThreshold(100, 200)).Is.False();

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
            .FindOverlaps([new TradeEntry(thing), new TradeEntry(category)])
            .ToList();

        Assert.ThatCollection(overlaps).Is.Empty();
    }

    [Test]
    public static void OverlapDetectedWhenThingIsDirectCategoryMember()
    {
        var thing = new ThingDef { defName = "CMR_TestOverlapC" };
        var category = MakeCategory("CMR_TestOverlapCategory2", thing);

        var thingEntry = new TradeEntry(thing);
        var categoryEntry = new TradeEntry(category);

        var overlaps = TradeEntry.FindOverlaps([thingEntry, categoryEntry]).ToList();

        Assert.ThatCollection(overlaps).Has.Count(1);
        Assert.That(overlaps[0].ThingEntry.Thing!.defName).Is.EqualTo(thing.defName);
        Assert.That(overlaps[0].CategoryEntry.Category!.defName).Is.EqualTo(category.defName);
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
            .FindOverlaps([new TradeEntry(thing), new TradeEntry(parentCategory)])
            .ToList();

        Assert.ThatCollection(overlaps).Has.Count(1);
    }

    [Test]
    public static void NoOverlapsAmongOnlyThingEntries()
    {
        var thingA = new ThingDef { defName = "CMR_TestOverlapE" };
        var thingB = new ThingDef { defName = "CMR_TestOverlapF" };

        var overlaps = TradeEntry
            .FindOverlaps([new TradeEntry(thingA), new TradeEntry(thingB)])
            .ToList();

        Assert.ThatCollection(overlaps).Is.Empty();
    }
}
