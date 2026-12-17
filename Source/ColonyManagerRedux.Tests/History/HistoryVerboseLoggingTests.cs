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
        var log = LogCapture.Run(
            true,
            Prefs.DevMode,
            () =>
                _ = new History([
                    new DirectHistoryLabel("HistoryA"),
                    new DirectHistoryLabel("HistoryB"),
                ])
        );

        LogCapture.ExpectTracedAsVerbose(log, ["History created: HistoryA, HistoryB"]);
    }

    [Test]
    public static void HistoryCreationIsNotLoggedWithVerboseLoggingOff()
    {
        var log = LogCapture.Run(
            false,
            Prefs.DevMode,
            () => _ = new History([new DirectHistoryLabel("HistoryA")])
        );

        LogCapture.ExpectNotTraced(log, ["HistoryA"]);
    }

    [Test]
    public static void ChapterScribingIsLoggedForSavingAndLoading()
    {
        var chapter = new History.Chapter(new DirectHistoryLabel("Chapter"), 10, Color.white);
        chapter.Add(5, 0, 0);
        var loaded = new History.Chapter();

        var log = LogCapture.Run(true, Prefs.DevMode, () => ScribeRoundTrip.Run(chapter, loaded));

        var expectedCount = chapter.counts[(int)Period.Day].Size;
        LogCapture.ExpectTracedAsVerbose(
            log,
            [
                $"{LoadSaveMode.Saving} for history chapter Chapter, day count: {expectedCount}",
                $"{LoadSaveMode.LoadingVars} for history chapter Chapter, day count: {expectedCount}",
            ]
        );
    }

    [Test]
    public static void ChapterScribingIsNotLoggedWithVerboseLoggingOff()
    {
        var chapter = new History.Chapter(new DirectHistoryLabel("Chapter"), 10, Color.white);

        var log = LogCapture.Run(
            false,
            Prefs.DevMode,
            () => ScribeRoundTrip.Run(chapter, new History.Chapter())
        );

        LogCapture.ExpectNotTraced(log, ["history chapter Chapter"]);
    }
}
