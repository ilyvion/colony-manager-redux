// TriggerThresholdSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="Trigger_Threshold"/> on a live map: op restriction, counting and caching, and the
/// by-label stockpile round trip.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TriggerThresholdSceneTests
{
    private static Trigger_Threshold AddTrigger(
        ManagerScene scene,
        out TestManagerJobA job,
        IReadOnlyList<Trigger_Threshold.Ops>? ops = null
    )
    {
        job = scene.AddJob<TestManagerJobA>();
        var trigger = ops == null ? new Trigger_Threshold(job) : new Trigger_Threshold(job, ops);
        job.SetTrigger(trigger);
        return trigger;
    }

    private static Trigger_Threshold AddSteelTrigger(
        ManagerScene scene,
        Zone_Stockpile stockpile,
        out TestManagerJobA job
    )
    {
        var trigger = AddTrigger(scene, out job);
        trigger.Stockpile = stockpile;
        trigger.CountAllOnMap = false;
        trigger.ThresholdFilter.SetAllow(ThingDefOf.Steel, true);
        return trigger;
    }

    // CORE-1: RestrictSupportedOps, constructor validation, DefaultOp

    [Test]
    public static void RestrictingToASetThatKeepsTheCurrentOpChangesNothing()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        trigger.Op = Trigger_Threshold.Ops.Equals;

        trigger.RestrictSupportedOps([
            Trigger_Threshold.Ops.LowerThan,
            Trigger_Threshold.Ops.Equals,
        ]);

        Expect.AreEqual(Trigger_Threshold.Ops.Equals, trigger.Op);
        Expect.AreEqual(Trigger_Threshold.Ops.LowerThan, trigger.DefaultOp);
        Expect.IsTrue(trigger.SupportsOp(Trigger_Threshold.Ops.Equals));
        Expect.IsFalse(trigger.SupportsOp(Trigger_Threshold.Ops.HigherThan));
        Expect.AreEqual(2, trigger.SupportedOps.Count);
    }

    [Test]
    [WarningsAllowed("no longer supported")]
    public static void RestrictingAwayTheCurrentOpMigratesToTheNewDefault()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        trigger.Op = Trigger_Threshold.Ops.HigherThan;

        trigger.RestrictSupportedOps(Trigger_Threshold.AccumulationOnlyOps);

        Expect.AreEqual(Trigger_Threshold.Ops.LowerThan, trigger.Op);
        Expect.AreEqual(Trigger_Threshold.Ops.LowerThan, trigger.DefaultOp);
        Expect.IsFalse(trigger.SupportsOp(Trigger_Threshold.Ops.HigherThan));
    }

    [Test]
    public static void RestrictingSupportedOpsRejectsNullAndEmpty()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);

        _ = Expect.Throws<ArgumentNullException>(() => trigger.RestrictSupportedOps(null!));
        _ = Expect.Throws<ArgumentException>(() => trigger.RestrictSupportedOps([]));
        Expect.AreEqual(Trigger_Threshold.AllOps.Count, trigger.SupportedOps.Count);
    }

    [Test]
    public static void ConstructorRejectsNullJobAndNullOrEmptyOps()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();

        _ = Expect.Throws<ArgumentNullException>(() => _ = new Trigger_Threshold(null!));
        _ = Expect.Throws<ArgumentNullException>(() => _ = new Trigger_Threshold(job, null!));
        _ = Expect.Throws<ArgumentException>(() => _ = new Trigger_Threshold(job, []));
    }

    [Test]
    public static void ConstructorStartsOnTheFirstSupportedOp()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(
            scene,
            out _,
            [Trigger_Threshold.Ops.NotEquals, Trigger_Threshold.Ops.Equals]
        );

        Expect.AreEqual(Trigger_Threshold.Ops.NotEquals, trigger.Op);
        Expect.AreEqual(Trigger_Threshold.Ops.NotEquals, trigger.DefaultOp);
    }

    // CORE-2: counting, caching and State

    [Test]
    public static void CountIsCachedUntilTheCacheIsInvalidated()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(3, 1));
        var cells = scene.Cells(3, 1).ToList();
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[0], 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        Expect.AreEqual(60, trigger.GetCurrentCount());

        _ = scene.SpawnThing(ThingDefOf.Steel, cells[1], 10);

        Expect.AreEqual(60, trigger.GetCurrentCount());
        Expect.AreEqual(70, trigger.GetCurrentCount(cached: false));
        Expect.AreEqual(70, trigger.GetCurrentCount());
    }

    // Regression guard: toggling CountAllOnMap must not keep serving the previous count. A
    // revolver is not a resource, so it is counted from the map rather than from storage.
    [Test]
    public static void TogglingCountAllOnMapInvalidatesTheCachedCount()
    {
        using var scene = new ManagerScene();
        var revolver = DefDatabase<ThingDef>.GetNamed("Gun_Revolver");
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        var outside = scene.Cells(2, 1, offsetZ: 5).First();
        _ = scene.SpawnThing(revolver, scene.Cells(1, 1).First());
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        trigger.Stockpile = null;
        trigger.ThresholdFilter.SetAllow(revolver, true);
        Expect.AreEqual(1, trigger.GetCurrentCount());
        _ = scene.SpawnThing(revolver, outside);
        Expect.AreEqual(1, trigger.GetCurrentCount());

        trigger.CountAllOnMap = true;

        Expect.IsTrue(trigger.GetCurrentCount() >= 2);
    }

    [Test]
    public static void TogglingCountInstalledBuildingsChangesTheCachedCount()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        trigger.CountAllOnMap = true;
        trigger.CountInstalledBuildings = false;
        trigger.ThresholdFilter.SetAllow(ThingDefOf.Bed, true);
        _ = scene.SpawnThing(ThingDefOf.Bed, scene.Cells(1, 1).First());
        var packedOnly = trigger.GetCurrentCount();

        trigger.CountInstalledBuildings = true;

        Expect.IsTrue(trigger.GetCurrentCount() > packedOnly);
        Boxed<int> count = new();
        Expect.IsNull(
            ManagerScene.RunToCompletionAllowingExceptions(trigger.GetCurrentCountCoroutine(count))
        );
        Expect.AreEqual(trigger.GetCurrentCount(), count.Value);
    }

    [Test]
    public static void AllowsBuildingsFollowsTheThresholdFilter()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        trigger.ThresholdFilter.SetAllow(ThingDefOf.Steel, true);
        Expect.IsFalse(trigger.AllowsBuildings);

        trigger.ThresholdFilter.SetAllow(ThingDefOf.Bed, true);
        Expect.IsTrue(trigger.AllowsBuildings);

        trigger.ThresholdFilter.SetAllow(ThingDefOf.Bed, false);
        Expect.IsFalse(trigger.AllowsBuildings);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void JobSavedWithoutCountInstalledBuildingsTakesItFromCountAllOnMap(
        bool countAllOnMap
    )
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.CountAllOnMap = countAllOnMap;
        trigger.CountInstalledBuildings = !countAllOnMap;
        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        Expect.AreEqual(!countAllOnMap, LoadTrigger(scene, xml)!.CountInstalledBuildings);

        var saved = $"<countInstalledBuildings>{!countAllOnMap}</countInstalledBuildings>";
        Expect.IsTrue(xml.Contains(saved, StringComparison.Ordinal));
        var loaded = LoadTrigger(scene, xml.Replace(saved, "", StringComparison.Ordinal));

        Expect.AreEqual(countAllOnMap, loaded!.CountInstalledBuildings);
    }

    [Test]
    public static void ChangingTheStockpileInvalidatesTheCachedCount()
    {
        using var scene = new ManagerScene();
        var first = scene.AddStockpile(scene.Cells(1, 1));
        var second = scene.AddStockpile(scene.Cells(1, 1, offsetX: 3));
        _ = scene.SpawnThing(ThingDefOf.Steel, first.Cells.First(), 60);
        _ = scene.SpawnThing(ThingDefOf.Steel, second.Cells.First(), 25);
        var trigger = AddSteelTrigger(scene, first, out _);
        Expect.AreEqual(60, trigger.GetCurrentCount());

        trigger.Stockpile = second;

        Expect.AreEqual(25, trigger.GetCurrentCount());
    }

    [Test]
    public static void SettingTheSameStockpileKeepsTheCachedCount()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        var cells = stockpile.Cells.ToList();
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[0], 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        Expect.AreEqual(60, trigger.GetCurrentCount());
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[1], 10);

        trigger.Stockpile = stockpile;

        Expect.AreEqual(60, trigger.GetCurrentCount());
    }

    [Test]
    public static void ChangingTheThresholdFilterInvalidatesTheCountAndRaisesSettingsChanged()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(3, 1));
        var cells = scene.Cells(3, 1).ToList();
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[0], 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        var changes = 0;
        trigger.SettingsChanged = () => changes++;
        Expect.AreEqual(60, trigger.GetCurrentCount());
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[1], 10);

        trigger.ThresholdFilter.SetAllow(ThingDefOf.Silver, true);

        Expect.AreEqual(1, changes);
        Expect.AreEqual(70, trigger.GetCurrentCount());
    }

    [Test]
    public static void StateIsTrueBelowTheTargetAndFalseAtIt()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        _ = scene.SpawnThing(ThingDefOf.Steel, scene.Cells(1, 1).First(), 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        trigger.Op = Trigger_Threshold.Ops.LowerThan;

        trigger.TargetCount = 61;
        Expect.IsTrue(trigger.State);

        trigger.TargetCount = 60;
        Expect.IsFalse(trigger.State);
    }

    [Test]
    public static void NoThresholdIsActiveWhateverTheTargetWithoutCounting()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        var synchronousCounts = CountSynchronously(trigger, 42);
        trigger.TargetCount = 0;
        trigger.Op = Trigger_Threshold.Ops.NoThreshold;

        Expect.IsFalse(trigger.HasThreshold);
        Expect.IsTrue(trigger.State);
        Expect.AreEqual(0, synchronousCounts());
    }

    [Test]
    public static void NoThresholdShowsNoTargetAndRemembersIt()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        _ = CountSynchronously(trigger, 42);
        trigger.TargetCount = 987;
        Expect.AreEqual(987, trigger.EffectiveTargetCount);

        trigger.Op = Trigger_Threshold.Ops.NoThreshold;

        Expect.AreEqual(0, trigger.EffectiveTargetCount);
        foreach (var expected in new[] { 0, 5 })
        {
            job.ExpectedCount = expected;
            Expect.IsTrue(trigger.StatusTooltip.Contains("42", StringComparison.Ordinal));
            Expect.IsFalse(trigger.StatusTooltip.Contains("987", StringComparison.Ordinal));
        }
        Expect.IsFalse(trigger.TargetLabel.Contains("987", StringComparison.Ordinal));
        Expect.IsFalse(trigger.TargetCountLabel.Contains("987", StringComparison.Ordinal));

        trigger.Op = Trigger_Threshold.Ops.LowerThan;
        Expect.AreEqual(987, trigger.EffectiveTargetCount);
    }

    [Test]
    public static void NoThresholdIsSavedAndLoaded()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.Op = Trigger_Threshold.Ops.NoThreshold;

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.AreEqual(Trigger_Threshold.Ops.NoThreshold, loaded!.Op);
    }

    [Test]
    public static void NewTriggerCountsOnItsFirstCachedRead()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        trigger.TryCountCurrentItems = (out count, out thrown) =>
        {
            count = 42;
            thrown = null;
            return true;
        };

        Expect.AreEqual(42, trigger.GetCurrentCount());
    }

    // Display counts

    // One past the count cache's interval.
    private const int CountCacheExpiryTicks = 251;

    private static Func<int> CountSynchronously(Trigger_Threshold trigger, int count)
    {
        var calls = 0;
        trigger.TryCountCurrentItems = (out counted, out thrown) =>
        {
            calls++;
            counted = count;
            thrown = null;
            return true;
        };
        return () => calls;
    }

    [Test]
    public static void ExpiredDisplayCountIsNotRecountedSynchronously()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        var synchronousCounts = CountSynchronously(trigger, 42);
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        Expect.AreEqual(1, synchronousCounts());

        scene.SkipTicks(CountCacheExpiryTicks);

        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        Expect.AreEqual(1, synchronousCounts());
    }

    private static void CountByCoroutine(Trigger_Threshold trigger, int count) =>
        trigger.CountCurrentItemsCoroutine = boxed => CountCoroutine(boxed, count);

    private static Coroutine CountCoroutine(Boxed<int> boxed, int count)
    {
        yield return ResumeImmediately.Singleton;
        boxed.Value = count;
    }

    private static Coroutine FailingCountCoroutine(Boxed<int> boxed)
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException("Count failed on purpose");
    }

    // Reads the display count from inside a coroutine, so a refresh it starts runs as part of
    // the immediate run, and returns the exceptions the run threw.
    private static List<Exception>? ReadDisplayCountRunningItsRefresh(Trigger_Threshold trigger)
    {
        static Coroutine Read(Trigger_Threshold trigger)
        {
            _ = trigger.GetCurrentCountForDisplay();
            yield break;
        }
        return ManagerScene.RunToCompletionAllowingExceptions(Read(trigger));
    }

    [Test]
    public static void ExpiredDisplayCountIsRefreshedByACoroutine()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        var synchronousCounts = CountSynchronously(trigger, 42);
        CountByCoroutine(trigger, 50);
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        scene.SkipTicks(CountCacheExpiryTicks);

        Expect.IsNull(ReadDisplayCountRunningItsRefresh(trigger));

        Expect.AreEqual(50, trigger.GetCurrentCountForDisplay());
        Expect.AreEqual(50, trigger.GetCurrentCount());
        Expect.AreEqual(1, synchronousCounts());
    }

    [Test]
    [ErrorsAllowed(CountFailedLog)]
    public static void FailedCountRefreshKeepsTheLastCountAndIsMarked()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        _ = CountSynchronously(trigger, 42);
        trigger.CountCurrentItemsCoroutine = FailingCountCoroutine;
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        scene.SkipTicks(CountCacheExpiryTicks);

        var errors = ManagerScene.CaptureErrors(() =>
            _ = ReadDisplayCountRunningItsRefresh(trigger)
        );

        Expect.AreEqual(1, CountFailedErrors(errors));
        Expect.IsTrue(trigger.CountFailed);
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        _ = Expect.Throws<AggregateException>(() => _ = trigger.GetCurrentCount());
    }

    // A refresh still running when the settings change must not overwrite the recount made for
    // the new settings.
    [Test]
    public static void CountRefreshStartedBeforeASettingsChangeIsDiscarded()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        _ = CountSynchronously(trigger, 42);
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        scene.SkipTicks(CountCacheExpiryTicks);
        trigger.CountCurrentItemsCoroutine = boxed => CountThenChangeSettings(trigger, boxed);

        Expect.IsNull(ReadDisplayCountRunningItsRefresh(trigger));

        Expect.AreEqual(60, trigger.GetCurrentCountForDisplay());
        Expect.AreEqual(60, trigger.GetCurrentCount());
    }

    private static Coroutine CountThenChangeSettings(Trigger_Threshold trigger, Boxed<int> boxed)
    {
        yield return ResumeImmediately.Singleton;
        boxed.Value = 50;
        _ = CountSynchronously(trigger, 60);
        trigger.CountAllOnMap = !trigger.CountAllOnMap;
        Expect.AreEqual(60, trigger.GetCurrentCountForDisplay());
    }

    [Test]
    public static void DisplayCountIsRecountedSynchronouslyAfterASettingsChange()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        _ = CountSynchronously(trigger, 42);
        Expect.AreEqual(42, trigger.GetCurrentCountForDisplay());
        var synchronousCounts = CountSynchronously(trigger, 50);

        trigger.CountAllOnMap = !trigger.CountAllOnMap;

        Expect.AreEqual(50, trigger.GetCurrentCountForDisplay());
        Expect.AreEqual(1, synchronousCounts());
    }

    // Failed counts

    private const string CountFailedLog = "Counting the threshold items of job";

    private static void FailCounting(Trigger_Threshold trigger, Exception failure) =>
        trigger.TryCountCurrentItems = (out count, out thrown) =>
        {
            count = 0;
            thrown = new AggregateException("Counting failed", failure);
            return false;
        };

    private static int CountFailedErrors(List<string> errors) =>
        errors.Count(e => e.Contains(CountFailedLog, StringComparison.Ordinal));

    [Test]
    [ErrorsAllowed(CountFailedLog)]
    public static void FailedCountShowsTheLastSuccessfulCountWithoutThrowing()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        _ = scene.SpawnThing(ThingDefOf.Steel, scene.Cells(1, 1).First(), 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        Expect.AreEqual(60, trigger.GetCurrentCount());
        InvalidOperationException failure = new("Count failed on purpose");
        FailCounting(trigger, failure);

        var errors = ManagerScene.CaptureErrors(() =>
            Expect.AreEqual(60, trigger.GetCurrentCountForDisplay(cached: false))
        );

        Expect.IsTrue(trigger.CountFailed);
        Expect.AreEqual(1, CountFailedErrors(errors));
        Expect.IsTrue(trigger.CurrentCountLabel.Contains("60?", StringComparison.Ordinal));
        Expect.IsTrue(trigger.StatusTooltip.Contains("60?", StringComparison.Ordinal));
        Expect.AreNotEqual("tooltip", trigger.WithCountFailureNote("tooltip"));
    }

    [Test]
    [ErrorsAllowed(CountFailedLog)]
    public static void FailedCountThrowsForJobCode()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        InvalidOperationException failure = new("Count failed on purpose");
        FailCounting(trigger, failure);

        var thrown = Expect.Throws<AggregateException>(() => _ = trigger.GetCurrentCount());
        Expect.IsTrue(thrown.InnerExceptions.Contains(failure));
        // The cached failure keeps failing the job until the count is refreshed.
        _ = Expect.Throws<AggregateException>(() => _ = trigger.State);
    }

    [Test]
    [ErrorsAllowed(CountFailedLog)]
    public static void RepeatedCountFailuresAreLoggedOnceUntilCountingWorksAgain()
    {
        using var scene = new ManagerScene();
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        _ = scene.SpawnThing(ThingDefOf.Steel, scene.Cells(1, 1).First(), 60);
        var trigger = AddSteelTrigger(scene, stockpile, out _);
        var countOnMap = trigger.TryCountCurrentItems;
        FailCounting(trigger, new InvalidOperationException("Count failed on purpose"));

        var errors = ManagerScene.CaptureErrors(() =>
        {
            _ = trigger.GetCurrentCountForDisplay(cached: false);
            _ = trigger.GetCurrentCountForDisplay(cached: false);
        });
        Expect.AreEqual(1, CountFailedErrors(errors));

        trigger.TryCountCurrentItems = countOnMap;
        Expect.AreEqual(60, trigger.GetCurrentCount(cached: false));
        Expect.IsFalse(trigger.CountFailed);
        Expect.AreEqual("60", trigger.CurrentCountLabel);
        Expect.AreEqual("tooltip", trigger.WithCountFailureNote("tooltip"));

        FailCounting(trigger, new InvalidOperationException("Count failed on purpose"));
        errors = ManagerScene.CaptureErrors(() =>
            _ = trigger.GetCurrentCountForDisplay(cached: false)
        );
        Expect.AreEqual(1, CountFailedErrors(errors));
    }

    [Test]
    public static void FailedExpectedCountIsMarkedAndNoted()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        job.ExpectedCount = 0;
        job.ExpectedCountFailed = true;

        // Shown even at 0, since that is only the last count that worked.
        Expect.IsTrue(trigger.StatusTooltip.Contains("0?", StringComparison.Ordinal));
        Expect.AreNotEqual("tooltip", trigger.WithCountFailureNote("tooltip"));

        job.ExpectedCountFailed = false;
        Expect.IsFalse(trigger.StatusTooltip.Contains('?', StringComparison.Ordinal));
        Expect.AreEqual("tooltip", trigger.WithCountFailureNote("tooltip"));
    }

    [Test]
    public static void CountLabelIsMarkedOnlyWhenCountingFailed()
    {
        Expect.AreEqual("12", Utilities.CountLabel(12, failed: false));
        var marked = Utilities.CountLabel(12, failed: true);
        Expect.IsTrue(marked.Contains("12?", StringComparison.Ordinal));
        Expect.AreNotEqual("12?", marked);
    }

    private static Coroutine FailingUpdater(AnyBoxed<int> count)
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException("Update failed on purpose");
    }

    [Test]
    [WarningsAllowed("MultiTickCachedValue's updater failed")]
    public static void CachedCountLabelIsMarkedWhenItsUpdateFailed()
    {
        MultiTickCachedValue<int> cached = new(12, FailingUpdater);
        Expect.AreEqual("12", cached.CountLabel());

        _ = ManagerScene.RunToCompletionAllowingExceptions(ForceUpdate(cached));

        Expect.IsTrue(cached.CountLabel().Contains("12?", StringComparison.Ordinal));
    }

    // Starts the update from inside the coroutine, so it runs as part of the immediate run.
    private static Coroutine ForceUpdate(MultiTickCachedValue<int> cached)
    {
        yield return cached.ForceUpdate().ResumeWhenOtherCoroutineIsCompleted();
    }

    // CORE-3: stockpile round trip by label

    private static (string xml, TestManagerJobA job) SaveTriggerJob(
        ManagerScene scene,
        Trigger_Threshold trigger,
        TestManagerJobA job
    )
    {
        job.SetTrigger(trigger);
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );
        return (xml, job);
    }

    private static Trigger_Threshold? LoadTrigger(ManagerScene scene, string xml)
    {
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return loaded.Jobs.Single().Trigger as Trigger_Threshold;
    }

    private static Zone_Stockpile Labeled(Zone_Stockpile stockpile, string label)
    {
        stockpile.label = label;
        return stockpile;
    }

    [Test]
    public static void StockpileIsResolvedByLabelOnLoad()
    {
        using var scene = new ManagerScene();
        var stockpile = Labeled(scene.AddStockpile(scene.Cells(1, 1)), "CMRTest-" + Guid.NewGuid());
        var trigger = AddTrigger(scene, out var job);
        trigger.Stockpile = stockpile;
        trigger.TargetCount = 42;

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.IsNotNull(loaded);
        Expect.ReferencesAreEqual(stockpile, loaded!.Stockpile);
        Expect.AreEqual(42, loaded.TargetCount);
    }

    [Test]
    public static void NoStockpileLoadsAsNoStockpile()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.IsNotNull(loaded);
        Expect.IsNull(loaded!.Stockpile);
    }

    [Test]
    public static void StockpilesWithTheSameLabelResolveToTheFirst()
    {
        using var scene = new ManagerScene();
        var label = "CMRTest-" + Guid.NewGuid();
        var first = Labeled(scene.AddStockpile(scene.Cells(1, 1)), label);
        var second = Labeled(scene.AddStockpile(scene.Cells(1, 1, offsetX: 3)), label);
        var trigger = AddTrigger(scene, out var job);
        trigger.Stockpile = second;

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.ReferencesAreEqual(first, loaded!.Stockpile);
    }

    [Test]
    public static void StockpileRenamedBetweenSaveAndLoadResolvesToNothing()
    {
        using var scene = new ManagerScene();
        var stockpile = Labeled(scene.AddStockpile(scene.Cells(1, 1)), "CMRTest-" + Guid.NewGuid());
        var trigger = AddTrigger(scene, out var job);
        trigger.Stockpile = stockpile;
        var (xml, _) = SaveTriggerJob(scene, trigger, job);

        stockpile.label = "CMRTest-renamed-" + Guid.NewGuid();
        var loaded = LoadTrigger(scene, xml);

        Expect.IsNull(loaded!.Stockpile);
    }

    [Test]
    public static void ZoneThatIsNotAStockpileIsIgnoredWhenResolvingTheLabel()
    {
        using var scene = new ManagerScene();
        var label = "CMRTest-" + Guid.NewGuid();
        var stockpile = Labeled(scene.AddStockpile(scene.Cells(1, 1)), label);
        var trigger = AddTrigger(scene, out var job);
        trigger.Stockpile = stockpile;
        var (xml, _) = SaveTriggerJob(scene, trigger, job);

        stockpile.label = "CMRTest-renamed-" + Guid.NewGuid();
        _ = scene.AddGrowingZone(label, scene.Cells(1, 1, offsetX: 3));
        var loaded = LoadTrigger(scene, xml);

        Expect.IsNull(loaded!.Stockpile);
    }

    // Per-colonist targets

    private static Faction OtherHumanlikeFaction() =>
        Find.FactionManager.AllFactionsListForReading.First(f =>
            !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && !f.defeated
        );

    private static Pawn SpawnHosted(ManagerScene scene, GuestStatus status, int index)
    {
        var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, OtherHumanlikeFaction());
        pawn.guest.SetGuestStatus(Faction.OfPlayer, status);
        return scene.SpawnPawn(pawn, scene.Cells(1, 1, 30 + index, 30).First());
    }

    private static Pawn SpawnVisitor(ManagerScene scene) =>
        scene.SpawnPawn(
            PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, OtherHumanlikeFaction()),
            scene.Cells(1, 1, 36, 30).First()
        );

    private static Trigger_Threshold AddPerColonistTrigger(
        ManagerScene scene,
        out TestManagerJobA job,
        float perColonist,
        int baseCount
    )
    {
        var trigger = AddTrigger(scene, out job);
        trigger.TargetMode = Trigger_Threshold.TargetModes.Scaled;
        trigger.TargetPerUnit = perColonist;
        trigger.TargetBase = baseCount;
        scene.Manager.Population.Invalidate();
        return trigger;
    }

    private static TargetScaler_Colonists Colonists(Trigger_Threshold trigger) =>
        (TargetScaler_Colonists)trigger.Scaler;

    private static Trigger_Threshold AddScaledTrigger<T>(
        ManagerScene scene,
        TargetScalerDef def,
        out T scaler
    )
        where T : TargetScaler
    {
        var trigger = AddTrigger(scene, out _);
        trigger.ScaleWith(def);
        trigger.TargetPerUnit = 1f;
        trigger.TargetBase = 0;
        scaler = (T)trigger.Scaler;
        return trigger;
    }

    [Test]
    public static void NewTriggerScalesWithColonists()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, trigger.TargetMode);
        Expect.AreEqual(TargetScalerDefOf.CM_TargetScaler_Colonists, trigger.Scaler.def);
        Expect.IsTrue(trigger.Scaler is TargetScaler_Colonists);
    }

    [Test]
    public static void PerColonistTargetGrowsWithTheColony()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 2f, 3);
        var colonists = scene.Manager.Population.Colonists;
        Expect.AreEqual((2 * colonists) + 3, trigger.TargetCount);

        _ = scene.SpawnColonist(scene.Cells(1, 1, 30, 32).First());
        scene.Manager.Population.Invalidate();

        Expect.AreEqual(colonists + 1, trigger.ScaleCount);
        Expect.AreEqual((2 * (colonists + 1)) + 3, trigger.TargetCount);
        Expect.AreEqual((2 * (colonists + 1)) + 3, trigger.EffectiveTargetCount);
    }

    [Test]
    public static void PerColonistPopulationIsCachedUntilInvalidated()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 1f, 0);
        var before = trigger.ScaleCount;

        _ = scene.SpawnColonist(scene.Cells(1, 1, 30, 32).First());

        Expect.AreEqual(before, trigger.ScaleCount);
        scene.Manager.Population.Invalidate();
        Expect.AreEqual(before + 1, trigger.ScaleCount);
    }

    [Test]
    public static void TamedAnimalTargetCountsTheColonysAnimalsOfTheChosenKind()
    {
        using var scene = new ManagerScene();
        var trigger = AddScaledTrigger<TargetScaler_TamedAnimals>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_TamedAnimals,
            out var animals
        );
        var muffalo = PawnKindDefOf.Muffalo;
        var tamedBefore = trigger.ScaleCount;
        animals.SelectRace(muffalo.race);
        var muffaloBefore = trigger.ScaleCount;
        animals.SelectDiet(DietCategory.Carnivorous);
        var carnivoresBefore = trigger.ScaleCount;

        var cells = scene.Cells(4, 1, 30, 34).ToList();
        _ = scene.SpawnAnimal(muffalo, cells[0], Faction.OfPlayer);
        _ = scene.SpawnAnimal(muffalo, cells[1], Faction.OfPlayer);
        var wolf = PawnKindDef.Named("Wolf_Timber");
        _ = scene.SpawnAnimal(wolf, cells[2], Faction.OfPlayer);
        _ = scene.SpawnAnimal(muffalo, cells[3]);

        animals.SelectAll();
        Expect.AreEqual(tamedBefore + 3, trigger.ScaleCount, "A wild muffalo isn't tamed");
        animals.SelectRace(muffalo.race);
        Expect.AreEqual(muffaloBefore + 2, trigger.ScaleCount);
        Expect.AreEqual(trigger.ScaleCount, trigger.TargetCount);
        animals.SelectDiet(DietCategory.Carnivorous);
        Expect.AreEqual(
            DietCategory.Carnivorous,
            wolf.race.race.ResolvedDietCategory,
            "The timber wolf the test spawns is a carnivore"
        );
        Expect.AreEqual(carnivoresBefore + 1, trigger.ScaleCount);
    }

    [Test]
    public static void TamedAnimalCountIsCachedUntilInvalidated()
    {
        using var scene = new ManagerScene();
        var trigger = AddScaledTrigger<TargetScaler_TamedAnimals>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_TamedAnimals,
            out var animals
        );
        var before = trigger.ScaleCount;

        _ = scene.SpawnAnimal(
            PawnKindDefOf.Muffalo,
            scene.Cells(1, 1, 30, 34).First(),
            Faction.OfPlayer
        );

        Expect.AreEqual(before, trigger.ScaleCount);
        animals.Invalidate();
        Expect.AreEqual(before + 1, trigger.ScaleCount);
    }

    [Test]
    public static void TamedAnimalTargetNamesTheChosenKind()
    {
        using var scene = new ManagerScene();
        var trigger = AddScaledTrigger<TargetScaler_TamedAnimals>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_TamedAnimals,
            out var animals
        );
        trigger.TargetPerUnit = 3f;

        Expect.AreEqual("tamed animal", animals.UnitLabel);
        animals.SelectDiet(DietCategory.Herbivorous);
        Expect.AreEqual("herbivore", animals.UnitLabel);
        Expect.AreEqual("herbivores", animals.UnitLabelPlural);
        animals.SelectRace(PawnKindDefOf.Muffalo.race);
        Expect.AreEqual(PawnKindDefOf.Muffalo.race.label, animals.UnitLabel);
        Expect.IsTrue(
            trigger.ScaledFormula.StartsWith("Target: 3 × ", StringComparison.Ordinal),
            trigger.ScaledFormula
        );
    }

    [Test]
    public static void BedTargetCountsTheSleepingPlacesOfTheChosenKinds()
    {
        using var scene = new ManagerScene();
        var trigger = AddScaledTrigger<TargetScaler_Beds>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_Beds,
            out var beds
        );
        Expect.AreEqual(TargetScaler_Beds.BedKinds.Colonist, beds.Counted);
        var colonistBefore = trigger.ScaleCount;
        beds.Counted = TargetScaler_Beds.BedKinds.Prisoner;
        var prisonerBefore = trigger.ScaleCount;
        beds.Counted = TargetScaler_Beds.BedKinds.Medical;
        var medicalBefore = trigger.ScaleCount;

        IntVec3 Cell(int index)
        {
            return scene.Cells(1, 1, -20 + (3 * index), -20).First();
        }

        var single = (Building_Bed)scene.SpawnBuilding(ThingDefOf.Bed, Cell(0));
        var doubleBed = (Building_Bed)scene.SpawnBuilding(ThingDef.Named("DoubleBed"), Cell(1));
        var prisonerBed = (Building_Bed)scene.SpawnBuilding(ThingDefOf.Bed, Cell(2));
        prisonerBed.ForOwnerType = BedOwnerType.Prisoner;
        var medicalBed = (Building_Bed)scene.SpawnBuilding(ThingDefOf.Bed, Cell(3));
        medicalBed.Medical = true;
        Expect.AreEqual(2, doubleBed.SleepingSlotsCount, "A double bed sleeps two");
        Expect.AreEqual(TargetScaler_Beds.BedKinds.Colonist, TargetScaler_Beds.KindOf(single));

        beds.Counted = TargetScaler_Beds.BedKinds.Colonist;
        Expect.AreEqual(colonistBefore + 3, trigger.ScaleCount, "One single and one double bed");
        beds.Counted = TargetScaler_Beds.BedKinds.Prisoner;
        Expect.AreEqual(prisonerBefore + 1, trigger.ScaleCount);
        beds.Counted = TargetScaler_Beds.BedKinds.Medical;
        Expect.AreEqual(medicalBefore + 1, trigger.ScaleCount);
        beds.Counted = TargetScaler_Beds.BedKinds.Colonist | TargetScaler_Beds.BedKinds.Medical;
        Expect.AreEqual(colonistBefore + medicalBefore + 4, trigger.ScaleCount);
        Expect.AreEqual(trigger.ScaleCount, trigger.TargetCount);
    }

#if !v1_5
    [Test]
    public static void GravshipTargetCountsNobodyWithoutAGravEngine()
    {
        if (!ModsConfig.OdysseyActive)
        {
            Test.Skip("Odyssey isn't active.");
        }
        using var scene = new ManagerScene();
        Expect.IsNull(
            GravshipUtility.GetPlayerGravEngine_NewTemp(scene.Map),
            "The test map has no grav engine"
        );
        var trigger = AddScaledTrigger<TargetScaler_GravshipCrew>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_GravshipCrew,
            out _
        );
        trigger.TargetBase = 5;

        Expect.AreEqual(0, trigger.ScaleCount);
        Expect.AreEqual(5, trigger.TargetCount);
    }
#endif

    [Test]
    public static void ChangingTheScalerKeepsTheTargetAboutWhereItIs()
    {
        using var scene = new ManagerScene();
        var cells = scene.Cells(6, 1, 30, 36).ToList();
        for (var i = 0; i < 4; i++)
        {
            _ = scene.SpawnAnimal(PawnKindDefOf.Muffalo, cells[i], Faction.OfPlayer);
        }
        var trigger = AddTrigger(scene, out _);
        trigger.TargetCount = 100;
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Colonists);
        var target = trigger.TargetCount;

        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);

        Expect.AreEqual(TargetScalerDefOf.CM_TargetScaler_TamedAnimals, trigger.Scaler.def);
        Expect.IsTrue(trigger.ScaleCount >= 4);
        Expect.IsTrue(
            trigger.TargetCount >= target && trigger.TargetCount < target + trigger.ScaleCount,
            $"the target ({trigger.TargetCount}) stays at about {target}"
        );
    }

    [Test]
    public static void ScalingWithTheSameScalerKeepsItsSettings()
    {
        using var scene = new ManagerScene();
        var trigger = AddScaledTrigger<TargetScaler_Beds>(
            scene,
            TargetScalerDefOf.CM_TargetScaler_Beds,
            out var beds
        );
        beds.Counted = TargetScaler_Beds.BedKinds.Animal;

        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);

        Expect.IsTrue(ReferenceEquals(beds, trigger.Scaler), "the scaler is kept");
        Expect.AreEqual(TargetScaler_Beds.BedKinds.Animal, beds.Counted);
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public static void PerColonistTargetCountsPrisonersAndGuestsOnlyWhenAskedTo(
        bool prisoners,
        bool guests
    )
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 1f, 0);
        var colonists = scene.Manager.Population.Colonists;
        var population = scene.Manager.Population;
        var prisonersBefore = population.Prisoners;
        var guestsBefore = population.Guests;
        _ = SpawnHosted(scene, GuestStatus.Prisoner, 0);
        _ = SpawnHosted(scene, GuestStatus.Prisoner, 1);
        _ = SpawnHosted(scene, GuestStatus.Guest, 2);
        _ = SpawnVisitor(scene);
        population.Invalidate();

        Colonists(trigger).CountsPrisoners = prisoners;
        Colonists(trigger).CountsGuests = guests;

        Expect.AreEqual(colonists, population.Colonists, "Hosted pawns aren't colonists");
        Expect.AreEqual(prisonersBefore + 2, population.Prisoners);
        Expect.AreEqual(guestsBefore + 1, population.Guests, "A visitor isn't a guest");
        var expected =
            colonists + (prisoners ? prisonersBefore + 2 : 0) + (guests ? guestsBefore + 1 : 0);
        Expect.AreEqual(expected, trigger.ScaleCount);
        Expect.AreEqual(expected, trigger.TargetCount);
    }

    [Test]
    public static void PerColonistFormulaNamesTheCountedPeople()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 15f, 10);
        var colonists = scene.Manager.Population.Colonists;

        var formula = trigger.ScaledFormula;
        Expect.IsTrue(
            formula.Contains(
                $"15 × {colonists} colonists + 10 = {trigger.TargetCount}",
                StringComparison.Ordinal
            ),
            formula
        );

        Colonists(trigger).CountsPrisoners = true;
        formula = trigger.ScaledFormula;
        Expect.IsTrue(formula.Contains("prisoners", StringComparison.Ordinal), formula);
        Expect.IsTrue(formula.EndsWith($"= {trigger.TargetCount}", StringComparison.Ordinal));
    }

    [TestCase(false, false, TargetScaler_Colonists.CountedPeople.Colonists)]
    [TestCase(true, false, TargetScaler_Colonists.CountedPeople.ColonistsAndPrisoners)]
    [TestCase(false, true, TargetScaler_Colonists.CountedPeople.ColonistsAndGuests)]
    [TestCase(true, true, TargetScaler_Colonists.CountedPeople.Everyone)]
    public static void CountedPeopleMatchesThePrisonerAndGuestSettings(
        bool prisoners,
        bool guests,
        TargetScaler_Colonists.CountedPeople people
    )
    {
        using var scene = new ManagerScene();
        var colonists = Colonists(AddPerColonistTrigger(scene, out _, 1f, 0));

        colonists.CountsPrisoners = prisoners;
        colonists.CountsGuests = guests;
        Expect.AreEqual(people, colonists.Counted);

        colonists.CountsPrisoners = !prisoners;
        colonists.CountsGuests = !guests;
        colonists.Counted = people;
        Expect.AreEqual(prisoners, colonists.CountsPrisoners);
        Expect.AreEqual(guests, colonists.CountsGuests);
    }

    [Test]
    public static void TargetLabelSaysHowAPerColonistTargetIsSet()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 10f, 5);
        trigger.Op = Trigger_Threshold.Ops.LowerThan;
        var op = trigger.OpString;

        var colonists = scene.Manager.Population.Colonists;
        var people = colonists == 1 ? "1 colonist" : $"{colonists} colonists";
        Expect.AreEqual(
            $"{op} {trigger.TargetCount} (10 × {people} (={trigger.TargetCount - 5}) + 5)",
            trigger.TargetLabel
        );
        Expect.AreEqual($"{op} {trigger.TargetCount}", trigger.ShortTargetLabel);

        trigger.TargetCount = 35;

        Expect.AreEqual($"{op} 35", trigger.TargetLabel);
        Expect.AreEqual($"{op} 35", trigger.ShortTargetLabel);
    }

    [Test]
    public static void StateComparesTheCountWithThePerColonistTarget()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 0f, 61);
        _ = CountSynchronously(trigger, 60);
        trigger.Op = Trigger_Threshold.Ops.LowerThan;
        Expect.IsTrue(trigger.State);

        trigger.TargetBase = 60;

        Expect.IsFalse(trigger.State);
    }

    [Test]
    public static void SettingTheTargetCountSwitchesToAFixedTarget()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out _, 5f, 0);

        trigger.TargetCount = 42;

        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, trigger.TargetMode);
        Expect.AreEqual(42, trigger.TargetCount);
    }

    [Test]
    public static void SwitchingTargetModesKeepsTheTargetAboutWhereItIs()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out _);
        _ = scene.SpawnColonist(scene.Cells(1, 1, 30, 32).First());
        scene.Manager.Population.Invalidate();
        var population = trigger.ScaleCount;
        trigger.TargetCount = 10 * population;

        trigger.TargetMode = Trigger_Threshold.TargetModes.Scaled;

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, trigger.TargetMode);
        Expect.AreEqual(0, trigger.TargetBase);
        Expect.AreEqual(10 * population, trigger.TargetCount);

        trigger.TargetBase = 7;
        var perColonistTarget = trigger.TargetCount;
        trigger.TargetMode = Trigger_Threshold.TargetModes.Fixed;

        Expect.AreEqual(perColonistTarget, trigger.TargetCount);
    }

    [Test]
    public static void PerColonistTargetIsSavedAndLoaded()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out var job, 1.5f, 12);
        Colonists(trigger).CountsPrisoners = true;
        Colonists(trigger).CountsGuests = true;

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loaded!.TargetMode);
        Expect.AreEqual(1.5f, loaded.TargetPerUnit);
        Expect.AreEqual(12, loaded.TargetBase);
        Expect.IsTrue(Colonists(loaded).CountsPrisoners);
        Expect.IsTrue(Colonists(loaded).CountsGuests);
    }

    [Test]
    public static void TamedAnimalTargetIsSavedAndLoaded()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        trigger.TargetPerUnit = 4.5f;
        ((TargetScaler_TamedAnimals)trigger.Scaler).SelectRace(PawnKindDefOf.Muffalo.race);

        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var loaded = LoadTrigger(scene, xml);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loaded!.TargetMode);
        Expect.AreEqual(4.5f, loaded.TargetPerUnit);
        var animals = loaded.Scaler as TargetScaler_TamedAnimals;
        Expect.IsNotNull(animals);
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Race, animals!.Selection);
        Expect.AreEqual(PawnKindDefOf.Muffalo.race, animals.Race);

        animals.SelectDiet(DietCategory.Omnivorous);
        (xml, _) = SaveTriggerJob(scene, loaded, job);
        animals = LoadTrigger(scene, xml)!.Scaler as TargetScaler_TamedAnimals;
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Diet, animals!.Selection);
        Expect.AreEqual(DietCategory.Omnivorous, animals.Diet);
    }

    [Test]
    public static void TargetSavedPerColonistBeforeScalersLoadsScaledWithColonists()
    {
        using var scene = new ManagerScene();
        var trigger = AddPerColonistTrigger(scene, out var job, 2.5f, 8);
        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        // the format a target per colonist was saved in before it could scale with anything else
        var legacy = Regex
            .Replace(
                xml,
                @"<targetScaler\b.*?</targetScaler>",
                "<perColonistCountsGuests>True</perColonistCountsGuests>",
                RegexOptions.Singleline
            )
            .Replace(
                "<targetMode>Scaled</targetMode>",
                "<targetMode>PerColonist</targetMode>",
                StringComparison.Ordinal
            )
            .Replace("targetPerUnit>", "targetPerColonist>", StringComparison.Ordinal);
        Expect.IsTrue(legacy.Contains("<targetPerColonist>2.5<", StringComparison.Ordinal), legacy);
        Expect.IsFalse(legacy.Contains("targetScaler", StringComparison.Ordinal), legacy);

        var loaded = LoadTrigger(scene, legacy);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loaded!.TargetMode);
        Expect.AreEqual(2.5f, loaded.TargetPerUnit);
        Expect.AreEqual(8, loaded.TargetBase);
        Expect.IsFalse(Colonists(loaded).CountsPrisoners);
        Expect.IsTrue(Colonists(loaded).CountsGuests);
    }

    [TestCase(false)]
    [TestCase(true)]
    [WarningsAllowed(RemovedModScaler.Warning)]
    public static void TargetScaledByARemovedModsScalerLoadsScaledWithColonistsWithoutErrors(
        bool classIsLoaded
    )
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);
        trigger.TargetPerUnit = 2.5f;
        trigger.TargetBase = 8;
        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        var saved = RemovedModScaler.ReplaceScalersIn(xml, classIsLoaded);

        Trigger_Threshold? loaded = null;
        var errors = ManagerScene.CaptureErrors(() => loaded = LoadTrigger(scene, saved));

        Expect.AreEqual("", string.Join("\n", errors));
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, loaded!.TargetMode);
        Expect.AreEqual(2.5f, loaded.TargetPerUnit);
        Expect.AreEqual(8, loaded.TargetBase);
        Expect.ReferencesAreEqual(TargetScalerDefOf.CM_TargetScaler_Colonists, loaded.Scaler.def);
    }

    [Test]
    public static void JobSavedWithoutATargetModeLoadsWithItsFixedTarget()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.TargetCount = 77;
        var (xml, _) = SaveTriggerJob(scene, trigger, job);
        Expect.IsFalse(xml.Contains("<targetMode>", StringComparison.Ordinal));

        var loaded = LoadTrigger(scene, xml);

        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, loaded!.TargetMode);
        Expect.AreEqual(77, loaded.TargetCount);
    }
}
