// ManagerRun.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// One manager's pass over a map's due jobs, gathering and then executing, which can go through
/// several jobs. It belongs to the map's <see cref="ColonyManagerRedux.JobTracker"/>, not to the
/// colonist or AI manager working on it: they pause it when they are interrupted, and whoever
/// manages next continues it where it was. Obtained from
/// <see cref="JobTracker.ContinueOrStartRun"/>.
/// </summary>
internal sealed class ManagerRun
{
    private readonly CoroutineHandle _handle;
    private ManagerJobSnapshot? _snapshot;
    private readonly WorkClock _runClock;
    private readonly WorkClock _jobClock;

    internal ManagerRun(JobTracker jobTracker, ManagerJob job, bool mayExecute)
    {
        JobTracker = jobTracker;
        CurrentJob = job;
        MayExecute = mayExecute;
        _runClock = new(0);
        _jobClock = new(0);
        _runClock.Start();
        _handle = MultiTickCoroutineManager.StartCoroutine(
            jobTracker.DoRunWork(this),
            debugHandle: $"{nameof(ManagerRun)}({job.GetUniqueLoadID()})"
        );
    }

    /// <summary>
    /// Restores a run from a save. It is paused, and carries out what it had gathered once it is
    /// continued.
    /// </summary>
    internal ManagerRun(JobTracker jobTracker, SavedManagerRun.Contents saved)
    {
        JobTracker = jobTracker;
        CurrentJob = saved.Job;
        PendingWork = new(saved.Job, saved.Log, saved.WasCompleted, responsibleForFlag: true)
        {
            Run = this,
            GatheredData = saved.WorkData,
        };
        PendingWork.WorkDone.Value = saved.WorkDone;
        HasGathered = true;
        IsExecuting = saved.IsExecuting;
        WorkProgress = saved.WorkProgress;
        _runClock = new(saved.TicksWorked);
        _jobClock = new(saved.TicksWorkedOnCurrentJob);
        _handle = MultiTickCoroutineManager.StartCoroutine(
            jobTracker.DoGatheredRunWork(this, PendingWork),
            debugHandle: $"{nameof(ManagerRun)}({saved.Job.GetUniqueLoadID()}, loaded)"
        );
        _handle.Pause();
        PausedAtTick = saved.PausedAtTick;
        _snapshot = ManagerJobSnapshot.TryTake(CurrentJob);
    }

    internal JobTracker JobTracker { get; }

    /// <summary>The job being worked on right now, which changes as the run goes on.</summary>
    internal ManagerJob CurrentJob { get; private set; }

    /// <summary>
    /// What was gathered for <see cref="CurrentJob"/>, or null while it is gathering and once the
    /// run is done with the job.
    /// </summary>
    internal JobTracker.PendingJobWork? PendingWork { get; private set; }

    /// <summary>Whether gathering has finished and found work to execute.</summary>
    internal bool HasGathered { get; private set; }

    /// <summary>
    /// Whether the run may go on to execute what it gathered. Doesn't matter once
    /// <see cref="IsExecuting"/>.
    /// </summary>
    internal bool MayExecute { get; set; }

    internal bool IsExecuting { get; private set; }

    /// <summary>
    /// How much of a colonist's managing work has been done for this run, from 0 to 1. The
    /// experience for it has been given out already.
    /// </summary>
    internal float WorkProgress { get; set; }

    internal bool IsCompleted => _handle.IsCompleted;

    /// <summary>
    /// Whether the run was ended before it was finished, such as because its job was deleted or
    /// suspended.
    /// </summary>
    internal bool IsCancelled => _handle.IsCancelled;

    /// <summary>The tick the run was paused on, or null while it is being worked on.</summary>
    internal int? PausedAtTick { get; private set; }

    internal bool IsPaused => !IsCompleted && PausedAtTick != null;

    /// <summary>The ticks the run has been worked on, leaving out the time it was paused.</summary>
    internal int TicksWorked => _runClock.Ticks;

    /// <summary>
    /// The ticks <see cref="CurrentJob"/> itself has been worked on, leaving out the time the run
    /// was paused and the time it waited for <see cref="MayExecute"/>.
    /// </summary>
    internal int TicksWorkedOnCurrentJob => _jobClock.Ticks;

    private bool IsWaitingToExecute => HasGathered && !IsExecuting;

    /// <summary>Whether the run is done with <see cref="CurrentJob"/>.</summary>
    internal bool IsDoneWithCurrentJob { get; private set; }

    internal void BeginJob(ManagerJob job)
    {
        CurrentJob = job;
        PendingWork = null;
        IsDoneWithCurrentJob = false;
        _jobClock.Reset();
        _jobClock.Start();
    }

    /// <summary>Gathering for <see cref="CurrentJob"/> has finished.</summary>
    internal void FinishGathering(JobTracker.PendingJobWork pendingWork) =>
        PendingWork = pendingWork;

    internal void FinishCurrentJob()
    {
        PendingWork = null;
        IsDoneWithCurrentJob = true;
        _jobClock.Stop();
    }

    /// <summary>The run has gathered work and waits for <see cref="MayExecute"/>.</summary>
    internal void WaitToExecute()
    {
        HasGathered = true;
        _jobClock.Stop();
    }

    internal void BeginExecuting()
    {
        IsExecuting = true;
        _jobClock.Start();
    }

    /// <summary>
    /// Stops the work until the run is continued. A run whose current job has been deleted or
    /// suspended is cancelled instead.
    /// </summary>
    internal void Pause()
    {
        if (IsCompleted || IsPaused)
        {
            return;
        }
        if (CurrentJob.IsSuspended || !JobTracker.HasJob(CurrentJob))
        {
            Cancel();
            return;
        }

        _handle.Pause();
        PausedAtTick = Find.TickManager.TicksGame;
        _runClock.Stop();
        _jobClock.Stop();
        _snapshot = ManagerJobSnapshot.TryTake(CurrentJob);
    }

    /// <summary>Continues a paused run.</summary>
    internal void Continue(bool mayExecute)
    {
        _runClock.Start();
        if (!IsWaitingToExecute && !IsDoneWithCurrentJob)
        {
            _jobClock.Start();
        }
        PausedAtTick = null;
        _snapshot = null;
        MayExecute = mayExecute;
        _handle.Unpause();
    }

    /// <summary>
    /// Whether the current job's settings are still what they were when the run was paused. False
    /// if that can't be determined.
    /// </summary>
    internal bool HasUnchangedSettings() =>
        _snapshot != null && _snapshot.Equals(ManagerJobSnapshot.TryTake(CurrentJob));

    /// <summary>
    /// Ends the run without finishing it. Its current job isn't marked as updated, so it stays due.
    /// </summary>
    internal void Cancel() => _handle.Cancel();

    /// <summary>
    /// Counts the game's ticks while it is started, on top of <paramref name="ticks"/>.
    /// </summary>
    private sealed class WorkClock(int ticks)
    {
        private int? _startedAtTick;

        internal int Ticks
        {
            // The field holds the ticks up to the last stop.
            get =>
                field
                + (_startedAtTick is { } startedAt ? Find.TickManager.TicksGame - startedAt : 0);
            private set;
        } = ticks;

        internal void Start() => _startedAtTick ??= Find.TickManager.TicksGame;

        internal void Stop()
        {
            var ticksSoFar = Ticks;
            Ticks = ticksSoFar;
            _startedAtTick = null;
        }

        internal void Reset()
        {
            Ticks = 0;
            _startedAtTick = null;
        }
    }
}
