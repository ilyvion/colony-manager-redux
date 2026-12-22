// ManagerJob_Designating.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// The gather-phase decisions every <see cref="ManagerJob_Designating{TDefaultSettings, TWorkData, TTarget}"/>
/// makes about its own designations. No field here should ever be read as a signal that a
/// change has already happened.
/// </summary>
/// <typeparam name="TTarget">The type of thing the job designates.</typeparam>
internal abstract class DesignatingWorkData<TTarget>
    where TTarget : Thing
{
    // Designations whose target has vanished or left the job's area.
    public List<Designation> AreaDesignationsToRemove = [];

    // Designations whose target the job no longer allows; never overlaps with
    // AreaDesignationsToRemove.
    public List<Designation> DisallowedDesignationsToRemove = [];

    // Designations to remove because the target is already covered.
    public List<(Designation Designation, int Yield, int CountAfter)> DesignationsToRemove = [];

    // Targets to designate because the target is not yet covered.
    public List<(TTarget Target, int Yield, int CountAfter)> DesignationsToAdd = [];

    // Whether executing has logged that there was nothing to remove.
    public bool HasLoggedTargetsAlreadySatisfied;

    private List<SavedDesignation>? _savedAreaDesignations;
    private List<SavedDesignation>? _savedDisallowedDesignations;
    private List<SavedDesignation>? _savedDesignationsToRemove;
    private List<SavedDesignationTarget>? _savedDesignationsToAdd;

    /// <summary>
    /// Saves and loads the shared part of a job's work data. Designations and targets that are gone
    /// are left out.
    /// </summary>
    protected void ExposeDesignatingData()
    {
        Scribe_WorkData.LookPlan(
            ref AreaDesignationsToRemove,
            ref _savedAreaDesignations,
            "areaDesignationsToRemove",
            SavedDesignation.Of,
            s => s.Find()
        );
        Scribe_WorkData.LookPlan(
            ref DisallowedDesignationsToRemove,
            ref _savedDisallowedDesignations,
            "disallowedDesignationsToRemove",
            SavedDesignation.Of,
            s => s.Find()
        );
        Scribe_WorkData.LookPlan(
            ref DesignationsToRemove,
            ref _savedDesignationsToRemove,
            "designationsToRemove",
            d => SavedDesignation.Of(d.Designation, d.Yield, d.CountAfter),
            s => s.Find() is { } designation ? (designation, s.Yield, s.CountAfter) : null
        );
        Scribe_WorkData.LookPlan(
            ref DesignationsToAdd,
            ref _savedDesignationsToAdd,
            "designationsToAdd",
            d => SavedDesignationTarget.Of(d.Target, d.Yield, d.CountAfter),
            s => s.Target is TTarget target ? (target, s.Yield, s.CountAfter) : null
        );
        Scribe_Values.Look(
            ref HasLoggedTargetsAlreadySatisfied,
            "hasLoggedTargetsAlreadySatisfied"
        );
    }
}

/// <summary>
/// A threshold-triggered job that keeps a list of <see cref="DesignationDef"/> designations on
/// <typeparamref name="TTarget"/>s inside an optional area, adding designations until their
/// yield covers the target and removing them once it is more than covered.
/// </summary>
/// <remarks>
/// The shared Plan/Execute coroutines take their operations-per-tick and ticks-between-operations
/// as arguments, so each job calls them from its own <see cref="CoroutineSettingsMethodAttribute"/>
/// methods and keeps its own coroutine settings.
/// </remarks>
[HotSwappable]
internal abstract class ManagerJob_Designating<TDefaultSettings, TWorkData, TTarget>(
    Manager manager
) : ManagerJob<ManagerSettings, TDefaultSettings, TWorkData>(manager)
    where TDefaultSettings : ManagerDefaultSettings
    where TWorkData : DesignatingWorkData<TTarget>
    where TTarget : Thing
{
    private List<Designation> _designations = [];

    /// <summary>The designation this job places.</summary>
    protected abstract DesignationDef DesignationDef { get; }

    /// <summary>The area the job's targets must be in, or null for anywhere.</summary>
    protected abstract Area? DesignationArea { get; }

    /// <summary>Whether targets must instead be outside <see cref="DesignationArea"/>.</summary>
    protected abstract bool InvertDesignationArea { get; }

    /// <summary>The singular label of one target, for the log.</summary>
    protected abstract string DesignationTargetLabel { get; }

    /// <summary>The plural label of the targets, for the log.</summary>
    protected abstract string DesignationTargetsLabel { get; }

    /// <summary>How much of the threshold's resource <paramref name="target"/> yields.</summary>
    protected abstract int YieldOf(TTarget target);

    /// <summary>Whether a designation's target is no longer allowed by the job.</summary>
    protected abstract bool IsDisallowedDesignation(Designation des);

    /// <summary>Whether an already designated target counts as one of this job's.</summary>
    protected abstract bool IsValidDesignatedTarget(TTarget target);

    /// <summary>Whether the job may designate a target that has no designation yet.</summary>
    protected abstract bool IsValidUndesignatedTarget(TTarget target);

    /// <summary>
    /// Whether a target planned for designation during gather can still be designated at
    /// execute time.
    /// </summary>
    protected virtual bool CanStillDesignate(TTarget target) =>
        Utilities_Planning.CanStillDesignate(target, Manager.map, DesignationDef);

    public Trigger_Threshold TriggerThreshold => (Trigger_Threshold)Trigger!;

    public List<Designation> Designations => [.. _designations];

    /// <summary>The job's own designations, without copying them.</summary>
    protected IReadOnlyList<Designation> ManagedDesignations => _designations;

    protected void ScribeDesignations() =>
        Utilities.Scribe_Designations(ref _designations, Manager);

    /// <summary>
    ///     Clean up all outstanding designations
    /// </summary>
    public override void CleanUp(ManagerLog? jobLog)
    {
        CleanDeadDesignations(_designations, DesignationDef, jobLog);
        CleanUpDesignations(_designations, jobLog);
    }

    /// <summary>
    /// Drops designations that no longer exist in the game from the job's own list.
    /// </summary>
    protected void CleanDeadDesignations(ManagerLog jobLog) =>
        CleanDeadDesignations(_designations, DesignationDef, jobLog);

    internal void AddDesignation(Designation des, bool addToGame = true)
    {
        if (addToGame)
        {
            Manager.map.designationManager.AddDesignation(des);
        }

        _designations.Add(des);
    }

    /// <summary>
    /// Adopts game designations not managed by this job that it could have placed itself.
    /// </summary>
    internal void AddRelevantGameDesignations(ManagerLog jobLog)
    {
        List<LocalTargetInfo> newTargets = [];
        foreach (
            var des in Manager
                .map.designationManager.SpawnedDesignationsOfDef(DesignationDef)
                .Except(_designations)
                .Where(des => des.target.Thing is TTarget target && IsValidDesignatedTarget(target))
                .ToList()
        )
        {
            AddDesignation(des, false);
            newTargets.Add(des.target);
        }
        if (newTargets.Count > 0)
        {
            jobLog.AddDetail(
                LanguageData.Logs.AddRelevantGameDesignations(newTargets.Count, Def.label),
                newTargets
            );
        }
    }

    private bool IsInDesignationArea(Thing thing) =>
        Utilities.IsInAllowedArea(DesignationArea, thing.Position, InvertDesignationArea);

    /// <summary>
    /// Decides which designations need to be removed because their target has vanished or has
    /// left the job's area, without deleting anything yet.
    /// </summary>
    internal List<Designation> PlanAreaCleanupDesignations() =>
        [
            .. _designations.Where(des =>
                Utilities_Planning.ShouldRemoveForAreaCleanup(
                    des.target.HasThing,
                    des.target.HasThing && IsInDesignationArea(des.target.Thing)
                )
            ),
        ];

    /// <summary>
    /// Plans removing the designations that left the area or are no longer allowed, and
    /// returns the designations that are kept.
    /// </summary>
    protected List<Designation> PlanDesignationCleanup(TWorkData data)
    {
        data.AreaDesignationsToRemove.AddRange(PlanAreaCleanupDesignations());
        data.DisallowedDesignationsToRemove.AddRange(
            PlanDisallowedDesignations(
                _designations,
                data.AreaDesignationsToRemove,
                IsDisallowedDesignation
            )
        );
        return
        [
            .. _designations
                .Except(data.AreaDesignationsToRemove)
                .Except(data.DisallowedDesignationsToRemove),
        ];
    }

    /// <summary>
    /// Deletes the designations <see cref="PlanDesignationCleanup"/> planned to remove whose
    /// reason for removal still holds.
    /// </summary>
    protected void ExecuteDesignationCleanup(ManagerLog jobLog, TWorkData data)
    {
        ExecuteAreaCleanupDesignations(jobLog, data);
        ExecuteDisallowedDesignations(
            _designations,
            data.DisallowedDesignationsToRemove,
            IsDisallowedDesignation,
            DesignationTargetsLabel,
            jobLog
        );
    }

    private void ExecuteAreaCleanupDesignations(ManagerLog jobLog, TWorkData data)
    {
        var missingThingCount = 0;
        var incorrectAreaCount = 0;
        foreach (var des in data.AreaDesignationsToRemove)
        {
            // The designation may have been removed between planning and executing.
            if (!des.IsInGame())
            {
                if (_designations.Remove(des) && !des.target.HasThing)
                {
                    missingThingCount++;
                }
                continue;
            }

            // The execute phase is gated behind ~95% of the job's work timer, so re-check
            // that the condition which flagged this designation during gather still holds
            // before deleting it.
            var hasThing = des.target.HasThing;
            var inAllowedArea = hasThing && IsInDesignationArea(des.target.Thing);
            if (!Utilities_Planning.ShouldRemoveForAreaCleanup(hasThing, inAllowedArea))
            {
                continue;
            }

            if (!hasThing)
            {
                missingThingCount++;
            }
            else
            {
                incorrectAreaCount++;
            }
            des.Delete();
            _ = _designations.Remove(des);
        }
        if (missingThingCount != 0 || incorrectAreaCount != 0)
        {
            jobLog.AddDetail(
                LanguageData.Logs.CleanAreaDesignations(
                    missingThingCount + incorrectAreaCount,
                    missingThingCount,
                    incorrectAreaCount,
                    Def.label
                )
            );
        }
    }

    /// <summary>
    /// Plans removing the lowest-value kept designations until the count is just above target.
    /// </summary>
    protected Coroutine PlanReduceDesignationsCore(
        int operationsPerTick,
        int ticksBetweenOperations,
        List<Designation> keptDesignations,
        Boxed<int> count,
        TWorkData data
    )
    {
        List<Designation> sortedDesignations = [];
        yield return GetThingsSorted(
                keptDesignations.Where(d => d.target.HasThing),
                sortedDesignations,
                _ => true,
                (t, d) => -YieldOf(t) / d,
                d => (TTarget)d.target.Thing
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        var sortedYields = sortedDesignations
            .Select(d => YieldOf((TTarget)d.target.Thing))
            .ToList();
        var removeCount = Utilities_Plants.ComputeReduceCount(
            count.Value,
            sortedYields,
            keptDesignations.Count,
            TriggerThreshold.DoesCountMeetTarget,
            ColonyManagerReduxMod.Settings.ShouldRemoveMoreDesignations
        );
        for (var i = 0; i < removeCount; i++)
        {
            var designation = sortedDesignations[i];
            var yield = sortedYields[i];
            count.Value -= yield;
            data.DesignationsToRemove.Add((designation, yield, count.Value));

            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    /// <summary>
    /// Plans designating the highest-value valid targets until the count meets the target.
    /// </summary>
    protected Coroutine PlanAddDesignationsCore(
        ManagerLog jobLog,
        int operationsPerTick,
        int ticksBetweenOperations,
        int keptDesignationCount,
        Boxed<int> count,
        TWorkData data
    )
    {
        if (!ColonyManagerReduxMod.Settings.CanAddMoreDesignations(keptDesignationCount))
        {
            jobLog.AddDetail(
                LanguageData.Logs.CantAddMoreDesignations(DesignationTargetsLabel, Def.label)
            );
            yield break;
        }

        List<TTarget> sortedTargets = [];
        yield return GetTargetsSorted(
                sortedTargets,
                IsValidUndesignatedTarget,
                (t, d) => YieldOf(t) / d
            )
            .ResumeWhenOtherCoroutineSucceeds();
        yield return new ResumeAfterTicks(ticksBetweenOperations);

        if (sortedTargets.Count == 0)
        {
            jobLog.AddDetail(LanguageData.Logs.NoValidTargets(DesignationTargetsLabel, Def.label));
            yield break;
        }

        var sortedYields = sortedTargets.Select(YieldOf).ToList();
        var designateCount = Utilities_Plants.ComputeNumberToDesignate(
            count.Value,
            sortedYields,
            keptDesignationCount,
            TriggerThreshold.DoesCountMeetTarget,
            ColonyManagerReduxMod.Settings.CanAddMoreDesignations
        );
        for (var i = 0; i < designateCount; i++)
        {
            var target = sortedTargets[i];
            var yield = sortedYields[i];
            count.Value += yield;
            data.DesignationsToAdd.Add((target, yield, count.Value));

            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }

    /// <summary>
    /// Removes the designations planned by <see cref="PlanReduceDesignationsCore"/>.
    /// </summary>
    protected Coroutine ExecuteReduceDesignationsCore(
        ManagerLog jobLog,
        TWorkData data,
        int operationsPerTick,
        int ticksBetweenOperations,
        Boxed<bool> workDone
    )
    {
        var i = 0;
        foreach (var (designation, yieldAmount, countAfter) in data.DesignationsToRemove)
        {
            _ = _designations.Remove(designation);
            if (!designation.IsInGame())
            {
                continue;
            }

            var target = (TTarget)designation.target.Thing;
            designation.Delete();

            // The target planned for removal during gather may already be gone by the time
            // the (now much later) execute phase actually runs; the designation is still
            // cleaned up above, but there's nothing to report in that case.
            if (!target.DestroyedOrNull())
            {
                jobLog.AddDetail(
                    LanguageData.Logs.RemoveDesignation(
                        DesignationDef.ActionText(),
                        DesignationTargetLabel,
                        target.Label,
                        yieldAmount,
                        countAfter,
                        TriggerThreshold.TargetLabel
                    ),
                    target
                );
                workDone.Value = true;
            }

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }

        if (!workDone.Value && !data.HasLoggedTargetsAlreadySatisfied)
        {
            data.HasLoggedTargetsAlreadySatisfied = true;
            jobLog.AddDetail(LanguageData.Logs.TargetsAlreadySatisfied);
        }
    }

    /// <summary>
    /// Places the designations planned by <see cref="PlanAddDesignationsCore"/> on the targets
    /// that can still be designated.
    /// </summary>
    protected Coroutine ExecuteAddDesignationsCore(
        ManagerLog jobLog,
        TWorkData data,
        int operationsPerTick,
        int ticksBetweenOperations,
        Boxed<bool> workDone
    )
    {
        var i = 0;
        foreach (var (target, yieldAmount, countAfter) in data.DesignationsToAdd)
        {
            // The target planned for designation during gather may have been destroyed,
            // despawned, or designated by someone else by the time the (now much later)
            // execute phase actually runs; re-validate before designating it.
            if (!CanStillDesignate(target))
            {
                continue;
            }

            AddDesignation(new(target, DesignationDef));
            workDone.Value = true;

            jobLog.AddDetail(
                LanguageData.Logs.AddDesignation(
                    DesignationDef.ActionText(),
                    DesignationTargetLabel,
                    target.Label,
                    yieldAmount,
                    countAfter,
                    TriggerThreshold.TargetLabel
                ),
                target
            );

            i++;
            if (i > 0 && i % operationsPerTick == 0)
            {
                yield return new ResumeAfterTicks(ticksBetweenOperations);
            }
        }
    }
}
