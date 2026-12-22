// WorkDataChecks.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saves and loads a job's plan, and executes it again from the top, as happens after loading a save
/// made in the middle of it.
/// </summary>
internal static class WorkDataChecks
{
    /// <summary>Saves and loads <paramref name="data"/>.</summary>
    /// <param name="scene">The scene the plan was made in.</param>
    /// <param name="data">The plan.</param>
    /// <param name="references">What the plan refers to, other than the map.</param>
    public static T RoundTrip<T>(ManagerScene scene, T data, params ILoadReferenceable[] references)
        where T : class, IExposable
    {
        var loaded = new ScribeRoundTrip.DeepHarness<T>();
        ScribeRoundTrip.Run(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.DeepHarness<T> { Value = data },
                [scene.Map, .. references]
            ),
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, [scene.Map, .. references])
        );
        return loaded.Value ?? throw new InvalidOperationException("The work data didn't load.");
    }

    /// <summary>Executes a plan from the top.</summary>
    public static void Execute(ManagerJob job, ManagerLog log, object data, Boxed<bool> workDone) =>
        ManagerScene.RunToCompletion(job.ExecuteJobDataCoroutine(log, data, workDone));

    /// <summary>
    /// Executes a plan twice, and expects the second time to change and log nothing. Removing a
    /// designation that is already gone logs a warning, which fails the test.
    /// </summary>
    /// <param name="scene">The scene the job is in.</param>
    /// <param name="job">The job the plan is for.</param>
    /// <param name="data">The plan.</param>
    /// <param name="expectedDetails">How many details the first time logs.</param>
    /// <param name="inBetween">What happens between the two times.</param>
    public static void ExpectSecondExecuteDoesNothing<TDefaultSettings, TWorkData, TTarget>(
        ManagerScene scene,
        ManagerJob_Designating<TDefaultSettings, TWorkData, TTarget> job,
        TWorkData data,
        int expectedDetails,
        Action? inBetween = null
    )
        where TDefaultSettings : ManagerDefaultSettings
        where TWorkData : DesignatingWorkData<TTarget>
        where TTarget : Thing =>
        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            () => job.Designations,
            data,
            expectedDetails,
            inBetween
        );

    /// <inheritdoc cref="ExpectSecondExecuteDoesNothing{TDefaultSettings, TWorkData, TTarget}"/>
    public static void ExpectSecondExecuteDoesNothing(
        ManagerScene scene,
        ManagerJob_Mining job,
        ManagerJob_Mining.MiningWorkData data,
        int expectedDetails,
        Action? inBetween = null
    ) =>
        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            () => job.Designations,
            data,
            expectedDetails,
            inBetween
        );

    /// <inheritdoc cref="ExpectSecondExecuteDoesNothing{TDefaultSettings, TWorkData, TTarget}"/>
    public static void ExpectSecondExecuteDoesNothing(
        ManagerScene scene,
        ManagerJob_Livestock job,
        ManagerJob_Livestock.LivestockWorkData data,
        int expectedDetails,
        Action? inBetween = null
    ) =>
        ExpectSecondExecuteDoesNothing(
            scene,
            job,
            () => job.Designations,
            data,
            expectedDetails,
            inBetween
        );

    private static void ExpectSecondExecuteDoesNothing(
        ManagerScene scene,
        ManagerJob job,
        Func<List<Designation>> jobDesignations,
        object data,
        int expectedDetails,
        Action? inBetween
    )
    {
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>(false);
        Execute(job, log, data, workDone);
        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the first time");
        inBetween?.Invoke();
        var workDoneBefore = workDone.Value;
        var designationsBefore = scene.Map.designationManager.AllDesignations.ToHashSet();
        var jobDesignationsBefore = jobDesignations();

        Execute(job, log, data, workDone);

        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the second time");
        Expect.AreEqual(workDoneBefore, workDone.Value);
        Expect.That(
            () => designationsBefore.SetEquals(scene.Map.designationManager.AllDesignations),
            "The game's designations are the same after the second time"
        );
        Expect.That(
            () => jobDesignationsBefore.SequenceEqual(jobDesignations()),
            "The job's designations are the same after the second time"
        );
    }
}
