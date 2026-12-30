// ManagerJobScribeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Scribing of <see cref="ManagerJob"/> in the same-game mode (normal saves) and the template
/// mode (import/export), and the restoring of the update interval on load.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobScribeTests
{
    private const string LoadingVarsWarning = "during LoadingVars";

    private static TestManagerJobA MakeJob(ManagerScene scene) =>
        new(scene.Manager)
        {
            IsManaged = true,
            Priority = 5,
            IsSuspended = true,
            State = ManagerJobState.Completed,
        };

    [Test]
    public static void SameGameRoundTripKeepsStateIdentityAndManager()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.RunsOverTimeLimit = 1;
        job.Touch();

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]);

        Expect.AreEqual(1, loaded.Count);
        var copy = loaded[0];
        Expect.AreEqual(5, copy.Priority);
        Expect.IsTrue(copy.IsSuspended);
        Expect.AreEqual(ManagerJobState.Completed, copy.JobState);
        Expect.AreEqual(1, copy.RunsOverTimeLimit);
        Expect.AreEqual(job.LoadID, copy.LoadID);
        Expect.IsTrue(copy.HasBeenUpdated);
        Expect.IsTrue(copy.IsManaged);
        Expect.ReferencesAreEqual(scene.Manager, copy.Manager);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void TemplateModeDropsGameStateAndAssignsANewLoadId()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.RunsOverTimeLimit = 1;

        var loaded = ScribeRoundTrip.RoundTripJobsAsTemplate(scene.Manager, [job]);

        Expect.AreEqual(1, loaded.Count);
        var copy = loaded[0];
        Expect.AreEqual(0, copy.Priority);
        Expect.IsFalse(copy.IsSuspended);
        Expect.AreEqual(ManagerJobState.Active, copy.JobState);
        Expect.AreEqual(0, copy.RunsOverTimeLimit);
        Expect.AreNotEqual(job.LoadID, copy.LoadID);
        Expect.IsFalse(copy.IsManaged, "Import marks it managed, not the load");
        Expect.IsTrue(scene.Manager.ScribeSameGameData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
    }

    [Test]
    public static void ErrorOfASuspendedJobSurvivesRepeatedRoundTrips()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.CausedException = Thrown("Job <failed>\nbadly");
        var text = job.CausedExceptionText;

        var once = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];
        var twice = ScribeRoundTrip.RoundTripJobs(scene.Manager, [once])[0];

        foreach (var copy in new[] { once, twice })
        {
            Expect.IsTrue(copy.IsSuspended);
            Expect.IsNotNull(copy.CausedException);
            Expect.AreEqual(text, copy.CausedExceptionText);
        }
    }

    [Test]
    public static void ResumingALoadedJobClearsItsError()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.CausedException = Thrown("Job failed");
        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];
        Expect.IsNotNull(loaded.CausedException);

        loaded.IsSuspended = false;

        Expect.IsNull(loaded.CausedException);
        Expect.IsNull(loaded.CausedExceptionText);
        var reloaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [loaded])[0];
        Expect.IsFalse(reloaded.IsSuspended);
        Expect.IsNull(reloaded.CausedException);
    }

    [Test]
    public static void JobSuspendedByThePlayerLoadsWithoutAnError()
    {
        using var scene = new ManagerScene();

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [MakeJob(scene)])[0];

        Expect.IsTrue(loaded.IsSuspended);
        Expect.IsNull(loaded.CausedException);
    }

    [Test]
    public static void ErrorOfAJobThatIsNotSuspendedIsNotSaved()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.IsSuspended = false;
        job.CausedException = Thrown("Found again on each load");

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];

        Expect.IsNull(loaded.CausedException);
    }

    [Test]
    public static void ErrorTextThatXmlCannotHoldDoesNotBreakSaving()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.CausedException = Thrown("Null \0, emoji \U0001F600 and path C:\\new");

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];

        Expect.AreEqual(job.CausedExceptionText, loaded.CausedExceptionText);
    }

    [Test]
    [WarningsAllowed("Could not get the error text")]
    public static void ErrorWhoseTextCannotBeReadIsSavedAsItsTypeName()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.CausedException = new ToStringThrowsException();

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job])[0];

        Expect.AreEqual(typeof(ToStringThrowsException).FullName, loaded.CausedExceptionText);
    }

    [Test]
    [WarningsAllowed(LoadingVarsWarning)]
    public static void TemplateModeDropsTheError()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.CausedException = Thrown("Job failed");

        var loaded = ScribeRoundTrip.RoundTripJobsAsTemplate(scene.Manager, [job])[0];

        Expect.IsFalse(loaded.IsSuspended);
        Expect.IsNull(loaded.CausedException);
    }

    private static InvalidOperationException Thrown(string message)
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    [SuppressMessage(
        "Design",
        "CA1032",
        Justification = "Test double; never constructed by callers"
    )]
    [SuppressMessage("Design", "CA1064", Justification = "Test double; never thrown")]
    private sealed class ToStringThrowsException : Exception
    {
        public override string ToString() => throw new InvalidOperationException("ToString");
    }

    [Test]
    public static void SavedIntervalIsRestoredFromTheOptions()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        var longest = Utilities.UpdateIntervalOptions.OrderBy(i => i.Ticks).Last();
        job.UpdateInterval = longest;

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]);

        Expect.AreEqual(longest.Ticks, loaded[0].UpdateInterval.Ticks);
    }

    [Test]
    public static void UnknownSavedIntervalIsKeptAsACustomInterval()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.UpdateInterval = new UpdateInterval(12345, "Not an option");

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]);

        Expect.AreEqual(12345, loaded[0].UpdateInterval.Ticks);
        Expect.AreEqual(
            LanguageData.UpdateInterval.Custom(12345.ToStringTicksToPeriodVerboseFull()).ToString(),
            loaded[0].UpdateInterval.Label
        );
    }

    [Test]
    public static void ZeroSavedIntervalFallsBackToTheDefault()
    {
        using var scene = new ManagerScene();
        var job = MakeJob(scene);
        job.UpdateInterval = new UpdateInterval(0, "Zero");

        var loaded = ScribeRoundTrip.RoundTripJobs(scene.Manager, [job]);

        Expect.AreEqual(
            ColonyManagerReduxMod.Settings.DefaultUpdateInterval.Ticks,
            loaded[0].UpdateInterval.Ticks
        );
    }

    /// <summary>
    /// The default interval is only for new jobs: a job whose interval was never chosen keeps the
    /// one it was made with, whether or not it has been saved and loaded since.
    /// </summary>
    [Test]
    public static void ChangingTheDefaultIntervalLeavesExistingJobsAlone()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        var original = settings.DefaultUpdateIntervalTicks;
        var changed = Utilities.UpdateIntervalOptions.First(i => i.Ticks != original).Ticks;
        var job = MakeJob(scene);
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );

        scene.Set(
            () => settings.DefaultUpdateIntervalTicks,
            v => settings.DefaultUpdateIntervalTicks = v,
            changed
        );
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));

        Expect.AreEqual(original, loaded.Jobs.Single().UpdateInterval.Ticks);
        Expect.AreEqual(original, job.UpdateInterval.Ticks);
        Expect.AreEqual(changed, MakeJob(scene).UpdateInterval.Ticks);
    }

    [Test]
    public static void CustomIntervalRemovedFromSettingsIsKeptByJobsUsingIt()
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        var previous = settings.CustomUpdateIntervalTickList;
        const int customTicks = 7777;
        try
        {
            settings.CustomUpdateIntervalTickList = [customTicks];
            var job = MakeJob(scene);
            job.UpdateInterval = Utilities.UpdateIntervalOptions.First(i => i.Ticks == customTicks);

            var xml = ScribeRoundTrip.Save(
                new ScribeRoundTrip.ManagerHarness(
                    scene.Manager,
                    new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
                )
            );
            var withCustom = new ScribeRoundTrip.JobListHarness(scene.Manager);
            ScribeRoundTrip.Load(
                xml,
                new ScribeRoundTrip.ManagerHarness(scene.Manager, withCustom)
            );
            Expect.AreEqual(customTicks, withCustom.Jobs[0].UpdateInterval.Ticks);

            settings.CustomUpdateIntervalTickList = [];
            var withoutCustom = new ScribeRoundTrip.JobListHarness(scene.Manager);
            ScribeRoundTrip.Load(
                xml,
                new ScribeRoundTrip.ManagerHarness(scene.Manager, withoutCustom)
            );
            Expect.AreEqual(customTicks, withoutCustom.Jobs[0].UpdateInterval.Ticks);
        }
        finally
        {
            settings.CustomUpdateIntervalTickList = previous;
        }
    }
}
