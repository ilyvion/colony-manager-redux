// ManagerJobTradingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Verse.AI.Group;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerJobTradingTests
{
    // ---- ComputeDesiredSignedCount: sell-over/buy-under semantics ----

    [Test]
    public static void NoThresholdsMeansNoTrade() =>
        Expect.AreEqual(0, ManagerJob_Trading.ComputeDesiredSignedCount(500, null, null));

    [Test]
    public static void StockWithinBothThresholdsHolds() =>
        // Between buy-under and sell-over: neither buying nor selling is warranted.
        Expect.AreEqual(0, ManagerJob_Trading.ComputeDesiredSignedCount(300, 500, 200));

    [Test]
    public static void StockAtSellOverExactlyDoesNotSell() =>
        // "Sell over 500" sells the surplus *down to* 500 - being exactly at 500 has no surplus.
        Expect.AreEqual(0, ManagerJob_Trading.ComputeDesiredSignedCount(500, 500, null));

    [Test]
    public static void StockAboveSellOverSellsTheSurplus() =>
        // "Sell over 500" with 620 in stock sells the 120 surplus, down to 500 - positive means sell.
        Expect.AreEqual(120, ManagerJob_Trading.ComputeDesiredSignedCount(620, 500, null));

    [Test]
    public static void StockAtBuyUnderExactlyDoesNotBuy() =>
        // "Buy under 200" buys up *to* 200 - being exactly at 200 needs nothing more.
        Expect.AreEqual(0, ManagerJob_Trading.ComputeDesiredSignedCount(200, null, 200));

    [Test]
    public static void StockBelowBuyUnderBuysTheShortfall() =>
        // "Buy under 200" with 50 in stock buys 150 to reach 200 - negative means buy.
        Expect.AreEqual(-150, ManagerJob_Trading.ComputeDesiredSignedCount(50, null, 200));

    // ---- CapBuyQuantitiesBySilver: reserve-silver capping in priority order ----

    [Test]
    public static void SingleBuyRequestIsCappedByAvailableSilver()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(100, 10f)], 550);
        Expect.AreEqual(55, result[0]);
    }

    [Test]
    public static void BuyRequestNotCappedWhenAffordable()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f)], 1000);
        Expect.AreEqual(10, result[0]);
    }

    [Test]
    public static void EarlierPriorityRequestsAreFullySatisfiedBeforeLaterOnesGetAnything()
    {
        // Regression guard: without priority-ordered spending, the first item processed could
        // eat the entire budget and starve the rest, or the budget could get split evenly
        // instead of respecting entry order.
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f), (10, 10f)], 120);
        Expect.AreEqual(10, result[0]);
        Expect.AreEqual(2, result[1]);
    }

    [Test]
    public static void LaterRequestGetsNothingWhenEarlierOnesExhaustTheBudget()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(50, 10f), (5, 10f)], 100);
        Expect.AreEqual(10, result[0]);
        Expect.AreEqual(0, result[1]);
    }

    [Test]
    public static void ZeroOrNegativeDesiredCountRequestsNothing() =>
        Expect.AreEqual(0, ManagerJob_Trading.CapBuyQuantitiesBySilver([(0, 10f)], 1000)[0]);

    [Test]
    public static void NoAvailableSilverBuysNothing() =>
        Expect.AreEqual(0, ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f)], 0)[0]);

    // ---- CapSellQuantitiesByTraderFunds: trader can only pay what it holds ----

    [Test]
    public static void SalesAreCappedByTraderSilver()
    {
        // 17 silver can't pay for a 2977-silver haul of 100-value goods.
        var result = ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 17f, 0f);
        Expect.AreEqual(0, result[0]);
    }

    [Test]
    public static void SalesAreCappedToWhatTraderSilverCanPayFor() =>
        Expect.AreEqual(
            3,
            ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 350f, 0f)[0]
        );

    [Test]
    public static void SilverWeSpendOnPurchasesFundsSales() =>
        Expect.AreEqual(
            5,
            ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 0f, 500f)[0]
        );

    [Test]
    public static void EarlierSalesGetTraderSilverFirst()
    {
        var result = ManagerJob_Trading.CapSellQuantitiesByTraderFunds(
            [(2, 100f), (10, 100f)],
            350f,
            0f
        );
        Expect.AreEqual(2, result[0]);
        Expect.AreEqual(1, result[1]);
    }

    [Test]
    public static void ZeroValueSalesNeedNoTraderSilver() =>
        Expect.AreEqual(5, ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(5, 0f)], 0f, 0f)[0]);

    // ---- CapTradeByFunds: sells and buys pay for each other ----

    [Test]
    public static void SalesAndPurchasesThatNetWithinTheTradersSilverAllGoThrough()
    {
        // The trader has 100 silver; we sell 300 worth and buy 200 worth, so it nets 100.
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds([(20, 10f)], [(30, 10f)], 0f, 100f);

        Expect.AreEqual(20, buys[0]);
        Expect.AreEqual(30, sells[0]);
    }

    [Test]
    public static void SalesPayForPurchasesTheColonyCouldNotAffordAlone()
    {
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds([(10, 10f)], [(10, 10f)], 0f, 0f);

        Expect.AreEqual(10, buys[0]);
        Expect.AreEqual(10, sells[0]);
    }

    [Test]
    public static void SalesTheTraderCanNotPayForAreTrimmed()
    {
        // 50 of buys plus 100 trader silver can only pay for 150 of the 300 we want to sell.
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds([(5, 10f)], [(30, 10f)], 0f, 100f);

        Expect.AreEqual(5, buys[0]);
        Expect.AreEqual(15, sells[0]);
    }

    [Test]
    public static void PurchasesNeitherSalesNorColonySilverCanPayForAreTrimmed()
    {
        // 50 of sales plus 30 colony silver can only pay for 80 of the 200 we want to buy.
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds([(20, 10f)], [(5, 10f)], 30f, 1000f);

        Expect.AreEqual(8, buys[0]);
        Expect.AreEqual(5, sells[0]);
    }

    [Test]
    public static void TrimmedSalesInTurnTrimThePurchasesTheyPaidFor()
    {
        // Neither side has silver, so the goods can only be swapped: 5 at 20 can't be paid for
        // by 4 at 30, and trimming either side leaves the other unable to pay, until 3 at 20
        // settle against 2 at 30.
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds([(5, 20f)], [(4, 30f)], 0f, 0f);

        Expect.AreEqual(3, buys[0]);
        Expect.AreEqual(2, sells[0]);
    }

    [Test]
    public static void EarlierEntriesOnEachSideGetFundsFirst()
    {
        var (buys, sells) = ManagerJob_Trading.CapTradeByFunds(
            [(3, 10f), (3, 10f)],
            [(3, 10f), (3, 10f)],
            0f,
            0f
        );

        Expect.IsTrue(buys.SequenceEqual([3, 3]), string.Join(",", buys));
        Expect.IsTrue(sells.SequenceEqual([3, 3]), string.Join(",", sells));

        (buys, sells) = ManagerJob_Trading.CapTradeByFunds(
            [(3, 10f), (3, 10f)],
            [(4, 10f)],
            0f,
            0f
        );

        Expect.IsTrue(buys.SequenceEqual([3, 1]), string.Join(",", buys));
        Expect.IsTrue(sells.SequenceEqual([4]), string.Join(",", sells));
    }

    // ---- TraderBuysKind: traders only buy what they stock ----

    [Test]
    public static void TraderWithNoStockGeneratorsBuysNothing() =>
        Expect.IsFalse(
            ManagerJob_Trading.TraderBuysKind(
                new TraderKindDef { defName = "CMR_TestTraderKind" },
                new ThingDef { defName = "CMR_TestSellable" }
            )
        );

    [Test]
    public static void MissingTraderKindBuysNothing() =>
        Expect.IsFalse(
            ManagerJob_Trading.TraderBuysKind(null, new ThingDef { defName = "CMR_TestSellable2" })
        );

    // ---- DistributeAcrossCategoryMembers: highest-value-first (sell) / cheapest-first (buy) ----

    [Test]
    public static void SellingDistributesFromHighestValueMemberFirst()
    {
        var cheap = new ThingDef { defName = "CMR_TestTradeCheap" };
        var expensive = new ThingDef { defName = "CMR_TestTradeExpensive" };

        var result = ManagerJob_Trading.DistributeAcrossCategoryMembers(
            [(cheap, 100, 2f), (expensive, 100, 10f)],
            150,
            highestValueFirst: true
        );

        Expect.AreEqual(2, result.Count);
        Expect.AreEqual(expensive.defName, result[0].Def.defName);
        Expect.AreEqual(100, result[0].Count);
        Expect.AreEqual(cheap.defName, result[1].Def.defName);
        Expect.AreEqual(50, result[1].Count);
    }

    [Test]
    public static void BuyingDistributesFromCheapestMemberFirst()
    {
        var cheap = new ThingDef { defName = "CMR_TestTradeCheap2" };
        var expensive = new ThingDef { defName = "CMR_TestTradeExpensive2" };

        var result = ManagerJob_Trading.DistributeAcrossCategoryMembers(
            [(expensive, 100, 10f), (cheap, 100, 2f)],
            150,
            highestValueFirst: false
        );

        Expect.AreEqual(2, result.Count);
        Expect.AreEqual(cheap.defName, result[0].Def.defName);
        Expect.AreEqual(100, result[0].Count);
        Expect.AreEqual(expensive.defName, result[1].Def.defName);
        Expect.AreEqual(50, result[1].Count);
    }

    [Test]
    public static void DistributionStopsOnceDesiredCountIsFullyMet()
    {
        var a = new ThingDef { defName = "CMR_TestTradeA" };
        var b = new ThingDef { defName = "CMR_TestTradeB" };

        var result = ManagerJob_Trading.DistributeAcrossCategoryMembers(
            [(a, 1000, 5f), (b, 1000, 1f)],
            50,
            highestValueFirst: true
        );

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual(a.defName, result[0].Def.defName);
        Expect.AreEqual(50, result[0].Count);
    }

    [Test]
    public static void MembersWithNoAvailableStockAreSkipped()
    {
        var empty = new ThingDef { defName = "CMR_TestTradeEmpty" };
        var stocked = new ThingDef { defName = "CMR_TestTradeStocked" };

        var result = ManagerJob_Trading.DistributeAcrossCategoryMembers(
            [(empty, 0, 10f), (stocked, 20, 5f)],
            15,
            highestValueFirst: true
        );

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual(stocked.defName, result[0].Def.defName);
        Expect.AreEqual(15, result[0].Count);
    }

    // ---- ClaimUnits: a count spread over the things of a trade ----

    private static readonly ThingDef StackDef = new() { defName = "CMR_TestClaimedStack" };

    private static Thing Stack(int id, int count) =>
        new()
        {
            def = StackDef,
            thingIDNumber = id,
            stackCount = count,
        };

    [Test]
    public static void ClaimingNeverExceedsWhatEachThingHolds()
    {
        var first = Stack(1, 30);
        var second = Stack(2, 50);
        var claims = new Dictionary<Thing, int>();

        ManagerJob_Trading.ClaimUnits([first, second], claims, 200, PendingOrbitalDeals.None);

        Expect.AreEqual(30, claims[first]);
        Expect.AreEqual(50, claims[second]);
    }

    [Test]
    public static void ClaimingPicksTheSameThingsWhateverOrderTheyAreGivenIn()
    {
        var first = Stack(1, 30);
        var second = Stack(2, 50);
        var third = Stack(3, 40);
        var claims = new Dictionary<Thing, int>();

        ManagerJob_Trading.ClaimUnits([third, second, first], claims, 60, PendingOrbitalDeals.None);

        Expect.AreEqual(2, claims.Count);
        Expect.AreEqual(30, claims[first]);
        Expect.AreEqual(30, claims[second]);
    }

    [Test]
    public static void ClaimingOnlyTakesUnitsNotYetClaimed()
    {
        var first = Stack(1, 30);
        var second = Stack(2, 50);
        var claims = new Dictionary<Thing, int> { [first] = 20 };

        ManagerJob_Trading.ClaimUnits([first, second], claims, 15, PendingOrbitalDeals.None);

        Expect.AreEqual(30, claims[first]);
        Expect.AreEqual(5, claims[second]);
    }

    [Test]
    public static void ClaimingLeavesUnitsOwedToPendingDeals()
    {
        var first = Stack(1, 30);
        var second = Stack(2, 50);
        var third = Stack(3, 40);
        var claims = new Dictionary<Thing, int> { [second] = 10 };
        // A reservation can be larger than what's left of its stack.
        var pending = new PendingOrbitalDeals(
            new Dictionary<Thing, int> { [first] = 100, [second] = 20 },
            []
        );

        ManagerJob_Trading.ClaimUnits([first, second, third], claims, 200, pending);

        Expect.IsFalse(claims.ContainsKey(first));
        Expect.AreEqual(30, claims[second]);
        Expect.AreEqual(40, claims[third]);
    }

    // ---- OrderSpendableSilver: which silver vanilla pays with, in list order ----

    [Test]
    public static void SilverNobodyIsOwedIsPaidWithFirst()
    {
        var uncounted = Stack(1, 500);
        var owed = Stack(2, 100);
        var partlyOwed = Stack(3, 100);
        var free = Stack(4, 50);
        List<Thing> stacks = [uncounted, owed, partlyOwed, free];
        var pending = new PendingOrbitalDeals(
            new Dictionary<Thing, int> { [owed] = 100, [partlyOwed] = 60 },
            []
        );

        var spendable = JobDriver_Trading.OrderSpendableSilver(
            stacks,
            t => t != uncounted,
            pending
        );

        Expect.AreEqual(free, stacks[0]);
        Expect.AreEqual(partlyOwed, stacks[1]);
        Expect.AreEqual(90, spendable);
    }

    [Test]
    public static void OnlyOnePartlyOwedStackOfSilverIsSpendable()
    {
        // Paying past the first partly owed stack would empty it, owed units included.
        var first = Stack(1, 100);
        var second = Stack(2, 100);
        var third = Stack(3, 100);
        List<Thing> stacks = [first, second, third];
        var pending = new PendingOrbitalDeals(
            new Dictionary<Thing, int>
            {
                [first] = 80,
                [second] = 30,
                [third] = 50,
            },
            []
        );

        var spendable = JobDriver_Trading.OrderSpendableSilver(stacks, _ => true, pending);

        Expect.AreEqual(second, stacks[0]);
        Expect.AreEqual(70, spendable);
    }

    // ---- PruneSuppressed: suppression-set pruning given fake presence checks ----

    [Test]
    public static void PruneSuppressedRemovesEntriesNoLongerPresent()
    {
        HashSet<string> suppressed = ["stillHere", "goneNow"];
        ManagerJob_Trading.PruneSuppressed(suppressed, s => s == "stillHere");

        Expect.AreEqual(1, suppressed.Count);
        Expect.IsTrue(suppressed.Contains("stillHere"));
    }

    [Test]
    public static void PruneSuppressedKeepsEverythingWhenAllStillPresent()
    {
        HashSet<int> suppressed = [1, 2, 3];
        ManagerJob_Trading.PruneSuppressed(suppressed, _ => true);

        Expect.AreEqual(3, suppressed.Count);
    }

    [Test]
    public static void PruneSuppressedClearsEverythingWhenNothingStillPresent()
    {
        HashSet<int> suppressed = [1, 2, 3];
        ManagerJob_Trading.PruneSuppressed(suppressed, _ => false);

        Expect.IsEmpty(suppressed);
    }

    // ---- IsBelowImpairedThreshold ----

    [Test]
    public static void ConsciousnessAtTheThresholdIsNotImpaired() =>
        Expect.IsFalse(
            ManagerJob_Trading.IsBelowImpairedThreshold(
                ManagerJob_Trading.ImpairedConsciousnessThreshold
            )
        );

    [Test]
    public static void ConsciousnessJustBelowTheThresholdIsImpaired() =>
        Expect.IsTrue(ManagerJob_Trading.IsBelowImpairedThreshold(0.79f));

    [Test]
    public static void FullConsciousnessIsNotImpaired() =>
        Expect.IsFalse(ManagerJob_Trading.IsBelowImpairedThreshold(1f));

    [Test]
    public static void NoConsciousnessIsImpaired() =>
        Expect.IsTrue(ManagerJob_Trading.IsBelowImpairedThreshold(0f));

    // ---- IsAvailableToTrade ----

    [Test]
    public static void TravellingAndLeavingToilsAreNotAvailableToTrade()
    {
        using var travel = new LordToil_Travel(IntVec3.Zero);
        using var exit = new LordToil_ExitMap();
        using var exitAndEscort = new LordToil_ExitMapAndEscortCarriers();
        using var exitFighting = new LordToil_ExitMapTraderFighting();

        Expect.IsFalse(ManagerJob_Trading.IsAvailableToTrade(travel));
        Expect.IsFalse(ManagerJob_Trading.IsAvailableToTrade(exit));
        Expect.IsFalse(ManagerJob_Trading.IsAvailableToTrade(exitAndEscort));
        Expect.IsFalse(ManagerJob_Trading.IsAvailableToTrade(exitFighting));
    }

    [Test]
    public static void AnyOtherToilIsAvailableToTrade()
    {
        // Trading is not tied to one specific 'arrived' toil type.
        using var defend = new LordToil_DefendPoint();

        Expect.IsTrue(ManagerJob_Trading.IsAvailableToTrade(defend));
    }

    [Test]
    public static void TraderWithinTheArrivedRadiusOfItsDestinationHasArrived()
    {
        var destination = new IntVec3(50, 0, 50);

        Expect.IsTrue(ManagerJob_Trading.HasArrived(destination, destination));
        Expect.IsTrue(ManagerJob_Trading.HasArrived(new IntVec3(59, 0, 50), destination));
    }

    [Test]
    public static void TraderBeyondTheArrivedRadiusOfItsDestinationHasNotArrived() =>
        Expect.IsFalse(
            ManagerJob_Trading.HasArrived(new IntVec3(61, 0, 50), new IntVec3(50, 0, 50))
        );

    [Test]
    public static void TraderWithAnInvalidDestinationHasNotArrived() =>
        Expect.IsFalse(ManagerJob_Trading.HasArrived(IntVec3.Zero, IntVec3.Invalid));

    [Test]
    public static void LordWithNoToilIsAvailableToTrade() =>
        Expect.IsTrue(ManagerJob_Trading.IsAvailableToTrade(null));
}
