// TradeItemFilterTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.TradeEntry;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The quality/hit points ranges of <see cref="TradeItemFilter"/> and how
/// <see cref="TradeEntry"/> uses them.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class TradeItemFilterTests
{
    private static TradeItemFilter Filter(
        QualityCategory minQuality,
        QualityCategory maxQuality,
        float minHitPoints = 0f,
        float maxHitPoints = 1f
    ) => new(new QualityRange(minQuality, maxQuality), new FloatRange(minHitPoints, maxHitPoints));

    private static readonly TradeItemFilter NormalOrWorse = Filter(
        QualityCategory.Awful,
        QualityCategory.Normal
    );
    private static readonly TradeItemFilter GoodOrBetter = Filter(
        QualityCategory.Good,
        QualityCategory.Legendary
    );

    // ---- Allows ----

    [Test]
    public static void TheDefaultFilterAllowsEverything()
    {
        Expect.IsTrue(TradeItemFilter.All.Allows(true, QualityCategory.Awful, true, 0f));
        Expect.IsTrue(TradeItemFilter.All.Allows(true, QualityCategory.Legendary, true, 1f));
    }

    [Test]
    public static void ItemsOutsideTheQualityRangeAreNotAllowed()
    {
        Expect.IsTrue(NormalOrWorse.Allows(true, QualityCategory.Normal, false, 1f));
        Expect.IsFalse(NormalOrWorse.Allows(true, QualityCategory.Good, false, 1f));
    }

    [Test]
    public static void ItemsWithoutQualityIgnoreTheQualityRange() =>
        Expect.IsTrue(GoodOrBetter.Allows(false, QualityCategory.Awful, false, 1f));

    [Test]
    public static void ItemsOutsideTheHitPointsRangeAreNotAllowed()
    {
        var damaged = Filter(QualityCategory.Awful, QualityCategory.Legendary, 0f, 0.6f);

        Expect.IsTrue(damaged.Allows(false, QualityCategory.Awful, true, 0.6f));
        Expect.IsFalse(damaged.Allows(false, QualityCategory.Awful, true, 0.61f));
    }

    [Test]
    public static void ItemsWithoutHitPointsIgnoreTheHitPointsRange()
    {
        var damaged = Filter(QualityCategory.Awful, QualityCategory.Legendary, 0f, 0.6f);

        Expect.IsTrue(damaged.Allows(false, QualityCategory.Awful, false, 1f));
    }

    [Test]
    public static void UntrackedHitPointsPassTheFullRange() =>
        Expect.IsTrue(TradeItemFilter.All.Allows(false, QualityCategory.Awful, true, -0.01f));

    // ---- Overlaps / FiltersOverlap ----

    [Test]
    public static void DisjointQualityRangesDoNotOverlapForItemsWithQuality()
    {
        Expect.IsFalse(NormalOrWorse.Overlaps(GoodOrBetter, hasQuality: true, useHitPoints: true));
        Expect.IsTrue(NormalOrWorse.Overlaps(GoodOrBetter, hasQuality: false, useHitPoints: true));
    }

    [Test]
    public static void RangesSharingABoundOverlap() =>
        Expect.IsTrue(
            NormalOrWorse.Overlaps(
                Filter(QualityCategory.Normal, QualityCategory.Legendary),
                hasQuality: true,
                useHitPoints: false
            )
        );

    [Test]
    public static void DisjointHitPointsRangesDoNotOverlapForItemsWithHitPoints()
    {
        var damaged = Filter(QualityCategory.Awful, QualityCategory.Legendary, 0f, 0.5f);
        var healthy = Filter(QualityCategory.Awful, QualityCategory.Legendary, 0.8f, 1f);

        Expect.IsFalse(damaged.Overlaps(healthy, hasQuality: true, useHitPoints: true));
        Expect.IsTrue(damaged.Overlaps(healthy, hasQuality: true, useHitPoints: false));
    }

    [Test]
    public static void FiltersOverlapWhenAnyTargetedItemKindCouldPassBoth()
    {
        Expect.IsFalse(FiltersOverlap(ItemTraits.QualityAndHitPoints, NormalOrWorse, GoodOrBetter));
        Expect.IsFalse(FiltersOverlap(ItemTraits.QualityOnly, NormalOrWorse, GoodOrBetter));
        Expect.IsTrue(FiltersOverlap(ItemTraits.HitPointsOnly, NormalOrWorse, GoodOrBetter));
        Expect.IsTrue(
            FiltersOverlap(
                ItemTraits.QualityAndHitPoints | ItemTraits.Neither,
                NormalOrWorse,
                GoodOrBetter
            )
        );
        Expect.IsFalse(FiltersOverlap(ItemTraits.None, NormalOrWorse, NormalOrWorse));
    }

    // ---- Traits ----

    // Defs compare equal by defNameHash, which is only set for defs loaded into the database, so
    // these need their own for TradeEntry's per-def cache to tell them apart.
    private static ThingDef MakeDef(string defName, bool quality, bool hitPoints) =>
        new()
        {
            defName = defName,
            defNameHash = defName.GetHashCode(StringComparison.Ordinal),
            useHitPoints = hitPoints,
            comps = quality ? [new CompProperties(typeof(CompQuality))] : [],
        };

    private static ThingCategoryDef MakeCategory(string defName, params ThingDef[] members) =>
        new()
        {
            defName = defName,
            defNameHash = defName.GetHashCode(StringComparison.Ordinal),
            childThingDefs = [.. members],
            childCategories = [],
        };

    [Test]
    public static void TraitsOfADefReflectItsQualityAndHitPoints()
    {
        Expect.AreEqual(
            ItemTraits.QualityAndHitPoints,
            TraitsOf(MakeDef("CMR_TestTraitsA", true, true))
        );
        Expect.AreEqual(ItemTraits.QualityOnly, TraitsOf(MakeDef("CMR_TestTraitsB", true, false)));
        Expect.AreEqual(
            ItemTraits.HitPointsOnly,
            TraitsOf(MakeDef("CMR_TestTraitsC", false, true))
        );
        Expect.AreEqual(ItemTraits.Neither, TraitsOf(MakeDef("CMR_TestTraitsD", false, false)));
    }

    [Test]
    public static void ACategorySupportsARangeWhenAnyOfItsItemsDo()
    {
        var category = MakeCategory(
            "CMR_TestTraitsCategory",
            MakeDef("CMR_TestTraitsE", true, false),
            MakeDef("CMR_TestTraitsF", false, false)
        );
        var entry = new TradeEntry(category);

        Expect.IsTrue(entry.SupportsQuality);
        Expect.IsFalse(entry.SupportsHitPoints);
    }

    [Test]
    public static void AnEntryWithoutQualityOrHitPointsSupportsNeitherRange()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestTraitsG", false, false));

        Expect.IsFalse(entry.SupportsQuality);
        Expect.IsFalse(entry.SupportsHitPoints);
    }

    // ---- HasValidThresholds ----

    [Test]
    public static void SellOverBelowBuyUnderIsInvalidWhenTheRangesOverlap()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestValidA", true, true))
        {
            SellOverCount = 0,
            BuyUnderCount = 5,
        };

        Expect.IsFalse(entry.HasValidThresholds);
    }

    [Test]
    public static void SellOverBelowBuyUnderIsValidWhenNoItemFitsBothRanges()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestValidB", true, true))
        {
            SellOverCount = 0,
            BuyUnderCount = 5,
            SellFilter = NormalOrWorse,
            BuyFilter = GoodOrBetter,
        };

        Expect.IsTrue(entry.HasValidThresholds);
    }

    [Test]
    public static void SellOverBelowBuyUnderIsInvalidWhenSomeItemsHaveNoQuality()
    {
        var category = MakeCategory(
            "CMR_TestValidCategory",
            MakeDef("CMR_TestValidC", true, false),
            MakeDef("CMR_TestValidD", false, false)
        );
        var entry = new TradeEntry(category)
        {
            SellOverCount = 0,
            BuyUnderCount = 5,
            SellFilter = NormalOrWorse,
            BuyFilter = GoodOrBetter,
        };

        Expect.IsFalse(entry.HasValidThresholds);
    }

    // ---- Several entries for the same target ----

    [Test]
    public static void ACopyHasTheSameTargetThresholdsAndFilters()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestSameA", true, true))
        {
            SellOverCount = 3,
            BuyUnderCount = 1,
            SellFilter = NormalOrWorse,
            BuyFilter = GoodOrBetter,
        };

        var copy = entry.Copy();

        Expect.ReferencesAreNotEqual(entry, copy);
        Expect.ReferencesAreEqual(entry.Thing, copy.Thing);
        Expect.IsNull(copy.Category);
        Expect.AreEqual(3, copy.SellOverCount);
        Expect.AreEqual(1, copy.BuyUnderCount);
        Expect.AreEqual(NormalOrWorse, copy.SellFilter);
        Expect.AreEqual(GoodOrBetter, copy.BuyFilter);
    }

    [Test]
    public static void EntriesShareATargetOnlyWhenTheyTargetTheSameThingOrCategory()
    {
        var thing = MakeDef("CMR_TestSameB", true, true);
        var category = MakeCategory("CMR_TestSameCategoryA", thing);

        Expect.IsTrue(new TradeEntry(thing).SharesTargetWith(new TradeEntry(thing)));
        Expect.IsTrue(new TradeEntry(category).SharesTargetWith(new TradeEntry(category)));
        Expect.IsFalse(new TradeEntry(thing).SharesTargetWith(new TradeEntry(category)));
        Expect.IsFalse(
            new TradeEntry(thing).SharesTargetWith(
                new TradeEntry(MakeDef("CMR_TestSameC", true, true))
            )
        );
        Expect.IsFalse(new TradeEntry().SharesTargetWith(new TradeEntry()));
    }

    [Test]
    public static void SameTargetEntriesWhoseSellRangesShareItemsOverlap()
    {
        var thing = MakeDef("CMR_TestSameD", true, true);
        var first = new TradeEntry(thing) { SellOverCount = 0 };
        var second = new TradeEntry(thing) { SellOverCount = 0, SellFilter = GoodOrBetter };

        var overlaps = FindSameTargetOverlaps([first, second]).ToList();

        Expect.AreEqual(1, overlaps.Count);
        Expect.ReferencesAreEqual(first, overlaps[0].First);
        Expect.ReferencesAreEqual(second, overlaps[0].Second);
    }

    [Test]
    public static void SameTargetEntriesWhoseBuyRangesShareItemsOverlap()
    {
        var thing = MakeDef("CMR_TestSameE", true, true);

        Expect.AreEqual(
            1,
            FindSameTargetOverlaps([
                    new TradeEntry(thing) { BuyUnderCount = 1 },
                    new TradeEntry(thing) { BuyUnderCount = 2 },
                ])
                .Count()
        );
    }

    [Test]
    public static void SameTargetEntriesWithDisjointRangesDoNotOverlap()
    {
        var thing = MakeDef("CMR_TestSameF", true, true);

        Expect.IsEmpty(
            FindSameTargetOverlaps([
                new TradeEntry(thing) { SellOverCount = 0, SellFilter = NormalOrWorse },
                new TradeEntry(thing)
                {
                    SellOverCount = 0,
                    SellFilter = Filter(QualityCategory.Good, QualityCategory.Legendary, 0f, 0.5f),
                },
            ])
        );
    }

    [Test]
    public static void ASellAndABuyOnSeparateSameTargetEntriesDoNotOverlap()
    {
        var thing = MakeDef("CMR_TestSameG", true, true);

        Expect.IsEmpty(
            FindSameTargetOverlaps([
                new TradeEntry(thing) { SellOverCount = 5 },
                new TradeEntry(thing) { BuyUnderCount = 1 },
            ])
        );
    }

    [Test]
    public static void EntriesWithDifferentTargetsDoNotOverlap() =>
        Expect.IsEmpty(
            FindSameTargetOverlaps([
                new TradeEntry(MakeDef("CMR_TestSameH", true, true)) { SellOverCount = 0 },
                new TradeEntry(MakeDef("CMR_TestSameI", true, true)) { SellOverCount = 0 },
            ])
        );

    [Test]
    public static void SellingBelowAnotherSameTargetEntrysBuyUnderIsInvalidWhenTheRangesOverlap()
    {
        var thing = MakeDef("CMR_TestSameJ", true, true);
        var seller = new TradeEntry(thing) { SellOverCount = 0 };
        var buyer = new TradeEntry(thing) { BuyUnderCount = 5 };
        List<TradeEntry> entries = [seller, buyer];

        Expect.IsTrue(seller.HasValidThresholds);
        Expect.IsTrue(buyer.HasValidThresholds);
        Expect.IsFalse(seller.HasValidThresholdsAmong(entries));
        Expect.IsFalse(buyer.HasValidThresholdsAmong(entries));
    }

    [Test]
    public static void SellingBelowAnotherSameTargetEntrysBuyUnderIsValidWhenNoItemFitsBoth()
    {
        var thing = MakeDef("CMR_TestSameK", true, true);
        var seller = new TradeEntry(thing) { SellOverCount = 0, SellFilter = NormalOrWorse };
        var buyer = new TradeEntry(thing) { BuyUnderCount = 5, BuyFilter = GoodOrBetter };
        List<TradeEntry> entries = [seller, buyer];

        Expect.IsTrue(seller.HasValidThresholdsAmong(entries));
        Expect.IsTrue(buyer.HasValidThresholdsAmong(entries));
    }

    [Test]
    public static void SellingAtOrAboveAnotherSameTargetEntrysBuyUnderIsValid()
    {
        var thing = MakeDef("CMR_TestSameL", true, true);
        var seller = new TradeEntry(thing) { SellOverCount = 5 };
        var buyer = new TradeEntry(thing) { BuyUnderCount = 5 };

        Expect.IsTrue(seller.HasValidThresholdsAmong([seller, buyer]));
    }

    [Test]
    public static void ADifferentTargetsBuyUnderDoesNotInvalidateAnEntry()
    {
        var seller = new TradeEntry(MakeDef("CMR_TestSameM", true, true)) { SellOverCount = 0 };
        var buyer = new TradeEntry(MakeDef("CMR_TestSameN", true, true)) { BuyUnderCount = 5 };

        Expect.IsTrue(seller.HasValidThresholdsAmong([seller, buyer]));
    }

    [Test]
    public static void AnEntryIsStillInvalidAmongOthersWhenItsOwnThresholdsAreInvalid()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestSameO", true, true))
        {
            SellOverCount = 0,
            BuyUnderCount = 5,
        };

        Expect.IsFalse(entry.HasValidThresholdsAmong([entry]));
    }

    // ---- Defaults and saving ----

    [Test]
    public static void ANewEntryTradesItemsOfAnyQualityAndHitPoints()
    {
        var entry = new TradeEntry(ThingDefOf.Steel);

        Expect.AreEqual(TradeItemFilter.All, entry.SellFilter);
        Expect.AreEqual(TradeItemFilter.All, entry.BuyFilter);
    }

    [Test]
    public static void TheRangesSurviveASaveAndLoad()
    {
        var sellFilter = Filter(QualityCategory.Poor, QualityCategory.Normal, 0f, 0.6f);
        var buyFilter = Filter(QualityCategory.Excellent, QualityCategory.Legendary, 0.9f, 1f);
        var entry = new TradeEntry(ThingDefOf.Steel)
        {
            SellFilter = sellFilter,
            BuyFilter = buyFilter,
        };
        var loaded = new ScribeRoundTrip.DeepHarness<TradeEntry>();

        ScribeRoundTrip.Run(new ScribeRoundTrip.DeepHarness<TradeEntry> { Value = entry }, loaded);

        Expect.AreEqual(sellFilter, loaded.Value!.SellFilter);
        Expect.AreEqual(buyFilter, loaded.Value.BuyFilter);
    }

    // ---- Tab layout ----

    [Test]
    public static void RangeSlidersTakeOneRowPerSupportedRangeWhileTrading()
    {
        Expect.AreEqual(0f, ManagerTab_Trading.FilterSlidersHeight(false, true, true));
        Expect.AreEqual(0f, ManagerTab_Trading.FilterSlidersHeight(true, false, false));
        Expect.AreEqual(
            ManagerTab_Trading.FilterSliderHeight,
            ManagerTab_Trading.FilterSlidersHeight(true, true, false)
        );
        Expect.AreEqual(
            2 * ManagerTab_Trading.FilterSliderHeight,
            ManagerTab_Trading.FilterSlidersHeight(true, true, true)
        );
    }
}
