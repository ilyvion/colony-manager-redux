// ManagerJob.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Buffers;
using System.Text;
using ilyvion.Laboratory.Extensions;
using Verse.AI;

namespace ColonyManagerRedux;

/// <summary>
/// Represents a manager job with specific settings of type <typeparamref name="TSettings"/>.
/// </summary>
/// <typeparam name="TSettings">The type of settings associated with this manager job.</typeparam>
public abstract class ManagerJob<TSettings>(Manager manager) : ManagerJob(manager)
    where TSettings : ManagerSettings
{
    /// <summary>
    /// Gets the manager settings for this job.
    /// </summary>
    public TSettings ManagerSettings =>
        ColonyManagerReduxMod.Settings.ManagerSettingsFor<TSettings>(Def)
        ?? throw new InvalidOperationException(
            $"Type {GetType().Name} claims to have a "
                + $"manager settings type of {typeof(TSettings).Name}, but no such type has been "
                + "registered. Did you remember to add your settings type to your ManagerDef with a "
                + "managerSettingsClass value?"
        );
}

/// <summary>
/// Represents a manager job with specific settings of type <typeparamref name="TSettings"/>,
/// whose asynchronous work is split into a gather phase (which decides what needs to be
/// done, without changing anything in the game) and an execute phase (which applies those
/// decisions), communicating between the two via a <typeparamref name="TWorkData"/> value.
/// </summary>
/// <typeparam name="TSettings">The type of settings associated with this manager job.</typeparam>
/// <typeparam name="TWorkData">The type used to carry the gather phase's decisions to the execute phase.</typeparam>
public abstract class ManagerJob<TSettings, TWorkData>(Manager manager)
    : ManagerJob<TSettings>(manager)
    where TSettings : ManagerSettings
{
    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the concrete job type derives from this class without overriding
    /// <see cref="GatherJobDataCoroutine(ManagerLog, AnyBoxed{TWorkData})"/> — every job built on
    /// this class must implement the gather phase.
    /// </exception>
    public sealed override Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<object?> data
    )
    {
        ArgumentNullException.ThrowIfNull(data);

        AnyBoxed<TWorkData?> typedData = new(default);
        yield return GatherJobDataCoroutine(jobLog, typedData).ResumeWhenOtherCoroutineSucceeds();
        data.Value = typedData.Value;
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    /// Thrown if called without gathered data of type <typeparamref name="TWorkData"/>; this
    /// would indicate a bug in the gather/execute sequencing that calls this method, not a
    /// legitimate "no work" state.
    /// </exception>
    public sealed override Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        object? data,
        Boxed<bool> workDone
    ) =>
        data is TWorkData typedData
            ? ExecuteJobDataCoroutine(jobLog, typedData, workDone)
            : throw new InvalidOperationException(
                $"{GetType().Name}.{nameof(ExecuteJobDataCoroutine)} was invoked without "
                    + $"gathered data of type {typeof(TWorkData).Name}. This indicates a bug in "
                    + "the caller's gather/execute sequencing."
            );

    /// <summary>
    /// Gathers the information needed to perform the job, without making any changes to
    /// the game world (e.g. finding and sorting candidate targets, but not designating
    /// them). The resulting data is passed to
    /// <see cref="ExecuteJobDataCoroutine(ManagerLog, TWorkData, Boxed{bool})"/>.
    /// </summary>
    /// <param name="jobLog">The log to record job actions and results.</param>
    /// <param name="data">A boxed value to store the gathered data in.</param>
    /// <returns>A coroutine representing the asynchronous gather operation.</returns>
    protected abstract Coroutine GatherJobDataCoroutine(
        ManagerLog jobLog,
        AnyBoxed<TWorkData?> data
    );

    /// <summary>
    /// Executes the job using the data gathered by
    /// <see cref="GatherJobDataCoroutine(ManagerLog, AnyBoxed{TWorkData})"/>.
    /// </summary>
    /// <param name="jobLog">The log to record job actions and results.</param>
    /// <param name="data">The data gathered by the gather phase.</param>
    /// <param name="workDone">A boxed boolean indicating whether work was done.</param>
    /// <returns>A coroutine representing the asynchronous execute operation.</returns>
    protected abstract Coroutine ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        TWorkData data,
        Boxed<bool> workDone
    );
}

/// <summary>
/// Represents a manager job with specific settings of type <typeparamref name="TSettings"/> and
/// default settings of type <typeparamref name="TDefaultSettings"/>, whose asynchronous work is
/// split into a gather phase and an execute phase as in
/// <see cref="ManagerJob{TSettings, TWorkData}"/>.
/// </summary>
/// <typeparam name="TSettings">The type of settings associated with this manager job.</typeparam>
/// <typeparam name="TDefaultSettings">
/// The type of default settings associated with this manager job's job type.
/// </typeparam>
/// <typeparam name="TWorkData">The type used to carry the gather phase's decisions to the execute phase.</typeparam>
#pragma warning disable CA1005 // Three type parameters are needed to expose both settings kinds
public abstract class ManagerJob<TSettings, TDefaultSettings, TWorkData>(Manager manager)
    : ManagerJob<TSettings, TWorkData>(manager)
    where TSettings : ManagerSettings
    where TDefaultSettings : ManagerDefaultSettings
#pragma warning restore CA1005
{
    /// <summary>
    /// Gets the manager default settings for this job's job type.
    /// </summary>
    public TDefaultSettings ManagerDefaultSettings =>
        ColonyManagerReduxMod.Settings.ManagerDefaultSettingsFor<TDefaultSettings>(Def)
        ?? throw new InvalidOperationException(
            $"Type {GetType().Name} claims to have a "
                + $"manager default settings type of {typeof(TDefaultSettings).Name}, but no such "
                + "type has been registered. Did you remember to add your default settings type "
                + "to your ManagerDef with a managerDefaultSettingsClass value?"
        );
}

/// <summary>
/// Represents a base class for all manager jobs, providing core functionality for job management,
/// serialization, and interaction with the manager system.
/// </summary>
[CoroutineSettingsType]
public abstract class ManagerJob : ILoadReferenceable, IExposable
{
    internal ManagerDef _def;

    /// <summary>
    /// Gets the <see cref="ManagerDef"/> associated with this manager job.
    /// </summary>
    public ManagerDef Def => _def;

    private List<ManagerJobComp> _comps = [];

    private bool _shouldCheckReachable;

    /// <summary>
    /// Gets or sets a value indicating whether the job should check if targets are reachable.
    /// </summary>
    public ref bool ShouldCheckReachable => ref _shouldCheckReachable;

    private int _jobCreatedTick = Find.TickManager.TicksGame;
    private int _lastActionTick = -1;
    private bool _forceUpdateRequested;

    /// <summary>
    /// Gets the number of ticks since the job was last updated.
    /// </summary>
    public int TicksSinceLastUpdate =>
        ComputeTicksSinceLastUpdate(
            _lastActionTick,
            _jobCreatedTick,
            _forceUpdateRequested,
            Find.TickManager.TicksGame
        );

    internal static int ComputeTicksSinceLastUpdate(
        int lastActionTick,
        int jobCreatedTick,
        bool forceUpdateRequested,
        int currentTick
    ) =>
        lastActionTick < 0
            ? (forceUpdateRequested ? 0 : currentTick - jobCreatedTick)
            : currentTick - lastActionTick;

    /// <summary>
    /// Gets the number of ticks since the job should have last been updated.
    /// </summary>
    public int TicksSinceShouldUpdate => TicksSinceLastUpdate - UpdateInterval.Ticks;

    /// <summary>
    /// Gets a value indicating whether the job has been updated at least once.
    /// </summary>
    public bool HasBeenUpdated => _lastActionTick != -1;

    /// <summary>
    /// Gets a value indicating whether the mod created this job automatically and it isn't in use
    /// yet. Such a job doesn't count as a conflict when a gravship lands, whether it's the map's
    /// or the gravship's, and the map's is replaced when the gravship carries a job of the same
    /// type.
    /// </summary>
    public virtual bool IsUnusedAutoCreatedJob => false;

    /// <summary>
    /// Gets a value indicating whether a force update has been requested (via <see cref="Untouch"/>)
    /// and is still awaiting the job actually being processed.
    /// </summary>
    public bool IsForceUpdatePending => _forceUpdateRequested;

    internal Manager _manager;

    /// <summary>
    /// Gets the <see cref="ColonyManagerRedux.Manager"/> instance associated with this job.
    /// </summary>
    public Manager Manager => _manager;

    private bool _usePathBasedDistance;

    /// <summary>
    /// Gets or sets a value indicating whether to use path-based distance calculations for this job.
    /// </summary>
    public ref bool UsePathBasedDistance => ref _usePathBasedDistance;

    internal int Priority;

    private bool _isSuspended;

    private int _runsOverTimeLimit;

    /// <summary>
    /// How many of the job's latest runs in a row were stopped for going over
    /// <see cref="Settings.JobTimeLimitTicks"/>.
    /// </summary>
    internal int RunsOverTimeLimit
    {
        get => _runsOverTimeLimit;
        set => _runsOverTimeLimit = value;
    }

    private UpdateInterval _updateInterval;
    private int _updateIntervalScribe;

    private int _loadID = -1;
    internal int LoadID => _loadID;
    private bool isManaged;

    private Trigger? _trigger;

    /// <summary>
    /// Gets the trigger associated with this manager job.
    /// </summary>
    public Trigger? Trigger
    {
        get => _trigger;
        protected set => _trigger = value;
    }

    /// <summary>
    /// Gets a value indicating whether this manager job can be imported and exported.
    /// </summary>
    public virtual bool IsTransferable => true;

    /// <summary>
    /// Gets the amount expected to be added on top of the trigger's current count once this
    /// job's pending designations are completed (e.g. wood on trees already marked for
    /// felling), for use as a "pending" overlay on top of the current-stock progress bar.
    /// </summary>
    public virtual int ExpectedAdditionalCount => 0;

    /// <summary>
    /// Gets whether counting <see cref="ExpectedAdditionalCount"/> failed, so that it is the last
    /// count that worked. The UI marks such a count.
    /// </summary>
    public virtual bool ExpectedAdditionalCountFailed => false;

    /// <summary>
    /// Initializes a new instance of the <see cref="ManagerJob"/> class with the specified manager.
    /// </summary>
    /// <param name="manager">The manager instance associated with this job.</param>
#pragma warning disable CS8618 // Set by ManagerDefMaker.MakeManagerJob
    protected ManagerJob(Manager manager)
#pragma warning restore CS8618
    {
        var settings = ColonyManagerReduxMod.Settings;
        ShouldCheckReachable = settings.DefaultShouldCheckReachable;
        UsePathBasedDistance = settings.DefaultUsePathBasedDistance;
        _updateInterval = settings.DefaultUpdateInterval;
        if (!settings.NewJobsAreImmediatelyOutdated)
        {
            // set last updated to current time
            Touch();
        }

        _manager = manager;
    }

    private ManagerJobState _jobState;

    /// <summary>
    /// Gets the current job state of the manager job.
    /// </summary>
    public ManagerJobState JobState
    {
        get => _jobState;
        protected set => _jobState = value;
    }

    /// <summary>
    /// Gets a value indicating whether the manager job has been completed.
    /// </summary>
    public bool IsCompleted => JobState == ManagerJobState.Completed;

    /// <summary>
    /// Gets the tooltip text displayed when the manager job has been completed.
    /// </summary>
    public virtual string IsCompletedTooltip => LanguageData.Job.JobHasbeenCompletedTooltip;

    /// <summary>
    /// Gets a value indicating whether this manager job is valid.
    /// </summary>
    public virtual bool IsValid => Manager != null && _def != null;

    /// <summary>
    /// Gets why this manager job isn't valid, for the log, such as "its recipe 'X' is no longer
    /// loaded". Null if the job is valid or the reason isn't known.
    /// </summary>
    /// <remarks>
    /// An invalid job is removed when a saved game is loaded. With a reason, that is logged as a
    /// warning that names the job; without one, as an error that asks for a report.
    /// </remarks>
    public virtual string? InvalidReason => null;

    /// <summary>
    /// Gets why this manager job isn't valid, for the player: full sentences in their language,
    /// shown as the job's tooltip in the import window. <see cref="InvalidReason"/> by default.
    /// </summary>
    public virtual string? InvalidTooltip => InvalidReason;

    /// <summary>
    /// Gets the display label for this manager job.
    /// </summary>
    public virtual string Label => _def.label.CapitalizeFirst();

    /// <summary>
    /// Gets or sets a value indicating whether this manager job is currently managed.
    /// </summary>
    public virtual bool IsManaged
    {
        get => isManaged;
        set
        {
            isManaged = value;
            if (isManaged && _loadID == -1)
            {
                _loadID = Manager.GetNextManagerJobID();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the job should be performed now, based on whether it is managed and should be updated.
    /// </summary>
    public bool ShouldDoNow => IsManaged && ShouldUpdate;

    /// <summary>
    /// Whether managers can work on this job when it's due: it isn't suspended, and loading it
    /// didn't find an error, which leaves <see cref="CausedException"/> set without suspending it.
    /// </summary>
    internal bool CanBeWorkedOn => !IsSuspended && CausedException == null;

    private bool ShouldUpdate =>
        ComputeShouldUpdate(
            _forceUpdateRequested,
            _lastActionTick,
            UpdateInterval.Ticks,
            Find.TickManager.TicksGame
        );

    internal static bool ComputeShouldUpdate(
        bool forceUpdateRequested,
        int lastActionTick,
        int intervalTicks,
        int currentTick
    ) =>
        forceUpdateRequested
        || lastActionTick < 0
        || (lastActionTick + intervalTicks) < currentTick;

    /// <summary>
    /// Gets or sets a value indicating whether this manager job is currently suspended. Suspending
    /// the job stops a manager's work on it, whether that is in progress or paused.
    /// </summary>
    public bool IsSuspended
    {
        get => _isSuspended;
        set
        {
            _isSuspended = value;
            CausedException = null;
            RunsOverTimeLimit = 0;
            if (value)
            {
                Manager?.JobTracker.CancelRunOf(this, "it was suspended");
            }
        }
    }

    /// <summary>
    /// Suspends the job because it threw <paramref name="exception"/> while being worked on. Unlike
    /// setting <see cref="IsSuspended"/>, this doesn't cancel the run, which goes on to the next
    /// due job.
    /// </summary>
    internal void SuspendForError(Exception exception)
    {
        _isSuspended = true;
        CausedException = exception;
    }

    /// <summary>
    /// Gets the tooltip text displayed when the manager job has been suspended.
    /// </summary>
    public virtual string IsSuspendedTooltip => LanguageData.Job.JobHasBeenSuspendedTooltip;

    /// <summary>
    /// Gets the tooltip text displayed when the manager job is suspended and has a
    /// <see cref="CausedException"/>: an exception it threw, going over the time limit, or a
    /// <see cref="JobProblemException"/>, which isn't why it is suspended.
    /// </summary>
    public virtual string IsSuspendedDueToExceptionTooltip =>
        CausedException switch
        {
            JobTimeLimitException => LanguageData.Job.JobHasBeenSuspendedOverTimeLimitTooltip,
            JobProblemException => IsSuspendedTooltip,
            _ => LanguageData.Job.JobHasBeenSuspendedDueToExceptionTooltip,
        };

    /// <summary>
    /// Whether <see cref="CausedException"/> is there because the job went over
    /// <see cref="Settings.JobTimeLimitTicks"/>, not because it threw.
    /// </summary>
    internal bool IsSuspendedForTimeLimit => CausedException is JobTimeLimitException;

    /// <summary>
    /// Gets the <see cref="ManagerTab"/> associated with this manager job.
    /// </summary>
    public ManagerTab Tab => Manager.TabFor(_def.managerTabClass);

    /// <summary>
    /// Gets an enumerable collection of target identifiers associated with this manager job.
    /// </summary>
    public abstract IEnumerable<string> Targets { get; }

    /// <summary>
    /// Gets the settings the player can change that exporting this job leaves out, such as
    /// references to things on the map. When a manager is interrupted, its work on a job continues
    /// later unless the job's exported data or any of these changed in the meantime. They are
    /// compared in order, with <see cref="object.Equals(object, object)"/>.
    /// </summary>
    public virtual IEnumerable<object?> SettingsLeftOutOfExport => [];

    private CachedValue<string>? _cachedTargetsLabel;

    /// <summary>
    /// Gets a comma-separated label of <see cref="Targets"/>, or a "none" placeholder if empty.
    /// </summary>
    /// <remarks>
    /// Building this can be expensive for jobs with large allow-lists (it resolves a label per
    /// target), so it's cached until <see cref="Notify_TargetsChanged"/> is called.
    /// </remarks>
    public string TargetsLabel =>
        (
            _cachedTargetsLabel ??= new CachedValue<string>(() =>
                Targets.Any() ? string.Join(", ", Targets) : (string)LanguageData.Common.None
            )
        ).TryGetValue(out var label)
            ? label
            : "";

    /// <summary>
    /// Invalidates the cached <see cref="TargetsLabel"/>. Call this whenever the set of allowed
    /// targets for this job changes.
    /// </summary>
    public void Notify_TargetsChanged() => _cachedTargetsLabel?.Invalidate();

    /// <summary>
    /// Gets or sets the update interval for this manager job. A new job starts with
    /// <see cref="Settings.DefaultUpdateInterval"/>.
    /// </summary>
    public virtual UpdateInterval UpdateInterval
    {
        get => _updateInterval;
        set => _updateInterval = value;
    }

    /// <summary>
    /// Gets the <see cref="WorkTypeDef"/> associated with this manager job, or null if none.
    /// </summary>
    public abstract WorkTypeDef? WorkTypeDef { get; }

    /// <summary>
    /// Gets the maximum upper threshold value for this manager job.
    /// </summary>
    public virtual int MaxUpperThreshold { get; } = Constants.DefaultMaxUpperThreshold;

    /// <summary>
    /// Gets or sets the exception that caused this manager job to be suspended, or the
    /// <see cref="JobProblemException"/> that keeps managers from working on it, if any.
    /// </summary>
    public Exception? CausedException
    {
        get;
        set
        {
            field = value;
            CausedExceptionText = null;
        }
    }

    /// <summary>
    /// Gets the cached string representation of <see cref="CausedException"/>, if any.
    /// </summary>
    public string? CausedExceptionText
    {
        get
        {
            if (field == null && CausedException != null)
            {
                field = HarmonyModStacktraceCaching.ToStringUncached(CausedException);
            }
            return field;
        }
        private set;
    }

    /// <summary>
    /// Gets the tooltip text that explains <see cref="CausedException"/> on the job's row in a job
    /// list, or null if there is none.
    /// </summary>
    public string? CausedExceptionTooltip =>
        CausedException == null ? null
        : !IsSuspended || CausedException is JobProblemException ? CausedExceptionText
        : LanguageData.Job.CausedException(CausedExceptionText).Resolve();

    internal void Initialize()
    {
        _comps = [];
        foreach (var compProperties in _def.jobComps)
        {
            ManagerJobComp? managerJobComp = null;
            try
            {
                managerJobComp = ActivatorUtility.CreateInstance<ManagerJobComp>(
                    compProperties.compClass
                );
                managerJobComp.Parent = this;
                _comps.Add(managerJobComp);
                managerJobComp.InitializeInt(compProperties);
            }
            catch (Exception ex)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Could not instantiate or initialize a ManagerJobComp: " + ex
                );
                if (managerJobComp != null)
                {
                    _ = _comps.Remove(managerJobComp);
                }
            }
        }
    }

    /// <summary>
    /// Called after the manager job has been created to perform any additional initialization.
    /// </summary>
    public virtual void PostMake() { }

    internal void PostMakeComps()
    {
        foreach (var comp in _comps)
        {
            try
            {
                comp.PostMake();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerJobComp caused exception during {nameof(ManagerJobComp.PostMake)}",
                    err
                );
            }
        }
    }

    /// <summary>
    /// Called before exporting this manager job, allowing for any necessary pre-export logic.
    /// </summary>
    public virtual void PreExport() { }

    /// <summary>
    /// Called after exporting this manager job, allowing for any necessary post-export logic.
    /// </summary>
    public virtual void PostExport() { }

    /// <summary>
    /// Called before importing this manager job, allowing for any necessary pre-import logic.
    /// </summary>
    public virtual void PreImport() { }

    /// <summary>
    /// Called after importing this manager job to perform internal post-import logic, such as setting management state and updating triggers.
    /// </summary>
    public void PostImportInt()
    {
        IsManaged = true;
        if (Trigger is Trigger trigger)
        {
            trigger.Job = this;
        }
        if (!ColonyManagerReduxMod.Settings.NewJobsAreImmediatelyOutdated)
        {
            // set last updated to current time
            Touch();
        }
        PostImport();
    }

    /// <summary>
    /// Called after importing this manager job, allowing for any necessary post-import logic.
    /// </summary>
    public virtual void PostImport() { }

    /// <inheritdoc/>
    public virtual void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            _updateIntervalScribe = UpdateInterval.Ticks;
        }

        Scribe_Defs.Look(ref _def, "def");
        if (_def == null)
        {
            return;
        }

        // Loaded first, since warnings about the rest of the job's data name the job by it.
        if (Manager.ScribeSameMapData)
        {
            Scribe_Values.Look(ref _loadID, "loadID", 0);
        }
        else if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _loadID = Manager.GetNextManagerJobID();
        }

        Scribe_Deep.Look(ref _trigger, "trigger", this);
        Scribe_Values.Look(ref _updateIntervalScribe, "updateInterval");
        Scribe_Values.Look(ref ShouldCheckReachable, "shouldCheckReachable", true);
        Scribe_Values.Look(ref UsePathBasedDistance, "usePathBasedDistance");

        if (Manager.ScribeSameGameData)
        {
            Scribe_Values.Look(ref _lastActionTick, "lastActionTick");
            Scribe_Values.Look(
                ref _jobCreatedTick,
                "jobCreatedTick",
                _lastActionTick < 0 ? Find.TickManager.TicksGame : _lastActionTick
            );
            Scribe_Values.Look(ref _forceUpdateRequested, "forceUpdateRequested");
            Scribe_Values.Look(ref Priority, "priority");
            Scribe_Values.Look(ref _isSuspended, "isSuspended");
            Scribe_Values.Look(ref _runsOverTimeLimit, "runsOverTimeLimit");
            ExposeCausedException();
            Scribe_Values.Look(ref _jobState, "jobState");
        }
        if (Manager.ScribeSameMapData)
        {
            Scribe_References.Look(ref _manager, "manager");

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                // must be true if it was saved.
                IsManaged = true;
            }
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _updateInterval =
                Utilities.UpdateIntervalFromTicks(_updateIntervalScribe)
                ?? ColonyManagerReduxMod.Settings.DefaultUpdateInterval;
        }

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Initialize();
        }

        foreach (var comp in _comps)
        {
            comp.PostExposeData();
        }
    }

    /// <summary>
    /// Scribes the text of the error that suspended this job. An error on a job that isn't
    /// suspended is one found while loading, which each load looks for again. Loading uses
    /// <see cref="RunsOverTimeLimit"/>, so that is scribed first.
    /// </summary>
    private void ExposeCausedException()
    {
        // Saved as bytes because an exception's text can hold characters that XML can't, which
        // would make saving the game fail.
        byte[]? textBytes = null;
        if (Scribe.mode == LoadSaveMode.Saving && _isSuspended && CausedException != null)
        {
            textBytes = Encoding.UTF8.GetBytes(CausedExceptionTextForSaving(CausedException));
        }

        DataExposeUtility.LookByteArray(ref textBytes, "causedException");

        if (Scribe.mode == LoadSaveMode.LoadingVars && _isSuspended && textBytes != null)
        {
            var text = Encoding.UTF8.GetString(textBytes);
            CausedException =
                RunsOverTimeLimit >= JobTracker.MaxRunsOverTimeLimit
                    ? new JobTimeLimitException(text)
                    : new SavedJobException(text);
        }
    }

    private string CausedExceptionTextForSaving(Exception exception)
    {
        try
        {
            return CausedExceptionText ?? exception.GetType().ToString();
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Could not get the error text of {GetUniqueLoadID()} for saving: "
                    + err.GetType().FullName
            );
            return exception.GetType().ToString();
        }
    }

    /// <summary>
    /// Called to finalize initialization of the manager job and its comps (called from MapComponent).
    /// </summary>
    protected internal void FinalizeInitInt()
    {
        try
        {
            FinalizeInit();
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogException(
                $"ManagerJob caused exception during {nameof(FinalizeInit)}",
                err
            );
        }

        foreach (var comp in _comps)
        {
            try
            {
                comp.FinalizeInit();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerJobComp caused exception during {nameof(ManagerJobComp.FinalizeInit)}",
                    err
                );
            }
        }
    }

    /// <summary>
    /// Called to finalize initialization of the manager job (called from MapComponent).
    /// </summary>
    protected internal virtual void FinalizeInit() { }

    /// <summary>
    /// Attempts to perform the manager job asynchronously using a coroutine.
    /// </summary>
    /// <remarks>
    /// This is a temporary fallback for jobs that don't yet implement the two-phase
    /// <see cref="GatherJobDataCoroutine(ManagerLog, AnyBoxed{object})"/>/
    /// <see cref="ExecuteJobDataCoroutine(ManagerLog, object, Boxed{bool})"/> API, and will be
    /// removed once every job has been migrated. Because this method's whole body typically
    /// mutates game state, the caller runs it as the job's <i>execute</i> phase (not gather) —
    /// it does not get the early-start benefit two-phase jobs get, only the "finish instantly
    /// once done" one.
    /// </remarks>
    /// <param name="jobLog">The log to record job actions and results.</param>
    /// <param name="workDone">A boxed boolean indicating whether work was done.</param>
    /// <returns>A coroutine representing the asynchronous job operation.</returns>
    [Obsolete(
        "Implement the two-phase GatherJobDataCoroutine/ExecuteJobDataCoroutine API instead; "
            + "this fallback will be removed in a future version."
    )]
    public virtual Coroutine? TryDoJobCoroutine(ManagerLog jobLog, Boxed<bool> workDone) => null;

    /// <summary>
    /// Gathers the information needed to perform the job, without making any changes to
    /// the game world. The resulting data is passed to
    /// <see cref="ExecuteJobDataCoroutine(ManagerLog, object, Boxed{bool})"/>.
    /// </summary>
    /// <remarks>
    /// Returns <see langword="null"/> by default to signal that this job hasn't
    /// implemented the two-phase API, in which case the obsolete <see cref="TryDoJobCoroutine"/>
    /// is used as a fallback instead — run in full during the execute phase, since (unlike
    /// gathering) its body isn't guaranteed to be free of game-state mutation.
    /// </remarks>
    /// <param name="jobLog">The log to record job actions and results.</param>
    /// <param name="data">A boxed value to store the gathered data in.</param>
    /// <returns>A coroutine representing the asynchronous gather operation, or <see langword="null"/> if not implemented.</returns>
    public virtual Coroutine? GatherJobDataCoroutine(ManagerLog jobLog, AnyBoxed<object?> data) =>
        null;

    /// <summary>
    /// Executes the job using the data gathered by
    /// <see cref="GatherJobDataCoroutine(ManagerLog, AnyBoxed{object})"/>.
    /// </summary>
    /// <param name="jobLog">The log to record job actions and results.</param>
    /// <param name="data">The data gathered by the gather phase.</param>
    /// <param name="workDone">A boxed boolean indicating whether work was done.</param>
    /// <returns>A coroutine representing the asynchronous execute operation.</returns>
    public virtual Coroutine? ExecuteJobDataCoroutine(
        ManagerLog jobLog,
        object? data,
        Boxed<bool> workDone
    ) => null;

    /// <summary>
    /// Cleans up any resources or state associated with this manager job.
    /// </summary>
    /// <param name="jobLog">The log to record cleanup actions and results, or null if not needed.</param>
    public abstract void CleanUp(ManagerLog? jobLog = null);

    /// <summary>
    /// Cleans up and removes all designations in the provided list, logging the operation if a job log is provided.
    /// </summary>
    /// <param name="designations">The list of designations to clean up and remove.</param>
    /// <param name="jobLog">The log to record cleanup actions and results, or null if not needed.</param>
    protected static void CleanUpDesignations(
        List<Designation> designations,
        ManagerLog? jobLog = null
    )
    {
        ArgumentNullException.ThrowIfNull(designations);

        var originalCount = designations.Count;

        // cancel outstanding designation
        foreach (var designation in designations)
        {
            designation.Delete();
        }

        // clear the list completely
        designations.Clear();

        var newCount = designations.Count;
        if (originalCount != newCount)
        {
            jobLog?.AddDetail(
                LanguageData.Logs.CleanJobCompletedDesignations(
                    originalCount - newCount,
                    originalCount,
                    newCount
                )
            );
        }
    }

    /// <summary>
    /// Gets the intersection of designations based on the specified <paramref name="designationDef"/>.
    /// </summary>
    /// <param name="designationDef">The designation definition to filter by, or null to return all designations.</param>
    /// <returns>An enumerable collection of <see cref="Designation"/> objects matching the criteria.</returns>
    protected virtual IEnumerable<Designation> GetIntersectionDesignations(
        DesignationDef? designationDef
    ) =>
        designationDef != null
            ? Manager.map.designationManager.SpawnedDesignationsOfDef(designationDef)
            : Manager.map.designationManager.AllDesignations;

    /// <summary>
    /// Cleans up the list of designations by retaining only those that still exist in the game, based on the specified designation definition.
    /// </summary>
    /// <param name="designations">The list of designations to clean up.</param>
    /// <param name="designationDef">The designation definition to filter by, or null to include all designations.</param>
    /// <param name="jobLog">The log to record cleanup actions and results, or null if not needed.</param>
    protected void CleanDeadDesignations(
        List<Designation> designations,
        DesignationDef? designationDef,
        ManagerLog? jobLog = null
    )
    {
        ArgumentNullException.ThrowIfNull(designations);

        var originalCount = designations.Count;
        var gameDesignations = GetIntersectionDesignations(designationDef);
        using var designationsIntersection = ArrayPool<Designation>.Shared.RentWithSelfReturn(
            designations.Count
        );
        var newCount = 0;
        foreach (var (d, i) in designations.Intersect(gameDesignations).Select((d, i) => (d, i)))
        {
            designationsIntersection[i] = d;
            newCount++;
        }
        designations.Clear();
        designations.AddRange(designationsIntersection.Arr.Take(newCount));

        if (originalCount != newCount)
        {
            jobLog?.AddDetail(
                LanguageData.Logs.CleanDeadDesignations(
                    originalCount - newCount,
                    originalCount,
                    newCount
                )
            );
        }
    }

    /// <summary>
    /// Decides which designations need to be removed because the job no longer allows their
    /// target, without deleting anything yet.
    /// </summary>
    /// <param name="designations">The designations to check.</param>
    /// <param name="alreadyRemoving">Designations already planned for removal, which are skipped.</param>
    /// <param name="isDisallowed">Whether a designation's target is no longer allowed.</param>
    /// <returns>The designations to remove.</returns>
    protected static List<Designation> PlanDisallowedDesignations(
        IEnumerable<Designation> designations,
        ICollection<Designation> alreadyRemoving,
        Func<Designation, bool> isDisallowed
    ) => [.. designations.Where(d => !alreadyRemoving.Contains(d) && isDisallowed(d))];

    /// <summary>
    /// Deletes the planned designations whose target is still not allowed, removes them from
    /// <paramref name="designations"/>, and logs the targets they were on.
    /// </summary>
    /// <param name="designations">The job's own list of designations.</param>
    /// <param name="toRemove">The designations planned by <see cref="PlanDisallowedDesignations"/>.</param>
    /// <param name="isDisallowed">Whether a designation's target is no longer allowed.</param>
    /// <param name="targetsLabel">The plural label of the job's targets, for the log.</param>
    /// <param name="jobLog">The log to record the removal in.</param>
    protected static void ExecuteDisallowedDesignations(
        List<Designation> designations,
        IEnumerable<Designation> toRemove,
        Func<Designation, bool> isDisallowed,
        string targetsLabel,
        ManagerLog jobLog
    )
    {
        ArgumentNullException.ThrowIfNull(designations);
        ArgumentNullException.ThrowIfNull(toRemove);
        ArgumentNullException.ThrowIfNull(isDisallowed);
        ArgumentNullException.ThrowIfNull(jobLog);

        List<LocalTargetInfo> removedTargets = [];
        foreach (var des in toRemove)
        {
            // The designation may have been removed between planning and executing.
            if (!des.IsInGame())
            {
                _ = designations.Remove(des);
                continue;
            }

            // The target may have been allowed again between planning and executing.
            if (!isDisallowed(des))
            {
                continue;
            }

            removedTargets.Add(des.target);
            des.Delete();
            _ = designations.Remove(des);
        }
        if (removedTargets.Count != 0)
        {
            jobLog.AddDetail(
                LanguageData.Logs.CleanDisallowedDesignations(removedTargets.Count, targetsLabel),
                removedTargets
            );
        }
    }

    /// <summary>
    /// Deletes this manager job, optionally performing cleanup before removal.
    /// </summary>
    /// <param name="cleanup">If true, performs cleanup before deleting the job.</param>
    public virtual void Delete(bool cleanup = true) => Manager.JobTracker.Delete(this, cleanup);

    /// <summary>
    /// Calculates the distance between the specified target and source position, optionally using path-based distance.
    /// </summary>
    /// <param name="target">The target <see cref="Thing"/> to measure distance to.</param>
    /// <param name="source">The source <see cref="IntVec3"/> position to measure distance from.</param>
    /// <returns>The calculated distance as a float value.</returns>
    public virtual float Distance(Thing target, IntVec3 source)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (UsePathBasedDistance)
        {
            if (target.Map == null)
            {
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"{target} does not have a valid Map; " + "cannot use path based distance."
                );
            }
            else
            {
                var path = target.Map.pathFinder.FindPathCmr(
                    source,
                    target,
                    TraverseParms.For(TraverseMode.PassDoors, Danger.Some),
                    PathEndMode.Touch
                );
                var cost = path.Found ? path.TotalCost : int.MaxValue;
                path.ReleaseToPool();
                return cost * 2;
            }
        }

        return Mathf.Sqrt(source.DistanceToSquared(target.Position)) * 2;
    }

    /// <summary>
    /// Calculates the distances from a source position to a collection of target <see cref="Thing"/> objects,
    /// optionally yielding after a configurable number of operations for coroutine support.
    /// </summary>
    /// <param name="targets">The collection of target <see cref="Thing"/> objects to measure distances to.</param>
    /// <param name="source">The source <see cref="IntVec3"/> position from which distances are measured.</param>
    /// <param name="distances">The list to which calculated distances will be added.</param>
    /// <returns>A coroutine that yields after a configurable number of operations.</returns>
    [CoroutineSettingsMethod]
    public virtual Coroutine DistancesCoroutine(
        IEnumerable<Thing> targets,
        IntVec3 source,
        List<float> distances
    )
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(distances);

        var operationsPerTick = ColonyManagerReduxMod.Settings.GetOperationsPerTickForCoroutine(
            DistancesCoroutine
        );
        var ticksBetweenOperations =
            ColonyManagerReduxMod.Settings.GetTicksBetweenOperationsForCoroutine(
                DistancesCoroutine
            );

        foreach (var (target, i) in targets.Select((t, i) => (t, i)))
        {
            distances.Add(Distance(target, source));

            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    private readonly Queue<List<(object thing, int i)>> _tmpTargets = [];
    private readonly Queue<List<float>> _tmpTargetDistances = [];

    /// <summary>
    /// Sorts a collection of targets based on a custom sorter and predicate, optionally using a source position for distance calculations.
    /// </summary>
    /// <typeparam name="TOrigin">The original type of the targets.</typeparam>
    /// <typeparam name="TThing">The type to which each target is converted for sorting and filtering.</typeparam>
    /// <typeparam name="TSorter">The type used for sorting, which must implement <see cref="IComparable{TSorter}"/>.</typeparam>
    /// <param name="unsortedTargets">The collection of unsorted targets.</param>
    /// <param name="sortedTargets">The list to store the sorted targets.</param>
    /// <param name="predicate">A predicate to filter the targets.</param>
    /// <param name="sorter">A function to determine the sort order based on the target and its distance.</param>
    /// <param name="toThing">A function to convert from <typeparamref name="TOrigin"/> to <typeparamref name="TThing"/>.</param>
    /// <param name="sourcePosition">An optional source position for distance calculations; if null, the base center is used.</param>
    /// <returns>A coroutine that sorts the targets as specified.</returns>
    protected virtual Coroutine GetThingsSorted<TOrigin, TThing, TSorter>(
        IEnumerable<TOrigin> unsortedTargets,
        List<TOrigin> sortedTargets,
        Func<TThing, bool> predicate,
        Func<TThing, float, TSorter> sorter,
        Func<TOrigin, TThing> toThing,
        IntVec3? sourcePosition = null
    )
        where TSorter : IComparable<TSorter>
    {
        ArgumentNullException.ThrowIfNull(unsortedTargets);
        ArgumentNullException.ThrowIfNull(sortedTargets);
        ArgumentNullException.ThrowIfNull(toThing);
        ArgumentNullException.ThrowIfNull(sorter);

        var targets = _tmpTargets.Count > 0 ? _tmpTargets.Dequeue() : [];
        var targetDistances = _tmpTargetDistances.Count > 0 ? _tmpTargetDistances.Dequeue() : [];
        targets.AddRange(
            unsortedTargets.Where(o => predicate(toThing(o))).Select((t, i) => ((object)t!, i))
        );

        using var _ = new DoOnDispose(() =>
        {
            targets.Clear();
            targetDistances.Clear();

            _tmpTargets.Enqueue(targets);
            _tmpTargetDistances.Enqueue(targetDistances);
        });

        var position = sourcePosition ?? Manager.map.GetBaseCenter();

        yield return DistancesCoroutine(
                targets.Select(t => (toThing((TOrigin)t.thing) as Thing)!),
                position,
                targetDistances
            )
            .ResumeWhenOtherCoroutineSucceeds();

        var origins = new List<TOrigin>(targets.Count);
        var things = new List<TThing>(targets.Count);
        foreach (var (thing, i) in targets)
        {
            var origin = (TOrigin)thing;
            origins.Add(origin);
            things.Add(toThing(origin));
        }

        sortedTargets.Clear();
        sortedTargets.AddRange(SortByScoreDescending(origins, things, targetDistances, sorter));
    }

    /// <summary>
    /// Sorts <paramref name="origins"/> descending by the score <paramref name="sorter"/> assigns
    /// each corresponding <paramref name="things"/>/<paramref name="distances"/> pair.
    /// </summary>
    internal static List<TOrigin> SortByScoreDescending<TOrigin, TThing, TSorter>(
        IReadOnlyList<TOrigin> origins,
        IReadOnlyList<TThing> things,
        IReadOnlyList<float> distances,
        Func<TThing, float, TSorter> sorter
    )
        where TSorter : IComparable<TSorter>
    {
        var scores = new TSorter[origins.Count];
        var indices = new List<int>(origins.Count);
        for (var i = 0; i < origins.Count; i++)
        {
            scores[i] = sorter(things[i], distances[i]);
            indices.Add(i);
        }
        indices.SortByDescending(i => scores[i]);

        var result = new List<TOrigin>(origins.Count);
        foreach (var i in indices)
        {
            result.Add(origins[i]);
        }
        return result;
    }

    /// <summary>
    /// Sorts a collection of targets based on a custom sorter and predicate, optionally using a source position for distance calculations.
    /// </summary>
    /// <typeparam name="TThing">The type of the targets, must be a Thing.</typeparam>
    /// <typeparam name="TSorter">The type used for sorting, which must implement <see cref="IComparable{TSorter}"/>.</typeparam>
    /// <param name="unsortedTargets">The collection of unsorted targets.</param>
    /// <param name="sortedTargets">The list to store the sorted targets.</param>
    /// <param name="predicate">A predicate to filter the targets.</param>
    /// <param name="sorter">A function to determine the sort order based on the target and its distance.</param>
    /// <param name="sourcePosition">An optional source position for distance calculations; if null, the base center is used.</param>
    /// <returns>A coroutine that sorts the targets as specified.</returns>
    [Obsolete("Use GetThingsSorted instead; " + "this method will be removed in a future version")]
    public virtual Coroutine GetTargetsSorted<TThing, TSorter>(
        IEnumerable<TThing> unsortedTargets,
        List<TThing> sortedTargets,
        Func<TThing, bool> predicate,
        Func<TThing, float, TSorter> sorter,
        IntVec3? sourcePosition = null
    )
        where TThing : Thing
        where TSorter : IComparable<TSorter> =>
        GetThingsSorted(unsortedTargets, sortedTargets, predicate, sorter, t => t, sourcePosition);

    /// <summary>
    /// Sorts a collection of targets of type <typeparamref name="TThing"/> based on a custom sorter and predicate,
    /// optionally using a source position for distance calculations.
    /// </summary>
    /// <typeparam name="TThing">The type of the targets, must be a Thing.</typeparam>
    /// <typeparam name="TSorter">The type used for sorting, which must implement <see cref="IComparable{TSorter}"/>.</typeparam>
    /// <param name="sortedTargets">The list to store the sorted targets.</param>
    /// <param name="predicate">A predicate to filter the targets.</param>
    /// <param name="sorter">A function to determine the sort order based on the target and its distance.</param>
    /// <param name="sourcePosition">An optional source position for distance calculations; if null, the base center is used.</param>
    /// <returns>A coroutine that sorts the targets as specified.</returns>
    public virtual Coroutine GetTargetsSorted<TThing, TSorter>(
        List<TThing> sortedTargets,
        Func<TThing, bool> predicate,
        Func<TThing, float, TSorter> sorter,
        IntVec3? sourcePosition = null
    )
        where TThing : Thing
        where TSorter : IComparable<TSorter> =>
        GetThingsSorted(
            typeof(Pawn).IsAssignableFrom(typeof(TThing))
                ? Manager.map.mapPawns.AllPawns.OfType<TThing>()
                : Manager.map.listerThings.AllThings.OfType<TThing>(),
            sortedTargets,
            predicate,
            sorter,
            t => t,
            sourcePosition: sourcePosition
        );

    /// <summary>
    /// <b>Obsolete.</b> This method is obsolete and will be removed in a future version.
    /// Use <see cref="IsReachable(Thing, PathEndMode, Danger)"/> instead.
    /// <para>
    /// Determines whether the specified target <see cref="Thing"/> is reachable by any free colonist on the map,
    /// considering fog of war and the <see cref="ShouldCheckReachable"/> setting.
    /// </para>
    /// </summary>
    /// <param name="target">The target <see cref="Thing"/> to check for reachability.</param>
    /// <returns>True if the target is reachable; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="target"/> is null.</exception>
    [Obsolete(
        "Use IsReachable(Thing, PathEndMode, Danger) instead. "
            + "This method will be removed in a future version."
    )]
    public virtual bool IsReachable(Thing target) =>
        IsReachable(target, PathEndMode.Touch, Danger.Some);

    /// <summary>
    /// Determines whether the specified target <see cref="Thing"/> is reachable by any free colonist on the map,
    /// considering fog of war and the <see cref="ShouldCheckReachable"/> setting, with specified path end mode and danger level.
    /// </summary>
    /// <param name="target">The target <see cref="Thing"/> to check for reachability.</param>
    /// <param name="pathEndMode">The path end mode to use when checking reachability (default is <see cref="PathEndMode.Touch"/>).</param>
    /// <param name="danger">The danger level to allow when checking reachability (default is <see cref="Danger.Some"/>).</param>
    /// <returns>True if the target is reachable; otherwise, false.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="target"/> is null.</exception>
    public virtual bool IsReachable(
        Thing target,
        PathEndMode pathEndMode = PathEndMode.Touch,
        Danger danger = Danger.Some
    )
    {
        ArgumentNullException.ThrowIfNull(target);

        if (target.Position.Fogged(Manager.map))
        {
            return false;
        }

        if (!ShouldCheckReachable)
        {
            return true;
        }

        var key = (target.Position, pathEndMode, danger);
        if (
            _reachabilityCache.TryGetValue(key, out var cachedValue)
            && cachedValue.TryGetValue(out var cached)
        )
        {
            return cached;
        }

        var result = Manager.map.mapPawns.FreeColonistsSpawned.Any(p =>
            p.CanReach(target, pathEndMode, danger)
        );

        if (cachedValue != null)
        {
            _ = cachedValue.Update(result);
        }
        else
        {
            var cache = new CachedValue<bool>(result, updated: true, ReachabilityCacheTicks);
            _ = cache.Update(result);
            _reachabilityCache.Add(key, cache);
        }

        return result;
    }

    // Colony reachability rarely changes tick-to-tick (only when doors/pathing
    // change nearby), but IsReachable is called once per candidate thing on every
    // job planning pass across every job type. A short-lived, per-(position,
    // pathEndMode, danger) TTL cache avoids re-running an O(free colonists)
    // CanReach scan per candidate per pass.
    private const int ReachabilityCacheTicks = 2000;
    private readonly Dictionary<
        (IntVec3 Position, PathEndMode PathEndMode, Danger Danger),
        CachedValue<bool>
    > _reachabilityCache = [];

    internal void IntTick()
    {
        Tick();
        foreach (var c in _comps)
        {
            c.CompTick();
        }
    }

    /// <summary>
    /// Called every tick to update the state of the manager job.
    /// </summary>
    public virtual void Tick() { }

    /// <inheritdoc/>
    public override string ToString() =>
        new StringBuilder()
            .AppendLine(Label)
            .AppendLine("Load ID:" + GetUniqueLoadID())
            .AppendLine("Priority: " + Priority)
            .AppendLine("Active: " + !IsSuspended)
            .AppendLine("JobCreatedTick: " + _jobCreatedTick)
            .AppendLine("LastActionTick: " + _lastActionTick)
            .AppendLine("ForceUpdateRequested: " + _forceUpdateRequested)
            .AppendLine("Interval: " + UpdateInterval.Label)
            .AppendLine("TicksSinceLastUpdate: " + TicksSinceLastUpdate)
            .AppendLine("TicksSinceShouldUpdate: " + TicksSinceShouldUpdate)
            .AppendLine("HasBeenUpdated: " + HasBeenUpdated)
            .AppendLine("IsSuspended: " + _isSuspended)
            .AppendLine("JobState: " + JobState)
            .AppendLine("IsManaged: " + IsManaged)
            .AppendLine("ShouldUpdate: " + ShouldUpdate)
            .AppendLine("ShouldDoNow: " + ShouldDoNow)
            .ToString();

    /// <summary>
    /// Sets the job's creation tick to the current game tick. Called when the job is added to a
    /// <see cref="JobTracker"/>, since tabs construct their new-job instance long before it's added.
    /// </summary>
    internal void ResetCreatedTick() => _jobCreatedTick = Find.TickManager.TicksGame;

    /// <summary>Sets the tick the job was last updated on.</summary>
    internal void SetLastActionTick(int tick) => _lastActionTick = tick;

    /// <summary>
    /// Updates the last action tick to the current game tick, marking the job as recently updated.
    /// </summary>
    public void Touch()
    {
        _lastActionTick = Find.TickManager.TicksGame;
        _forceUpdateRequested = false;
    }

    /// <summary>
    /// Requests that the job be force-updated: treated as due for an update right away, and as
    /// freshly updated for outdated-tracking purposes, until it is next actually processed.
    /// </summary>
    public void Untouch()
    {
        _forceUpdateRequested = true;
        Manager?.JobTracker.CancelPausedRunOf(this, "an update was forced");
    }

    /// <inheritdoc/>
    public string GetUniqueLoadID() => $"ColonyManagerRedux_ManagerJob_{Manager.id}_{_loadID}";

    /// <summary>
    /// Returns the first component of type <typeparamref name="T"/> attached to this manager job, or null if none exists.
    /// </summary>
    /// <typeparam name="T">The type of the component to retrieve.</typeparam>
    /// <returns>The first component of type <typeparamref name="T"/>, or null if not found.</returns>
    public T? CompOfType<T>()
        where T : ManagerJobComp => _comps?.FirstOrDefault(c => c is T) as T;

    /// <summary>
    /// Returns all components of type <typeparamref name="T"/> attached to this manager job.
    /// </summary>
    /// <typeparam name="T">The type of the components to retrieve.</typeparam>
    /// <returns>An enumerable collection of components of type <typeparamref name="T"/>.</returns>
    public IEnumerable<T> CompsOfType<T>()
        where T : ManagerJobComp => _comps?.Where(c => c is T).Cast<T>() ?? [];

    /// <summary>
    /// Executes the specified action for all components of type <typeparamref name="T"/> attached to this manager job.
    /// </summary>
    /// <typeparam name="T">The type of the components to operate on.</typeparam>
    /// <param name="action">The action to execute for each component of type <typeparamref name="T"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="action"/> is null.</exception>
    public void ForAllCompsOfType<T>(Action<T> action)
        where T : ManagerJobComp
    {
        ArgumentNullException.ThrowIfNull(action);

        foreach (var comp in CompsOfType<T>())
        {
            action(comp);
        }
    }

    /// <summary>
    /// Called when an area is removed from the map, allowing the manager job to respond as needed.
    /// </summary>
    /// <param name="area">The area that was removed.</param>
    protected internal virtual void Notify_AreaRemoved(Area area) { }

    internal void Notify_AreaRemovedInt(Area area)
    {
        try
        {
            Notify_AreaRemoved(area);
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogException(
                $"ManagerJob caused exception during {nameof(Notify_AreaRemoved)}",
                err
            );
        }

        foreach (var comp in _comps)
        {
            try
            {
                comp.Notify_AreaRemoved(area);
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerJobComp caused exception during {nameof(ManagerJobComp.Notify_AreaRemoved)}",
                    err
                );
            }
        }
    }
}
