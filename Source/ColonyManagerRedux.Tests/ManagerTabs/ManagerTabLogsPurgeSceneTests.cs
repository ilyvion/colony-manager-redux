// ManagerTabLogsPurgeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Logs tab's 'Purge manager history' button, which clears every job's history on the map.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabLogsPurgeSceneTests
{
    private static ManagerTab_Logs LogsTab(ManagerScene scene) =>
        scene.Manager.Tabs.OfType<ManagerTab_Logs>().Single();

    private static History RecordedHistory(ManagerJob job)
    {
        var history = job.CompOfType<CompManagerJobHistory>()!.History;
        var count = history._chapters.Count;
        history.Update(0, [.. Enumerable.Repeat(7, count)], [.. Enumerable.Repeat(7, count)]);
        Expect.Any(history._chapters[0].ValuesFor(Period.Day), v => v == 7);
        return history;
    }

    [Test]
    public static void NoDialogWhenTheMapHasNoJobs()
    {
        using var scene = new ManagerScene();

        Expect.IsNull(LogsTab(scene).RequestPurgeAllHistory());
    }

    [Test]
    public static void HistoryIsKeptUntilConfirmed()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var history = RecordedHistory(job);

        var dialog = LogsTab(scene).RequestPurgeAllHistory();

        Expect.IsNotNull(dialog, "a confirmation dialog is returned");
        Expect.Any(history._chapters[0].ValuesFor(Period.Day), v => v == 7);
    }

    [Test]
    public static void ConfirmingClearsTheHistoryOfEveryJobButKeepsTheJobs()
    {
        using var scene = new ManagerScene();
        var hunting = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var forestry = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var huntingHistory = RecordedHistory(hunting);
        var forestryHistory = RecordedHistory(forestry);

        LogsTab(scene).RequestPurgeAllHistory()!.onConfirm();

        Expect.None(huntingHistory._chapters[0].ValuesFor(Period.Day), v => v == 7);
        Expect.None(forestryHistory._chapters[0].ValuesFor(Period.Day), v => v == 7);
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(hunting));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(forestry));
    }
}
