// HistoryMissingChapterDefSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading a job whose history has a chapter that a mod added to the job's def, after the mod was
/// removed.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class HistoryMissingChapterDefSceneTests
{
    private static History HistoryOf(ManagerJob job) =>
        job.CompOfType<CompManagerJobHistory>()!.History;

    /// <summary>
    /// Records a value of its own in each chapter: the job's own count up from 1, and the removed
    /// mod's, which comes first, gets 0.
    /// </summary>
    private static ManagerJob_Mining JobWithARemovedModsChapter(ManagerScene scene)
    {
        var job = scene.AddMiningJob();
        var history = HistoryOf(job);
        var def = new ManagerJobHistoryChapterDef
        {
            defName = RemovedMod.DefName,
            historyLabel = new DirectHistoryLabel("Removed"),
        };
        history._chapters.Insert(
            0,
            new History.Chapter(
                new ManagerJobHistoryChapterDefLabel(def),
                History.EntriesPerInterval,
                Color.red
            )
            {
                def = def,
            }
        );
        for (var i = 0; i < history.ChapterCount; i++)
        {
            history._chapters[i].Add(i, 0, 0);
        }
        return job;
    }

    private static ManagerJob SaveAndLoad(ManagerScene scene, ManagerJob job)
    {
        List<ManagerJob> loaded = [];
        RemovedMod.ExpectNoProblems(() =>
            loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])
        );
        return loaded.Single();
    }

    [Test]
    public static void TheOtherChaptersKeepTheirValuesAndGetTheRightNewOnes()
    {
        using var scene = new ManagerScene();
        var job = JobWithARemovedModsChapter(scene);

        var loaded = SaveAndLoad(scene, job);
        var history = HistoryOf(loaded);
        var defs = loaded.CompOfType<CompManagerJobHistory>()!.Props.chapters;

        Expect.That(() => history._chapters.Select(c => c.def).SequenceEqual(defs));
        var expected = Enumerable.Range(1, defs.Count).ToArray();
        Expect.That(() =>
            history._chapters.Select(c => c.Last(Period.Day).count).SequenceEqual(expected)
        );

        int[] updated = [.. expected.Select(c => c * 10)];
        history.Update(0, updated, updated);
        Expect.That(() =>
            history._chapters.Select(c => c.Last(Period.Day).count).SequenceEqual(updated)
        );
    }

    [Test]
    public static IEnumerator TheGraphDrawsAndTheHistorySavesAgain()
    {
        using var scene = new ManagerScene();
        var loaded = SaveAndLoad(scene, JobWithARemovedModsChapter(scene));

        yield return UiSmoke.Draw(
            rect => HistoryOf(loaded).DrawPlot(rect),
            "the graph of a job with a removed chapter"
        );

        _ = SaveAndLoad(scene, loaded);
    }
}
