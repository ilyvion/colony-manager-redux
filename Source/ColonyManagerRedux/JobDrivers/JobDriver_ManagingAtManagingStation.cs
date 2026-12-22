// JobDriver_ManagingAtManagingStation.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using Verse.AI;

namespace ColonyManagerRedux;

[HotSwappable]
internal sealed class JobDriver_ManagingAtManagingStation : JobDriver
{
    // The fraction of workNeeded reserved for the gather phase; the execute phase may only
    // start once this fraction of the timer has elapsed (and the gather phase has finished).
    internal const float GatherPhaseFraction = 0.95f;

    /// <summary>How often a managing pawn checks whether it needs a break.</summary>
    internal const int BreakCheckInterval = 250;

    // The priorities vanilla's JobGiver_GetFood and JobGiver_GetRest give themselves are 9.5 and 8.
    // Work has up to 9, so a hungry pawn without food doesn't switch to other work.
    private const float MinFoodPriority = 9.1f;
    private const float MinRestPriority = 8f;

    private static readonly JobGiver_GetFood getFood = new();
    private static readonly JobGiver_GetRest getRest = new();

    private float workDone;
    private float workNeeded;

    private JobDriverPhase phase = new JobDriverPhase.NotStarted();

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref workNeeded, "workNeeded", 100);
        Scribe_Values.Look(ref workDone, "workDone");
        // phase isn't persisted, since the run belongs to the JobTracker, which saves it if it can;
        // resuming from NotStarted continues that run or starts a new one.
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA, job);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        _ = this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        _ = this.FailOn(() =>
            !Manager.For(pawn.Map).JobTracker.HasWork
            && phase is JobDriverPhase.NotStarted or JobDriverPhase.NoWorkFound
        );
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        var manage = Manage(TargetIndex.A);
        if (manage == null)
        {
            yield break;
        }
        yield return manage;

        // if made to by player, keep doing that untill we're out of jobs
        yield return Toils_Jump.JumpIf(
            manage,
            () => GetActor().CurJob.playerForced && Manager.For(Map).JobTracker.HasWork
        );
    }

    /// <summary>
    /// Given how much of the pawn's work timer has elapsed and whether the gather phase has
    /// completed, decides whether the execute phase is allowed to start. The execute phase is
    /// held back until at least <see cref="GatherPhaseFraction"/> of <paramref name="workNeeded"/>
    /// has elapsed, but is never held back further just because the gather phase took longer
    /// than that fraction.
    /// </summary>
    internal static bool ShouldStartExecutePhase(
        bool gatherCompleted,
        float workDone,
        float workNeeded
    ) => gatherCompleted && workDone >= workNeeded * GatherPhaseFraction;

    /// <summary>
    /// Caps how far <paramref name="workDone"/> may advance while waiting for the execute
    /// phase to be allowed to start, so the progress bar visibly holds at
    /// <see cref="GatherPhaseFraction"/> instead of running all the way to completion before
    /// the job's real work is actually done.
    /// </summary>
    internal static float AdvanceWorkDoneWhileWaiting(
        float workDone,
        float managingSpeed,
        float workNeeded
    ) => Math.Min(workDone + managingSpeed, workNeeded * GatherPhaseFraction);

    /// <summary>
    /// Advances <paramref name="workDone"/> during the execute phase, holding it at
    /// <paramref name="workNeeded"/> if executing takes longer than the rest of the timer.
    /// </summary>
    internal static float AdvanceWorkDoneWhileExecuting(
        float workDone,
        float managingSpeed,
        float workNeeded
    ) => Math.Min(workDone + managingSpeed, workNeeded);

    /// <summary>
    /// The skill experience gained per tick of managing. It is given for every tick the pawn
    /// spends managing, including those where the progress is held because gathering or executing
    /// takes long, so such a job grants more experience.
    /// </summary>
    internal static float ComputeSkillGainPerTick(float managingSpeed) =>
        managingSpeed * SkillTuning.XpPerTickDefault;

    /// <summary>
    /// The pawn doesn't stand around for the rest of the timer once the execute phase is done,
    /// but still receives the skill experience the rest of the timer would have granted; this
    /// computes that lump sum.
    /// </summary>
    internal static float ComputeCatchUpSkillGain(float workDone, float workNeeded) =>
        Math.Max(0f, workNeeded - workDone) * SkillTuning.XpPerTickDefault;

    /// <summary>
    /// Whether a managing pawn is hungry enough to take a break. A pawn the player ordered to
    /// manage keeps at it for longer.
    /// </summary>
    internal static bool IsHungryEnoughForBreak(HungerCategory category, bool playerForced) =>
        category >= (playerForced ? HungerCategory.UrgentlyHungry : HungerCategory.Hungry);

    /// <summary>
    /// Whether a managing pawn is tired enough to take a break. A pawn the player ordered to
    /// manage keeps at it for longer.
    /// </summary>
    internal static bool IsTiredEnoughForBreak(RestCategory category, bool playerForced) =>
        category >= (playerForced ? RestCategory.VeryTired : RestCategory.Tired);

    /// <summary>
    /// Has the pawn switch to eating or sleeping if it needs to and can. GetPriority leaves out
    /// pawns that vanilla wouldn't have eat or sleep now, such as ones scheduled to work instead of
    /// sleeping.
    /// </summary>
    /// <returns>
    /// Whether this job has ended because of that, after which the driver must not do anything more.
    /// </returns>
    private bool TryTakeBreak()
    {
        var playerForced = job.playerForced;
        if (
            pawn.needs?.food is { } food
            && IsHungryEnoughForBreak(food.CurCategory, playerForced)
            && getFood.GetPriority(pawn) >= MinFoodPriority
        )
        {
            pawn.jobs.CheckForJobOverride(MinFoodPriority);
            if (pawn.jobs.curDriver != this)
            {
                return true;
            }
        }
        if (
            pawn.needs?.rest is { } rest
            && IsTiredEnoughForBreak(rest.CurCategory, playerForced)
            && getRest.GetPriority(pawn) >= MinRestPriority
        )
        {
            pawn.jobs.CheckForJobOverride(MinRestPriority);
        }
        return pawn.jobs.curDriver != this;
    }

    private Toil? Manage(TargetIndex targetIndex)
    {
        if (
            GetActor().jobs.curJob.GetTarget(targetIndex).Thing
            is not Building_ManagerStation station
        )
        {
            ColonyManagerReduxMod.Instance.LogError(
                "Target of manager job was not a manager station."
            );
            return null;
        }

        var comp = station.GetComp<CompManagerStation>();
        if (comp == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                "Target of manager job does not have manager station comp. "
                    + "This should never happen."
            );
            return null;
        }

        var intlSkill = pawn.skills.GetSkill(SkillDefOf.Intellectual);
        var managingSpeed =
            pawn.GetStatValue(ManagerStatDefOf.ManagingSpeed)
            * station.GetStatValue(StatDefOf.WorkTableEfficiencyFactor);
        var toil = new Toil
        {
            defaultCompleteMode = ToilCompleteMode.Never,
            initAction = () =>
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"Pawn {pawn.Name} began toiling with managing at {station.Label}."
                );

                workDone = 0;
                workNeeded = comp.Props.speed;

                phase = new JobDriverPhase.NotStarted();
            },
            tickAction = () =>
            {
                if (pawn.IsHashIntervalTick(BreakCheckInterval) && TryTakeBreak())
                {
                    return;
                }

                // Gathering doesn't change anything in the game, so it can start immediately
                // instead of waiting for the pawn's timer to reach any particular point. Falls
                // through (no return) so the resulting phase is handled in this same tick.
                if (phase is JobDriverPhase.NotStarted)
                {
                    var jobTracker = Manager.For(pawn.Map).JobTracker;
                    if (jobTracker.Run is { IsPaused: false })
                    {
                        // Only one manager may run a map's jobs at a time.
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                    phase = StartWorking(jobTracker);
                }

                switch (phase)
                {
                    case JobDriverPhase.Working { Run: var run }:
                        TickWorking(run);
                        break;
                    case JobDriverPhase.NoWorkFound:
                        TickNoWorkFound();
                        break;
                    default:
                        // NotStarted: unreachable, just transitioned away from this above.
                        break;
                }

                JobDriverPhase StartWorking(JobTracker jobTracker)
                {
                    ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                        $"Setting up a run due to pawn {pawn.Name} toiling with managing at {station.Label} having managing speed {managingSpeed}..."
                    );
                    if (jobTracker.ContinueOrStartRun(mayExecute: false) is not { } run)
                    {
                        ColonyManagerReduxMod.Instance.LogVerboseMessage(
                            $"...there was no job to do."
                        );
                        return new JobDriverPhase.NoWorkFound();
                    }

                    // A new run has no progress, while workDone can have been loaded from a save.
                    workDone = Math.Max(workDone, run.WorkProgress * workNeeded);
                    return new JobDriverPhase.Working(run);
                }

                // Advances the progress bar/skill learning while waiting for the execute phase
                // to be allowed to start, or reports that it's time to move on. Shared between
                // the Working and NoWorkFound phases, which both just wait out the same gate.
                bool ReadyToAdvance(bool gatherCompleted)
                {
                    if (ShouldStartExecutePhase(gatherCompleted, workDone, workNeeded))
                    {
                        return true;
                    }
                    intlSkill.Learn(ComputeSkillGainPerTick(managingSpeed));
                    workDone = AdvanceWorkDoneWhileWaiting(workDone, managingSpeed, workNeeded);
                    return false;
                }

                void TickWorking(ManagerRun run)
                {
                    if (run.IsCancelled)
                    {
                        // Any other due job is a new run, for which the pawn starts managing again.
                        ReadyForNextToil();
                        return;
                    }

                    if (run.IsCompleted)
                    {
                        if (!run.HasGathered)
                        {
                            // The gather phase's recursive "try next job" chain can bottom out
                            // without finding any work (e.g. every remaining candidate job errored
                            // out during gather).
                            phase = new JobDriverPhase.NoWorkFound();
                            return;
                        }

                        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                            $"Pawn {pawn.Name} toiling with managing at {station.Label} having managing speed {managingSpeed} completed a run that took {run.TicksWorked} ticks of work"
                        );
                        ManagerLessons.Notify_ManagingWorkDone();
                        FinishInstantly();
                        return;
                    }

                    if (run.IsExecuting || run.MayExecute)
                    {
                        intlSkill.Learn(ComputeSkillGainPerTick(managingSpeed));
                        workDone = AdvanceWorkDoneWhileExecuting(
                            workDone,
                            managingSpeed,
                            workNeeded
                        );
                    }
                    else if (ReadyToAdvance(run.HasGathered))
                    {
                        run.MayExecute = true;
                    }
                    // Kept up to date for when the game is saved.
                    run.WorkProgress = workDone / workNeeded;
                }

                void TickNoWorkFound()
                {
                    if (ReadyToAdvance(gatherCompleted: true))
                    {
                        FinishInstantly();
                    }
                }

                void FinishInstantly()
                {
                    intlSkill.Learn(ComputeCatchUpSkillGain(workDone, workNeeded));
                    workDone = workNeeded;
                    ReadyForNextToil();
                }
            },
        };
        toil.AddFinishAction(() =>
        {
            if (phase is JobDriverPhase.Working { Run: { IsCompleted: false } run })
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                    $"Pausing the run because pawn {pawn.Name} toiling with managing at {station.Label} was interrupted."
                );
                run.WorkProgress = workDone / workNeeded;
                run.Pause();
            }
        });

        return toil.WithEffect(EffecterDefOf.Research, TargetIndex.A)
            .WithProgressBar(TargetIndex.A, () => workDone / workNeeded);
    }
}
