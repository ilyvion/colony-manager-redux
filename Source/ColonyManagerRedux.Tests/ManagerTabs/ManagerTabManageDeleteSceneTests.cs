// ManagerTabManageDeleteSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Manage and Delete actions behind <see cref="ManagerTab{T}"/>'s shared Manage/Delete button.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabManageDeleteSceneTests
{
    private static TTab TabOf<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    private static bool IsTracked(ManagerScene scene, ManagerJob job) =>
        scene.Manager.JobTracker.JobsOfType<ManagerJob>().Contains(job);

    [Test]
    public static void DeleteWithoutShiftKeepsTheJobUntilConfirmed()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        try
        {
            tab.Selected = job;

            var dialog = tab.RequestDeleteJob(job, skipConfirmation: false);

            Expect.IsNotNull(dialog, "a confirmation dialog is returned");
            Expect.IsTrue(IsTracked(scene, job), "job is still tracked before confirming");
            Expect.ReferencesAreEqual(job, tab.Selected);
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void ConfirmingTheDialogDeletesTheJobAndSelectsANewOne()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        try
        {
            tab.Selected = job;

            tab.RequestDeleteJob(job, skipConfirmation: false)!.onConfirm();

            Expect.IsFalse(IsTracked(scene, job), "job is no longer tracked");
            Expect.IsTrue(tab.Selected is ManagerJob_Hunting, "a new hunting job is selected");
            Expect.ReferencesAreNotEqual(job, tab.Selected);
            Expect.IsFalse(tab.Selected!.IsManaged, "the new job is not managed");
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void DeleteWithShiftDeletesRightAway()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        try
        {
            tab.Selected = job;

            var dialog = tab.RequestDeleteJob(job, skipConfirmation: true);

            Expect.IsNull(dialog, "no confirmation dialog");
            Expect.IsFalse(IsTracked(scene, job), "job is no longer tracked");
            Expect.ReferencesAreNotEqual(job, tab.Selected);
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void DeletingAJobThatIsNoLongerSelectedKeepsTheSelection()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var deleted = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var other = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        try
        {
            tab.Selected = other;

            tab.DeleteJob(deleted);

            Expect.IsFalse(IsTracked(scene, deleted), "job is no longer tracked");
            Expect.ReferencesAreEqual(other, tab.Selected);
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void ManageAddsTheJobAsManaged()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var job = (ManagerJob_Hunting)tab.MakeNewJob()!;
        try
        {
            tab.Selected = job;

            tab.ManageJob(job);

            Expect.IsTrue(job.IsManaged, "job is managed");
            Expect.IsTrue(IsTracked(scene, job), "job is tracked");
            Expect.ReferencesAreEqual(job, tab.Selected);
        }
        finally
        {
            scene.Manager.JobTracker.Delete(job);
            tab.Selected = original;
        }
    }

    [Test]
    public static void CopySelectsAnUnmanagedJobWithTheSameSettings()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var area = scene.AddArea("CMR copy test area");
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.TriggerThreshold.TargetCount = 1234;
        job.HuntingGrounds = area;
        job.InvertHuntingGrounds = true;
        job.Priority = 7;
        var jobCount = scene.Manager.JobTracker.JobsOfType<ManagerJob>().Count();
        try
        {
            tab.Selected = job;

            var copy = tab.CopyJob(job);

            Expect.IsNotNull(copy, "the job was copied");
            Expect.ReferencesAreEqual(copy, tab.Selected, "the copy is selected");
            Expect.ReferencesAreNotEqual(job, copy);
            Expect.IsFalse(copy!.IsManaged, "the copy is not managed");
            Expect.IsFalse(IsTracked(scene, copy), "the copy is not tracked");
            Expect.AreEqual(
                jobCount,
                scene.Manager.JobTracker.JobsOfType<ManagerJob>().Count(),
                "no job was added"
            );
            Expect.AreEqual(1234, copy.TriggerThreshold.TargetCount);
            Expect.ReferencesAreEqual(area, copy.HuntingGrounds, "the area is kept");
            Expect.IsTrue(copy.InvertHuntingGrounds);
            Expect.AreEqual(0, copy.Priority, "same-game data isn't copied");
            Expect.ReferencesAreEqual(
                copy,
                copy.TriggerThreshold.Job,
                "the copy's trigger belongs to the copy"
            );
            Expect.IsTrue(job.IsManaged, "the original is still managed");
            Expect.AreEqual(1234, job.TriggerThreshold.TargetCount);
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void ManagingACopyAddsItNextToTheOriginal()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        ManagerJob_Hunting? copy = null;
        try
        {
            tab.Selected = job;
            copy = tab.CopyJob(job)!;

            tab.ManageJob(copy);

            Expect.IsTrue(copy.IsManaged, "the copy is managed");
            Expect.IsTrue(IsTracked(scene, copy), "the copy is tracked");
            Expect.IsTrue(IsTracked(scene, job), "the original is still tracked");
            Expect.AreNotEqual(job.LoadID, copy.LoadID, "the copy has its own load ID");
        }
        finally
        {
            if (copy != null)
            {
                scene.Manager.JobTracker.Delete(copy);
            }
            tab.Selected = original;
        }
    }

    [Test]
    public static void OnlyManagedJobsCanBeCopied()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Hunting>(scene);
        var managed = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var unmanaged = (ManagerJob_Hunting)tab.MakeNewJob()!;

        Expect.IsTrue(tab.CanCopyJob(managed), "a managed job can be copied");
        Expect.IsFalse(tab.CanCopyJob(unmanaged), "an unmanaged job can't be copied");
    }

    [Test]
    public static void LivestockJobsCannotBeCopied()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Livestock>(scene);
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");

        Expect.IsFalse(tab.CanCopyJob(job));
    }

    [Test]
    public static void DeletingTheSelectedProductionJobClearsTheSelection()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Production>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        try
        {
            tab.Selected = job;

            tab.DeleteJob(job);

            Expect.IsFalse(IsTracked(scene, job), "job is no longer tracked");
            Expect.IsNull(tab.Selected);
        }
        finally
        {
            tab.Selected = original;
        }
    }

    [Test]
    public static void DeletingTheSelectedLivestockJobClearsTheSelection()
    {
        using var scene = new ManagerScene();
        var tab = TabOf<ManagerTab_Livestock>(scene);
        var original = tab.Selected;
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        try
        {
            tab.Selected = job;

            tab.DeleteJob(job);

            Expect.IsFalse(IsTracked(scene, job), "job is no longer tracked");
            Expect.IsNull(tab.Selected);
        }
        finally
        {
            tab.Selected = original;
        }
    }
}

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerTabManageDeleteTranslationTests
{
    [Test]
    public static void ManageTipIsTranslated() =>
        Expect.IsTrue(ManagerTab<ManagerJob>.ManageTipKey.CanTranslate());

    [Test]
    public static void DeleteTipIsTranslated() =>
        Expect.IsTrue(ManagerTab<ManagerJob>.DeleteTipKey.CanTranslate());

    [Test]
    public static void DeleteConfirmIsTranslated() =>
        Expect.IsTrue(ManagerTab<ManagerJob>.DeleteConfirmKey.CanTranslate());

    [Test]
    public static void CopyTipIsTranslated() =>
        Expect.IsTrue(ManagerTab<ManagerJob>.CopyTipKey.CanTranslate());
}
