// HistoryVerboseLoggingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The verbose log traces of <see cref="History"/> construction and chapter scribing.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class HistoryVerboseLoggingTests
{
    [Test]
    public static void HistoryCreationIsLoggedWithSeparatedLabels()
    {
        var a = VerboseLog.NewMarker("HistoryA");
        var b = VerboseLog.NewMarker("HistoryB");

        VerboseLog.With(
            true,
            () => _ = new History([new DirectHistoryLabel(a), new DirectHistoryLabel(b)])
        );

        Expect.IsTrue(VerboseLog.Contains($"History created: {a}, {b}"));
    }

    [Test]
    public static void HistoryCreationIsNotLoggedWithVerboseLoggingOff()
    {
        var a = VerboseLog.NewMarker("HistoryA");

        VerboseLog.With(false, () => _ = new History([new DirectHistoryLabel(a)]));

        Expect.IsFalse(VerboseLog.Contains(a));
    }

    [Test]
    public static void ChapterScribingIsLoggedForSavingAndLoading()
    {
        var marker = VerboseLog.NewMarker("Chapter");
        var chapter = new History.Chapter(new DirectHistoryLabel(marker), 10, Color.white);
        chapter.Add(5, 0, 0);
        var loaded = new History.Chapter();

        VerboseLog.With(true, () => ScribeRoundTrip.Run(chapter, loaded));

        var expectedCount = chapter.counts[(int)Period.Day].Size;
        Expect.IsTrue(
            VerboseLog.Contains(
                $"{LoadSaveMode.Saving} for history chapter {marker}, day count: {expectedCount}"
            )
        );
        Expect.IsTrue(
            VerboseLog.Contains(
                $"{LoadSaveMode.LoadingVars} for history chapter {marker}, day count: {expectedCount}"
            )
        );
    }

    [Test]
    public static void ChapterScribingIsNotLoggedWithVerboseLoggingOff()
    {
        var marker = VerboseLog.NewMarker("Chapter");
        var chapter = new History.Chapter(new DirectHistoryLabel(marker), 10, Color.white);

        VerboseLog.With(false, () => ScribeRoundTrip.Run(chapter, new History.Chapter()));

        Expect.IsFalse(VerboseLog.Contains(marker));
    }
}
