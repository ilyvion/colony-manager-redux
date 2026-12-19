// ScribeRoundTrip.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Manager-aware Scribe round trips on top of the shared
/// <see cref="ilyvion.TestKit.ScribeRoundTrip"/>.
/// </summary>
internal static class ScribeRoundTrip
{
    /// <inheritdoc cref="ilyvion.TestKit.ScribeRoundTrip.Run"/>
    public static void Run(IExposable saveTarget, IExposable loadTarget) =>
        ilyvion.TestKit.ScribeRoundTrip.Run(saveTarget, loadTarget);

    /// <inheritdoc cref="ilyvion.TestKit.ScribeRoundTrip.Save"/>
    public static string Save(IExposable saveTarget) =>
        ilyvion.TestKit.ScribeRoundTrip.Save(saveTarget);

    /// <inheritdoc cref="ilyvion.TestKit.ScribeRoundTrip.Load"/>
    public static void Load(string xml, IExposable loadTarget) =>
        ilyvion.TestKit.ScribeRoundTrip.Load(xml, loadTarget);

    /// <summary>
    /// Wraps an <see cref="IExposable"/> that holds manager jobs, making the manager and
    /// <paramref name="references"/> (things, areas and the like on the map) resolvable as
    /// cross-references the way they are inside a real save.
    /// </summary>
    public sealed class ManagerHarness(
        Manager manager,
        IExposable inner,
        params ILoadReferenceable[] references
    ) : IExposable
    {
        public void ExposeData()
        {
            foreach (var referenceable in references.Prepend(manager))
            {
                if (Scribe.mode == LoadSaveMode.Saving)
                {
                    Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(referenceable, "reference");
                }
                else if (Scribe.mode == LoadSaveMode.LoadingVars)
                {
                    Scribe.loader.crossRefs.loadedObjectDirectory.RegisterLoaded(referenceable);
                }
            }
            inner.ExposeData();
        }
    }

    /// <summary>
    /// Scribes a single deep-saved object, so its <c>PostLoadInit</c> runs like in a real save.
    /// </summary>
    public sealed class DeepHarness<T>(params object[] ctorArgs) : IExposable
        where T : class, IExposable
    {
        public T? Value;

        public void ExposeData() => Scribe_Deep.Look(ref Value, "value", ctorArgs);
    }

    /// <summary>
    /// Scribes a list of manager jobs the way <c>JobTracker</c> does.
    /// </summary>
    public sealed class JobListHarness(Manager manager, List<ManagerJob>? jobs = null) : IExposable
    {
        public List<ManagerJob> Jobs = jobs ?? [];

        public void ExposeData() =>
            Scribe_Collections.Look(ref Jobs, "jobs", LookMode.Deep, manager);
    }

    /// <summary>
    /// Round-trips a deep-saved <paramref name="value"/> (constructed on load with
    /// <paramref name="ctorArgs"/>) inside a manager-aware harness.
    /// </summary>
    public static T? RoundTripDeep<T>(Manager manager, T value, params object[] ctorArgs)
        where T : class, IExposable
    {
        var loaded = new DeepHarness<T>(ctorArgs);
        Run(
            new ManagerHarness(manager, new DeepHarness<T>(ctorArgs) { Value = value }),
            new ManagerHarness(manager, loaded)
        );
        return loaded.Value;
    }

    /// <summary>
    /// Round-trips <paramref name="jobs"/> through Scribe using the manager's current scribing
    /// mode flags, returning the loaded jobs. <paramref name="references"/> are resolvable as
    /// cross-references, as described on <see cref="ManagerHarness"/>.
    /// </summary>
    public static List<ManagerJob> RoundTripJobs(
        Manager manager,
        List<ManagerJob> jobs,
        params ILoadReferenceable[] references
    )
    {
        var loaded = new JobListHarness(manager);
        Run(
            new ManagerHarness(manager, new JobListHarness(manager, jobs), references),
            new ManagerHarness(manager, loaded, references)
        );
        return loaded.Jobs;
    }

    /// <summary>
    /// Round-trips <paramref name="jobs"/> through Scribe the way a job template is exported and
    /// imported, with neither same-game nor same-map data, returning the loaded jobs.
    /// </summary>
    public static List<ManagerJob> RoundTripJobsAsTemplate(Manager manager, List<ManagerJob> jobs)
    {
        var previousMap = manager.ScribeSameMapData;
        var previousGame = manager.ScribeSameGameData;
        manager.ScribeSameMapData = false;
        manager.ScribeSameGameData = false;
        try
        {
            return RoundTripJobs(manager, jobs);
        }
        finally
        {
            manager.ScribeSameMapData = previousMap;
            manager.ScribeSameGameData = previousGame;
        }
    }
}
