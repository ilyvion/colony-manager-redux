// SavedManagerRun.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// What is saved of a <see cref="ManagerRun"/> that has gathered for its current job, so that the
/// job's changes can be carried out after loading without gathering again.
/// </summary>
internal sealed class SavedManagerRun : IExposable
{
    private const int CurrentVersion = 1;

    private int _version = CurrentVersion;
    private ManagerJob? _job;
    private ManagerLog? _log;
    private SavedWorkData? _workData;
    private bool _wasCompleted;
    private bool _workDone;
    private bool _isExecuting;
    private float _workProgress;
    private int _ticksWorked;
    private int _ticksWorkedOnCurrentJob;
    private int _pausedAtTick;

    /// <summary>
    /// Captures <paramref name="run"/>, or returns null if there is nothing to continue after
    /// loading: it is still gathering, or its job's work data isn't <see cref="IExposable"/>.
    /// </summary>
    internal static SavedManagerRun? TryCapture(ManagerRun? run) =>
        run is { PendingWork: { GatheredData: IExposable workData } pending }
        && !pending.Job.IsSuspended
        && run.JobTracker.HasJob(pending.Job)
            ? new SavedManagerRun
            {
                _job = pending.Job,
                _log = pending.Log,
                _workData = new SavedWorkData(workData),
                _wasCompleted = pending.WasCompleted,
                _workDone = pending.WorkDone.Value,
                _isExecuting = run.IsExecuting,
                _workProgress = run.WorkProgress,
                _ticksWorked = run.TicksWorked,
                _ticksWorkedOnCurrentJob = run.TicksWorkedOnCurrentJob,
                _pausedAtTick = run.PausedAtTick ?? Find.TickManager.TicksGame,
            }
            : null;

    /// <summary>
    /// The loaded run's data, or null if any of it is missing, failed to load or has an unknown
    /// format.
    /// </summary>
    internal Contents? LoadedContents =>
        _version == CurrentVersion
        && _job != null
        && _log != null
        && _workData?.LoadedData is { } workData
            ? new Contents(
                _job,
                _log,
                workData,
                _wasCompleted,
                _workDone,
                _isExecuting,
                _workProgress,
                _ticksWorked,
                _ticksWorkedOnCurrentJob,
                _pausedAtTick
            )
            : null;

    public void ExposeData()
    {
        Scribe_Values.Look(ref _version, "version");
        if (_version != CurrentVersion)
        {
            return;
        }

        Scribe_References.Look(ref _job, "job");
        Scribe_Deep.Look(ref _log, "log");
        Scribe_Deep.Look(ref _workData, "workData");
        Scribe_Values.Look(ref _wasCompleted, "wasCompleted");
        Scribe_Values.Look(ref _workDone, "workDone");
        Scribe_Values.Look(ref _isExecuting, "isExecuting");
        Scribe_Values.Look(ref _workProgress, "workProgress");
        Scribe_Values.Look(ref _ticksWorked, "ticksWorked");
        Scribe_Values.Look(ref _ticksWorkedOnCurrentJob, "ticksWorkedOnCurrentJob");
        Scribe_Values.Look(ref _pausedAtTick, "pausedAtTick");
    }

    internal sealed record Contents(
        ManagerJob Job,
        ManagerLog Log,
        IExposable WorkData,
        bool WasCompleted,
        bool WorkDone,
        bool IsExecuting,
        float WorkProgress,
        int TicksWorked,
        int TicksWorkedOnCurrentJob,
        int PausedAtTick
    );

    /// <summary>
    /// Saves a job's work data and notices when any part of loading it throws. Scribe itself keeps
    /// an object that throws in one of the later passes, half loaded.
    /// </summary>
    private sealed class SavedWorkData : IExposable
    {
        private IExposable? _data;
        private bool _hasFailed;

        // Used by Scribe.
        public SavedWorkData() { }

        internal SavedWorkData(IExposable data)
        {
            _data = data;
        }

        internal IExposable? LoadedData => _hasFailed ? null : _data;

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                var typeName = GenTypes.GetTypeNameWithoutIgnoredNamespaces(_data!.GetType());
                Scribe_Values.Look(ref typeName, "class");
                ExposeWorkData();
                return;
            }

            var loader = Scribe.loader;
            var (xmlParent, parent, path) = (
                loader.curXmlParent,
                loader.curParent,
                loader.curPathRelToParent
            );
            try
            {
                if (Scribe.mode == LoadSaveMode.LoadingVars)
                {
                    string? typeName = null;
                    Scribe_Values.Look(ref typeName, "class");
                    _data = CreateWorkData(typeName);
                }
                ExposeWorkData();
            }
            catch (Exception err)
            {
                _hasFailed = true;
                ColonyManagerReduxMod.Instance.LogWarning(
                    $"Could not load the saved work of a manager job ({Scribe.mode}): {err}"
                );
            }
            finally
            {
                // The work data may have thrown inside a node.
                loader.curXmlParent = xmlParent;
                loader.curParent = parent;
                loader.curPathRelToParent = path;
            }
        }

        private void ExposeWorkData()
        {
            if (_data != null && Scribe.EnterNode("data"))
            {
                try
                {
                    _data.ExposeData();
                }
                finally
                {
                    Scribe.ExitNode();
                }
            }
        }

        private static IExposable CreateWorkData(string? typeName) =>
            typeName != null && GenTypes.GetTypeInAnyAssembly(typeName) is { } type
                ? Activator.CreateInstance(type, nonPublic: true) as IExposable
                    ?? throw new InvalidOperationException($"'{typeName}' isn't IExposable.")
                : throw new InvalidOperationException($"There is no type named '{typeName}'.");
    }
}
