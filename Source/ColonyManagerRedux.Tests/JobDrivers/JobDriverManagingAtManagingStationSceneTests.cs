// JobDriverManagingAtManagingStationSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using Verse.AI;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="JobDriver_ManagingAtManagingStation"/> driven by a spawned pawn, with the
/// <see cref="MultiTickCoroutineManager"/> pumped by hand.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class JobDriverManagingAtManagingStationSceneTests
{
    private const int MaxTicks = 1000;

    [Test]
    public static void InterruptingBeforeTheExecutePhaseRunsPausesTheRun()
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene);
        var run = StartWorking(driver);
        TickUntil(() => run.HasGathered, driver);

        driver.workDone = driver.workNeeded;
        driver.DriverTick();
        Expect.IsTrue(run.MayExecute, "The execute phase may start.");
        Expect.IsFalse(run.IsExecuting, "The execute phase hasn't run yet.");

        Interrupt(pawn);

        Expect.IsTrue(run.IsPaused);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
        PumpCoroutines(10);
        Expect.AreEqual(0, job.ExecuteCount);
        Expect.IsTrue(job.ShouldDoNow, "The job is still due.");
    }

    [Test]
    public static void AnInterruptedGatherIsContinuedByAnotherPawnWithoutGatheringAgain() =>
        AssertAnotherPawnFinishesTheRun(TestManagerJob.Mode.WaitDuringGather);

    [Test]
    public static void AnInterruptedExecuteIsContinuedByAnotherPawnWithoutGatheringAgain() =>
        AssertAnotherPawnFinishesTheRun(TestManagerJob.Mode.WaitDuringExecute);

    private static void AssertAnotherPawnFinishesTheRun(TestManagerJob.Mode mode)
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene, mode);
        var run = StartWorking(driver);
        if (mode == TestManagerJob.Mode.WaitDuringExecute)
        {
            driver.workDone = driver.workNeeded;
            TickUntil(() => job.ExecuteCount == 1, driver);
        }
        else
        {
            TickUntil(() => job.GatherCount == 1, driver);
        }

        Interrupt(pawn);
        Expect.IsTrue(run.IsPaused, "The interrupted run is paused.");
        job.Released = true;
        PumpCoroutines(10);
        Expect.IsFalse(run.IsCompleted, "Nothing is done while it is paused.");

        var (_, otherDriver) = StartManagingAtAnotherSpot(scene);
        Expect.AreEqual(run, StartWorking(otherDriver), "The other pawn continues the same run.");
        otherDriver.workDone = otherDriver.workNeeded;
        TickUntil(() => run.IsCompleted, otherDriver);

        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
        Expect.IsFalse(job.ShouldDoNow, "The job is updated.");
        Expect.AreEqual(1, scene.NewLogs.Count(l => l.IsForJob(job)));
        Expect.IsFalse(scene.Manager.JobTracker.HasPausedRun);
        Expect.IsFalse(scene.Manager.JobTracker.IsRunningJobs);
    }

    [Test]
    public static void AContinuedRunStartsFromTheWorkAlreadyDone()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        _ = StartWorking(driver);
        driver.workDone = driver.workNeeded * 0.5f;
        Interrupt(pawn);

        var (otherPawn, otherDriver) = StartManagingAtAnotherSpot(scene);
        var skill = otherPawn.skills.GetSkill(SkillDefOf.Intellectual);
        var experienceBefore = skill.XpTotalEarned + skill.xpSinceLastLevel;
        _ = StartWorking(otherDriver);

        Expect.IsTrue(
            otherDriver.workDone >= otherDriver.workNeeded * 0.5f
                && otherDriver.workDone < otherDriver.workNeeded * 0.95f,
            $"The work continues at half ({otherDriver.workDone} of {otherDriver.workNeeded})."
        );
        Expect.IsTrue(
            skill.XpTotalEarned + skill.xpSinceLastLevel - experienceBefore
                < otherDriver.workNeeded * 0.5f * SkillTuning.XpPerTickDefault,
            "The experience for the first half isn't given again."
        );
    }

    // Experience while the progress bar is held

    [Test]
    public static void AManagerKeepsLearningWhileSlowGatheringHoldsTheProgress() =>
        AssertLearnsAtTheFullRateWhileProgressIsHeld(TestManagerJob.Mode.WaitDuringGather);

    [Test]
    public static void AManagerKeepsLearningWhileSlowExecutingHoldsTheProgress() =>
        AssertLearnsAtTheFullRateWhileProgressIsHeld(TestManagerJob.Mode.WaitDuringExecute);

    private static void AssertLearnsAtTheFullRateWhileProgressIsHeld(TestManagerJob.Mode mode)
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene, mode);
        var run = StartWorking(driver);

        driver.workDone = 0f;
        var gainWithProgress = ExperienceFromTicking(pawn, driver);
        Expect.IsTrue(driver.workDone > 0f, "The work progresses.");
        Expect.IsTrue(gainWithProgress > 0f, "Working gives experience.");

        var isExecuting = mode == TestManagerJob.Mode.WaitDuringExecute;
        var heldAt = isExecuting
            ? driver.workNeeded
            : driver.workNeeded * JobDriver_ManagingAtManagingStation.GatherPhaseFraction;
        driver.workDone = driver.workNeeded;
        TickUntil(() => isExecuting ? job.ExecuteCount == 1 : job.GatherCount == 1, driver);
        driver.workDone = heldAt;
        var gainWhileHeld = ExperienceFromTicking(pawn, driver);

        Expect.AreEqual(heldAt, driver.workDone, "The progress is held.");
        Expect.IsFalse(run.IsCompleted, "The run is still going.");
        Expect.IsTrue(
            Math.Abs(gainWhileHeld - gainWithProgress) < gainWithProgress * 0.01f,
            $"Waiting gives as much experience as progress does ({gainWhileHeld} and {gainWithProgress})."
        );
    }

    // Progress while executing

    [Test]
    public static void SlowExecutingFillsTheRestOfTheProgressAndThenHoldsIt()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringExecute);
        var run = StartWorking(driver);
        var executeStart =
            driver.workNeeded * JobDriver_ManagingAtManagingStation.GatherPhaseFraction;
        driver.workDone = executeStart;
        TickUntil(() => job.ExecuteCount == 1, driver);

        var before = driver.workDone;
        driver.DriverTick();
        Expect.IsTrue(
            driver.workDone > before && driver.workDone < driver.workNeeded,
            $"The progress moves on gradually ({before} to {driver.workDone} of {driver.workNeeded})."
        );

        TickUntil(() => driver.workDone >= driver.workNeeded, driver);
        for (var i = 0; i < 20; i++)
        {
            driver.DriverTick();
        }
        Expect.AreEqual(driver.workNeeded, driver.workDone, "The progress stays full.");
        Expect.IsFalse(run.IsCompleted, "Full progress doesn't end the run.");
    }

    [Test]
    public static void ManagingEndsEarlyWhenExecutingFinishesBeforeTheProgressIsFull()
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(
            scene,
            TestManagerJob.Mode.WaitDuringExecute
        );
        var run = StartWorking(driver);
        driver.workDone =
            driver.workNeeded * JobDriver_ManagingAtManagingStation.GatherPhaseFraction;
        TickUntil(() => job.ExecuteCount == 1, driver);

        job.Released = true;
        for (var i = 0; i < MaxTicks && !run.IsCompleted; i++)
        {
            PumpCoroutines(1);
        }
        Expect.IsTrue(run.IsCompleted, "The run is done.");
        Expect.IsTrue(driver.workDone < driver.workNeeded, "The progress isn't full yet.");
        for (var i = 0; i < 2 && pawn.jobs.curDriver == driver; i++)
        {
            driver.DriverTick();
        }

        Expect.AreNotEqual(driver, pawn.jobs.curDriver, "The pawn stopped managing.");
    }

    // The experience gained over a few driver ticks. Starts from a fixed level, so that the pawn
    // neither levels up nor is at the level cap.
    private static float ExperienceFromTicking(
        Pawn pawn,
        JobDriver_ManagingAtManagingStation driver
    )
    {
        var skill = pawn.skills.GetSkill(SkillDefOf.Intellectual);
        skill.Level = 5;
        skill.xpSinceLastLevel = 0f;
        for (var i = 0; i < 20; i++)
        {
            driver.DriverTick();
        }
        return skill.xpSinceLastLevel;
    }

    [Test]
    public static void DraftingPausesTheRun()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartWorking(driver);

        pawn.drafter.Drafted = true;

        Expect.AreNotEqual(ManagerJobDefOf.ManagingAtManagingStation, pawn.CurJobDef);
        Expect.IsTrue(run.IsPaused);
    }

    [Test]
    public static void DespawningPausesTheRun()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartWorking(driver);

        pawn.DeSpawn();

        Expect.IsTrue(run.IsPaused);
    }

    [Test]
    public static void ASecondManagerStopsInsteadOfStartingItsOwnRun()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartWorking(driver);
        var (otherPawn, otherDriver) = StartManagingAtAnotherSpot(scene);

        for (var i = 0; i < 5 && otherPawn.jobs.curDriver == otherDriver; i++)
        {
            otherDriver.DriverTick();
        }
        PumpCoroutines(5);

        Expect.AreNotEqual(otherDriver, otherPawn.jobs.curDriver);
        Expect.AreEqual(1, job.GatherCount);
        Expect.IsFalse(run.IsPaused);
    }

    // Toil chain

    [Test]
    public static void ManagingGoesToTheStationThenManagesThenMaybeRepeats()
    {
        using var scene = new ManagerScene();
        var (_, _, driver) = StartManagingAtASpot(scene);

        Expect.AreEqual(3, driver.toils.Count);
        Expect.AreEqual(ToilCompleteMode.Never, ManageToil(driver).defaultCompleteMode);
        Expect.AreEqual("JumpIf", JumpToil(driver).debugName);
    }

    // Fail condition

    [Test]
    public static void ManagingCarriesOnWhileThereIsANextJob()
    {
        using var scene = new ManagerScene();
        var (_, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NotStarted();

        Expect.IsFalse(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatHasNotStartedFailsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NotStarted();

        job.IsSuspended = true;

        Expect.IsTrue(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatFoundNoWorkFailsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        driver.phase = new JobDriverPhase.NoWorkFound();

        job.IsSuspended = true;

        Expect.IsTrue(AnyGlobalFailConditionFails(driver));
    }

    [Test]
    public static void ManagingThatIsWorkingCarriesOnWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, _, driver) = StartManagingAtASpot(scene);
        _ = StartWorking(driver);

        job.Touch();
        Expect.IsNull(scene.Manager.JobTracker.NextJob);

        Expect.IsFalse(AnyGlobalFailConditionFails(driver));
    }

    // Stopping the job being worked on

    [Test]
    public static void SuspendingTheJobWhileGatheringEndsManaging() =>
        AssertSuspendingEndsManaging(hasGathered: false);

    [Test]
    public static void SuspendingTheJobAfterGatheringEndsManaging() =>
        AssertSuspendingEndsManaging(hasGathered: true);

    private static void AssertSuspendingEndsManaging(bool hasGathered)
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(
            scene,
            hasGathered ? TestManagerJob.Mode.Work : TestManagerJob.Mode.WaitDuringGather
        );
        var run = StartWorking(driver);
        TickUntil(() => hasGathered ? run.HasGathered : job.GatherCount == 1, driver);
        var skill = pawn.skills.GetSkill(SkillDefOf.Intellectual);
        var experienceBefore = skill.XpTotalEarned + skill.xpSinceLastLevel;

        job.IsSuspended = true;
        for (var i = 0; i < 5 && pawn.jobs.curDriver == driver; i++)
        {
            driver.DriverTick();
        }

        Expect.AreNotEqual(driver, pawn.jobs.curDriver, "The pawn stopped managing.");
        Expect.IsTrue(
            skill.XpTotalEarned + skill.xpSinceLastLevel - experienceBefore
                < driver.workNeeded * 0.5f * SkillTuning.XpPerTickDefault,
            "The experience for the work that wasn't done isn't given."
        );
        Expect.AreEqual(0, job.ExecuteCount);
    }

    [Test]
    public static void AForcedManagerGoesOnToTheNextJobWhenTheJobIsSuspended()
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        pawn.CurJob.playerForced = true;
        var next = scene.AddJob<TestManagerJobB>();
        next.Untouch();
        var run = StartWorking(driver);
        TickUntil(() => job.GatherCount == 1, driver);

        job.IsSuspended = true;
        TickUntil(
            () => driver.phase is JobDriverPhase.Working { Run: var newRun } && newRun != run,
            driver
        );
        driver.workDone = driver.workNeeded;
        TickUntil(() => next.ExecuteCount == 1, driver);

        Expect.AreEqual(0, job.ExecuteCount);
    }

    // Repeating

    [Test]
    public static void ForcedManagingRepeatsWhileThereIsANextJob()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = true;

        Expect.IsTrue(JumpsBackToManaging(driver));
    }

    [Test]
    public static void ForcedManagingStopsWithoutANextJob()
    {
        using var scene = new ManagerScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = true;

        job.IsSuspended = true;

        Expect.IsFalse(JumpsBackToManaging(driver));
    }

    [Test]
    public static void UnforcedManagingDoesNotRepeat()
    {
        using var scene = new ManagerScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene);
        pawn.CurJob.playerForced = false;

        Expect.IsFalse(JumpsBackToManaging(driver));
    }

    // Breaks

    [Test]
    public static IEnumerator AStarvingManagerGoesToEatAndThenFinishesWithoutGatheringAgain()
    {
        using var scene = NewTickingScene();
        var (job, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        _ = scene.SpawnThing(ThingDefOf.MealSimple, scene.Cells(1, 1, -8, 4).First(), 5);
        var run = StartWorking(driver);
        pawn.needs.food.CurLevelPercentage = 0f;

        yield return TickUntilDoing(pawn, JobDefOf.Ingest);
        Expect.IsTrue(run.IsPaused, "The run is paused during the break.");

        job.Released = true;
        yield return TestScene.TickUntil(
            () => run.IsCompleted,
            15000,
            () => $"the run was finished (the pawn is doing {pawn.CurJobDef?.defName})"
        );
        Expect.AreEqual(1, job.GatherCount);
        Expect.AreEqual(1, job.ExecuteCount);
        Expect.IsFalse(job.ShouldDoNow, "The job is updated.");
    }

    [Test]
    public static IEnumerator ATiredManagerGoesToSleep()
    {
        using var scene = NewTickingScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        var run = StartWorking(driver);
        pawn.needs.rest.CurLevelPercentage = 0.2f;

        yield return TickUntilDoing(pawn, JobDefOf.LayDown);

        Expect.IsTrue(run.IsPaused);
    }

    [Test]
    public static IEnumerator APlayerForcedStarvingManagerGoesToEat()
    {
        using var scene = NewTickingScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        _ = scene.SpawnThing(ThingDefOf.MealSimple, scene.Cells(1, 1, -8, 4).First(), 5);
        pawn.CurJob.playerForced = true;
        var run = StartWorking(driver);
        pawn.needs.food.CurLevelPercentage = 0f;

        yield return TickUntilDoing(pawn, JobDefOf.Ingest);

        Expect.IsTrue(run.IsPaused);
    }

    // Under a work schedule, vanilla gives work a higher priority than it gives sleep, so this is
    // where other work is most likely to interrupt managing.
    [Test]
    public static IEnumerator AHungryManagerWithoutFoodKeepsManaging()
    {
        using var scene = NewTickingScene();
        var (_, pawn, driver) = StartManagingAtASpot(scene, TestManagerJob.Mode.WaitDuringGather);
        for (var hour = 0; hour < GenDate.HoursPerDay; hour++)
        {
            pawn.timetable.SetAssignment(hour, TimeAssignmentDefOf.Work);
        }
        pawn.foodRestriction.CurrentFoodPolicy = new FoodPolicy(int.MaxValue, "Nothing");
        var run = StartWorking(driver);
        pawn.needs.food.CurLevelPercentage = 0.1f;

        yield return TestScene.TickFor(JobDriver_ManagingAtManagingStation.BreakCheckInterval * 3);

        Expect.AreEqual(driver, pawn.jobs.curDriver, "It is still the same job.");
        Expect.IsFalse(run.IsPaused);
        Expect.IsFalse(run.IsCompleted);
    }

    private static ManagerScene NewTickingScene()
    {
        var scene = new ManagerScene();
        scene.DisableRandomEvents();
        scene.DisableAutosave();
        return scene;
    }

    private static IEnumerator TickUntilDoing(Pawn pawn, JobDef jobDef) =>
        TestScene.TickUntil(
            () => pawn.CurJobDef == jobDef,
            MaxTicks,
            () => $"the pawn is doing {jobDef.defName} (it is doing {pawn.CurJobDef?.defName})"
        );

    private static void PumpCoroutines(int ticks)
    {
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < ticks; i++)
        {
            coroutines.GameComponentTick();
        }
    }

    // Ticks the driver and the coroutines, without game ticks, until the condition holds.
    private static void TickUntil(Func<bool> condition, JobDriver_ManagingAtManagingStation driver)
    {
        for (var tick = 0; tick < MaxTicks && !condition(); tick++)
        {
            driver.DriverTick();
            PumpCoroutines(1);
        }
        Expect.IsTrue(condition(), $"The driver got there; it is {driver.phase}.");
    }

    // Has the driver reach the station and start working on a run.
    private static ManagerRun StartWorking(JobDriver_ManagingAtManagingStation driver)
    {
        for (var tick = 0; tick < MaxTicks && driver.phase is JobDriverPhase.NotStarted; tick++)
        {
            driver.DriverTick();
        }
        return driver.phase is JobDriverPhase.Working working
            ? working.Run
            : throw new InvalidOperationException(
                $"The driver never started working; it is {driver.phase}."
            );
    }

    private static void Interrupt(Pawn pawn) =>
        pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);

    // Full needs, no schedule, and only managing work, so nothing but a need lowered by the test
    // competes with managing.
    private static void MakeManagingTheOnlyConcern(Pawn pawn)
    {
        pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
        foreach (var workType in DefDatabase<WorkTypeDef>.AllDefs)
        {
            pawn.workSettings.SetPriority(workType, 0);
        }
        pawn.workSettings.SetPriority(DefDatabase<WorkTypeDef>.GetNamed("Managing"), 1);
        TestScene.SetTimetableToAnything(pawn);
        foreach (var need in pawn.needs.AllNeeds)
        {
            need.CurLevelPercentage = 1f;
        }
    }

    private static (
        TestManagerJobA Job,
        Pawn Pawn,
        JobDriver_ManagingAtManagingStation Driver
    ) StartManagingAtASpot(ManagerScene scene, TestManagerJob.Mode mode = TestManagerJob.Mode.Work)
    {
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = mode;
        job.Untouch();
        var (pawn, driver) = StartManagingAt(scene, scene.Cells(1, 1, -12, 4).First());
        Expect.IsNotNull(scene.Manager.JobTracker.NextJob, "The scene has a next job.");
        return (job, pawn, driver);
    }

    private static (
        Pawn Pawn,
        JobDriver_ManagingAtManagingStation Driver
    ) StartManagingAtAnotherSpot(ManagerScene scene) =>
        StartManagingAt(scene, scene.Cells(1, 1, -6, 4).First());

    private static (Pawn Pawn, JobDriver_ManagingAtManagingStation Driver) StartManagingAt(
        ManagerScene scene,
        IntVec3 cell
    )
    {
        var spot = scene.SpawnBuilding(DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot"), cell);
        var managing = DefDatabase<WorkTypeDef>.GetNamed("Managing");
        var pawn = scene.SpawnColonist(
            spot.InteractionCell,
            accept: p =>
                !p.WorkTypeIsDisabled(managing)
                && !ManagerStatDefOf.ManagingSpeed.Worker.IsDisabledFor(p)
                && p.needs.food != null
                && p.needs.rest != null
        );
        MakeManagingTheOnlyConcern(pawn);
        WorkGiverManageSceneTests.StartManaging(pawn, spot);
        return (pawn, (JobDriver_ManagingAtManagingStation)pawn.jobs.curDriver);
    }

    private static Toil ManageToil(JobDriver driver) => driver.toils[1];

    private static Toil JumpToil(JobDriver driver) => driver.toils[2];

    private static bool AnyGlobalFailConditionFails(JobDriver driver) =>
        driver.globalFailConditions.Any(c => c() == JobCondition.Incompletable);

    // Runs the jump toil's check with a marker in workDone, which the managing toil's start resets.
    private static bool JumpsBackToManaging(JobDriver_ManagingAtManagingStation driver)
    {
        const float Marker = 42f;
        driver.workDone = Marker;

        JumpToil(driver).initAction();

        var jumped = driver.workDone != Marker;
        if (jumped)
        {
            Expect.AreEqual(1, driver.CurToilIndex, "The jump landed on the managing toil.");
        }
        return jumped;
    }
}
