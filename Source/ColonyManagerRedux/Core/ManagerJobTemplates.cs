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
            "ColonyManagerRedux.Templates.FileTypeTemplate"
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
    /// Loads (but does not apply) the jobs contained in the named template. Returns <see
    /// langword="null"/> if the template does not exist or fails to load.
    /// </summary>
    public static List<ManagerJob>? TryLoadTemplateJobs(Manager manager, string name)
    {
        ArgumentNullException.ThrowIfNull(manager);

        if (!TemplateExists(name))
        {
            return null;
        }

        List<ManagerJob>? loadedJobs = null;
        JobFile.Load(manager, name, jobs => loadedJobs = jobs);
        return loadedJobs;
    }

    /// <summary>
    /// Loads and directly applies (adds to the map's job tracker) every valid job in the named
    /// template. Returns the number of jobs added, or <see langword="null"/> if the template
    /// could not be loaded.
    /// </summary>
    public static int? ApplyTemplate(Manager manager, string name)
    {
        var jobs = TryLoadTemplateJobs(manager, name);
        if (jobs == null)
        {
            return null;
        }

        var addedCount = 0;
        foreach (var job in jobs.Where(j => j.IsValid))
        {
            job.PreImport();
            manager.JobTracker.Add(job);
            job.PostImportInt();
            addedCount++;
        }

        return addedCount;
    }
}
