// ManagerJobMiningTaskPriorityOrderSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Task = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Each Mining job owns its <see cref="ManagerJob_Mining.TaskPriorityOrder"/>, so reordering
/// it leaves the default settings and other jobs unchanged.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobMiningTaskPriorityOrderSceneTests
{
    private static readonly List<Task> Order =
    [
        Task.HaulChunks,
        Task.DeconstructBuildings,
        Task.Mine,
    ];

    private static ManagerDefaultSettings_Mining Defaults =>
        ManagerScene.DefaultSettings<ManagerDefaultSettings_Mining>("CM_MiningManager");

    /// <summary>A scene whose Mining defaults use <see cref="Order"/>.</summary>
    private static ManagerScene SceneWithDefaultOrder()
    {
        var scene = new ManagerScene();
        Defaults.DefaultTaskPriorityOrder = [.. Order];
        return scene;
    }

    private static ManagerJob_Mining NewJob(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");
        job.PostMake();
        return job;
    }

    private static void ExpectOrder(List<Task> actual, string message) =>
        Expect.That(() => Order.SequenceEqual(actual), $"{message}: {string.Join(", ", actual)}");

    private static void Reorder(List<Task> order) => (order[0], order[2]) = (order[2], order[0]);

    [Test]
    public static void NewJobTakesTheDefaultOrder()
    {
        using var scene = SceneWithDefaultOrder();
        var job = NewJob(scene);

        ExpectOrder(job.TaskPriorityOrder, "The job's order");
    }

    [Test]
    public static void ReorderingANewJobLeavesTheDefaultsAndOtherJobsUnchanged()
    {
        using var scene = SceneWithDefaultOrder();
        var first = NewJob(scene);
        var second = NewJob(scene);

        Reorder(first.TaskPriorityOrder);

        ExpectOrder(Defaults.DefaultTaskPriorityOrder, "The default order");
        ExpectOrder(second.TaskPriorityOrder, "The second job's order");
    }

    [Test]
    public static void ReorderingAJobLoadedWithoutAnOrderLeavesTheDefaultsUnchanged()
    {
        using var scene = SceneWithDefaultOrder();
        var job = NewJob(scene);
        job.TaskPriorityOrder = null!;

        var loaded = (ManagerJob_Mining)
            ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]).Single();
        ExpectOrder(loaded.TaskPriorityOrder, "The loaded job's order");

        Reorder(loaded.TaskPriorityOrder);

        ExpectOrder(Defaults.DefaultTaskPriorityOrder, "The default order");
    }
}
