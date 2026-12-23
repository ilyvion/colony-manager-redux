// ManagerJobScribe.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Saves and loads lists of manager jobs, leaving out the ones that can't be used.
/// </summary>
internal static class ManagerJobScribe
{
    /// <summary>
    /// Saves and loads a list of jobs. While loading, jobs whose class or <see cref="ManagerDef"/>
    /// isn't loaded are left out, and one warning names what is missing. A job that fails to load
    /// for another reason is null in the list.
    /// </summary>
    /// <returns>The number of saved jobs that were left out.</returns>
    public static int LookJobs(ref List<ManagerJob> jobs, string label, Manager manager)
    {
        List<string> missing = [];
        ScribeMissingUtility.RemoveEntriesOfUnknownClass<ManagerJob>(label, missing.AddRange);
        ScribeMissingUtility.RemoveEntriesOfMissingDef<ManagerDef>(
            label,
            onRemoved: missing.AddRange
        );
        Scribe_Collections.Look(ref jobs, label, LookMode.Deep, manager);
        if (missing.Count > 0)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"Leaving out {missing.Count} manager job(s) whose class or def is no longer "
                    + $"loaded: {string.Join(", ", missing)}."
            );
        }
        return missing.Count;
    }

    /// <summary>
    /// Removes the jobs that failed to load or aren't valid from <paramref name="jobs"/>, and logs
    /// why.
    /// </summary>
    /// <param name="jobs">The loaded jobs.</param>
    /// <param name="source">What the jobs were loaded from, for the log, such as "a template".</param>
    /// <returns>The number of jobs removed.</returns>
    public static int RemoveInvalidJobs(List<ManagerJob> jobs, string source) =>
        jobs.RemoveAll(job =>
        {
            // Scribe has logged why the job failed to load.
            if (job == null)
            {
                return true;
            }
            if (job.IsValid)
            {
                return false;
            }

            ColonyManagerReduxMod.Instance.LogWarning(
                job.InvalidReason is { } reason
                    ? $"Leaving out a job of {source} ({job.Label}): {reason}."
                    : $"Leaving out a job of {source} ({job.GetType().FullName}): it isn't valid."
            );
            return true;
        });
}
