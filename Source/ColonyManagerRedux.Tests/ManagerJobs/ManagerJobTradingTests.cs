// ManagerJobTradingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using RimTestRedux;

namespace ColonyManagerRedux.Tests;

[TestSuite]
internal static class ManagerJobTradingTests
{
    // ---- ComputeDesiredSignedCount: sell-over/buy-under semantics ----

    [Test]
    public static void NoThresholdsMeansNoTrade() =>
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(500, null, null)).Is.EqualTo(0);

    [Test]
    public static void StockWithinBothThresholdsHolds() =>
        // Between buy-under and sell-over: neither buying nor selling is warranted.
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(300, 500, 200)).Is.EqualTo(0);

    [Test]
    public static void StockAtSellOverExactlyDoesNotSell() =>
        // "Sell over 500" sells the surplus *down to* 500 - being exactly at 500 has no surplus.
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(500, 500, null)).Is.EqualTo(0);

    [Test]
    public static void StockAboveSellOverSellsTheSurplus() =>
        // "Sell over 500" with 620 in stock sells the 120 surplus, down to 500 - positive means sell.
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(620, 500, null)).Is.EqualTo(120);

    [Test]
    public static void StockAtBuyUnderExactlyDoesNotBuy() =>
        // "Buy under 200" buys up *to* 200 - being exactly at 200 needs nothing more.
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(200, null, 200)).Is.EqualTo(0);

    [Test]
    public static void StockBelowBuyUnderBuysTheShortfall() =>
        // "Buy under 200" with 50 in stock buys 150 to reach 200 - negative means buy.
        Assert.That(ManagerJob_Trading.ComputeDesiredSignedCount(50, null, 200)).Is.EqualTo(-150);

    // ---- CapBuyQuantitiesBySilver: reserve-silver capping in priority order ----

    [Test]
    public static void SingleBuyRequestIsCappedByAvailableSilver()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(100, 10f)], 550);
        Assert.That(result[0]).Is.EqualTo(55);
    }

    [Test]
    public static void BuyRequestNotCappedWhenAffordable()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f)], 1000);
        Assert.That(result[0]).Is.EqualTo(10);
    }

    [Test]
    public static void EarlierPriorityRequestsAreFullySatisfiedBeforeLaterOnesGetAnything()
    {
        // Regression guard: without priority-ordered spending, the first item processed could
        // eat the entire budget and starve the rest, or the budget could get split evenly
        // instead of respecting entry order.
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f), (10, 10f)], 120);
        Assert.That(result[0]).Is.EqualTo(10);
        Assert.That(result[1]).Is.EqualTo(2);
    }

    [Test]
    public static void LaterRequestGetsNothingWhenEarlierOnesExhaustTheBudget()
    {
        var result = ManagerJob_Trading.CapBuyQuantitiesBySilver([(50, 10f), (5, 10f)], 100);
        Assert.That(result[0]).Is.EqualTo(10);
        Assert.That(result[1]).Is.EqualTo(0);
    }

    [Test]
    public static void ZeroOrNegativeDesiredCountRequestsNothing() =>
        Assert.That(ManagerJob_Trading.CapBuyQuantitiesBySilver([(0, 10f)], 1000)[0]).Is.EqualTo(0);

    [Test]
    public static void NoAvailableSilverBuysNothing() =>
        Assert.That(ManagerJob_Trading.CapBuyQuantitiesBySilver([(10, 10f)], 0)[0]).Is.EqualTo(0);

    // ---- CapSellQuantitiesByTraderFunds: trader can only pay what it holds ----

    [Test]
    public static void SalesAreCappedByTraderSilver()
    {
        // 17 silver can't pay for a 2977-silver haul of 100-value goods.
        var result = ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 17f, 0f);
        Assert.That(result[0]).Is.EqualTo(0);
    }

    [Test]
    public static void SalesAreCappedToWhatTraderSilverCanPayFor() =>
        Assert
            .That(ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 350f, 0f)[0])
            .Is.EqualTo(3);

    [Test]
    public static void SilverWeSpendOnPurchasesFundsSales() =>
        Assert
            .That(ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(30, 100f)], 0f, 500f)[0])
            .Is.EqualTo(5);

    [Test]
    public static void EarlierSalesGetTraderSilverFirst()
    {
        var result = ManagerJob_Trading.CapSellQuantitiesByTraderFunds(
            [(2, 100f), (10, 100f)],
            350f,
            0f
        );
        Assert.That(result[0]).Is.EqualTo(2);
        Assert.That(result[1]).Is.EqualTo(1);
    }

    [Test]
    public static void ZeroValueSalesNeedNoTraderSilver() =>
        Assert
            .That(ManagerJob_Trading.CapSellQuantitiesByTraderFunds([(5, 0f)], 0f, 0f)[0])
            .Is.EqualTo(5);

    // ---- TraderBuysKind: traders only buy what they stock ----

    [Test]
    public static void TraderWithNoStockGeneratorsBuysNothing() =>
        Assert
            .That(
                ManagerJob_Trading.TraderBuysKind(
                    new TraderKindDef { defName = "CMR_TestTraderKind" },
                    new ThingDef { defName = "CMR_TestSellable" }
                )
            )
            .Is.False();

    [Test]
    public static void MissingTraderKindBuysNothing() =>
        Assert
            .That(
                ManagerJob_Trading.TraderBuysKind(
                    null,
                    new ThingDef { defName = "CMR_TestSellable2" }
                )
            )
            .Is.False();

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

        Assert.ThatCollection(result).Has.Count(2);
        Assert.That(result[0].Def.defName).Is.EqualTo(expensive.defName);
        Assert.That(result[0].Count).Is.EqualTo(100);
        Assert.That(result[1].Def.defName).Is.EqualTo(cheap.defName);
        Assert.That(result[1].Count).Is.EqualTo(50);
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

        Assert.ThatCollection(result).Has.Count(2);
        Assert.That(result[0].Def.defName).Is.EqualTo(cheap.defName);
        Assert.That(result[0].Count).Is.EqualTo(100);
        Assert.That(result[1].Def.defName).Is.EqualTo(expensive.defName);
        Assert.That(result[1].Count).Is.EqualTo(50);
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

        Assert.ThatCollection(result).Has.Count(1);
        Assert.That(result[0].Def.defName).Is.EqualTo(a.defName);
        Assert.That(result[0].Count).Is.EqualTo(50);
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

        Assert.ThatCollection(result).Has.Count(1);
        Assert.That(result[0].Def.defName).Is.EqualTo(stocked.defName);
        Assert.That(result[0].Count).Is.EqualTo(15);
    }

    // ---- PruneSuppressed: suppression-set pruning given fake presence checks ----

    [Test]
    public static void PruneSuppressedRemovesEntriesNoLongerPresent()
    {
        HashSet<string> suppressed = ["stillHere", "goneNow"];
        ManagerJob_Trading.PruneSuppressed(suppressed, s => s == "stillHere");

        Assert.ThatCollection(suppressed).Has.Count(1);
        Assert.ThatCollection(suppressed).Does.Contain("stillHere");
    }

    [Test]
    public static void PruneSuppressedKeepsEverythingWhenAllStillPresent()
    {
        HashSet<int> suppressed = [1, 2, 3];
        ManagerJob_Trading.PruneSuppressed(suppressed, _ => true);

        Assert.ThatCollection(suppressed).Has.Count(3);
    }

    [Test]
    public static void PruneSuppressedClearsEverythingWhenNothingStillPresent()
    {
        HashSet<int> suppressed = [1, 2, 3];
        ManagerJob_Trading.PruneSuppressed(suppressed, _ => false);

        Assert.ThatCollection(suppressed).Is.Empty();
    }
}
