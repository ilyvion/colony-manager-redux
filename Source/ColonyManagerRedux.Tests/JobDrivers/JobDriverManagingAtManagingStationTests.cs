// JobDriverManagingAtManagingStationTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class JobDriverManagingAtManagingStationTests
{
    [Test]
    public static void ShouldStartExecutePhaseWaitsWhenGatherStillRunning() =>
        Expect.IsFalse(
            JobDriver_ManagingAtManagingStation.ShouldStartExecutePhase(
                gatherCompleted: false,
                workDone: 100,
                workNeeded: 100
            )
        );

    [Test]
    public static void ShouldStartExecutePhaseWaitsWhenGatherDoneButBefore95Percent() =>
        Expect.IsFalse(
            JobDriver_ManagingAtManagingStation.ShouldStartExecutePhase(
                gatherCompleted: true,
                workDone: 50,
                workNeeded: 100
            )
        );

    [Test]
    public static void ShouldStartExecutePhaseStartsOnceGatherDoneAnd95PercentReached() =>
        Expect.IsTrue(
            JobDriver_ManagingAtManagingStation.ShouldStartExecutePhase(
                gatherCompleted: true,
                workDone: 95,
                workNeeded: 100
            )
        );

    [Test]
    public static void ShouldStartExecutePhaseStartsWhenGatherTookLongerThan95Percent() =>
        // Gathering finishing late shouldn't hold execution back any further than the 95%
        // floor; once workDone catches up to (or passes) that mark, execution may begin.
        Expect.IsTrue(
            JobDriver_ManagingAtManagingStation.ShouldStartExecutePhase(
                gatherCompleted: true,
                workDone: 100,
                workNeeded: 100
            )
        );

    [Test]
    public static void AdvanceWorkDoneWhileWaitingAdvancesNormallyBelowCap() =>
        Expect.AreEqual(
            15f,
            JobDriver_ManagingAtManagingStation.AdvanceWorkDoneWhileWaiting(
                workDone: 10,
                managingSpeed: 5,
                workNeeded: 100
            )
        );

    [Test]
    public static void AdvanceWorkDoneWhileWaitingClampsAt95Percent() =>
        // Even though 93 + 5 = 98, the display shouldn't run past the 95% gather-phase
        // ceiling while still waiting for the execute phase to be allowed to start.
        Expect.AreEqual(
            95f,
            JobDriver_ManagingAtManagingStation.AdvanceWorkDoneWhileWaiting(
                workDone: 93,
                managingSpeed: 5,
                workNeeded: 100
            )
        );

    [Test]
    public static void AdvanceWorkDoneWhileExecutingAdvancesPast95PercentAndStopsWhenFull()
    {
        static float Advance(float workDone)
        {
            return JobDriver_ManagingAtManagingStation.AdvanceWorkDoneWhileExecuting(
                workDone,
                managingSpeed: 2,
                workNeeded: 100
            );
        }

        Expect.AreEqual(97f, Advance(95));
        Expect.AreEqual(100f, Advance(99));
        Expect.AreEqual(100f, Advance(100));
    }

    [Test]
    public static void ComputeSkillGainPerTickIsVanillaDefaultRateScaledByManagingSpeed() =>
        Expect.AreEqual(
            2 * SkillTuning.XpPerTickDefault,
            JobDriver_ManagingAtManagingStation.ComputeSkillGainPerTick(managingSpeed: 2)
        );

    [Test]
    public static void ComputeCatchUpSkillGainIsZeroWhenAlreadyAtFullWorkDone() =>
        Expect.AreEqual(
            0f,
            JobDriver_ManagingAtManagingStation.ComputeCatchUpSkillGain(
                workDone: 100,
                workNeeded: 100
            )
        );

    [Test]
    public static void ComputeCatchUpSkillGainCoversSkippedRemainderAtStandardRate() =>
        // The job finished with 5 units of workNeeded left unspent; the pawn should still
        // get the vanilla default per-unit skill gain that timer would have granted had it run
        // out.
        Expect.AreEqual(
            5 * SkillTuning.XpPerTickDefault,
            JobDriver_ManagingAtManagingStation.ComputeCatchUpSkillGain(
                workDone: 95,
                workNeeded: 100
            )
        );

    [Test]
    public static void HungryPawnsTakeBreaksAndForcedOnesOnlyWhenUrgent()
    {
        static bool Break(HungerCategory category, bool forced)
        {
            return JobDriver_ManagingAtManagingStation.IsHungryEnoughForBreak(category, forced);
        }

        Expect.IsFalse(Break(HungerCategory.Fed, false));
        Expect.IsTrue(Break(HungerCategory.Hungry, false));
        Expect.IsFalse(Break(HungerCategory.Hungry, true));
        Expect.IsTrue(Break(HungerCategory.UrgentlyHungry, true));
        Expect.IsTrue(Break(HungerCategory.Starving, true));
    }

    [Test]
    public static void TiredPawnsTakeBreaksAndForcedOnesOnlyWhenVeryTired()
    {
        static bool Break(RestCategory category, bool forced)
        {
            return JobDriver_ManagingAtManagingStation.IsTiredEnoughForBreak(category, forced);
        }

        Expect.IsFalse(Break(RestCategory.Rested, false));
        Expect.IsTrue(Break(RestCategory.Tired, false));
        Expect.IsFalse(Break(RestCategory.Tired, true));
        Expect.IsTrue(Break(RestCategory.VeryTired, true));
        Expect.IsTrue(Break(RestCategory.Exhausted, true));
    }
}
