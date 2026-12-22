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
    private int _workingSinceTick;

    internal ManagerRun(JobTracker jobTracker, ManagerJob job, bool mayExecute)
    {
        JobTracker = jobTracker;
        CurrentJob = job;
        MayExecute = mayExecute;
        _workingSinceTick = Find.TickManager.TicksGame;
        _handle = MultiTickCoroutineManager.StartCoroutine(
            jobTracker.DoRunWork(this),
            debugHandle: $"{nameof(ManagerRun)}({job.GetUniqueLoadID()})"
        );
    }

    internal JobTracker JobTracker { get; }

    /// <summary>The job being worked on right now, which changes as the run goes on.</summary>
    internal ManagerJob CurrentJob { get; set; }

    /// <summary>Whether gathering has finished and found work to execute.</summary>
    internal bool HasGathered { get; set; }

    /// <summary>
    /// Whether the run may go on to execute what it gathered. Doesn't matter once
    /// <see cref="IsExecuting"/>.
    /// </summary>
    internal bool MayExecute { get; set; }

    internal bool IsExecuting { get; set; }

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
    internal int TicksWorked
    {
        // The field holds the ticks up to the last pause.
        get => field + (PausedAtTick == null ? Find.TickManager.TicksGame - _workingSinceTick : 0);
        private set;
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
        var now = Find.TickManager.TicksGame;
        PausedAtTick = now;
        TicksWorked += now - _workingSinceTick;
        _snapshot = ManagerJobSnapshot.TryTake(CurrentJob);
    }

    /// <summary>Continues a paused run.</summary>
    internal void Continue(bool mayExecute)
    {
        _workingSinceTick = Find.TickManager.TicksGame;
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
}
