// ManagerJobTemplates.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Handles saving and loading of named, reusable manager job templates: sets of manager jobs
/// that were exported once and can then be applied to any map, either manually or automatically
/// when the first manager station is built on a map (see <see cref="Settings.DefaultTemplateName"/>).
/// </summary>
public static class ManagerJobTemplates
{
    /// <summary>
    /// The file extension used for saved manager job templates.
    /// </summary>
    public const string TemplateExtension = ".cmt";

    /// <summary>
    /// The files templates are saved to and loaded from.
    /// </summary>
    public static ManagerJobFile JobFile { get; } =
        new(
            "ManagerJobTemplates",
            TemplateExtension,
            "ManagerJobTemplate",
            LanguageData.Keys.Templates.FileTypeTemplate
        );

    /// <summary>
    /// Gets the folder templates are stored in.
    /// </summary>
    public static string GetTemplateSaveLocation() =>
        GenFilePaths.FolderUnderSaveData(JobFile.FolderName);

    internal static string FilePath(string name) => JobFile.FilePath(name);

    /// <summary>
    /// Gets the names of all currently saved templates, ordered by name.
    /// </summary>
    public static List<string> GetTemplateNames() => JobFile.GetNames();

    /// <summary>
    /// Determines whether a template with the given name exists.
    /// </summary>
    public static bool TemplateExists(string name) => JobFile.Exists(name);

    /// <summary>
    /// Deletes the named template, if it exists.
    /// </summary>
    public static void DeleteTemplate(string name) => JobFile.Delete(name);

    /// <summary>
    /// Saves the given jobs as a named template that can later be applied to any map.
    /// </summary>
    public static void SaveTemplate(Manager manager, string name, IEnumerable<ManagerJob> jobs) =>
        _ = JobFile.Save(manager, name, jobs);

    /// <summary>
    /// Loads (but does not apply) the jobs contained in the named template and passes them to
    /// <paramref name="onLoaded"/>. If the template was saved with a different mod list, the
    /// player is first asked to confirm loading it, and <paramref name="onLoaded"/> only runs once
    /// they do; if they cancel, neither callback runs. If the template does not exist, a <see
    /// cref="FileNotFoundException"/> is passed to <paramref name="onFailed"/>; if it fails to
    /// load, the error is logged and passed to <paramref name="onFailed"/>.
    /// </summary>
    public static void LoadTemplateJobs(
        Manager manager,
        string name,
        Action<List<ManagerJob>> onLoaded,
        Action<Exception>? onFailed = null
    )
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(onLoaded);

        if (ExistsOrFails(name, onFailed))
        {
            JobFile.Load(manager, name, onLoaded, onFailed);
        }
    }

    private static bool ExistsOrFails(string name, Action<Exception>? onFailed)
    {
        if (TemplateExists(name))
        {
            return true;
        }
        onFailed?.Invoke(
            new FileNotFoundException($"Template '{name}' does not exist.", FilePath(name))
        );
        return false;
    }

    /// <summary>
    /// Loads and directly applies (adds to the map's job tracker) every valid job in the named
    /// template, then passes the number of jobs added to <paramref name="onApplied"/>. If any jobs
    /// can't be loaded or aren't valid, a message tells the player how many were left out. Loading
    /// behaves as in <see cref="LoadTemplateJobs"/>: a template saved with a different mod list
    /// is only applied once the player confirms, and a missing or unloadable template is passed
    /// to <paramref name="onFailed"/>.
    /// </summary>
    public static void ApplyTemplate(
        Manager manager,
        string name,
        Action<int> onApplied,
        Action<Exception>? onFailed = null
    )
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(onApplied);

        if (!ExistsOrFails(name, onFailed))
        {
            return;
        }

        JobFile.LoadAndCountLeftOut(
            manager,
            name,
            (jobs, leftOutCount) =>
            {
                leftOutCount += ManagerJobScribe.RemoveInvalidJobs(jobs, "a template");
                JobFile.ShowLeftOutMessage(name, leftOutCount);
                AddJobs(manager, jobs);
                onApplied(jobs.Count);
            },
            onFailed
        );
    }

    /// <summary>
    /// Loads (but does not apply) the jobs contained in the named template. Returns <see
    /// langword="null"/> if the template does not exist or fails to load, and also if it was
    /// saved with a different mod list, in which case the jobs the player can still confirm
    /// loading are discarded.
    /// </summary>
    [Obsolete(
        "Returns null for a template saved with a different mod list; switch to "
            + "LoadTemplateJobs instead; this method will be removed in a future version"
    )]
    public static List<ManagerJob>? TryLoadTemplateJobs(Manager manager, string name)
    {
        List<ManagerJob>? loadedJobs = null;
        LoadTemplateJobs(manager, name, jobs => loadedJobs = jobs);
        return loadedJobs;
    }

    /// <summary>
    /// Loads and directly applies (adds to the map's job tracker) every valid job in the named
    /// template. Returns the number of jobs added, or <see langword="null"/> if the template
    /// could not be loaded, and also if it was saved with a different mod list, in which case
    /// the jobs are only applied once the player confirms loading it, after this method returns.
    /// </summary>
    [Obsolete(
        "Returns null for a template saved with a different mod list; switch to the "
            + "ApplyTemplate overload taking callbacks instead; this method will be removed in a "
            + "future version"
    )]
    public static int? ApplyTemplate(Manager manager, string name)
    {
        int? addedCount = null;
        ApplyTemplate(manager, name, count => addedCount = count);
        return addedCount;
    }

    private static void AddJobs(Manager manager, List<ManagerJob> jobs)
    {
        foreach (var job in jobs)
        {
            job.PreImport();
            manager.JobTracker.Add(job);
            job.PostImportInt();
        }
    }
}
