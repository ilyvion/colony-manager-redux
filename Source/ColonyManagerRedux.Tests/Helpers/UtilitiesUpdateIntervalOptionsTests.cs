// UtilitiesUpdateIntervalOptionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UtilitiesUpdateIntervalOptionsTests
{
    private static Settings Live => ColonyManagerReduxMod.Settings;

    private static void SetCustomIntervals(StateRestorer restorer, List<int> ticks) =>
        restorer.Set(
            () => Live.CustomUpdateIntervalTickList,
            v => Live.CustomUpdateIntervalTickList = v,
            ticks
        );

    private static int[] OptionTicks() => [.. Utilities.UpdateIntervalOptions.Select(i => i.Ticks)];

    private static int[] Expected(params int[] customTicks) =>
        [.. UpdateInterval.BuiltInTicks.Concat(customTicks).OrderBy(t => t)];

    [Test]
    public static void RepeatedReadsWithCustomIntervalsReturnTheSameOptions()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);

        var first = Utilities.UpdateIntervalOptions;
        var second = Utilities.UpdateIntervalOptions;

        Expect.IsTrue(
            ReferenceEquals(first, second),
            "The update interval options were built again although the custom intervals didn't change."
        );
    }

    [Test]
    public static void OptionsCannotBeChangedThroughTheReturnedCollection()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);

        var options = Utilities.UpdateIntervalOptions;

        Expect.IsTrue(
            options is ICollection<UpdateInterval> { IsReadOnly: true },
            "The update interval options can be changed by whoever reads them."
        );
    }

    [Test]
    public static void OptionsIncludeACustomIntervalAddedToTheList()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);
        _ = Utilities.UpdateIntervalOptions;

        Expect.AreEqual(
            Settings.AddCustomUpdateIntervalResult.Added,
            Live.TryAddCustomUpdateInterval(8888)
        );

        Expect.That(() => OptionTicks().SequenceEqual(Expected(7777, 8888)));
    }

    [Test]
    public static void OptionsDropACustomIntervalRemovedFromTheList()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777, 8888]);
        _ = Utilities.UpdateIntervalOptions;

        Live.CustomUpdateIntervalTickList.RemoveAt(0);

        Expect.That(() => OptionTicks().SequenceEqual(Expected(8888)));
    }

    [Test]
    public static void OptionsDropTheLastCustomIntervalRemovedFromTheList()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);
        _ = Utilities.UpdateIntervalOptions;

        Live.CustomUpdateIntervalTickList.RemoveAt(0);

        Expect.That(() => OptionTicks().SequenceEqual(Expected()));
    }

    [Test]
    public static void OptionsFollowAReplacedListOfTheSameLength()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);
        _ = Utilities.UpdateIntervalOptions;

        Live.CustomUpdateIntervalTickList = [8888];

        Expect.That(() => OptionTicks().SequenceEqual(Expected(8888)));
    }

    [Test]
    public static void OptionsFollowAnIntervalChangedInPlace()
    {
        using var restorer = new StateRestorer();
        SetCustomIntervals(restorer, [7777]);
        _ = Utilities.UpdateIntervalOptions;

        Live.CustomUpdateIntervalTickList[0] = 8888;

        Expect.That(() => OptionTicks().SequenceEqual(Expected(8888)));
    }
}
