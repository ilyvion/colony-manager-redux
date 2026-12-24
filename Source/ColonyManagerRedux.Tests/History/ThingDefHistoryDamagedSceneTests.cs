// ThingDefHistoryDamagedSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading Power and Trading jobs whose history per building or item is missing from the save, or
/// can't be read.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ThingDefHistoryDamagedSceneTests
{
    private const string PowerHistory = "tradingHistory";
    private const string TradingHistory = "tradeVolumeHistory";

    private static string Names(IEnumerable<ThingDef> defs) =>
        string.Join(", ", defs.Select(d => d.defName).OrderBy(n => n, StringComparer.Ordinal));

    /// <summary>
    /// The history has to have a chapter for each of <paramref name="defs"/>, all as long as each
    /// other, before and after <paramref name="record"/> records new values.
    /// </summary>
    private static void ExpectWorkingHistory(
        History? history,
        IEnumerable<ThingDef> defs,
        Func<Coroutine> record
    )
    {
        Expect.IsNotNull(history, "The loaded job's history");
        Expect.IsNotNull(history!._chapters, "The loaded history's chapters");
        Expect.IsFalse(history._chapters.Any(c => c == null), "A chapter is null");
        Expect.AreEqual(
            Names(defs),
            Names(history._chapters.Select(c => c.ThingDefCount.thingDef))
        );
        Expect.AreEqual(history._chapters.Count, history._chaptersShown.Count);

        var entries = history._chapters[0].ValuesFor(Period.Day).Length;
        ManagerScene.RunToCompletion(record());
        Expect.IsTrue(
            history._chapters.All(c => c.ValuesFor(Period.Day).Length == entries + 1),
            "Every chapter recorded a value"
        );
    }

    private static ManagerJob SaveDamageAndLoad(
        Manager manager,
        ManagerJob job,
        string damaged,
        string replacement
    )
    {
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                manager,
                new ScribeRoundTrip.JobListHarness(manager, [job])
            )
        );
        var pattern = new Regex(damaged, RegexOptions.Singleline);
        Expect.IsTrue(pattern.IsMatch(xml), $"{damaged} was saved");

        var loaded = new ScribeRoundTrip.JobListHarness(manager);
        ScribeRoundTrip.Load(
            pattern.Replace(xml, replacement, 1),
            new ScribeRoundTrip.ManagerHarness(manager, loaded)
        );
        Expect.IsNotNull(loaded.Jobs.Single(), "The job loaded");
        return loaded.Jobs.Single();
    }

    private static void ExpectPowerJobSurvives(string damaged, string replacement)
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");

        var loaded = (ManagerJob_Power)SaveDamageAndLoad(scene.Manager, job, damaged, replacement);

        ExpectWorkingPowerHistory(loaded);
    }

    private static void ExpectWorkingPowerHistory(ManagerJob_Power job)
    {
        ExpectWorkingHistory(
            job.tradingHistory,
            ManagerJob_Power.TraderDefs,
            () => new ManagerJob_Power.HistoryWorker().HistoryUpdateCoroutine(job, 0)
        );
        Expect.AreEqual("W", job.tradingHistory.YAxisSuffix);
        Expect.IsFalse(job.tradingHistory.DrawOptions);
        Expect.IsFalse(job.tradingHistory.DrawInlineLegend);
        Expect.IsFalse(job.tradingHistory.DrawTargetLine);
    }

    private static void ExpectTradingJobSurvives(string damaged, string replacement)
    {
        using var scene = new TradeScene();
        ThingDef[] defs = [ThingDefOf.Steel, ThingDefOf.WoodLog];
        foreach (var def in defs)
        {
            _ = scene.WantToSell(def, 50);
        }
        scene.Job.tradeVolumeHistory.UpdateThingDefs([.. defs], removalsExpected: true);

        var loaded = (ManagerJob_Trading)SaveDamageAndLoad(
            scene.Scene.Manager,
            scene.Job,
            damaged,
            replacement
        );

        ExpectWorkingHistory(
            loaded.tradeVolumeHistory,
            defs,
            () => new ManagerJob_Trading.HistoryWorker().HistoryUpdateCoroutine(loaded, 0)
        );
        Expect.IsFalse(loaded.tradeVolumeHistory.DrawInlineLegend);
        Expect.IsFalse(loaded.tradeVolumeHistory.AllowTogglingLegend);
        Expect.IsFalse(loaded.tradeVolumeHistory.DrawTargetLine);
    }

    private static string Element(string name) => $"<{name}>.*?</{name}>";

    /// <summary>The first <paramref name="name"/> element inside <paramref name="history"/>.</summary>
    private static string ElementIn(string history, string name) =>
        $"(?<=<{history}>.*?){Element(name)}";

    [Test]
    public static void APowerJobWithoutASavedHistoryStartsAnEmptyOne() =>
        ExpectPowerJobSurvives(Element(PowerHistory), "");

    [Test]
    public static void ATradingJobWithoutASavedHistoryStartsAnEmptyOne() =>
        ExpectTradingJobSurvives(Element(TradingHistory), "");

    // An abstract class can't be instantiated, which Scribe logs and loads as null.
    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void APowerJobWhoseHistoryFailsToLoadStartsAnEmptyOne() =>
        ExpectPowerJobSurvives(
            Element(PowerHistory),
            $"<{PowerHistory} Class=\"ColonyManagerRedux.HistoryLabel\" />"
        );

    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void ATradingJobWhoseHistoryFailsToLoadStartsAnEmptyOne() =>
        ExpectTradingJobSurvives(
            Element(TradingHistory),
            $"<{TradingHistory} Class=\"ColonyManagerRedux.HistoryLabel\" />"
        );

    [Test]
    public static void APowerJobWhoseHistoryHasNoSavedChaptersGetsThemBack() =>
        ExpectPowerJobSurvives(ElementIn(PowerHistory, "chapters"), "");

    [Test]
    public static void ATradingJobWhoseHistoryHasNoSavedChaptersGetsThemBack() =>
        ExpectTradingJobSurvives(ElementIn(TradingHistory, "chapters"), "");

    // Scribe loads a list entry that it can't read as null.
    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void APowerJobGetsBackAChapterThatFailsToLoad() =>
        ExpectPowerJobSurvives(ElementIn(PowerHistory, "day"), "<day>damaged</day>");

    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void ATradingJobGetsBackAChapterThatFailsToLoad() =>
        ExpectTradingJobSurvives(ElementIn(TradingHistory, "day"), "<day>damaged</day>");

    // Copies, templates and exports leave the history out.
    [Test]
    public static void ACopiedPowerJobStartsAnEmptyHistory()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");

        var loaded = ScribeRoundTrip.RoundTripJobsAsTemplate(scene.Manager, [job]).Single();

        ExpectWorkingPowerHistory((ManagerJob_Power)loaded);
    }
}
