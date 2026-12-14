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
            label = defName,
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

    private static TradeEntry Seller(ThingDef thing, int count = 0) =>
        new(thing, TradeDirection.Sell) { Count = count };

    private static TradeEntry Seller(ThingCategoryDef category, int count = 0) =>
        new(category, TradeDirection.Sell) { Count = count };

    private static TradeEntry Buyer(ThingDef thing, int count = 0) =>
        new(thing, TradeDirection.Buy) { Count = count };

    private static TradeEntry Buyer(ThingCategoryDef category, int count = 0) =>
        new(category, TradeDirection.Buy) { Count = count };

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
        var entry = Seller(category);

        Expect.IsTrue(entry.SupportsQuality);
        Expect.IsFalse(entry.SupportsHitPoints);
    }

    [Test]
    public static void AnEntryWithoutQualityOrHitPointsSupportsNeitherRange()
    {
        var entry = Seller(MakeDef("CMR_TestTraitsG", false, false));

        Expect.IsFalse(entry.SupportsQuality);
        Expect.IsFalse(entry.SupportsHitPoints);
    }

    // ---- Conflicts between sell and buy entries ----

    [Test]
    public static void SellingBelowABuyEntrysCountConflictsWhenTheRangesOverlap()
    {
        var thing = MakeDef("CMR_TestConflictA", true, true);
        var seller = Seller(thing, 0);
        var buyer = Buyer(thing, 5);

        Expect.IsTrue(seller.ConflictsWith(buyer));
        Expect.IsTrue(buyer.ConflictsWith(seller));
    }

    [Test]
    public static void SellingBelowABuyEntrysCountDoesNotConflictWhenNoItemFitsBothRanges()
    {
        var thing = MakeDef("CMR_TestConflictB", true, true);
        var seller = Seller(thing, 0);
        seller.Filter = NormalOrWorse;
        var buyer = Buyer(thing, 5);
        buyer.Filter = GoodOrBetter;

        Expect.IsFalse(seller.ConflictsWith(buyer));
        Expect.IsFalse(buyer.ConflictsWith(seller));
    }

    [Test]
    public static void SellingBelowABuyEntrysCountConflictsWhenSomeItemsHaveNoQuality()
    {
        var category = MakeCategory(
            "CMR_TestConflictCategory",
            MakeDef("CMR_TestConflictC", true, false),
            MakeDef("CMR_TestConflictD", false, false)
        );
        var seller = Seller(category, 0);
        seller.Filter = NormalOrWorse;
        var buyer = Buyer(category, 5);
        buyer.Filter = GoodOrBetter;

        Expect.IsTrue(seller.ConflictsWith(buyer));
    }

    [Test]
    public static void SellingAtOrAboveABuyEntrysCountDoesNotConflict()
    {
        var thing = MakeDef("CMR_TestConflictE", true, true);

        Expect.IsFalse(Seller(thing, 5).ConflictsWith(Buyer(thing, 5)));
        Expect.IsFalse(Seller(thing, 6).ConflictsWith(Buyer(thing, 5)));
    }

    [Test]
    public static void ADifferentTargetsBuyEntryDoesNotConflict() =>
        Expect.IsFalse(
            Seller(MakeDef("CMR_TestConflictF", true, true), 0)
                .ConflictsWith(Buyer(MakeDef("CMR_TestConflictG", true, true), 5))
        );

    [Test]
    public static void EntriesTradingTheSameWayNeverConflict()
    {
        var thing = MakeDef("CMR_TestConflictH", true, true);

        Expect.IsFalse(Seller(thing, 0).ConflictsWith(Seller(thing, 5)));
        Expect.IsFalse(Buyer(thing, 0).ConflictsWith(Buyer(thing, 5)));
    }

    [Test]
    public static void ConflictingEntriesAmongListsOnlyTheConflictingOnes()
    {
        var thing = MakeDef("CMR_TestConflictI", true, true);
        var seller = Seller(thing, 3);
        var conflicting = Buyer(thing, 5);
        var fine = Buyer(thing, 2);

        Expect.IsTrue(
            seller.ConflictingEntriesAmong([seller, conflicting, fine]).SequenceEqual([conflicting])
        );
    }

    [Test]
    public static void SameTargetEntriesCoveringDifferentItemsDoNotConflict()
    {
        var seller = Seller(PresenceCategory, 0);
        seller.QualityPresence = PresenceFilter.OnlyWith;
        var buyer = Buyer(PresenceCategory, 5);
        buyer.QualityPresence = PresenceFilter.OnlyWithout;

        Expect.IsFalse(seller.ConflictsWith(buyer));
        Expect.IsFalse(buyer.ConflictsWith(seller));
    }

    [Test]
    public static void TheConflictWarningNamesTheMostConflictingCount()
    {
        var thing = MakeDef("CMR_TestConflictJ", true, true);
        var seller = Seller(thing, 2);
        var lowBuyer = Buyer(thing, 4);
        var highBuyer = Buyer(thing, 9);

        Expect.AreEqual(9, ManagerTab_Trading.ConflictingCount(seller, [lowBuyer, highBuyer]));
        Expect.AreEqual(
            2,
            ManagerTab_Trading.ConflictingCount(highBuyer, [Seller(thing, 5), seller])
        );
        Expect.IsFalse(ManagerTab_Trading.ConflictingCount(seller, [Buyer(thing, 1)]).HasValue);
    }

    // ---- Several entries for the same target ----

    [Test]
    public static void ACopyHasTheSameTargetDirectionCountAndFilters()
    {
        var entry = new TradeEntry(MakeDef("CMR_TestSameA", true, true), TradeDirection.Buy)
        {
            Count = 3,
            Filter = GoodOrBetter,
            QualityPresence = PresenceFilter.OnlyWith,
            HitPointsPresence = PresenceFilter.OnlyWithout,
            CountUnsellable = false,
        };

        var copy = entry.Copy();

        Expect.ReferencesAreNotEqual(entry, copy);
        Expect.ReferencesAreEqual(entry.Thing, copy.Thing);
        Expect.IsNull(copy.Category);
        Expect.AreEqual(TradeDirection.Buy, copy.Direction);
        Expect.AreEqual(3, copy.Count);
        Expect.AreEqual(GoodOrBetter, copy.Filter);
        Expect.AreEqual(PresenceFilter.OnlyWith, copy.QualityPresence);
        Expect.AreEqual(PresenceFilter.OnlyWithout, copy.HitPointsPresence);
        Expect.IsFalse(copy.CountUnsellable);
    }

    [Test]
    public static void EntriesShareATargetOnlyWhenTheyTargetTheSameThingOrCategory()
    {
        var thing = MakeDef("CMR_TestSameB", true, true);
        var category = MakeCategory("CMR_TestSameCategoryA", thing);

        Expect.IsTrue(Seller(thing).SharesTargetWith(Buyer(thing)));
        Expect.IsTrue(Seller(category).SharesTargetWith(Seller(category)));
        Expect.IsFalse(Seller(thing).SharesTargetWith(Seller(category)));
        Expect.IsFalse(
            Seller(thing).SharesTargetWith(Seller(MakeDef("CMR_TestSameC", true, true)))
        );
        Expect.IsFalse(new TradeEntry().SharesTargetWith(new TradeEntry()));
    }

    [Test]
    public static void SameTargetSellEntriesWhoseRangesShareItemsOverlap()
    {
        var thing = MakeDef("CMR_TestSameD", true, true);
        var first = Seller(thing);
        var second = Seller(thing);
        second.Filter = GoodOrBetter;

        var overlaps = FindSameTargetOverlaps([first, second]).ToList();

        Expect.AreEqual(1, overlaps.Count);
        Expect.ReferencesAreEqual(first, overlaps[0].First);
        Expect.ReferencesAreEqual(second, overlaps[0].Second);
    }

    [Test]
    public static void SameTargetBuyEntriesWhoseRangesShareItemsOverlap()
    {
        var thing = MakeDef("CMR_TestSameE", true, true);

        Expect.AreEqual(1, FindSameTargetOverlaps([Buyer(thing, 1), Buyer(thing, 2)]).Count());
    }

    [Test]
    public static void SameTargetEntriesWithDisjointRangesDoNotOverlap()
    {
        var thing = MakeDef("CMR_TestSameF", true, true);
        var first = Seller(thing);
        first.Filter = NormalOrWorse;
        var second = Seller(thing);
        second.Filter = Filter(QualityCategory.Good, QualityCategory.Legendary, 0f, 0.5f);

        Expect.IsEmpty(FindSameTargetOverlaps([first, second]));
    }

    [Test]
    public static void ASellEntryAndABuyEntryForTheSameTargetDoNotOverlap()
    {
        var thing = MakeDef("CMR_TestSameG", true, true);

        Expect.IsEmpty(FindSameTargetOverlaps([Seller(thing, 5), Buyer(thing, 1)]));
    }

    [Test]
    public static void EntriesWithDifferentTargetsDoNotOverlap() =>
        Expect.IsEmpty(
            FindSameTargetOverlaps([
                Seller(MakeDef("CMR_TestSameH", true, true)),
                Seller(MakeDef("CMR_TestSameI", true, true)),
            ])
        );

    // ---- Defaults and saving ----

    [Test]
    public static void ANewEntryTradesItemsOfAnyQualityAndHitPoints() =>
        Expect.AreEqual(TradeItemFilter.All, Seller(ThingDefOf.Steel).Filter);

    [Test]
    public static void TheEntrySurvivesASaveAndLoad()
    {
        var filter = Filter(QualityCategory.Poor, QualityCategory.Normal, 0f, 0.6f);
        var entry = new TradeEntry(ThingDefOf.Steel, TradeDirection.Buy)
        {
            Count = 42,
            Filter = filter,
            QualityPresence = PresenceFilter.OnlyWithout,
            HitPointsPresence = PresenceFilter.OnlyWith,
            CountUnsellable = false,
        };
        var loaded = new ScribeRoundTrip.DeepHarness<TradeEntry>();

        ScribeRoundTrip.Run(new ScribeRoundTrip.DeepHarness<TradeEntry> { Value = entry }, loaded);

        Expect.AreEqual(TradeDirection.Buy, loaded.Value!.Direction);
        Expect.AreEqual(42, loaded.Value.Count);
        Expect.AreEqual(filter, loaded.Value.Filter);
        Expect.AreEqual(PresenceFilter.OnlyWithout, loaded.Value.QualityPresence);
        Expect.AreEqual(PresenceFilter.OnlyWith, loaded.Value.HitPointsPresence);
        Expect.IsFalse(loaded.Value.CountUnsellable);
    }

    [Test]
    public static void ANewEntryCountsUnsellableItems() =>
        Expect.IsTrue(Buyer(ThingDefOf.Steel).CountUnsellable);

    [Test]
    public static void OnlyBuyEntriesForItemsThatCanBecomeUnsellableOfferToCountThem()
    {
        var duster = ThingDef.Named("Apparel_Duster");

        Expect.IsTrue(Buyer(duster).CanChooseCountUnsellable);
        Expect.IsTrue(Buyer(ThingCategoryDefOf.Apparel).CanChooseCountUnsellable);
        Expect.IsFalse(Seller(duster).CanChooseCountUnsellable);
        Expect.IsFalse(Buyer(ThingDefOf.Steel).CanChooseCountUnsellable);
        Expect.IsFalse(new TradeEntry().CanChooseCountUnsellable);
    }

    [Test]
    public static void ANewEntryCoversItemsWithAndWithoutQualityAndHitPoints()
    {
        var entry = Seller(ThingDefOf.Steel);

        Expect.AreEqual(PresenceFilter.Any, entry.QualityPresence);
        Expect.AreEqual(PresenceFilter.Any, entry.HitPointsPresence);
    }

    // ---- Covering items with or without quality and hit points ----

    private static readonly ThingDef PresenceQualityAndHitPoints = MakeDef(
        "CMR_TestPresenceA",
        true,
        true
    );
    private static readonly ThingDef PresenceQualityOnly = MakeDef(
        "CMR_TestPresenceB",
        true,
        false
    );
    private static readonly ThingDef PresenceHitPointsOnly = MakeDef(
        "CMR_TestPresenceC",
        false,
        true
    );
    private static readonly ThingDef PresenceNeither = MakeDef("CMR_TestPresenceD", false, false);
    private static readonly ThingCategoryDef PresenceCategory = MakeCategory(
        "CMR_TestPresenceCategory",
        PresenceQualityAndHitPoints,
        PresenceQualityOnly,
        PresenceHitPointsOnly,
        PresenceNeither
    );

    private static List<ThingDef> Resolved(PresenceFilter quality, PresenceFilter hitPoints) =>
        [
            .. new TradeEntry(PresenceCategory, TradeDirection.Sell)
            {
                QualityPresence = quality,
                HitPointsPresence = hitPoints,
            }.ResolvedThingDefs,
        ];

    [Test]
    public static void AnEntryCanCoverOnlyItemsWithOrOnlyItemsWithoutQuality()
    {
        Expect.AreEqual(4, Resolved(PresenceFilter.Any, PresenceFilter.Any).Count);
        Expect.IsTrue(
            Resolved(PresenceFilter.OnlyWith, PresenceFilter.Any)
                .SequenceEqual([PresenceQualityAndHitPoints, PresenceQualityOnly])
        );
        Expect.IsTrue(
            Resolved(PresenceFilter.OnlyWithout, PresenceFilter.Any)
                .SequenceEqual([PresenceHitPointsOnly, PresenceNeither])
        );
    }

    [Test]
    public static void AnEntryCanCoverOnlyItemsWithOrOnlyItemsWithoutHitPoints()
    {
        Expect.IsTrue(
            Resolved(PresenceFilter.Any, PresenceFilter.OnlyWith)
                .SequenceEqual([PresenceQualityAndHitPoints, PresenceHitPointsOnly])
        );
        Expect.IsTrue(
            Resolved(PresenceFilter.Any, PresenceFilter.OnlyWithout)
                .SequenceEqual([PresenceQualityOnly, PresenceNeither])
        );
    }

    [Test]
    public static void QualityAndHitPointsPresenceCombine() =>
        Expect.IsTrue(
            Resolved(PresenceFilter.OnlyWith, PresenceFilter.OnlyWithout)
                .SequenceEqual([PresenceQualityOnly])
        );

    [Test]
    public static void AnEntryOnlySupportsTheRangesOfTheItemsItCovers()
    {
        var entry = Seller(PresenceCategory);
        entry.QualityPresence = PresenceFilter.OnlyWithout;

        Expect.IsFalse(entry.SupportsQuality);
        Expect.IsTrue(entry.SupportsHitPoints);
    }

    [Test]
    public static void PresenceCanBeChosenWhenTheTargetHoldsItemsWithAndWithout()
    {
        var mixed = Seller(PresenceCategory);
        var uniform = Seller(MakeCategory("CMR_TestPresenceUniform", PresenceQualityAndHitPoints));

        Expect.IsTrue(mixed.CanChooseQualityPresence);
        Expect.IsTrue(mixed.CanChooseHitPointsPresence);
        Expect.IsFalse(uniform.CanChooseQualityPresence);
        Expect.IsFalse(uniform.CanChooseHitPointsPresence);
        Expect.IsFalse(Seller(PresenceQualityAndHitPoints).CanChooseQualityPresence);
    }

    [Test]
    public static void PresenceCanStillBeChosenOnceSetEvenWhenTheTargetIsUniform()
    {
        var uniform = Seller(
            MakeCategory("CMR_TestPresenceUniformSet", PresenceQualityAndHitPoints)
        );
        uniform.HitPointsPresence = PresenceFilter.OnlyWithout;

        Expect.IsTrue(uniform.CanChooseHitPointsPresence);
    }

    [Test]
    public static void ItemsWithoutQualityMakeDisjointQualityRangesOverlap()
    {
        var category = MakeCategory(
            "CMR_TestPresenceOverlapCategory",
            PresenceQualityAndHitPoints,
            PresenceHitPointsOnly
        );
        var first = Seller(category);
        first.Filter = NormalOrWorse;
        var second = Seller(category);
        second.Filter = Filter(QualityCategory.Good, QualityCategory.Legendary, 0f, 0.5f);

        var overlaps = FindSameTargetOverlaps([first, second]).ToList();

        Expect.AreEqual(1, overlaps.Count);
        Expect.AreEqual(ItemTraits.HitPointsOnly, overlaps[0].Traits);
        Expect.IsTrue(
            first.ResolvedThingDefsWith(overlaps[0].Traits).SequenceEqual([PresenceHitPointsOnly])
        );
    }

    [Test]
    public static void CoveringOnlyItemsWithQualityRemovesTheOverlap()
    {
        var category = MakeCategory(
            "CMR_TestPresenceNoOverlapCategory",
            PresenceQualityAndHitPoints,
            PresenceHitPointsOnly
        );
        var first = Seller(category);
        first.Filter = NormalOrWorse;
        first.QualityPresence = PresenceFilter.OnlyWith;
        var second = Seller(category);
        second.Filter = Filter(QualityCategory.Good, QualityCategory.Legendary, 0f, 0.5f);

        Expect.IsEmpty(FindSameTargetOverlaps([first, second]));
    }

    [Test]
    public static void AThingEntryOnlyOverlapsACategoryEntryThatCoversIt()
    {
        var thingEntry = Seller(PresenceHitPointsOnly);
        var categoryEntry = Seller(PresenceCategory);

        Expect.AreEqual(1, FindOverlaps([thingEntry, categoryEntry]).Count());

        categoryEntry.QualityPresence = PresenceFilter.OnlyWith;

        Expect.IsEmpty(FindOverlaps([thingEntry, categoryEntry]));
    }

    [Test]
    public static void TheApparelCategoryCanLeaveOutApparelWithoutQuality()
    {
        var withQuality = new TradeEntry(ThingCategoryDefOf.Apparel, TradeDirection.Sell)
        {
            QualityPresence = PresenceFilter.OnlyWith,
        }.ResolvedThingDefs.ToList();
        var withoutQuality = new TradeEntry(ThingCategoryDefOf.Apparel, TradeDirection.Sell)
        {
            QualityPresence = PresenceFilter.OnlyWithout,
        }.ResolvedThingDefs.ToList();
        var duster = ThingDef.Named("Apparel_Duster");
        var firefoamPack = ThingDef.Named("Apparel_FirefoampopPack");

        Expect.IsTrue(withQuality.Contains(duster), "The duster was left out.");
        Expect.IsFalse(withQuality.Contains(firefoamPack), "The firefoam popper pack was kept.");
        Expect.IsFalse(withoutQuality.Contains(duster), "The duster was kept.");
        Expect.IsTrue(withoutQuality.Contains(firefoamPack), "The firefoam pack was left out.");
    }

    // ---- Same-target overlap note ----

    [Test]
    public static void TheNoteNamesWhatTheOverlappingItemsLack()
    {
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoQuality",
            ManagerTab_Trading.SameTargetOverlapNoteKey(
                ItemTraits.HitPointsOnly | ItemTraits.Neither
            )
        );
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoHitPoints",
            ManagerTab_Trading.SameTargetOverlapNoteKey(ItemTraits.QualityOnly)
        );
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.SameTargetOverlapNote.NoQualityOrHitPoints",
            ManagerTab_Trading.SameTargetOverlapNoteKey(ItemTraits.Neither)
        );
        Expect.AreEqual(
            "ColonyManagerRedux.Trading.SameTargetOverlapNote",
            ManagerTab_Trading.SameTargetOverlapNoteKey(
                ItemTraits.QualityAndHitPoints | ItemTraits.Neither
            )
        );
    }

    [Test]
    public static void TheNoteTipListsTheOverlappingItems()
    {
        var tip = ManagerTab_Trading.SameTargetOverlapTip(
            Seller(PresenceCategory),
            ItemTraits.HitPointsOnly | ItemTraits.Neither
        );

        Expect.IsTrue(tip.Contains("CMR_TestPresenceC", StringComparison.Ordinal), tip);
        Expect.IsTrue(tip.Contains("CMR_TestPresenceD", StringComparison.Ordinal), tip);
        Expect.IsFalse(tip.Contains("CMR_TestPresenceA", StringComparison.Ordinal), tip);
        Expect.IsFalse(tip.Contains("CMR_TestPresenceB", StringComparison.Ordinal), tip);
    }

    [Test]
    public static void TheNoteTipListsAtMostSoManyItems()
    {
        var tip = ManagerTab_Trading.SameTargetOverlapTip(
            Seller(ThingCategoryDefOf.Apparel),
            AllTraits
        );

        Expect.AreEqual(
            ManagerTab_Trading.MaxListedOverlapItems,
            tip.Split('\n').Count(line => line.StartsWith("  - ", StringComparison.Ordinal))
        );
    }

    // ---- Tab layout ----

    [Test]
    public static void RangeSlidersTakeOneRowPerSupportedRange()
    {
        Expect.AreEqual(0f, ManagerTab_Trading.FilterSlidersHeight(false, false));
        Expect.AreEqual(
            ManagerTab_Trading.FilterSliderHeight,
            ManagerTab_Trading.FilterSlidersHeight(true, false)
        );
        Expect.AreEqual(
            2 * ManagerTab_Trading.FilterSliderHeight,
            ManagerTab_Trading.FilterSlidersHeight(true, true)
        );
    }
}
