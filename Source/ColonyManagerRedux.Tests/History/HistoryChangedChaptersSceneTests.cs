// HistoryChangedChaptersSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading a job whose history was saved while its def listed other chapters, or the same ones in
/// another order. Values are recorded by position in the def's list.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class HistoryChangedChaptersSceneTests
{
    private static CompManagerJobHistory CompOf(ManagerJob job) =>
        job.CompOfType<CompManagerJobHistory>()!;

    /// <summary>The value recorded for a def before saving.</summary>
    private static int ValueOf(List<ManagerJobHistoryChapterDef> defs, int index) =>
        index < 0 || index >= defs.Count ? 0 : index + 1;

    /// <summary>
    /// Records values in a job's history, saves it with its chapters changed by
    /// <paramref name="changeSaved"/> and loads it. The chapters then have to be the def's, with
    /// the values recorded for them, or zeros for those that weren't saved.
    /// </summary>
    private static ManagerJob ExpectChaptersFollowTheDef(
        ManagerScene scene,
        Action<List<History.Chapter>> changeSaved
    )
    {
        var job = scene.AddMiningJob();
        var chapters = CompOf(job).History._chapters;
        var defs = CompOf(job).Props.chapters;
        Expect.AreEqual(3, defs.Count, "The Mining job's chapters");
        for (var i = 0; i < chapters.Count; i++)
        {
            chapters[i].Add(ValueOf(defs, i), ValueOf(defs, i) * 100, 0);
            chapters[i].Add(ValueOf(defs, i), ValueOf(defs, i) * 100, 0);
        }
        changeSaved(chapters);
        var savedDefs = chapters.Select(c => c.def).ToHashSet();

        List<ManagerJob> loaded = [];
        RemovedMod.ExpectNoProblems(() =>
            loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])
        );
        var history = CompOf(loaded.Single()).History;

        Expect.AreEqual(Names(defs), Names(history._chapters.Select(c => c.def)));
        Expect.AreEqual(Names(defs), Names(history._chaptersShown.Select(c => c.def)));
        for (var i = 0; i < defs.Count; i++)
        {
            var value = savedDefs.Contains(defs[i]) ? ValueOf(defs, i) : 0;
            foreach (var period in History.Periods)
            {
                Expect.AreEqual(
                    (value, value * 100),
                    history._chapters[i].Last(period),
                    $"{defs[i].defName}, {period}"
                );
                Expect.AreEqual(
                    3,
                    history._chapters[i].ValuesFor(period).Length,
                    $"Entries of {defs[i].defName}, {period}"
                );
            }
        }

        history.Update(0, [10, 20, 30], [11, 21, 31]);
        history.UpdateMax(1000, 2000, 3000);
        for (var i = 0; i < defs.Count; i++)
        {
            Expect.AreEqual(
                ((i + 1) * 10, ((i + 1) * 10) + 1),
                history._chapters[i].Last(Period.Day)
            );
            Expect.AreEqual((i + 1) * 1000, history._chapters[i].TrueMax);
        }
        return loaded.Single();
    }

    /// <summary>
    /// Saves a job with values 1, 2 and 3 in its chapters, damages the saved XML and loads it. The
    /// job has to load, with the def's chapters and the <paramref name="expected"/> values, and be
    /// able to record new ones.
    /// </summary>
    private static void ExpectJobSurvivesADamagedHistory(
        string damagedElement,
        string replacement,
        params int[] expected
    )
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var defs = CompOf(job).Props.chapters;
        for (var i = 0; i < defs.Count; i++)
        {
            CompOf(job).History._chapters[i].Add(i + 1, 0, 0);
        }
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );
        var element = new Regex(
            $"<{damagedElement}>.*?</{damagedElement}>",
            RegexOptions.Singleline
        );
        Expect.IsTrue(element.IsMatch(xml), $"{damagedElement} was saved");

        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(
            element.Replace(xml, replacement, 1),
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded)
        );

        Expect.IsNotNull(loaded.Jobs.Single(), "The job loaded");
        var history = CompOf(loaded.Jobs.Single()).History;
        Expect.IsNotNull(history, "The loaded job's history");
        Expect.AreEqual(Names(defs), Names(history._chapters.Select(c => c.def)));
        Expect.AreEqual(Names(defs), Names(history._chaptersShown.Select(c => c.def)));
        Expect.AreEqual(
            string.Join(", ", expected),
            string.Join(", ", history._chapters.Select(c => c.Last(Period.Day).count))
        );

        history.Update(0, [10, 20, 30], [0, 0, 0]);
        Expect.AreEqual(
            "10, 20, 30",
            string.Join(", ", history._chapters.Select(c => c.Last(Period.Day).count))
        );
    }

    // Scribe loads an entry it can't read as null, and an exception while the job itself loads
    // makes it drop the job.
    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void AChapterThatFailsToLoadStartsEmptyAndTheJobIsKept() =>
        ExpectJobSurvivesADamagedHistory("day", "<day>damaged</day>", 0, 2, 3);

    [Test]
    public static void AHistoryWithoutSavedChaptersStartsEmptyAndTheJobIsKept() =>
        ExpectJobSurvivesADamagedHistory("chapters", "", 0, 0, 0);

    // The save of a job whose def had no history comp yet.
    [Test]
    public static void AJobSavedWithoutAHistoryStartsAnEmptyOne() =>
        ExpectJobSurvivesADamagedHistory("history", "", 0, 0, 0);

    [Test]
    public static void AJobWhoseHistoryWasSavedAsNullStartsAnEmptyOne() =>
        ExpectJobSurvivesADamagedHistory("history", "<history IsNull=\"True\" />", 0, 0, 0);

    // An abstract class can't be instantiated, which Scribe logs and loads as null.
    [Test]
    [ErrorsAllowed("SaveableFromNode exception")]
    public static void AHistoryThatFailsToLoadStartsEmptyAndTheJobIsKept() =>
        ExpectJobSurvivesADamagedHistory(
            "history",
            "<history Class=\"ColonyManagerRedux.HistoryLabel\" />",
            0,
            0,
            0
        );

    [Test]
    public static void AChapterAddedToAFullHistoryStaysAlignedWithTheOthers()
    {
        using var scene = new ManagerScene();
        var job = scene.AddMiningJob();
        var defs = CompOf(job).Props.chapters;
        var saved = CompOf(job).History._chapters;
        foreach (var chapter in saved)
        {
            for (var i = 0; i < History.EntriesPerInterval + 5; i++)
            {
                chapter.Add(7, 0, 0);
            }
        }
        saved.RemoveAt(1);

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]).Single();
        var history = CompOf(loaded).History;
        history.Update(0, [1, 2, 3], [0, 0, 0]);

        Expect.AreEqual(Names(defs), Names(history._chapters.Select(c => c.def)));
        for (var i = 0; i < defs.Count; i++)
        {
            var values = history._chapters[i].ValuesFor(Period.Day);
            Expect.AreEqual(History.EntriesPerInterval, values.Length);
            Expect.AreEqual(i + 1, values[^1]);
            Expect.AreEqual(i == 1 ? 0 : 7, values[^2]);
        }
    }

    private static string Names(IEnumerable<ManagerJobHistoryChapterDef?> defs) =>
        string.Join(", ", defs.Select(d => d?.defName ?? "null"));

    [Test]
    public static void AChapterAddedFirstStartsEmpty()
    {
        using var scene = new ManagerScene();
        _ = ExpectChaptersFollowTheDef(scene, saved => saved.RemoveAt(0));
    }

    [Test]
    public static void AChapterAddedInTheMiddleStartsEmpty()
    {
        using var scene = new ManagerScene();
        _ = ExpectChaptersFollowTheDef(scene, saved => saved.RemoveAt(1));
    }

    [Test]
    public static void AChapterAddedLastStartsEmpty()
    {
        using var scene = new ManagerScene();
        _ = ExpectChaptersFollowTheDef(scene, saved => saved.RemoveAt(2));
    }

    [Test]
    public static void SwappedChaptersKeepTheirOwnValues()
    {
        using var scene = new ManagerScene();
        _ = ExpectChaptersFollowTheDef(scene, saved => (saved[0], saved[2]) = (saved[2], saved[0]));
    }

    [Test]
    public static void AChapterTheDefNoLongerListsIsDropped()
    {
        using var scene = new ManagerScene();
        _ = ExpectChaptersFollowTheDef(
            scene,
            saved =>
                saved.Insert(
                    0,
                    new History([ManagerJobHistoryChapterDefOf.CM_HistoryBatteries])._chapters[0]
                )
        );
    }

    [Test]
    public static IEnumerator TheGraphDrawsWithAnAddedChapter()
    {
        using var scene = new ManagerScene();
        var loaded = ExpectChaptersFollowTheDef(scene, saved => saved.RemoveAt(0));

        yield return UiSmoke.Draw(
            rect => CompOf(loaded).History.DrawPlot(rect),
            "the graph of a job with an added chapter"
        );
    }
}
