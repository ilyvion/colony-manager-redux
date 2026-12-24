// TriggerThresholdMissingDefsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading a <see cref="Trigger_Threshold"/> whose threshold filter or target scaler refers to
/// defs of a mod that was removed.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TriggerThresholdMissingDefsSceneTests
{
    private const string Warning = "no longer loaded";
    private const string MissingSpecialFilter = "RemovedMod_SpecialFilter";
    private const int SteelCount = 60;

    private static Trigger_Threshold AddTrigger(ManagerScene scene, out TestManagerJobA job)
    {
        job = scene.AddJob<TestManagerJobA>();
        var trigger = new Trigger_Threshold(job);
        job.SetTrigger(trigger);
        return trigger;
    }

    /// <summary>
    /// Adds a trigger that allows only steel, counting a stockpile with steel and wood in it.
    /// </summary>
    private static Trigger_Threshold AddSteelTrigger(ManagerScene scene, out TestManagerJobA job)
    {
        var stockpile = scene.AddStockpile(scene.Cells(2, 1));
        var cells = stockpile.Cells.ToList();
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[0], SteelCount);
        _ = scene.SpawnThing(ThingDefOf.WoodLog, cells[1], 25);
        var trigger = AddTrigger(scene, out job);
        trigger.Stockpile = stockpile;
        trigger.CountAllOnMap = false;
        trigger.ThresholdFilter.SetAllow(ThingDefOf.Steel, true);
        return trigger;
    }

    private static string Save(ManagerScene scene, TestManagerJobA job) =>
        ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );

    private static TestManagerJobA Load(ManagerScene scene, string xml)
    {
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return (TestManagerJobA)loaded.Jobs.Single();
    }

    private static Trigger_Threshold TriggerOf(TestManagerJobA job) =>
        (Trigger_Threshold)job.Trigger!;

    private static void ExpectSavesAndLoadsAgainWithoutProblems(
        ManagerScene scene,
        TestManagerJobA job
    )
    {
        var xml = Save(scene, job);
        Expect.IsFalse(xml.Contains(">null</li>", StringComparison.Ordinal), xml);
        RemovedMod.ExpectNoProblems(() => Load(scene, xml));
    }

    [Test]
    [WarningsAllowed(Warning)]
    public static void AMissingRaceMakesTheTargetScaleWithAllTamedAnimals()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        trigger.TargetPerUnit = 4.5f;
        ((TargetScaler_TamedAnimals)trigger.Scaler).SelectRace(PawnKindDefOf.Muffalo.race);
        var xml = RemovedMod.Rename(Save(scene, job), PawnKindDefOf.Muffalo.race.defName);

        var loaded = job;
        RemovedMod.ExpectOneWarning(() => loaded = Load(scene, xml), RemovedMod.DefName, Warning);

        Expect.AreEqual(4.5f, TriggerOf(loaded).TargetPerUnit);
        var animals = (TargetScaler_TamedAnimals)TriggerOf(loaded).Scaler;
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.All, animals.Selection);
        ExpectSavesAndLoadsAgainWithoutProblems(scene, loaded);
    }

    // The race stays saved after another choice is made.
    [Test]
    public static void AMissingRaceThatIsNotCountedLoadsSilently()
    {
        using var scene = new ManagerScene();
        var trigger = AddTrigger(scene, out var job);
        trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        var scaler = (TargetScaler_TamedAnimals)trigger.Scaler;
        scaler.SelectRace(PawnKindDefOf.Muffalo.race);
        scaler.SelectDiet(DietCategory.Omnivorous);
        var xml = RemovedMod.Rename(Save(scene, job), PawnKindDefOf.Muffalo.race.defName);

        var loaded = job;
        RemovedMod.ExpectNoProblems(() => loaded = Load(scene, xml));

        var animals = (TargetScaler_TamedAnimals)TriggerOf(loaded).Scaler;
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Diet, animals.Selection);
    }

    [Test]
    [WarningsAllowed(Warning)]
    public static void MissingDefsAreLeftOutOfTheFilterWithOneWarning()
    {
        using var scene = new ManagerScene();
        var filter = AddSteelTrigger(scene, out var job).ThresholdFilter;
        filter.SetAllow(ThingDefOf.WoodLog, true);
        filter.SetAllow(ThingDefOf.Gold, true);
        filter.SetAllow(SpecialThingFilterDefOf.AllowFresh, false);
        var xml = RemovedMod.Rename(Save(scene, job), ThingDefOf.WoodLog.defName);
        // Saved by a game that had loaded a missing def before.
        xml = RemovedMod.Rename(xml, ThingDefOf.Gold.defName, "null");
        xml = RemovedMod.Rename(
            xml,
            SpecialThingFilterDefOf.AllowFresh.defName,
            MissingSpecialFilter
        );

        var loaded = job;
        RemovedMod.ExpectOneWarning(
            () => loaded = Load(scene, xml),
            job.GetUniqueLoadID(),
            RemovedMod.DefName,
            MissingSpecialFilter
        );

        filter = TriggerOf(loaded).ThresholdFilter;
        Expect.That(() => filter.AllowedThingDefs.SequenceEqual([ThingDefOf.Steel]));
        Expect.AreEqual(SteelCount, TriggerOf(loaded).GetCurrentCount(cached: false));
        ExpectSavesAndLoadsAgainWithoutProblems(scene, loaded);
    }

    [Test]
    [WarningsAllowed(Warning)]
    public static void AFilterThatAllowedOnlyAMissingDefCountsNothing()
    {
        using var scene = new ManagerScene();
        _ = AddSteelTrigger(scene, out var job);
        var xml = RemovedMod.Rename(Save(scene, job), ThingDefOf.Steel.defName);

        var loaded = job;
        RemovedMod.ExpectOneWarning(() => loaded = Load(scene, xml), RemovedMod.DefName);

        Expect.AreEqual(0, TriggerOf(loaded).GetCurrentCount(cached: false));
        Expect.IsFalse(TriggerOf(loaded).IsValid, "The filter allows nothing");
        ExpectSavesAndLoadsAgainWithoutProblems(scene, loaded);
    }
}
