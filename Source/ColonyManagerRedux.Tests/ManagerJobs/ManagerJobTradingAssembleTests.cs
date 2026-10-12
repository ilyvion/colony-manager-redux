// ManagerJobTradingAssembleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerJobTradingAssembleTests
{
    private static readonly List<(string Def, int Count)> Sells = [("steel", 10), ("gold", 2)];
    private static readonly List<(string Def, int Desired, float UnitValue)> Buys =
    [
        ("cloth", 5, 1.5f),
    ];

    private static List<(string Def, int SignedCount)> Assemble(
        List<(string Def, int Count)> sells,
        List<(string Def, int Desired, float UnitValue)> buys,
        int silver,
        bool silverTrader,
        int traderSilver
    ) => ManagerJob_Trading.AssembleTrade(sells, buys, silver, silverTrader, traderSilver);

    [Test]
    public static void SellsComeFirstThenNegatedBuys()
    {
        var result = Assemble(Sells, Buys, 100, true, 100);

        Expect.AreEqual(3, result.Count);
        Expect.AreEqual(("steel", 10), result[0]);
        Expect.AreEqual(("gold", 2), result[1]);
        Expect.AreEqual(("cloth", -5), result[2]);
    }

    [Test]
    public static void NoSilverKeepsBuysThatSellsCanPayFor() =>
        Expect.AreEqual(3, Assemble(Sells, Buys, 0, false, 0).Count);

    [Test]
    public static void NoSilverAndNothingToSellDropsBuys() =>
        Expect.IsEmpty(Assemble([], Buys, 0, true, 100));

    [Test]
    public static void SilverTraderWithoutSilverAndNothingToBuyDropsSells() =>
        Expect.IsEmpty(Assemble(Sells, [], 100, true, 0));

    [Test]
    public static void SilverTraderWithoutSilverStillSellsWhenWeAlsoBuy()
    {
        var result = Assemble(Sells, Buys, 100, true, 0);

        Expect.AreEqual(3, result.Count);
    }

    [Test]
    public static void NeitherSideHavingSilverStillLetsTheGoodsBeSwapped() =>
        Expect.AreEqual(3, Assemble(Sells, Buys, 0, true, 0).Count);

    [Test]
    public static void NonSilverCurrencyTraderAlwaysAllowsSells() =>
        Expect.AreEqual(2, Assemble(Sells, [], 0, false, 0).Count);

    [Test]
    public static void EmptyPlansGiveEmptyResult() =>
        Expect.IsEmpty(Assemble([], [], 100, false, 100));
}
