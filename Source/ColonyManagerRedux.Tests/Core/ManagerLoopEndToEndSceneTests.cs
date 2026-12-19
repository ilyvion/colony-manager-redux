// ManagerLoopEndToEndSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The whole manager loop driven by game ticks: a colonist picking up the managing work and
/// walking to a station, or a powered AI manager, running a real job's gather and execute
/// phases, and the job's history recording the result.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerLoopEndToEndSceneTests
{
    private const ulong Seed = 20261219;
    private const int MaxRunTicks = 15000;

    private static WorkTypeDef Managing => DefDatabase<WorkTypeDef>.GetNamed("Managing");

    private static ThingDef ManagingSpot => DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot");
    private static ThingDef AIManager => DefDatabase<ThingDef>.GetNamed("CM_AIManager");
    private static ThingDef Stove => DefDatabase<ThingDef>.GetNamed("FueledStove");
    private static RecipeDef CookSimpleMeal => DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static ManagerScene NewScene()
    {
        var scene = new ManagerScene();
        scene.DisableRandomEvents();
        scene.DisableAutosave();
        scene.UseOwnRand(Seed);
        return scene;
    }

    private static bool RunFinished(ManagerScene scene, ManagerJob job) =>
        !job.ShouldDoNow && !scene.Manager.JobTracker.IsRunningJobs;

    /// <summary>
    /// A colonist who only does managing work, with full needs and no time off, so the work
    /// giver is what it picks.
    /// </summary>
    private static Pawn SpawnManager(ManagerScene scene, IntVec3 cell)
    {
        var pawn = scene.SpawnColonist(
            cell,
            accept: p =>
                !p.WorkTypeIsDisabled(Managing)
                && !ManagerStatDefOf.ManagingSpeed.Worker.IsDisabledFor(p)
        );
        pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
        foreach (var workType in DefDatabase<WorkTypeDef>.AllDefs)
        {
            pawn.workSettings.SetPriority(workType, 0);
        }
        pawn.workSettings.SetPriority(Managing, 1);
        TestScene.SetTimetableToAnything(pawn);
        foreach (var need in pawn.needs.AllNeeds)
        {
            need.CurLevelPercentage = 1f;
        }
        return pawn;
    }

    private static Building_AIManager SpawnPoweredAIManager(ManagerScene scene)
    {
        var aiManager = (Building_AIManager)
            scene.SpawnBuilding(AIManager, scene.Cells(1, 1, -14, 8).First());
        aiManager.PowerTrader.PowerOn = true;
        return aiManager;
    }

    private static Mineable SpawnSteelVein(ManagerScene scene) =>
        (Mineable)scene.SpawnThing(SceneJobs.SteelVein, scene.Cells(1, 1, 14, -10).First());

    [Test]
    public static IEnumerator ColonistWalksToTheStationAndDesignatesAVein()
    {
        using var scene = NewScene();
        var vein = SpawnSteelVein(scene);
        var job = scene.AddMiningJob();
        job.Untouch();
        var spot = scene.SpawnBuilding(ManagingSpot, scene.Cells(1, 1, -12, 6).First());
        var pawn = SpawnManager(scene, scene.Cells(1, 1, 8, -8).First());
        Expect.AreNotEqual(spot.InteractionCell, pawn.Position, "The colonist starts elsewhere.");

        var managedAtStation = false;
        yield return TestScene.TickUntil(
            () =>
            {
                managedAtStation |=
                    pawn.CurJobDef == ManagerJobDefOf.ManagingAtManagingStation
                    && pawn.CurJob.targetA.Thing == spot
                    && pawn.Position == spot.InteractionCell;
                return RunFinished(scene, job);
            },
            MaxRunTicks,
            () => $"the mining job was run (pawn is doing {pawn.CurJobDef?.defName ?? "nothing"})"
        );

        Expect.IsTrue(managedAtStation, "The colonist managed at the station's interaction cell.");
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationAt(vein.Position, DesignationDefOf.Mine),
            "The run designated the vein for mining."
        );
        Expect.Any(scene.NewLogs, l => l.IsForJob(job) && l.WorkDone, "The run was logged.");
    }

    [Test]
    public static IEnumerator AIManagerAddsABillForAProductionJob()
    {
        using var scene = NewScene();
        var stove = (Building_WorkTable)
            scene.SpawnBuilding(Stove, scene.Cells(1, 1, offsetX: -10, offsetZ: -6).First());
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = CookSimpleMeal;
        job.TriggerThreshold.TargetCount = 30;
        job.Untouch();
        var aiManager = SpawnPoweredAIManager(scene);

        var aiManagerRan = false;
        yield return TestScene.TickUntil(
            () =>
            {
                aiManagerRan |= aiManager.IsRunningWork;
                return RunFinished(scene, job);
            },
            MaxRunTicks,
            "the production job was run"
        );

        Expect.IsTrue(aiManagerRan, "The AI manager ran the job.");
        var bill = job.ManagedBills.SingleOrDefault(b => b.billStack == stove.billStack);
        Expect.IsNotNull(bill, "The run added a managed bill to the stove.");
        Expect.AreEqual(CookSimpleMeal, bill?.recipe);
        Expect.Any(scene.NewLogs, l => l.IsForJob(job) && l.WorkDone, "The run was logged.");
    }

    [Test]
    public static IEnumerator HistoryRecordsWhatARunDesignated()
    {
        using var scene = NewScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.RecordHistoricalData,
            v => settings.RecordHistoricalData = v,
            true
        );
        var vein = SpawnSteelVein(scene);
        var job = scene.AddMiningJob();
        job.Untouch();
        _ = SpawnPoweredAIManager(scene);

        yield return TestScene.TickUntil(
            () => RunFinished(scene, job),
            MaxRunTicks,
            "the mining job was run"
        );
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationAt(vein.Position, DesignationDefOf.Mine),
            "The run designated the vein for mining."
        );

        var designated = job.CompOfType<CompManagerJobHistory>()!
            .History._chapters.Single(c =>
                c.def == ManagerJobHistoryChapterDefOf.CM_HistoryDesignated
            );
        var dayPage = designated.counts[(int)Period.Day];
        var entriesBefore = dayPage.Size;
        yield return TestScene.TickUntil(
            () => dayPage.Size > entriesBefore,
            History.PeriodTickInterval(Period.Day) * 2,
            "the history recorded a day entry"
        );

        Expect.AreEqual(job.GetCountInMineral(vein), dayPage.Back());
    }
}
