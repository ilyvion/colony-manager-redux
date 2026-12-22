// BuildingAIManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>The AI manager's power draw and glow colour on a real map.</summary>
[TestFixture(TestType.Playing)]
internal sealed class BuildingAIManagerSceneTests
{
    [Test]
    public static void OffTicksLeaveTheLastDecidedPowerDraw()
    {
        using var scene = new ManagerScene();
        var tickManager = Find.TickManager;
        scene.Set(
            () => tickManager.TicksGame,
            tickManager.DebugSetTicksGame,
            (tickManager.TicksGame / 250 * 250) + 251
        );
        var aiManager = (Building_AIManager)
            scene.SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
                scene.Cells(2, 2, offsetX: -12).First()
            );
        aiManager.PowerTrader.PowerOn = true;
        var fullPower = -aiManager.PowerTrader.Props.PowerConsumption;
        aiManager.PowerTrader.PowerOutput = fullPower;

        aiManager.DoTick();

        Expect.AreEqual(fullPower, aiManager.PowerTrader.PowerOutput);
    }

    [Test]
    public static void BlinkingLeavesTheGameRandomNumberGeneratorAlone()
    {
        using var scene = new ManagerScene();
        var tickManager = Find.TickManager;
        scene.Set(
            () => tickManager.TicksGame,
            tickManager.DebugSetTicksGame,
            (tickManager.TicksGame / 250 * 250) + 251
        );
        var aiManager = PoweredAIManager(scene, -18);
        const int Seed = 1234;

        Rand.PushState(Seed);
        int expected;
        try
        {
            expected = Rand.Int;
        }
        finally
        {
            Rand.PopState();
        }

        Rand.PushState(Seed);
        int actual;
        try
        {
            aiManager.DoTick();
            actual = Rand.Int;
        }
        finally
        {
            Rand.PopState();
        }

        Expect.AreEqual(expected, actual);
    }

    [Test]
    public static void AIManagerIdlesWhileAPawnIsManaging()
    {
        using var scene = new ManagerScene();
        SetWorkCheckTick(scene);
        var (managing, _, spot, _) = WorkGiverManageSceneTests.TwoPawnsAndTwoSpots(scene);
        WorkGiverManageSceneTests.StartManaging(managing, spot);
        var aiManager = PoweredAIManager(scene, -18);

        aiManager.DoTick();

        Expect.AreEqual(
            -aiManager.PowerTrader.Props.idlePowerDraw,
            aiManager.PowerTrader.PowerOutput
        );
        Expect.AreNotEqual(Color.green, aiManager.PrimaryColour);
    }

    [Test]
    public static void AIManagerIdlesWhileAnotherAIManagerIsRunning()
    {
        using var scene = new ManagerScene();
        SetWorkCheckTick(scene);
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var running = PoweredAIManager(scene, -18);
        var waiting = PoweredAIManager(scene, -14);
        try
        {
            running.DoTick();
            Expect.IsTrue(running.IsRunningWork, "The first AI manager started a run.");

            waiting.DoTick();

            Expect.IsFalse(waiting.IsRunningWork);
            Expect.AreEqual(
                -waiting.PowerTrader.Props.idlePowerDraw,
                waiting.PowerTrader.PowerOutput
            );
        }
        finally
        {
            running.RunningWork?.Cancel();
        }
    }

    [Test]
    public static void ARunningAIManagerBlocksPawnsEvenAfterLosingPower()
    {
        using var scene = new ManagerScene();
        SetWorkCheckTick(scene);
        var (pawn, _, spot, _) = WorkGiverManageSceneTests.TwoPawnsAndTwoSpots(scene);
        var job = scene.Manager.JobTracker.JobList.OfType<TestManagerJobA>().Single();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        var aiManager = PoweredAIManager(scene, -18);
        try
        {
            aiManager.DoTick();
            Expect.IsTrue(aiManager.IsRunningWork, "The AI manager started a run.");
            aiManager.PowerTrader.PowerOn = false;
            aiManager.Powered = false;

            Expect.IsFalse(new WorkGiver_Manage().HasJobOnThing(pawn, spot, true));
        }
        finally
        {
            aiManager.RunningWork?.Cancel();
        }
    }

    [Test]
    public static void LosingPowerPausesARunningGather() =>
        AssertRunIsPausedAndContinued(
            TestManagerJob.Mode.WaitDuringGather,
            aiManager => aiManager.PowerTrader.PowerOn = false
        );

    [Test]
    public static void LosingPowerPausesARunningExecute() =>
        AssertRunIsPausedAndContinued(
            TestManagerJob.Mode.WaitDuringExecute,
            aiManager => aiManager.PowerTrader.PowerOn = false
        );

    [Test]
    public static void DespawningPausesARunningGather() =>
        AssertRunIsPausedAndContinued(
            TestManagerJob.Mode.WaitDuringGather,
            aiManager => aiManager.DeSpawn()
        );

    [Test]
    public static void DespawningPausesARunningExecute() =>
        AssertRunIsPausedAndContinued(
            TestManagerJob.Mode.WaitDuringExecute,
            aiManager => aiManager.DeSpawn()
        );

    [Test]
    public static void AnAIManagerGoesOnToTheNextJobWhenItsJobIsSuspended() =>
        AssertGoesOnToTheNextJob((_, job) => job.IsSuspended = true);

    [Test]
    [WarningsAllowed("over the time limit")]
    public static void AnAIManagerGoesOnToTheNextJobWhenItsJobIsOverTheTimeLimit() =>
        AssertGoesOnToTheNextJob(
            (scene, _) =>
            {
                var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
                coroutines.GameComponentTick();
                // Keeps the clock on a tick on which AI managers look for work.
                scene.SkipTicks(ColonyManagerReduxMod.Settings.JobTimeLimitTicks + 250);
                scene.Manager.MapComponentTick();
            }
        );

    private static void AssertGoesOnToTheNextJob(Action<ManagerScene, TestManagerJob> stop)
    {
        using var scene = new ManagerScene();
        SetWorkCheckTick(scene);
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.WaitDuringGather;
        job.Untouch();
        var next = scene.AddJob<TestManagerJobB>();
        next.Behavior = TestManagerJob.Mode.WaitDuringGather;
        next.Untouch();
        var aiManager = PoweredAIManager(scene, -18);
        try
        {
            aiManager.DoTick();
            Expect.AreEqual(job, aiManager.RunningWork?.CurrentJob);

            stop(scene, job);
            Expect.IsFalse(aiManager.IsRunningWork, "The run has ended.");

            // One work check notices that the run has ended, and the next looks for work.
            aiManager.DoTick();
            aiManager.DoTick();
            Expect.AreEqual(next, aiManager.RunningWork?.CurrentJob);
        }
        finally
        {
            aiManager.RunningWork?.Cancel();
        }
    }

    // Starts a run on a powered AI manager and lets it reach the job's waiting phase, then
    // applies stop and ticks the AI manager if it is still spawned. Another AI manager then has to
    // finish the same run.
    private static void AssertRunIsPausedAndContinued(
        TestManagerJob.Mode mode,
        Action<Building_AIManager> stop
    )
    {
        using var scene = new ManagerScene();
        SetWorkCheckTick(scene);
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = mode;
        job.Untouch();
        var aiManager = PoweredAIManager(scene, -18);
        try
        {
            aiManager.DoTick();
            var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
            for (var i = 0; i < 5; i++)
            {
                coroutines.GameComponentTick();
            }
            Expect.IsTrue(aiManager.IsRunningWork, "The AI manager started a run.");
            Expect.IsTrue(scene.Manager.JobTracker.IsRunningJobs, "The run is in progress.");
            Expect.AreEqual(
                mode == TestManagerJob.Mode.WaitDuringExecute ? 1 : 0,
                job.ExecuteCount,
                "The run reached the phase it waits in."
            );

            stop(aiManager);
            if (aiManager.Spawned)
            {
                aiManager.DoTick();
            }

            Expect.IsFalse(aiManager.IsRunningWork);
            Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
            Expect.IsTrue(scene.Manager.JobTracker.HasPausedRun);

            var other = PoweredAIManager(scene, -14);
            other.DoTick();
            Expect.IsTrue(other.IsRunningWork, "The other AI manager continues the run.");
            job.Released = true;
            for (var i = 0; i < 10; i++)
            {
                coroutines.GameComponentTick();
            }

            Expect.IsFalse(other.IsRunningWork, "The run is finished.");
            Expect.AreEqual(1, job.GatherCount);
            Expect.AreEqual(1, job.ExecuteCount);
            Expect.IsFalse(job.ShouldDoNow, "The job is updated.");
        }
        finally
        {
            aiManager.RunningWork?.Cancel();
        }
    }

    private static void SetWorkCheckTick(ManagerScene scene)
    {
        var tickManager = Find.TickManager;
        scene.Set(
            () => tickManager.TicksGame,
            tickManager.DebugSetTicksGame,
            (tickManager.TicksGame / 250 * 250) + 250
        );
    }

    private static Building_AIManager PoweredAIManager(ManagerScene scene, int offsetX)
    {
        var aiManager = (Building_AIManager)
            scene.SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("CM_AIManager"),
                scene.Cells(2, 2, offsetX, -6).First()
            );
        aiManager.PowerTrader.PowerOn = true;
        return aiManager;
    }

    [Test]
    public static void ChangingOneAIManagersColourLeavesOtherAIManagersAndTheDefAlone()
    {
        var def = DefDatabase<ThingDef>.GetNamed("CM_AIManager");
        var props = def.GetCompProperties<CompProperties_Glower>();
        var defColour = props.glowColor;
        try
        {
            using var scene = new ManagerScene();
            var changed = (Building_AIManager)
                scene.SpawnBuilding(def, scene.Cells(1, 1, offsetX: -12).First());
            var other = (Building_AIManager)
                scene.SpawnBuilding(def, scene.Cells(1, 1, offsetX: -8).First());
            changed.Powered = true;

            changed.PrimaryColour = Color.green;

            Expect.AreEqual(new ColorInt(0, 255, 0, 0), changed.Glower.GlowColor);
            Expect.AreEqual(defColour, other.Glower.GlowColor);
            Expect.AreEqual(defColour, props.glowColor);
        }
        finally
        {
            props.glowColor = defColour;
        }
    }
}
