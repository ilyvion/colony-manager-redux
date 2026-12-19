// Manager.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace ColonyManagerRedux;

/// <summary>
/// The main manager component for Colony Manager Redux, responsible for managing jobs,
/// tabs, and map-specific state.
/// </summary>
[HotSwappable]
public class Manager : MapComponent, ILoadReferenceable
{
    private readonly List<ManagerTab> _tabs;
    private readonly ReadOnlyCollection<ManagerTab> _readOnlyTabs;

    // Built on first lookup; reset whenever an entry of _tabs is replaced.
    private Dictionary<Type, ManagerTab>? _tabsByType;

    /// <summary>
    /// Gets the list of manager tabs associated with this manager instance.
    /// </summary>
    public IReadOnlyList<ManagerTab> Tabs => _readOnlyTabs;

    /// <summary>
    /// Gets the first tab in <see cref="Tabs"/> whose type is exactly <paramref name="tabClass"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">No tab has that type.</exception>
    internal ManagerTab TabFor(Type tabClass)
    {
        if (_tabsByType == null)
        {
            _tabsByType = [];
            foreach (var tab in _tabs)
            {
                _ = _tabsByType.TryAdd(tab.GetType(), tab);
            }
        }
        return _tabsByType.TryGetValue(tabClass, out var found)
            ? found
            : throw new InvalidOperationException($"This manager has no tab of type {tabClass}");
    }

    internal int id = -1;

    private bool _wasLoaded;
    internal int _nextManagerJobID;

    private bool _hasCheckedAncientDangerRect;
    private CellRect? _ancientDangerRect;

    internal bool _hasCheckedDefaultTemplate;

    /// <summary>
    /// (Obsolete) Gets the ancient danger rectangle for the map.
    /// This property is obsolete; use <see cref="AncientDangerRects"/> instead.
    /// </summary>
    [Obsolete(
        "The logic behind this property was entirely wrong; switch to the AncientDangerRects "
            + "property instead; this property will be removed in a future version",
        true
    )]
    public CellRect? AncientDangerRect => _ancientDangerRect;

    private List<CellRect> _ancientDangerRects = [];

    /// <summary>
    /// Gets the list of ancient danger rectangles for the map.
    /// </summary>
    public List<CellRect> AncientDangerRects => _ancientDangerRects;

#pragma warning disable IDE0032 // Use auto property
    private readonly List<ManagerComp> _comps;
#pragma warning restore IDE0032 // Use auto property

    /// <summary>
    /// Controls whether data specific to the current map (such as references to Things, areas, and per-map state)
    /// should be serialized (scribed). This is <c>true</c> only during normal gameplay, saving, and loading.
    /// It is <c>false</c> during import/export or inter-map transfers. This flag implies <see cref="ScribeSameGameData"/> is also <c>true</c>.
    /// </summary>
    public bool ScribeSameMapData { get; set; } = true;

    /// <summary>
    /// (Obsolete) Controls whether data specific to the current map should be serialized (scribed).
    /// Use <see cref="ScribeSameGameData"/> instead. This property will be removed in a future version.
    /// </summary>
    [Obsolete("Use ScribeSameGameData instead. This will be removed in a future version.")]
    public bool ScribeGameSpecificData
    {
        get => ScribeSameMapData;
        set => ScribeSameMapData = value;
    }

    /// <summary>
    /// Controls whether data that is valid within the same game session but across different maps
    /// (e.g., timestamps, game-unique identifiers) should be serialized (scribed). This is <c>true</c>
    /// during gameplay, saving, loading, and inter-map operations, but <c>false</c> during import/export
    /// between different game instances.
    /// </summary>
    public bool ScribeSameGameData { get; set; } = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="Manager"/> class for the specified map.
    /// </summary>
    /// <param name="map">The map to associate with this manager instance.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="map"/> is null.</exception>
    public Manager(Map map)
        : base(map)
    {
        ArgumentNullException.ThrowIfNull(map);

        _jobTracker = new(this);

        _tabs =
        [
            .. DefDatabase<ManagerDef>
                .AllDefs.OrderBy(m => m.order)
                .Select(m => ManagerDefMaker.MakeManagerTab(m, this))
                .OfType<ManagerTab>(),
        ];
        _readOnlyTabs = _tabs.AsReadOnly();

        _comps = [];
        var managerComps = DefDatabase<ManagerDef>.AllDefs.SelectMany(m => m.managerComps);
        foreach (var compProperties in managerComps)
        {
            ManagerComp? managerComp = null;
            try
            {
                managerComp = ActivatorUtility.CreateInstance<ManagerComp>(
                    compProperties.compClass
                );
                managerComp.Manager = this;
                _comps.Add(managerComp);
                managerComp.InitializeInt(compProperties);
            }
            catch (Exception ex)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Could not instantiate or initialize a ManagerComp: " + ex
                );
                if (managerComp != null)
                {
                    _ = _comps.Remove(managerComp);
                }
            }
        }

        // if not created in SavingLoading, give yourself the ID of the map you were constructed on.
        id = map.uniqueID;
    }

    private JobTracker _jobTracker;

    /// <summary>
    /// Gets the job tracker associated with this manager instance.
    /// </summary>
    public JobTracker JobTracker => _jobTracker ??= new JobTracker(this);

    /// <inheritdoc/>
    public string GetUniqueLoadID() => $"ColonyManagerRedux_{id}";

    /// <summary>
    /// Gets the <see cref="Manager"/> instance associated with the specified map.
    /// </summary>
    /// <param name="map">The map for which to retrieve the manager.</param>
    /// <returns>The <see cref="Manager"/> instance for the given map.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="map"/> is null.</exception>
    public static Manager For(Map map) =>
        map == null ? throw new ArgumentNullException(nameof(map)) : map.GetComponent<Manager>();

    /// <summary>
    /// Implicitly converts a <see cref="Manager"/> instance to its associated <see cref="Map"/>.
    /// </summary>
    /// <param name="manager">The <see cref="Manager"/> instance to convert.</param>
    /// <returns>The <see cref="Map"/> associated with the manager, or <c>null</c> if the manager is <c>null</c>.</returns>
    [return: NotNullIfNotNull(nameof(manager))]
    public static implicit operator Map?(Manager? manager)
    {
        return manager?.map;
    }

    /// <summary>
    /// Returns the <see cref="Map"/> associated with this <see cref="Manager"/> instance.
    /// </summary>
    /// <returns>The associated <see cref="Map"/>.</returns>
    public Map ToMap() => this;

    private List<IExposable> _tmpExposableTabs = [];

    /// <inheritdoc/>
    public override void ExposeData()
    {
        Scribe_Values.Look(ref id, "id", -1, true);
        Scribe_Deep.Look(ref _jobTracker, "jobStack", this);

        Scribe_Values.Look(ref _nextManagerJobID, "nextManagerJobID", 0);

        Scribe_Values.Look(ref _hasCheckedAncientDangerRect, "hasCheckedAncientDangerRect", false);
        Scribe_Collections.Look(ref _ancientDangerRects, "ancientDangerRects", LookMode.Value);

        Scribe_Values.Look(ref _hasCheckedDefaultTemplate, "hasCheckedDefaultTemplate", false);

        _tmpExposableTabs.AddRange(Tabs.OfType<IExposable>());
        using var _ = new DoOnDispose(_tmpExposableTabs.Clear);
        Scribe_Collections.Look(ref _tmpExposableTabs, "tabs", LookMode.Deep, this);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Scribe_Values.Look(ref _ancientDangerRect, "ancientDangerRect", null);

            foreach (var exposableTab in _tmpExposableTabs.Where(t => t != null))
            {
                var oldTab = Tabs.Select((t, i) => (t, i))
                    .SingleOrDefault(v => v.t.GetType() == exposableTab.GetType());
                if (oldTab.t != null)
                {
                    var newTab = (ManagerTab)exposableTab;
                    newTab.Def = oldTab.t.Def;
                    _tabs[oldTab.i] = newTab;
                    _tabsByType = null;
                }
            }

            _wasLoaded = true;
        }

        _jobTracker ??= new JobTracker(this);

        foreach (var comp in _comps)
        {
            try
            {
                comp.PostExposeData();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerComp caused exception during {nameof(ManagerComp.PostExposeData)}",
                    err
                );
            }
        }
    }

    /// <inheritdoc/>
    public override void FinalizeInit()
    {
        if (_ancientDangerRects == null)
        {
            _ancientDangerRects = [];
            CheckAncientDangerRects();

            // This might add a duplicated entry, but that's not a big deal; the logic will work
            // just fine nonetheless.
            if (_ancientDangerRect.HasValue)
            {
                ColonyManagerReduxMod.Instance.LogDebug("Transferred _ancientDangerRect value");
                _ancientDangerRects.Add(_ancientDangerRect.Value);
                _ancientDangerRect = null;
            }
            else
            {
                ColonyManagerReduxMod.Instance.LogDebug("Had no _ancientDangerRect value");
            }
        }

        foreach (var job in _jobTracker.Jobs)
        {
            job.FinalizeInitInt();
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
                    $"ManagerComp caused exception during {nameof(ManagerComp.FinalizeInit)}",
                    err
                );
            }
        }

        // Let's retroactively finish research that should be finished for the given starting faction.
        var startingResearchTags = Faction.OfPlayer.def.startingResearchTags;
        if (startingResearchTags != null)
        {
            foreach (var startingResearchTag in startingResearchTags)
            {
                foreach (
                    var allDef in DefDatabase<ResearchProjectDef>.AllDefs.Where(r =>
                        r.tab == ManagerResearchTabDefOf.CMR_ResearchTab
                    )
                )
                {
                    if (allDef.HasTag(startingResearchTag))
                    {
                        Find.ResearchManager.FinishProject(
                            allDef,
                            doCompletionDialog: false,
                            null,
                            doCompletionLetter: false
                        );
                    }
                }
            }
        }

        _wasLoaded = true;
    }

    /// <inheritdoc/>
    public override void MapComponentTick()
    {
        base.MapComponentTick();
        if (!_hasCheckedAncientDangerRect)
        {
            CheckAncientDangerRects();
        }

        // tick jobs
        foreach (var job in JobTracker.JobsOfType<ManagerJob>())
        {
            if (!job.IsSuspended)
            {
                try
                {
                    job.IntTick();
                }
                catch (Exception err)
                {
                    ColonyManagerReduxMod.Instance.LogException(
                        $"Suspending manager job because it errored on tick",
                        err
                    );
                    job.IsSuspended = true;
                    job.CausedException = err;
                }
            }
        }

        // tick tabs
        foreach (var tab in Tabs)
        {
            try
            {
                tab.Tick();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"Tab caused exception during {nameof(ManagerTab.Tick)}",
                    err
                );
            }
        }

        // tick comps
        foreach (var c in _comps)
        {
            try
            {
                c.CompTick();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerComp caused exception during {nameof(ManagerComp.CompTick)}",
                    err
                );
            }
        }
    }

    private void CheckAncientDangerRects()
    {
        _ancientDangerRects.AddRange(
            map.listerThings.GetThingsOfType<RectTrigger>()
                .Where(t =>
                    t.signalTag.StartsWith("ancientTempleApproached", StringComparison.Ordinal)
                )
                .Select(t => t.Rect)
        );

        ColonyManagerReduxMod.Instance.LogDebug(
            $"_ancientDangerRects.Count = {_ancientDangerRects.Count} after "
                + "CheckAncientDangerRects"
        );

        _hasCheckedAncientDangerRect = true;
    }

    /// <inheritdoc/>
    public override void MapComponentUpdate()
    {
        base.MapComponentUpdate();

        foreach (var c in _comps)
        {
            try
            {
                c.CompUpdate();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    $"ManagerComp caused exception during {nameof(ManagerComp.CompUpdate)}",
                    err
                );
            }
        }
    }

    /// <summary>
    /// Attempts to execute the next available manager job, if any, running both its gather
    /// and execute phases back-to-back.
    /// </summary>
    /// <returns>
    /// A <see cref="Coroutine"/> representing the job execution, or <c>null</c> if no job was executed.
    /// </returns>
    public Coroutine? TryDoWork()
    {
        AnyBoxed<JobTracker.PendingJobWork?> pendingWork = new(null);
        return DoWork(JobTracker.TryGatherNextJobWork(pendingWork), pendingWork);
    }

    /// <summary>
    /// As <see cref="TryDoWork"/>, but starting at <paramref name="job"/>, whether it is due or
    /// not, before going on to the next due jobs as <see cref="TryDoWork"/> does.
    /// </summary>
    internal Coroutine? TryDoJobWork(ManagerJob job)
    {
        AnyBoxed<JobTracker.PendingJobWork?> pendingWork = new(null);
        return DoWork(JobTracker.TryGatherJobWork(job, pendingWork), pendingWork);
    }

    private Coroutine? DoWork(
        Coroutine? gatherCoroutine,
        AnyBoxed<JobTracker.PendingJobWork?> pendingWork
    )
    {
        return gatherCoroutine == null ? null : TryDoWorkInner();

        Coroutine TryDoWorkInner()
        {
            var executeStarted = false;
            try
            {
                yield return gatherCoroutine.ResumeWhenOtherCoroutineIsCompleted();
                if (pendingWork.Value != null)
                {
                    yield return Execute(pendingWork.Value).ResumeWhenOtherCoroutineIsCompleted();
                }
            }
            finally
            {
                // Cancelled after gathering, before the execute phase took over the gathered work.
                if (!executeStarted && pendingWork.Value is { } pending)
                {
                    AbandonWork(pending);
                }
            }

            Coroutine Execute(JobTracker.PendingJobWork pending)
            {
                executeStarted = true;
                foreach (var condition in JobTracker.TryExecuteJobWork(pending))
                {
                    yield return condition;
                }
            }
        }
    }

    /// <summary>
    /// Gathers the information needed for the next available manager job to do its work,
    /// without changing anything in the game. Must be followed by a matching call to
    /// <see cref="TryExecuteWork"/> or <see cref="AbandonWork"/> using the same
    /// <paramref name="pendingWork"/>, or by cancelling the returned coroutine.
    /// </summary>
    /// <param name="pendingWork">Receives the gathered job state to pass to <see cref="TryExecuteWork"/>.</param>
    /// <returns>
    /// A <see cref="Coroutine"/> representing the gather operation, or <c>null</c> if there was no job to do.
    /// </returns>
    public Coroutine? TryGatherWork(AnyBoxed<JobTracker.PendingJobWork?> pendingWork) =>
        JobTracker.TryGatherNextJobWork(pendingWork);

    /// <summary>
    /// Executes the job work gathered by a preceding call to <see cref="TryGatherWork"/>.
    /// </summary>
    /// <param name="pendingWork">The job state gathered by <see cref="TryGatherWork"/>.</param>
    /// <returns>A <see cref="Coroutine"/> representing the execute operation.</returns>
    public Coroutine TryExecuteWork(JobTracker.PendingJobWork pendingWork) =>
        JobTracker.TryExecuteJobWork(
            pendingWork ?? throw new ArgumentNullException(nameof(pendingWork))
        );

    /// <summary>
    /// Gives up on the job work gathered by a preceding call to <see cref="TryGatherWork"/>
    /// without executing it.
    /// </summary>
    /// <param name="pendingWork">The job state gathered by <see cref="TryGatherWork"/>.</param>
    public void AbandonWork(JobTracker.PendingJobWork pendingWork) =>
        JobTracker.AbandonJobWork(
            pendingWork ?? throw new ArgumentNullException(nameof(pendingWork))
        );

    /// <summary>
    /// Applies the configured default manager job template to this map, but only the first time
    /// it is called for this map (subsequent manager stations built on the same map are ignored).
    /// Does nothing if auto-applying is disabled, no default template is configured, or the
    /// configured template no longer exists.
    /// </summary>
    internal void TryApplyDefaultTemplateOnFirstManagerStation()
    {
        var alreadyChecked = _hasCheckedDefaultTemplate;
        _hasCheckedDefaultTemplate = true;

        var settings = ColonyManagerReduxMod.Settings;
        var templateName = settings.DefaultTemplateName;
        var wouldApply = ShouldApplyDefaultTemplate(
            alreadyChecked,
            settings.AutoApplyDefaultTemplateOnFirstStation,
            templateName,
            ManagerJobTemplates.TemplateExists
        );
        if (!wouldApply)
        {
            return;
        }

        var modMismatchDetected = ScribeModMismatchUtility.TryDetectModMismatch(
            ManagerJobTemplates.FilePath(templateName!),
            out _,
            out _
        );
        if (ShouldSkipDefaultTemplateForModMismatch(wouldApply, modMismatchDetected))
        {
            Messages.Message(
                LanguageData.Templates.DefaultTemplateSkippedModMismatch(templateName),
                MessageTypeDefOf.RejectInput
            );
            return;
        }

        ManagerJobTemplates.ApplyTemplate(
            this,
            templateName!,
            addedCount =>
            {
                if (addedCount > 0)
                {
                    Messages.Message(
                        LanguageData.DefaultTemplateApplied(addedCount, templateName),
                        MessageTypeDefOf.TaskCompletion
                    );
                }
            }
        );
    }

    /// <summary>
    /// Decides whether the default manager job template should be applied. Kept separate from
    /// <see cref="TryApplyDefaultTemplateOnFirstManagerStation"/> so this is unit-testable without
    /// live settings or a template store.
    /// </summary>
    internal static bool ShouldApplyDefaultTemplate(
        bool alreadyChecked,
        bool autoApplyEnabled,
        string? templateName,
        Func<string, bool> templateExists
    ) =>
        !alreadyChecked
        && autoApplyEnabled
        && templateName is { Length: > 0 }
        && templateExists(templateName);

    /// <summary>
    /// Decides whether an otherwise-applicable default template should be skipped because its
    /// mod list doesn't match the currently active mods. Kept separate so this trivial
    /// combination is unit-testable without live Scribe state.
    /// </summary>
    internal static bool ShouldSkipDefaultTemplateForModMismatch(
        bool wouldApply,
        bool modMismatchDetected
    ) => wouldApply && modMismatchDetected;

    internal int GetNextManagerJobID()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars && !_wasLoaded)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                "Getting next unique manager job ID during LoadingVars before Manager was "
                    + "loaded. Searching for an unused ID."
            );
            return GetUnusedManagerJobID();
        }
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                "Getting next unique manager job ID during saving. This may cause bugs."
            );
        }
        var result = _nextManagerJobID;
        _nextManagerJobID++;
        if (_nextManagerJobID == int.MaxValue)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                "Next manager job ID is at max value. Searching for an unused ID."
            );
            _nextManagerJobID = GetUnusedManagerJobID();
        }
        return result;
    }

    // Finds the lowest ID not currently in use by any tracked job, so IDs assigned outside the
    // normal incrementing counter (e.g. during a loading race, or after the counter overflows)
    // can't collide with an existing job's load ID.
    private int GetUnusedManagerJobID() =>
        FindLowestUnusedId(JobTracker.Jobs.Select(job => job.LoadID));

    /// <summary>
    /// Walks upward from 0 to find the lowest ID not present in <paramref name="usedIds"/>. Kept
    /// separate from <see cref="GetUnusedManagerJobID"/> so this is unit-testable without a live
    /// <see cref="JobTracker"/>.
    /// </summary>
    internal static int FindLowestUnusedId(IEnumerable<int> usedIds)
    {
        var used = usedIds.ToHashSet();
        var candidate = 0;
        while (used.Contains(candidate))
        {
            candidate++;
        }
        return candidate;
    }

    /// <summary>
    /// Clears the recorded history for every job tracked by this manager, without removing the
    /// jobs themselves.
    /// </summary>
    public void PurgeHistory()
    {
        foreach (var job in JobTracker.Jobs)
        {
            job.CompOfType<CompManagerJobHistory>()?.History.Clear();
        }
    }

    /// <summary>
    /// Returns the first manager component of the specified type, or <c>null</c> if none exists.
    /// </summary>
    /// <typeparam name="T">The type of the manager component to retrieve.</typeparam>
    /// <returns>The first component of type <typeparamref name="T"/>, or <c>null</c> if not found.</returns>
    public T? CompOfType<T>()
        where T : class => _comps?.FirstOrDefault(c => c is T) as T;

    /// <summary>
    /// Returns all manager components of the specified type.
    /// </summary>
    /// <typeparam name="T">The type of the manager components to retrieve.</typeparam>
    /// <returns>An enumerable of components of type <typeparamref name="T"/>.</returns>
    public IEnumerable<T> CompsOfType<T>()
        where T : class => _comps?.Where(c => c is T).Cast<T>() ?? [];

    /// <summary>
    /// Gets all manager components attached to this manager. Do not modify the returned list.
    /// </summary>
    public List<ManagerComp> AllCompsForReading => _comps;
}
