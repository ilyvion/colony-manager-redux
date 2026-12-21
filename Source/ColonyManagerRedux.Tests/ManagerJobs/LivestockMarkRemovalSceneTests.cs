// LivestockMarkRemovalSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Tests.CullingStrategyChangeSceneTests;
using static ColonyManagerRedux.Tests.ManagerJobLivestockSceneTests;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// What happens to the marks a <see cref="ManagerJob_Livestock"/> has placed when its taming is
/// turned off, and when the job is deleted.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class LivestockMarkRemovalSceneTests
{
    /// <summary>
    /// A job that doesn't cull and has marked <paramref name="count"/> wild animals for taming.
    /// </summary>
    private static (ManagerJob_Livestock Job, Pawn[] Animals) JobWithTamingMarks(
        ManagerScene scene,
        int count = 2
    )
    {
        var job = NewJob(scene, LivestockCullingStrategy.None);
        var animals = Enumerable.Range(0, count).Select(i => Wild(scene, i)).ToArray();
        TameOnly(scene, job, animals);
        InvalidateCaches(scene.Manager);

        scene.RunJob(job);

        Expect.AreEqual(
            count,
            CountMarked(scene, animals, DesignationDefOf.Tame),
            "The job didn't mark every wild animal for taming."
        );
        return (job, animals);
    }

    // Turning off taming

    [Test]
    public static void TurningOffTamingRemovesTheJobsMarks()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithTamingMarks(scene);

        job.TryTameMore = false;
        scene.RunJob(job);

        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Tame));
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void RemovingATamingMarkIsLogged()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithTamingMarks(scene, count: 1);

        job.TryTameMore = false;
        scene.RunJob(job);

        var expected = "ColonyManagerRedux.Livestock.Logs.RemoveOutdatedTamingDesignation"
            .Translate(DesignationDefOf.Tame.ActionText(), animals[0].Label)
            .ToString();
        Expect.AreEqual(1, scene.NewLogs.SelectMany(l => l.Details).Count(d => d.Text == expected));
    }

    [Test]
    public static void TurningOffTamingRemovesTheJobsMarksAfterASaveAndLoad()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithTamingMarks(scene);
        job.TryTameMore = false;

        var loaded = SaveAndLoad(scene, job, animals);
        scene.RunJob(loaded);

        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Tame));
    }

    [Test]
    public static void TamingMarksAreKeptWhileTamingIsOn()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithTamingMarks(scene);

        scene.RunJob(job);

        Expect.AreEqual(2, CountMarked(scene, animals, DesignationDefOf.Tame));
    }

    [Test]
    public static void AJobThatDoesNotTameKeepsThePlayersTamingMarks()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.None);
        var animal = Wild(scene, 0);
        _ = Designate(scene, animal, DesignationDefOf.Tame);

        scene.RunJob(job);
        scene.RunJob(job);

        Expect.AreEqual(1, CountMarked(scene, [animal], DesignationDefOf.Tame));
        Expect.IsEmpty(job.Designations);
    }

    [Test]
    public static void AJobThatDoesNotTameKeepsThePlayersTamingMarksAfterASaveAndLoad()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, LivestockCullingStrategy.None);
        var animal = Wild(scene, 0);
        _ = Designate(scene, animal, DesignationDefOf.Tame);

        var loaded = SaveAndLoad(scene, job, [animal]);
        scene.RunJob(loaded);

        Expect.AreEqual(1, CountMarked(scene, [animal], DesignationDefOf.Tame));
        Expect.IsEmpty(loaded.Designations);
    }

    // Deleting the job

    private static void ExpectDeletingRemovesTheCullingMarks(LivestockCullingStrategy strategy)
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, strategy);
        var action = job.CullingStrategyAction;

        scene.Manager.JobTracker.Delete(job);

        Expect.AreEqual(0, animals.Count(action.IsAlreadyCulling));
    }

    [Test]
    public static void DeletingAJobRemovesItsSlaughterMarks() =>
        ExpectDeletingRemovesTheCullingMarks(LivestockCullingStrategy.Butcher);

    [Test]
    public static void DeletingAJobRemovesItsReleaseMarks() =>
        ExpectDeletingRemovesTheCullingMarks(LivestockCullingStrategy.Release);

    [Test]
    public static void DeletingAJobRemovesItsTradeMarks() =>
        ExpectDeletingRemovesTheCullingMarks(LivestockCullingStrategy.Trade);

    [Test]
    public static void DeletingAJobRemovesItsSterilizationSurgeries() =>
        ExpectDeletingRemovesTheCullingMarks(LivestockCullingStrategy.Sterilize);

    [Test]
    public static void DeletingAJobRemovesItsTamingMarks()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithTamingMarks(scene);

        scene.Manager.JobTracker.Delete(job);

        Expect.AreEqual(0, CountMarked(scene, animals, DesignationDefOf.Tame));
    }

    [Test]
    public static void DeletingAJobRemovesTheSurgeriesOfItsPreviousStrategy()
    {
        using var scene = new ManagerScene();
        var (job, animals) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);

        job.CullingStrategy = LivestockCullingStrategy.Butcher;
        scene.Manager.JobTracker.Delete(job);

        Expect.IsEmpty(animals.SelectMany(SterilizeBillsOn));
    }

    [Test]
    public static void DeletingAJobKeepsThePlayersSurgeries()
    {
        using var scene = new ManagerScene();
        var (job, _) = JobWithMarks(scene, LivestockCullingStrategy.Sterilize);
        var playersAnimal = Tame(scene, 5);
        var playersBill = AddPlayersSterilizeBill(playersAnimal);

        scene.Manager.JobTracker.Delete(job);

        Expect.ReferencesAreEqual(playersBill, SterilizeBillsOn(playersAnimal).Single());
    }

    /// <summary>
    /// Saves <paramref name="job"/> and returns the loaded copy, which is the only one of the two
    /// that still acts on the marks.
    /// </summary>
    private static ManagerJob_Livestock SaveAndLoad(
        ManagerScene scene,
        ManagerJob_Livestock job,
        Pawn[] animals
    )
    {
        List<ILoadReferenceable> references = [.. animals];
        if (job.TameArea is { } area)
        {
            references.Add(area);
        }
        var loaded = (ManagerJob_Livestock)
            ScribeRoundTrip.RoundTripJobs(scene.Manager, [job], [.. references]).Single();
        _ = scene.Register(loaded);
        job.IsSuspended = true;
        return loaded;
    }
}
