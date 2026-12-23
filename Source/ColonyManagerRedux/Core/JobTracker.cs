// JobTracker.cs
// Copyright Karel Kroeze, 2017-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Buffers;
using System.Collections.ObjectModel;
using System.Text;
using ilyvion.Laboratory.Extensions;
using LudeonTK;

namespace ColonyManagerRedux;

/// <summary>
/// Tracks and manages all manager jobs for a given manager instance.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="JobTracker"/> class for the specified manager.
/// </remarks>
/// <param name="manager">The manager instance this job tracker is associated with.</param>
[HotSwappable]
public class JobTracker(Manager manager) : IExposable
{
    private readonly Manager _manager = manager;

    private List<ManagerJob> jobs = [];

    internal List<ManagerJob> JobList
    {
        get
        {
            if (jobs == null)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "The jobs collection was null. This "
                        + "should never happen, but it means that any configured jobs you had will "
                        + "have been lost. If this happens repeatedly, there's something seriously "
                        + "wrong with your game somewhere."
                );
                jobs = [];
            }
            return jobs;
        }
    }

    /// <summary>
    /// Gets a read-only collection of all manager jobs associated with this tracker, in priority
    /// order (see <see cref="CleanPriorities"/> for the invariant that keeps it that way).
    /// </summary>
    public IEnumerable<ManagerJob> Jobs
    {
        get
        {
            var list = JobList;
            if (!ReferenceEquals(_readOnlyJobsSource, list))
            {
                _readOnlyJobsSource = list;
                _readOnlyJobs = list.AsReadOnly();
            }
            return _readOnlyJobs!;
        }
    }

    // The list _readOnlyJobs wraps; jobs is replaced on load, which makes it stale.
    private List<ManagerJob>? _readOnlyJobsSource;
    private ReadOnlyCollection<ManagerJob>? _readOnlyJobs;

    // Jobs is always kept physically sorted by Priority (see CleanPriorities), so this can filter
    // without a separate OrderBy.
    private IEnumerable<ManagerJob> JobsInOrderOfPriority =>
        Jobs.Where(mj => mj.CanBeWorkedOn && mj.ShouldDoNow);

    /// <summary>
    /// Gets a value indicating whether there are no jobs in the job tracker.
    /// </summary>
    public bool HasNoJobs => JobList.Count == 0;

    /// <summary>
    /// Gets the maximum priority value among the jobs in the job tracker.
    /// </summary>
    public int MaxPriority => JobList.Count - 1;

    /// <summary>
    ///     Highest priority available job
    /// </summary>
    public ManagerJob? NextJob => JobsInOrderOfPriority.FirstOrDefault();

    [DebugOutput("Colony Manager Redux", true)]
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
    public static void JobStatuses()
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
    {
        var manager = Manager.For(Find.CurrentMap);
        var jobTracker = manager.JobTracker;

        var stringBuilder = new StringBuilder()
            .AppendLine("Job count: " + jobTracker.JobList.Count)
            .AppendLine("Has no jobs: " + jobTracker.HasNoJobs)
            .AppendLine("Next job: " + (jobTracker.NextJob?.GetUniqueLoadID() ?? "<none>"))
            .AppendLine();

        _ = stringBuilder.AppendLine("Next jobs in order of priority: ");
        foreach (var job in jobTracker.JobsInOrderOfPriority)
        {
            _ = stringBuilder.AppendLine(job.GetUniqueLoadID());
        }
        _ = stringBuilder.AppendLine();

        _ = stringBuilder.AppendLine("All jobs: ");
        foreach (var job in jobTracker.Jobs)
        {
            _ = stringBuilder.AppendLine(job.ToString());
        }
        ColonyManagerReduxMod.Instance.LogDevMessage(stringBuilder.ToString());
    }

    /// <inheritdoc/>
    public void ExposeData()
    {
        Scribe_Collections.Look(ref jobs, "jobs", LookMode.Deep, _manager);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (jobs == null)
            {
                jobs = [];
                ColonyManagerReduxMod.Instance.LogError(
                    "The jobs collection was null on load. "
                        + "This means it wasn't saved properly and any configured jobs you had will "
                        + "have been lost. If this happens repeatedly, there's something seriously "
                        + "wrong with your game somewhere."
                );
            }
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            RemoveInvalidJobs();
            CleanPriorities();
        }

        ExposeRun();
    }

    private static bool IsInvalidWithoutReason(ManagerJob? job) =>
        job == null || (!job.IsValid && job.InvalidReason == null);

    private void RemoveInvalidJobs()
    {
        var withoutReason = jobs.Count(IsInvalidWithoutReason);
        if (withoutReason > 0)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Removing {withoutReason} invalid manager jobs. "
                    + "If this keeps happening, please report it."
            );
            jobs.RemoveWhere(IsInvalidWithoutReason);
        }

        foreach (var job in jobs.Where(job => !job.IsValid).ToList())
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Removing job {job.GetUniqueLoadID()} ({job.Label}): {job.InvalidReason}."
            );
            Delete(job);
        }
    }

    // Holds the run while the game is being saved, and from loading it until RestoreRun.
    private SavedManagerRun? _savedRun;

    private void ExposeRun()
    {
        if (!_manager.ScribeSameMapData)
        {
            return;
        }

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            _savedRun = SavedManagerRun.TryCapture(Run);
            if (_savedRun == null)
            {
                return;
            }
        }
        Scribe_Deep.Look(ref _savedRun, "run");
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            _savedRun = null;
        }
    }

    /// <summary>
    /// Brings back the run from the loaded save, if it has one, for the next manager to continue.
    /// If it can't be continued, its job stays due and starts over.
    /// </summary>
    internal void RestoreRun()
    {
        if (_savedRun is not { } savedRun)
        {
            return;
        }
        _savedRun = null;

        if (savedRun.LoadedContents is not { } contents)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                "Could not load the work a manager was in the middle of when the game was saved. "
                    + "The job will start over."
            );
            return;
        }

        // The job was removed because it is invalid, which has been logged.
        if (!HasJob(contents.Job))
        {
            return;
        }
        Run = new ManagerRun(this, contents);
    }

    /// <summary>
    /// Adds a manager job to the job tracker and assigns it the next available priority.
    /// </summary>
    /// <param name="job">The manager job to add.</param>
    /// <exception cref="ArgumentNullException">Thrown if the job is null.</exception>
    public void Add(ManagerJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        job.Priority = MaxPriority + 1;
        job.ResetCreatedTick();
        JobList.Add(job);
    }

    /// <summary>
    ///     Cleanup job, delete from stack and update priorities.
    /// </summary>
    /// <param name="job">The manager job to delete.</param>
    /// <param name="cleanup">Whether to perform cleanup on the job before deleting.</param>
    public void Delete(ManagerJob job, bool cleanup = true)
    {
        ArgumentNullException.ThrowIfNull(job);

        // Before CleanUp, so the run can't add designations that no job owns afterwards.
        CancelRunOf(job, "it was deleted");

        if (cleanup)
        {
            try
            {
                job.CleanUp();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerJob caused exception during {nameof(ManagerJob.CleanUp)}",
                    err
                );
            }
        }

        _ = JobList.Remove(job);
        CleanPriorities();

        foreach (var comp in _manager.AllCompsForReading)
        {
            comp.Notify_JobDeleted(job);
        }
    }

    /// <summary>
    /// Returns an ordered enumerable of jobs of the specified type.
    /// </summary>
    /// <typeparam name="T">The type of ManagerJob to filter by.</typeparam>
    // Jobs is always kept physically sorted by Priority (see CleanPriorities), so OfType alone
    // preserves that order without needing to sort again here.
    public IEnumerable<T> JobsOfType<T>() => Jobs.OfType<T>();

    internal (int lowest, int highest) GetBoundsForJobsOfType<T>()
        where T : ManagerJob => Jobs.OfType<T>().Select(j => j.Priority).MinAndMax();

    /// <summary>
    /// Determines whether the specified job exists in the job tracker.
    /// </summary>
    /// <param name="job">The manager job to check for existence.</param>
    /// <returns>True if the job exists in the tracker; otherwise, false.</returns>
    public bool HasJob(ManagerJob job) => JobList.Contains(job);

    // Whether a gather or execute coroutine is in progress, paused or not.
    private bool _isRunningJobs;

    /// <summary>
    /// Gets a value indicating whether jobs are currently being executed by the job tracker. This
    /// is <see langword="false"/> while the work is paused because its manager was interrupted;
    /// see <see cref="HasPausedRun"/>.
    /// </summary>
    public bool IsRunningJobs => _isRunningJobs && !HasPausedRun;

    /// <summary>
    /// Gets a value indicating whether a manager was interrupted while working on this map's jobs,
    /// and the work is waiting for the next manager to continue it.
    /// </summary>
    public bool HasPausedRun => Run is { IsPaused: true };

    /// <summary>
    /// Whether there is anything for a manager to do: a paused run to continue or a due job.
    /// </summary>
    internal bool HasWork => HasPausedRun || NextJob != null;

    /// <summary>
    /// The run started by <see cref="ContinueOrStartRun"/>, being worked on or paused, or null once
    /// it has ended.
    /// </summary>
    internal ManagerRun? Run
    {
        get => field is { IsCompleted: false } ? field : null;
        private set;
    }

    /// <summary>How long a paused run waits for a manager before it is cancelled.</summary>
    internal const int MaxPausedTicks = GenDate.TicksPerDay;

    /// <summary>
    /// The number of runs in a row over the time limit after which a job is suspended.
    /// </summary>
    internal const int MaxRunsOverTimeLimit = 2;

    /// <summary>
    /// Continues the paused run, or starts one if there is none or it can't be continued. The
    /// caller works on it until it completes, or calls <see cref="ManagerRun.Pause"/> if it is
    /// interrupted. Returns null if no job is due, or if someone else is working on a run.
    /// </summary>
    /// <param name="mayExecute">
    /// Whether the run may execute what it gathers right away. If not, the caller sets
    /// <see cref="ManagerRun.MayExecute"/> later.
    /// </param>
    internal ManagerRun? ContinueOrStartRun(bool mayExecute)
    {
        CancelExpiredRun();
        CancelEditedRun();
        if (Run is { IsPaused: true } paused)
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"Continuing the paused run of {paused.CurrentJob.GetUniqueLoadID()}, worked on for {paused.TicksWorked} ticks so far."
            );
            paused.Continue(mayExecute);
            return paused;
        }

        return Run == null && NextJob is { } job
            ? Run = new ManagerRun(this, job, mayExecute)
            : null;
    }

    /// <summary>
    /// Cancels the run, paused or not, if <paramref name="job"/> is the job it is working on.
    /// </summary>
    internal void CancelRunOf(ManagerJob job, string reason)
    {
        if (Run?.CurrentJob == job)
        {
            CancelRun(reason);
        }
    }

    /// <summary>
    /// Cancels the run if it is paused and <paramref name="job"/> is the job it was working on.
    /// </summary>
    internal void CancelPausedRunOf(ManagerJob job, string reason)
    {
        if (Run is { IsPaused: true } run && run.CurrentJob == job)
        {
            CancelRun(reason);
        }
    }

    /// <summary>
    /// Cancels the run if it is paused and its job's settings have changed since, or if that can't
    /// be determined.
    /// </summary>
    internal void CancelEditedRun()
    {
        if (Run is { IsPaused: true } run && !run.HasUnchangedSettings())
        {
            CancelRun("the job's settings changed");
        }
    }

    /// <summary>Cancels the run if it has been paused for <see cref="MaxPausedTicks"/>.</summary>
    internal void CancelExpiredRun()
    {
        if (
            Run?.PausedAtTick is { } pausedAtTick
            && Find.TickManager.TicksGame - pausedAtTick >= MaxPausedTicks
        )
        {
            CancelRun("it was paused for too long");
        }
    }

    /// <summary>
    /// Stops the run if its current job has been worked on for longer than
    /// <see cref="Settings.JobTimeLimitTicks"/>. The job then waits for its next update, or is
    /// suspended if that happened on its previous run as well.
    /// </summary>
    internal void StopRunOverTimeLimit()
    {
        if (
            Run is not { IsPaused: false, IsDoneWithCurrentJob: false } run
            || run.CurrentJob is not { IsSuspended: false } job
            || !ColonyManagerReduxMod.Settings.IsOverJobTimeLimit(run.TicksWorkedOnCurrentJob)
        )
        {
            return;
        }

        CancelRun("it was over the time limit");
        job.RunsOverTimeLimit++;
        var limit =
            ColonyManagerReduxMod.Settings.JobTimeLimitTicks.ToStringTicksToPeriodVerboseFull();
        var message =
            $"{job.Label} ({job.GetUniqueLoadID()}) was stopped because it was over the time limit of {limit}.";
        if (job.RunsOverTimeLimit < MaxRunsOverTimeLimit)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                message + " It will be tried again on its next update."
            );
            job.Touch();
        }
        else
        {
            ColonyManagerReduxMod.Instance.LogError(
                "Suspending manager job because it kept taking too long: " + message
            );
            job.SuspendForError(new JobTimeLimitException(LanguageData.Job.OverTimeLimit(limit)));
        }
    }

    /// <summary>Cancels the run, paused or not, if there is one.</summary>
    internal void CancelRun(string reason)
    {
        if (Run is not { } run)
        {
            return;
        }
        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"Cancelling the run of {run.CurrentJob.GetUniqueLoadID()} because {reason}."
        );
        run.Cancel();
        Run = null;
    }

    /// <summary>The work of <paramref name="run"/>, starting at the next due job.</summary>
    internal Coroutine DoRunWork(ManagerRun run)
    {
        AnyBoxed<PendingJobWork?> pendingWork = new(null);
        return DoWork(
            TryGatherJobWork(run.CurrentJob, pendingWork, null, run) ?? [],
            pendingWork,
            run
        );
    }

    /// <summary>
    /// The work of a <paramref name="run"/> that has gathered <paramref name="pending"/> already.
    /// </summary>
    internal Coroutine DoGatheredRunWork(ManagerRun run, PendingJobWork pending)
    {
        return DoWork(Resume(), new(pending), run);

        Coroutine Resume()
        {
            _isRunningJobs = true;
            yield break;
        }
    }

    /// <summary>
    /// Gathers with <paramref name="gatherCoroutine"/> and executes the result, which it puts in
    /// <paramref name="pendingWork"/>. A <paramref name="run"/> that isn't executing yet waits in
    /// between until <see cref="ManagerRun.MayExecute"/>.
    /// </summary>
    internal Coroutine DoWork(
        Coroutine gatherCoroutine,
        AnyBoxed<PendingJobWork?> pendingWork,
        ManagerRun? run
    )
    {
        var executeStarted = false;
        try
        {
            yield return gatherCoroutine.ResumeWhenOtherCoroutineIsCompleted();
            if (pendingWork.Value != null)
            {
                if (run is { IsExecuting: false })
                {
                    run.WaitToExecute();
                    yield return new ResumeWhenTrue(() => run.MayExecute);
                    run.BeginExecuting();
                }
                yield return Execute(pendingWork.Value).ResumeWhenOtherCoroutineIsCompleted();
            }
        }
        finally
        {
            // Cancelled after gathering, before the execute phase took over the gathered work.
            if (!executeStarted && pendingWork.Value is { } pending)
            {
                AbandonJobWork(pending);
            }
        }

        Coroutine Execute(PendingJobWork pending)
        {
            executeStarted = true;
            foreach (var condition in TryExecuteJobWork(pending))
            {
                yield return condition;
            }
        }
    }

    /// <summary>
    /// Carries state gathered for a job between
    /// <see cref="TryGatherNextJobWork(AnyBoxed{PendingJobWork})"/> and the
    /// later matching call to <see cref="TryExecuteJobWork"/>.
    /// </summary>
#pragma warning disable CA1034 // Nested types should not be visible; this type only makes sense alongside JobTracker
    public sealed class PendingJobWork(
        ManagerJob job,
        ManagerLog log,
        bool wasCompleted,
        bool responsibleForFlag
    )
#pragma warning restore CA1034
    {
        internal ManagerJob Job { get; } = job;
        internal ManagerLog Log { get; } = log;
        internal bool WasCompleted { get; } = wasCompleted;
        internal bool ResponsibleForFlag { get; } = responsibleForFlag;

        /// <summary>The run this is part of, if it was started as one.</summary>
        internal ManagerRun? Run { get; init; }

        // True if this job doesn't implement the two-phase API; its obsolete
        // TryDoJobCoroutine fallback is run in full during the execute step
        // since its body isn't guaranteed to be free of game-state mutation.
        internal bool IsLegacyFallback { get; set; }
        internal object? GatheredData { get; set; }

        /// <summary>Whether executing has changed anything so far.</summary>
        internal Boxed<bool> WorkDone { get; } = new(false);
    }

    /// <summary>
    ///     Gather the information needed for the next available job to do its work, without
    ///     changing anything in the game. Must be followed by a matching call to
    ///     <see cref="TryExecuteJobWork"/> or <see cref="AbandonJobWork"/> using the same
    ///     <see cref="PendingJobWork"/>, or by cancelling the returned coroutine.
    /// </summary>
    internal Coroutine? TryGatherNextJobWork(AnyBoxed<PendingJobWork?> pendingWork) =>
        TryGatherJobWork(NextJob, pendingWork, null, null);

    /// <summary>
    ///     As <see cref="TryGatherNextJobWork(AnyBoxed{PendingJobWork})"/>, but starting at
    ///     <paramref name="job"/> instead of <see cref="NextJob"/>, whether it is due or not.
    /// </summary>
    internal Coroutine? TryGatherJobWork(ManagerJob job, AnyBoxed<PendingJobWork?> pendingWork) =>
        TryGatherJobWork(job, pendingWork, null, null);

    // The responsibleForFlag parameter is threaded through explicitly (once computed) rather
    // than recomputed from !_isRunningJobs on every call: the exception-recovery branches below
    // recurse on the same pendingWork chain after _isRunningJobs has already been set true
    // by this same call chain, so recomputing it there would always yield false and the
    // chain would never reset _isRunningJobs once it finally succeeds or bottoms out. It's passed
    // in as a nullable override so that it's read from _isRunningJobs lazily, on the coroutine's
    // first pump, since the returned Coroutine isn't necessarily pumped immediately.
    private Coroutine? TryGatherJobWork(
        ManagerJob? job,
        AnyBoxed<PendingJobWork?> pendingWork,
        bool? responsibleForFlagOverride,
        ManagerRun? run
    )
    {
        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"Manager.TryDoWork called with {job} as next job."
        );
        return job == null ? null : TryGatherNextJobWorkInner();

        Coroutine TryGatherNextJobWorkInner()
        {
            if (run != null)
            {
                run.BeginJob(job);
            }
            else if (HasPausedRun)
            {
                // Work must never start next to a paused run, which would continue with what it
                // gathered before.
                CancelRun("other work was started");
            }

            var responsibleForFlag = responsibleForFlagOverride ?? !_isRunningJobs;
            _isRunningJobs = true;

            // The finally also runs when the coroutine is cancelled (e.g. the managing pawn was
            // interrupted), which is the only way the flag gets reset in that case.
            try
            {
                foreach (var condition in GatherBody(responsibleForFlag))
                {
                    yield return condition;
                }
            }
            finally
            {
                if (responsibleForFlag && pendingWork.Value == null)
                {
                    _isRunningJobs = false;
                }
            }
        }

        Coroutine GatherBody(bool responsibleForFlag)
        {
            string jobLogLabel = null!;
            try
            {
                jobLogLabel = job.Tab.GetMainLabel(job) + " (" + job.Tab.GetSubLabel(job) + ")";
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Suspending manager job because it errored on "
                        + $"{nameof(TryGatherNextJobWork)}: \n{err}"
                );
                job.SuspendForError(err);
            }
            if (job.CausedException != null)
            {
                yield return (
                    TryGatherJobWork(NextJob, pendingWork, responsibleForFlag, run) ?? []
                ).ResumeWhenOtherCoroutineIsCompleted(
                    debugHandle: $"TryGatherNextJobWorkAfterException1({job.GetUniqueLoadID()})"
                );
                yield break;
            }

            ManagerLog log = new(job) { LogLabel = jobLogLabel };
            var wasCompleted = job.JobState == ManagerJobState.Completed;
            var pending = new PendingJobWork(job, log, wasCompleted, responsibleForFlag)
            {
                Run = run,
            };

            AnyBoxed<object?> data = new(null);
            Coroutine coroutine = null!;
            try
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(
                    $"Setting up job's gather coroutine."
                );
                var outcome = JobPhaseOutcome.For(job.GatherJobDataCoroutine(log, data));
                coroutine = outcome.Match(
                    r => r.Value,
                    _ =>
                    {
                        // Legacy (obsolete TryDoJobCoroutine) jobs mutate game state in a single
                        // step, so none of that can safely run during gather; defer running the
                        // whole thing to the execute phase instead, same as a two-phase job's real
                        // mutations would be.
                        pending.IsLegacyFallback = true;
                        return [];
                    }
                );
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Suspending manager job because it errored on setting up "
                        + $"{nameof(TryGatherNextJobWork)}: \n{err}"
                );
                job.SuspendForError(err);
            }
            if (job.CausedException != null)
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(
                    $"Since setting up the job caused an exception, let's try to do the next job."
                );
                yield return (
                    TryGatherJobWork(NextJob, pendingWork, responsibleForFlag, run) ?? []
                ).ResumeWhenOtherCoroutineIsCompleted(
                    debugHandle: $"TryGatherNextJobWorkAfterException2({job.GetUniqueLoadID()})"
                );
                yield break;
            }

            ColonyManagerReduxMod.Instance.LogVerboseMessage(
                $"Waiting for job's gather coroutine to complete."
            );
            var handle = MultiTickCoroutineManager.StartCoroutine(
                coroutine,
                debugHandle: $"TryGatherNextJobWork({job.GetUniqueLoadID()})"
            );
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            ColonyManagerReduxMod.Instance.LogVerboseMessage($"Job's gather coroutine completed.");

            if (handle.Exception is Exception err2)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Suspending manager job because it errored on gathering "
                        + $"{nameof(TryGatherNextJobWork)}: \n{err2}"
                );
                job.SuspendForError(err2);

                ColonyManagerReduxMod.Instance.LogVerboseMessage(
                    $"Since gathering the job caused an exception, let's try to do the next job."
                );
                yield return (
                    TryGatherJobWork(NextJob, pendingWork, responsibleForFlag, run) ?? []
                ).ResumeWhenOtherCoroutineIsCompleted(
                    debugHandle: $"TryGatherNextJobWorkAfterException3({job.GetUniqueLoadID()})"
                );
                yield break;
            }

            pending.GatheredData = data.Value;
            pendingWork.Value = pending;
            run?.FinishGathering(pending);
        }
    }

    /// <summary>
    ///     Execute the work gathered by a preceding call to
    ///     <see cref="TryGatherNextJobWork(AnyBoxed{PendingJobWork})"/>
    ///     for the same job, applying whatever changes it decided on. Does nothing if the job has
    ///     been deleted or suspended since.
    /// </summary>
    internal Coroutine TryExecuteJobWork(PendingJobWork pending)
    {
        // The finally also runs when the coroutine is cancelled (e.g. the managing pawn was
        // interrupted), which is the only way the flag gets reset in that case.
        try
        {
            foreach (var condition in ExecuteJobWorkBody(pending))
            {
                yield return condition;
            }
        }
        finally
        {
            if (pending.ResponsibleForFlag)
            {
                _isRunningJobs = false;
            }
        }
    }

    /// <summary>
    ///     Gives up on work gathered by a preceding call to
    ///     <see cref="TryGatherNextJobWork(AnyBoxed{PendingJobWork})"/> without executing it.
    /// </summary>
    internal void AbandonJobWork(PendingJobWork pending)
    {
        if (pending.ResponsibleForFlag)
        {
            _isRunningJobs = false;
        }
    }

    private Coroutine ExecuteJobWorkBody(PendingJobWork pending)
    {
        var job = pending.Job;
        var log = pending.Log;
        var workDone = pending.WorkDone;

        // Work that isn't part of a run isn't cancelled when its job is deleted or suspended.
        if (job.IsSuspended || !HasJob(job))
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"Not executing {job.GetUniqueLoadID()} because it was deleted or suspended."
            );
            yield break;
        }

        if (pending.IsLegacyFallback || pending.GatheredData != null)
        {
            Coroutine? executeCoroutine = null;
            try
            {
                ColonyManagerReduxMod.Instance.LogVerboseMessage(
                    $"Setting up job's execute coroutine."
                );
                executeCoroutine = pending.IsLegacyFallback
                    // The obsolete fallback mutates game state in one step, so - unlike a
                    // two-phase job - it only runs now, gated behind the execute phase's
                    // timing, instead of during gather.
#pragma warning disable CS0618 // Type or member is obsolete
                    ? job.TryDoJobCoroutine(log, workDone)
#pragma warning restore CS0618
                    : job.ExecuteJobDataCoroutine(log, pending.GatheredData, workDone);
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Suspending manager job because it errored on setting up "
                        + $"{nameof(TryExecuteJobWork)}: \n{err}"
                );
                job.SuspendForError(err);
            }

            if (job.CausedException == null)
            {
                var outcome = JobPhaseOutcome.For(executeCoroutine);
                if (outcome is not JobPhaseOutcome.Ready { Value: var readyExecuteCoroutine })
                {
                    ColonyManagerReduxMod.Instance.LogError(
                        $"Manager job {job.GetUniqueLoadID()} ({job.GetType().Name}) "
                            + $"implements neither the two-phase {nameof(ManagerJob.GatherJobDataCoroutine)} "
                            + $"API nor the (obsolete) {nameof(ManagerJob.TryDoJobCoroutine)} "
                            + "fallback, so it cannot do any work. Suspending it."
                    );
                    job.SuspendForError(
                        new NotImplementedException(
                            $"{job.GetType().Name} does not implement "
                                + $"{nameof(ManagerJob.GatherJobDataCoroutine)} or "
                                + $"{nameof(ManagerJob.TryDoJobCoroutine)}."
                        )
                    );
                }
                else
                {
                    ColonyManagerReduxMod.Instance.LogVerboseMessage(
                        $"Waiting for job's execute coroutine to complete."
                    );
                    var handle = MultiTickCoroutineManager.StartCoroutine(
                        readyExecuteCoroutine,
                        debugHandle: $"TryExecuteJobWork({job.GetUniqueLoadID()})"
                    );
                    yield return handle.ResumeWhenOtherCoroutineIsCompleted();
                    ColonyManagerReduxMod.Instance.LogVerboseMessage(
                        $"Job's execute coroutine completed."
                    );

                    if (handle.Exception is Exception err2)
                    {
                        ColonyManagerReduxMod.Instance.LogError(
                            "Suspending manager job because it errored on executing "
                                + $"{nameof(TryExecuteJobWork)}: \n{err2}"
                        );
                        job.SuspendForError(err2);
                    }
                }
            }
        }

        pending.Run?.FinishCurrentJob();

        if (job.CausedException != null)
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(
                $"Since executing the job caused an exception, let's try to do the next job."
            );
            AnyBoxed<PendingJobWork?> nextPending = new(null);
            yield return (
                TryGatherJobWork(NextJob, nextPending, null, pending.Run) ?? []
            ).ResumeWhenOtherCoroutineIsCompleted(
                debugHandle: $"TryExecuteJobWorkAfterException({job.GetUniqueLoadID()})"
            );
            if (nextPending.Value != null)
            {
                yield return TryExecuteJobWork(nextPending.Value)
                    .ResumeWhenOtherCoroutineIsCompleted();
            }
            yield break;
        }

        if (ShouldLogJobRun(pending.WasCompleted, job.JobState))
        {
            // Don't log jobs where the state is Completed both before and after; those runs
            // are only for checking whether a job should be resumed again, and it was
            // decided we weren't about to resume yet.
            ColonyManagerReduxMod.Instance.LogVerboseMessage(
                $"Since the job did something, let's log it."
            );
            log._workDone = workDone;
            foreach (var jobLogger in _manager.CompsOfType<IJobLogger>())
            {
                jobLogger.AddLog(log);
            }
        }

        // mark job as dealt with
        ColonyManagerReduxMod.Instance.LogVerboseMessage($"Mark the job as having been updated.");
        job.Touch();
        if (pending.Run != null)
        {
            job.RunsOverTimeLimit = 0;
        }

        if (!workDone)
        {
            ColonyManagerReduxMod.Instance.LogVerboseMessage(
                $"Since the job did not do any work, let's try to do the next job."
            );
            AnyBoxed<PendingJobWork?> nextPending = new(null);
            yield return (
                TryGatherJobWork(NextJob, nextPending, null, pending.Run) ?? []
            ).ResumeWhenOtherCoroutineIsCompleted(
                debugHandle: $"TryExecuteJobWorkAfterNoWorkDone({job.GetUniqueLoadID()})"
            );
            if (nextPending.Value != null)
            {
                yield return TryExecuteJobWork(nextPending.Value)
                    .ResumeWhenOtherCoroutineIsCompleted();
            }
            ColonyManagerReduxMod.Instance.LogVerboseMessage(
                $"Back from the next job after the one with no work done."
            );
        }
    }

    // Suppresses logging a job run that was Completed both before and after TryDoJob; those
    // runs are only checking whether a job should be resumed and didn't actually do anything.
    internal static bool ShouldLogJobRun(bool wasCompletedBefore, ManagerJobState stateAfter) =>
        !wasCompletedBefore || stateAfter != ManagerJobState.Completed;

    // Renumbers priorities densely from 0 (preserving relative priority order) and physically
    // re-sorts the backing list to match, so Jobs/JobList/JobsOfType<T> can always be trusted as
    // already priority-ordered instead of every read site needing its own OrderBy.
    //
    // Priorities are a single space shared across every job type (Add assigns MaxPriority + 1
    // globally, not per-type), while Reprioritize/SwitchPriorities (used by Top/Bottom/Increase/
    // DecreasePriority) only mutate Priority fields on same-type jobs without moving list entries.
    // So after one of those calls the list can be physically out of order relative to the newly
    // assigned priorities; this is the one place - called after every mutating operation, plus
    // post-load - that reconciles physical order back to priority order for every job, not just
    // the ones that were just touched.
    private void CleanPriorities()
    {
        var jobList = JobList;
        var currentPriorities = new int[jobList.Count];
        for (var i = 0; i < jobList.Count; i++)
        {
            currentPriorities[i] = jobList[i].Priority;
        }

        var newPriorities = ComputeCleanedPriorities(currentPriorities);
        for (var i = 0; i < jobList.Count; i++)
        {
            jobList[i].Priority = newPriorities[i];
        }

        // ComputeSortOrder on the old priorities yields the same order as on the new (dense) ones
        // -- the renumbering above preserves relative order, it's a monotonic relabeling.
        var sortOrder = ComputeSortOrder(currentPriorities);
        var sortedJobs = new ManagerJob[jobList.Count];
        for (var rank = 0; rank < sortOrder.Length; rank++)
        {
            sortedJobs[rank] = jobList[sortOrder[rank]];
        }
        jobList.Clear();
        jobList.AddRange(sortedJobs);
    }

    // Renumbers priorities densely from 0, preserving the relative order jobs are already in
    // (ties broken by original position).
    internal static int[] ComputeCleanedPriorities(IReadOnlyList<int> currentPrioritiesInOrder)
    {
        var order = ComputeSortOrder(currentPrioritiesInOrder);
        var result = new int[currentPrioritiesInOrder.Count];
        for (var rank = 0; rank < order.Length; rank++)
        {
            result[order[rank]] = rank;
        }
        return result;
    }

    // Returns the indices of `priorities` in ascending-priority visiting order (ties broken by
    // original position) -- i.e. applying this as a permutation to the original sequence
    // physically sorts it by priority.
    internal static int[] ComputeSortOrder(IReadOnlyList<int> priorities) =>
        [.. Enumerable.Range(0, priorities.Count).OrderBy(i => priorities[i])];

    private static void SwitchPriorities(ManagerJob a, ManagerJob b) =>
        (b.Priority, a.Priority) = (a.Priority, b.Priority);

    private void Reprioritize<T>(T job, int newPriority)
        where T : ManagerJob
    {
        // get list of priorities for this type.
        var jobsOfTypeCount = Jobs.OfType<T>().Count();
        using var jobsOfType = ArrayPool<ManagerJob>.Shared.RentWithSelfReturn(jobsOfTypeCount);
        var priorities = new int[jobsOfTypeCount];
        var movedIndex = -1;
        // Jobs is always kept physically sorted by Priority (see CleanPriorities), so OfType
        // alone already yields this type's jobs in priority order.
        foreach (var (j, i) in Jobs.OfType<T>().Select((j, i) => (j, i)))
        {
            jobsOfType[i] = j;
            priorities[i] = j.Priority;
            if (j == job)
            {
                movedIndex = i;
            }
        }

        var newPriorities = ComputeReprioritizedPriorities(priorities, movedIndex, newPriority);

        // fill in priorities, making sure we don't affect other types.
        for (var i = 0; i < jobsOfTypeCount; i++)
        {
            jobsOfType[i].Priority = newPriorities[i];
        }
        CleanPriorities();
    }

    // Moves the job at `movedIndex` (within the ascending-by-priority `oldPrioritiesAscending`
    // list) to `newPriorityForMoved`, then redistributes the original set of priority values
    // across the resulting order, so other same-type jobs' priority values are otherwise
    // untouched (they still get renumbered densely afterwards by CleanPriorities).
    internal static int[] ComputeReprioritizedPriorities(
        IReadOnlyList<int> oldPrioritiesAscending,
        int movedIndex,
        int newPriorityForMoved
    )
    {
        var n = oldPrioritiesAscending.Count;
        var currentPriority = new int[n];
        for (var i = 0; i < n; i++)
        {
            currentPriority[i] = oldPrioritiesAscending[i];
        }
        currentPriority[movedIndex] = newPriorityForMoved;

        var order = Enumerable.Range(0, n).OrderBy(i => currentPriority[i]).ToArray();

        var result = new int[n];
        for (var rank = 0; rank < n; rank++)
        {
            result[order[rank]] = oldPrioritiesAscending[rank];
        }
        return result;
    }

    internal void TopPriority<T>(T job)
        where T : ManagerJob => Reprioritize(job, -1);

    internal void BottomPriority<T>(T job)
        where T : ManagerJob => Reprioritize(job, MaxPriority + 1);

    internal void IncreasePriority<T>(T job)
        where T : ManagerJob
    {
        var prioritiesOfType = Jobs.OfType<T>().Select(mj => mj.Priority).ToArray();
        var adjacentPriority = FindAdjacentPriority(prioritiesOfType, job.Priority, lower: true);
        ManagerJob jobB = Jobs.OfType<T>().First(mj => mj.Priority == adjacentPriority);
        SwitchPriorities(job, jobB);
        CleanPriorities();
    }

    internal void DecreasePriority<T>(T job)
        where T : ManagerJob
    {
        var prioritiesOfType = Jobs.OfType<T>().Select(mj => mj.Priority).ToArray();
        var adjacentPriority = FindAdjacentPriority(prioritiesOfType, job.Priority, lower: false);
        ManagerJob jobB = Jobs.OfType<T>().First(mj => mj.Priority == adjacentPriority);
        SwitchPriorities(job, jobB);
        CleanPriorities();
    }

    // Finds the priority value immediately adjacent to `currentPriority` within
    // `prioritiesOfType` (the largest one below it, or the smallest one above it). Throws
    // InvalidOperationException if there's no such value (i.e. currentPriority is already at
    // the top/bottom of its type).
    internal static int FindAdjacentPriority(
        IReadOnlyList<int> prioritiesOfType,
        int currentPriority,
        bool lower
    ) =>
        lower
            ? prioritiesOfType.Where(p => p < currentPriority).Max()
            : prioritiesOfType.Where(p => p > currentPriority).Min();
}
