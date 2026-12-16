// UtilitiesFilterBySearchTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UtilitiesFilterBySearchTests
{
    private static readonly string[] Labels = ["Muffalo", "Megasloth", "Boomalope", "Alpaca"];

    [Test]
    public static void InactiveFilterKeepsEveryItemInOrder()
    {
        var filter = new QuickSearchFilter();

        var result = Utilities.FilterBySearch(Labels, filter, l => l).ToList();

        Expect.AreEqual(Labels.Length, result.Count);
        for (var i = 0; i < Labels.Length; i++)
        {
            Expect.AreEqual(Labels[i], result[i]);
        }
    }

    [Test]
    public static void ActiveFilterKeepsOnlyItemsWhoseLabelMatchesCaseInsensitively()
    {
        var filter = new QuickSearchFilter { Text = "AL" };

        var result = Utilities.FilterBySearch(Labels, filter, l => l).ToList();

        Expect.AreEqual(3, result.Count);
        Expect.AreEqual("Muffalo", result[0]);
        Expect.AreEqual("Boomalope", result[1]);
        Expect.AreEqual("Alpaca", result[2]);
    }

    [Test]
    public static void ActiveFilterMatchesAgainstTheGivenLabelNotTheItem()
    {
        var filter = new QuickSearchFilter { Text = "sloth" };

        var result = Utilities
            .FilterBySearch(Labels, filter, l => l == "Megasloth" ? "Big one" : "sloth")
            .ToList();

        Expect.AreEqual(3, result.Count);
        Expect.IsFalse(result.Contains("Megasloth"));
    }

    [Test]
    public static void ActiveFilterWithNoMatchesYieldsNothing()
    {
        var filter = new QuickSearchFilter { Text = "thrumbo" };

        Expect.IsFalse(Utilities.FilterBySearch(Labels, filter, l => l).Any());
    }
}
