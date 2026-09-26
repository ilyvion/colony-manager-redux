// ManagerTabHelperTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The list and threshold logic the Livestock, Trading and Logs tabs run before drawing.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerTabHelperTests
{
    // Livestock: available pawn kinds

    private static string Kinds(string[] wild, string[] colony, string?[] managed) =>
        string.Join(",", ManagerTab_Livestock.AvailableKinds(wild, colony, managed, s => s));

    [Test]
    public static void KindInBothWildAndColonyAppearsOnce() =>
        Expect.AreEqual("a,b,c", Kinds(["a", "b"], ["b", "c"], []));

    [Test]
    public static void ManagedKindsAreRemoved() =>
        Expect.AreEqual("a,c", Kinds(["a", "b"], ["c"], ["b"]));

    [Test]
    public static void ManagedEntryWithoutAKindDoesNotBreakTheList() =>
        Expect.AreEqual("a,b", Kinds(["a"], ["b"], [null]));

    [Test]
    public static void KindsAreOrderedByLabelIgnoringCase() =>
        Expect.AreEqual("Alpaca,bear,Cow,dog", Kinds(["dog", "Alpaca"], ["Cow", "bear"], []));

    [Test]
    public static void NoKindsGivesAnEmptyList() =>
        Expect.IsEmpty(Kinds([], [], []).Split(',', StringSplitOptions.RemoveEmptyEntries));

    // Trading: available targets

    private static ThingDef Thing(string name, Tradeability tradeability) =>
        new()
        {
            defName = name,
            label = name,
            tradeability = tradeability,
        };

    private static ThingCategoryDef Category(string name, params ThingDef[] children) =>
        new()
        {
            defName = name,
            label = name,
            childThingDefs = [.. children],
        };

    private static string Targets(
        ThingDef[] things,
        ThingCategoryDef[] categories,
        HashSet<ThingDef?>? usedThings = null,
        HashSet<ThingCategoryDef?>? usedCategories = null,
        Func<ThingDef, bool>? isTradeGood = null
    ) =>
        string.Join(
            ",",
            ManagerTab_Trading
                .ComputeAvailableTargets(
                    things,
                    categories,
                    usedThings ?? [],
                    usedCategories ?? [],
                    isTradeGood
                )
                .Select(t => t.Thing?.defName ?? ("cat:" + t.Category!.defName))
        );

    [Test]
    public static void UntradeableThingsAreNotAvailable() =>
        Expect.AreEqual(
            "sell",
            Targets([Thing("none", Tradeability.None), Thing("sell", Tradeability.Sellable)], [])
        );

    [Test]
    public static void NonTradeGoodsAndCategoriesOnlyContainingThemAreNotAvailable()
    {
        var blueprint = Thing("blueprint", Tradeability.All);
        var item = Thing("item", Tradeability.All);

        Expect.AreEqual(
            "item,cat:mixed",
            Targets(
                [blueprint, item],
                [Category("onlyBlueprint", blueprint), Category("mixed", blueprint, item)],
                isTradeGood: td => td == item
            )
        );
    }

    [Test]
    public static void CanExistAsTradeGoodAcceptsItemsAndRejectsBlueprintsFilthAndPlants()
    {
        foreach (
            var (def, expected) in new[]
            {
                (ThingDefOf.Silver, true),
                (ThingDefOf.Filth_Blood, false),
                (ThingDefOf.Plant_Grass, false),
                (ThingDefOf.Wall, false),
                (ThingDefOf.Wall.blueprintDef, false),
                (ThingDefOf.Wall.frameDef, false),
            }
        )
        {
            Expect.AreEqual(expected, ManagerTab_Trading.CanExistAsTradeGood(def), def.defName);
        }
    }

    [Test]
    public static void RootCategoryIsNotAvailable()
    {
        var item = Thing("item", Tradeability.All);
        var root = ThingCategoryDefOf.Root;

        Expect.AreEqual("item,cat:cat", Targets([item], [root, Category("cat", item)]));
    }

    [Test]
    public static void UsedThingsAndCategoriesAreNotAvailable()
    {
        var used = Thing("used", Tradeability.All);
        var free = Thing("free", Tradeability.All);
        var usedCategory = Category("usedCat", free);
        var freeCategory = Category("freeCat", free);

        Expect.AreEqual(
            "free,cat:freeCat",
            Targets([used, free], [usedCategory, freeCategory], [used], [usedCategory])
        );
    }

    [Test]
    public static void CategoryWithOnlyUntradeableThingsIsNotAvailable() =>
        Expect.AreEqual(
            "",
            Targets([], [Category("empty"), Category("junk", Thing("j", Tradeability.None))])
        );

    [Test]
    public static void ThingsComeBeforeCategoriesAndEachGroupIsOrderedIgnoringCase()
    {
        var b = Thing("b", Tradeability.All);
        var a = Thing("A", Tradeability.All);
        var c = Thing("c", Tradeability.All);

        Expect.AreEqual(
            "A,b,c,cat:Cats,cat:dogs",
            Targets([b, c, a], [Category("dogs", a), Category("Cats", a)])
        );
    }

    // Trading: stock graph height

    [Test]
    public static void TradeVolumePlotFitsEveryRecordedSeriesLegendRow()
    {
        Expect.AreEqual(150f, ManagerTab_Trading.TradeVolumePlotHeight(2, 10f));
        Expect.AreEqual(1100f, ManagerTab_Trading.TradeVolumePlotHeight(99, 10f));
    }

    // Trading: threshold checkbox

    [Test]
    public static void DisablingAThresholdClearsIt()
    {
        Expect.IsFalse(ManagerTab_Trading.NextThreshold(true, false, 5).HasValue);
        Expect.IsFalse(ManagerTab_Trading.NextThreshold(false, false, 5).HasValue);
    }

    [Test]
    public static void EnablingTheBuyThresholdStartsAtZero() =>
        Expect.AreEqual(0, ManagerTab_Trading.NextThreshold(false, true, 40));

    [Test]
    public static void EnablingTheSellThresholdStartsAtTheBuyThreshold() =>
        Expect.AreEqual(40, ManagerTab_Trading.NextThreshold(true, true, 40));

    [Test]
    public static void EnablingTheSellThresholdWithoutABuyThresholdStartsAtZero() =>
        Expect.AreEqual(0, ManagerTab_Trading.NextThreshold(true, true, null));

    [Test]
    public static void EnablingTheSellThresholdNeverStartsNegative() =>
        Expect.AreEqual(0, ManagerTab_Trading.NextThreshold(true, true, -3));

    // Logs

    private static string Logs(
        int[] oldestFirst,
        Func<int, bool>? forSelectedJob = null,
        bool showNoWork = true
    ) =>
        string.Join(
            ",",
            ManagerTab_Logs.VisibleLogs(oldestFirst, forSelectedJob, showNoWork, l => l > 2)
        );

    [Test]
    public static void LogsAreListedNewestFirst() => Expect.AreEqual("4,3,2,1", Logs([1, 2, 3, 4]));

    [Test]
    public static void OnlyTheSelectedJobsLogsAreListed() =>
        Expect.AreEqual("3,1", Logs([1, 2, 3, 4], forSelectedJob: l => l % 2 == 1));

    [Test]
    public static void LogsThatDidNoWorkAreHiddenUnlessAsked() =>
        Expect.AreEqual("4,3", Logs([1, 2, 3, 4], showNoWork: false));

    [Test]
    public static void JobFilterAndNoWorkFilterCombine() =>
        Expect.AreEqual("3", Logs([1, 2, 3, 4], l => l % 2 == 1, showNoWork: false));

    [Test]
    public static void NoLogsGivesAnEmptyList() => Expect.AreEqual("", Logs([]));

    // Livestock: milk and wool fullness ordering

    [Test]
    public static void FullnessDifferencesBelowOnePercentStillOrder() =>
        Expect.IsTrue(
            ManagerTab_Livestock.PawnColumnWorker_Livestock.CompareFullness(0.994f, 0.991f) > 0
        );

    [Test]
    public static void EqualFullnessComparesEqual() =>
        Expect.AreEqual(
            0,
            ManagerTab_Livestock.PawnColumnWorker_Livestock.CompareFullness(0.5f, 0.5f)
        );

    [Test]
    public static void FullnessComparisonIsSymmetric()
    {
        var forwards = ManagerTab_Livestock.PawnColumnWorker_Livestock.CompareFullness(0.2f, 0.7f);
        var backwards = ManagerTab_Livestock.PawnColumnWorker_Livestock.CompareFullness(0.7f, 0.2f);

        Expect.IsTrue(forwards < 0, "lower sorts first");
        Expect.AreEqual(-forwards, backwards);
    }

    [Test]
    public static void NaNFullnessDoesNotThrow() =>
        Expect.AreEqual(
            0,
            ManagerTab_Livestock.PawnColumnWorker_Livestock.CompareFullness(float.NaN, float.NaN)
        );
}
