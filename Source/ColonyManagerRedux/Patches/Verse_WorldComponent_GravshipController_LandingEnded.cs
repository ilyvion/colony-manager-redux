// Verse_WorldComponent_GravshipController_LandingEnded.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

#if !v1_5
using RimWorld.Planet;

namespace ColonyManagerRedux;

[HarmonyPatch(typeof(WorldComponent_GravshipController), "LandingEnded")]
internal static class Verse_WorldComponent_GravshipController_LandingEnded
{
    internal static void Prefix(out Building_GravEngine __state, Gravship ___gravship) =>
        // Store the gravship's grav engine for use in the postfix
        __state = ___gravship.Engine;

    internal static void Postfix(Building_GravEngine __state)
    {
        var managerDatabase = __state.ManagerDatabase();
        if (managerDatabase == null)
        {
            return;
        }
        var compManagerDatabase = managerDatabase.TryGetComp<CompManagerDatabase>();
        if (compManagerDatabase == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                "GravshipController.LandingEnded: CompManagerDatabase not found on grav ship's manager database."
            );
            return;
        }
        if (compManagerDatabase.JobTransferData == null)
        {
            ColonyManagerReduxMod.Instance.LogError(
                "GravshipController.LandingEnded: JobTransferData is null, cannot transfer jobs."
            );
            return;
        }

        var manager = Manager.For(__state.Map);

        var jobList = LoadJobs(compManagerDatabase, manager);

        var localJobs = manager.JobTracker.JobList.ToList();

        var action = DetermineLandingAction(
            localJobs,
            jobList,
            ColonyManagerReduxMod.Settings.GravshipJobConflictResolution
        );
        ApplyLandingAction(
            action,
            manager,
            localJobs,
            jobList,
            askPlayer: () => AskPlayer(manager, localJobs, jobList)
        );
    }

    /// <summary>
    /// Loads the jobs that were exported into <paramref name="compManagerDatabase"/> at takeoff
    /// and clears the transfer data. Jobs that can't be loaded or aren't valid are left out, and a
    /// message tells the player how many. Returns an empty list when loading fails.
    /// </summary>
    internal static List<ManagerJob> LoadJobs(
        CompManagerDatabase compManagerDatabase,
        Manager manager
    )
    {
        if (compManagerDatabase.JobTransferData is not { } jobTransferData)
        {
            return [];
        }

        using var jobTransferDataStream = new MemoryStream(jobTransferData);
        using var loadStreamReader = new StreamReader(jobTransferDataStream);

        List<ManagerJob> jobList = [];
        var previousSameMapData = manager.ScribeSameMapData;
        try
        {
            CustomStreamReaderScribeLoader.InitLoading(loadStreamReader);
            manager.ScribeSameMapData = false;
            ScribeMetaHeaderUtility.LoadGameDataHeader(
                ScribeMetaHeaderUtility.ScribeHeaderMode.None,
                logVersionConflictWarning: true
            );
            var leftOutCount = ManagerJobScribe.LookJobs(ref jobList, "jobList", manager);
            Scribe.loader.FinalizeLoading();
            leftOutCount += ManagerJobScribe.RemoveInvalidJobs(jobList, "a gravship");
            if (leftOutCount > 0)
            {
                Messages.Message(
                    LanguageData.Gravship.JobsLeftOut(leftOutCount),
                    MessageTypeDefOf.CautionInput
                );
            }
        }
        catch (Exception ex)
        {
            Scribe.ForceStop();
            jobList = [];
            ColonyManagerReduxMod.Instance.LogException(
                "GravshipController.LandingEnded: Failed to load job list from grav ship's manager database.",
                ex
            );
        }
        finally
        {
            manager.ScribeSameMapData = previousSameMapData;
            compManagerDatabase.JobTransferData = null; // Clear the data after use
        }

        return jobList;
    }

    /// <summary>
    /// Applies <paramref name="action"/> to the manager's <paramref name="localJobs"/> and the
    /// jobs the gravship brought. <paramref name="askPlayer"/> runs for
    /// <see cref="GravshipLandingAction.Ask"/>.
    /// </summary>
    internal static void ApplyLandingAction(
        GravshipLandingAction action,
        Manager manager,
        List<ManagerJob> localJobs,
        List<ManagerJob> gravshipJobs,
        Action askPlayer
    )
    {
        switch (action)
        {
            case GravshipLandingAction.Import:
                MergeJobs(manager, localJobs, gravshipJobs);
                break;
            case GravshipLandingAction.KeepLocalOnly:
                Messages.Message(
                    LanguageData.Gravship.KeptLocalJobsMessage,
                    MessageTypeDefOf.TaskCompletion
                );
                break;
            case GravshipLandingAction.KeepGravshipOnly:
                Messages.Message(
                    LanguageData.Gravship.KeptGravshipJobsMessage,
                    MessageTypeDefOf.TaskCompletion
                );
                DeleteJobs(manager, localJobs);
                ImportJobs(manager, gravshipJobs);
                break;
            case GravshipLandingAction.Ask:
            default:
                askPlayer();
                break;
        }
    }

    internal static void AskPlayer(
        Manager manager,
        List<ManagerJob> localJobs,
        List<ManagerJob> jobList
    ) =>
        Find.WindowStack.Add(
            new Dialog_GravshipJobConflict(
                ConflictingJobCount(localJobs),
                ConflictingJobCount(jobList),
                keepLocalJobs: () => { },
                keepGravshipJobs: () =>
                {
                    DeleteJobs(manager, localJobs);
                    ImportJobs(manager, jobList);
                },
                keepBothJobs: () => MergeJobs(manager, localJobs, jobList),
                chooseIndividually: () =>
                    Find.WindowStack.Add(
                        new Dialog_GravshipJobPicker(
                            ConflictingJobs(localJobs),
                            ConflictingJobs(jobList),
                            onConfirm: (keptLocalJobs, keptGravshipJobs) =>
                                ApplyPickedJobs(
                                    manager,
                                    localJobs,
                                    jobList,
                                    keptLocalJobs,
                                    keptGravshipJobs
                                )
                        )
                    )
            )
        );

    /// <summary>
    /// Applies the player's picks from <see cref="Dialog_GravshipJobPicker"/>, which lists only
    /// the conflicting jobs: the gravship's unused auto-created jobs are imported with the picked
    /// ones, and the map's are kept unless an imported job replaces them.
    /// </summary>
    private static void ApplyPickedJobs(
        Manager manager,
        List<ManagerJob> localJobs,
        List<ManagerJob> gravshipJobs,
        List<ManagerJob> keptLocalJobs,
        List<ManagerJob> keptGravshipJobs
    )
    {
        List<ManagerJob> importedJobs =
        [
            .. gravshipJobs.Where(job =>
                job.IsUnusedAutoCreatedJob || keptGravshipJobs.Contains(job)
            ),
        ];
        DeleteJobs(manager, [.. ConflictingJobs(localJobs).Except(keptLocalJobs)]);
        MergeJobs(manager, localJobs, importedJobs);
    }

    /// <summary>
    /// Imports <paramref name="gravshipJobs"/> next to the map's <paramref name="localJobs"/>,
    /// deleting the unused auto-created local jobs they replace.
    /// </summary>
    private static void MergeJobs(
        Manager manager,
        List<ManagerJob> localJobs,
        List<ManagerJob> gravshipJobs
    )
    {
        DeleteJobs(manager, AutoCreatedJobsReplacedBy(localJobs, gravshipJobs));
        ImportJobs(manager, gravshipJobs);
    }

    private static List<ManagerJob> ConflictingJobs(IEnumerable<ManagerJob> jobs) =>
        [.. jobs.Where(job => !job.IsUnusedAutoCreatedJob)];

    /// <summary>
    /// The number of <paramref name="jobs"/>, either the map's or a landing gravship's, that
    /// conflict with the other side's jobs; unused auto-created jobs don't count.
    /// </summary>
    internal static int ConflictingJobCount(IEnumerable<ManagerJob> jobs) =>
        jobs.Count(job => !job.IsUnusedAutoCreatedJob);

    /// <summary>
    /// The unused auto-created <paramref name="localJobs"/> that a job of the same type among
    /// <paramref name="gravshipJobs"/> replaces when the gravship's jobs are imported.
    /// </summary>
    internal static List<ManagerJob> AutoCreatedJobsReplacedBy(
        IEnumerable<ManagerJob> localJobs,
        IEnumerable<ManagerJob> gravshipJobs
    ) =>
        [
            .. localJobs.Where(local =>
                local.IsUnusedAutoCreatedJob
                && gravshipJobs.Any(gravship => gravship.GetType() == local.GetType())
            ),
        ];

    /// <summary>
    /// What to do with <paramref name="gravshipJobs"/> given the map's
    /// <paramref name="localJobs"/> and the configured conflict-resolution setting.
    /// </summary>
    internal static GravshipLandingAction DetermineLandingAction(
        IEnumerable<ManagerJob> localJobs,
        IEnumerable<ManagerJob> gravshipJobs,
        GravshipJobConflictResolution resolution
    ) =>
        DetermineLandingAction(
            ConflictingJobCount(localJobs),
            ConflictingJobCount(gravshipJobs),
            resolution
        );

    /// <summary>
    /// Pure decision behind the landing postfix: what to do with a landing gravship's manager
    /// jobs given how many conflicting jobs already exist locally, how many the gravship carries,
    /// and the configured conflict-resolution setting. Kept separate so it's unit-testable without a
    /// live <see cref="Manager"/>.
    /// </summary>
    internal static GravshipLandingAction DetermineLandingAction(
        int localJobCount,
        int gravshipJobCount,
        GravshipJobConflictResolution resolution
    )
    {
        if (localJobCount == 0 || gravshipJobCount == 0)
        {
            // Nothing to reconcile: one side has no conflicting jobs.
            return GravshipLandingAction.Import;
        }

        return resolution switch
        {
            GravshipJobConflictResolution.KeepLocalJobs => GravshipLandingAction.KeepLocalOnly,
            GravshipJobConflictResolution.KeepGravshipJobs =>
                GravshipLandingAction.KeepGravshipOnly,
            GravshipJobConflictResolution.MergeJobs => GravshipLandingAction.Import,
            GravshipJobConflictResolution.AlwaysAsk => GravshipLandingAction.Ask,
            _ => GravshipLandingAction.Ask,
        };
    }

    private static void ImportJobs(Manager manager, List<ManagerJob> jobList)
    {
        foreach (var job in jobList)
        {
            try
            {
                job.PreImport();
                manager.JobTracker.Add(job);
                job.PostImportInt();
            }
            catch (Exception err)
            {
                ColonyManagerReduxMod.Instance.LogException(
                    "ManagerJob caused exception while being imported after gravship landing.",
                    err
                );
            }
        }
    }

    private static void DeleteJobs(Manager manager, List<ManagerJob> jobList)
    {
        foreach (var job in jobList)
        {
            manager.JobTracker.Delete(job);
        }
    }
}

/// <summary>
/// What to do with a landing gravship's manager jobs relative to the ones already on the map it's
/// landing on. See <see cref="Verse_WorldComponent_GravshipController_LandingEnded.DetermineLandingAction(int, int, GravshipJobConflictResolution)"/>.
/// </summary>
internal enum GravshipLandingAction
{
    /// <summary>
    /// Import the gravship's jobs as-is; there's no conflict to resolve.
    /// </summary>
    Import,

    /// <summary>
    /// Keep only the jobs already on the map; discard the gravship's jobs.
    /// </summary>
    KeepLocalOnly,

    /// <summary>
    /// Delete the map's existing jobs and import the gravship's jobs in their place.
    /// </summary>
    KeepGravshipOnly,

    /// <summary>
    /// Prompt the player to choose which jobs to keep.
    /// </summary>
    Ask,
}
#endif // !v1_5
