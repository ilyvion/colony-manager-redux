// ManagerJobFile.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// A set of named files, in one folder under the save data folder, that manager jobs are saved
/// to and loaded from without their map- and game-specific data.
/// </summary>
/// <param name="folderName">The folder, under the save data folder, the files are stored in.</param>
/// <param name="extension">The file extension, including the leading dot.</param>
/// <param name="rootNodeName">The name of the root XML node written to the files.</param>
/// <param name="fileTypeLabelKey">The translation key of the label naming this kind of file.</param>
public sealed class ManagerJobFile(
    string folderName,
    string extension,
    string rootNodeName,
    string fileTypeLabelKey
)
{
    /// <summary>
    /// The folder, under the save data folder, the files are stored in.
    /// </summary>
    public string FolderName { get; } = folderName;

    /// <summary>
    /// The file extension, including the leading dot.
    /// </summary>
    public string Extension { get; } = extension;

    /// <summary>
    /// The name of the root XML node written to the files.
    /// </summary>
    public string RootNodeName { get; } = rootNodeName;

    /// <summary>
    /// The translation key of the label naming this kind of file.
    /// </summary>
    public string FileTypeLabelKey { get; } = fileTypeLabelKey;

    /// <summary>
    /// The label naming this kind of file, for use in messages shown to the player.
    /// </summary>
    public TaggedString FileTypeLabel => FileTypeLabelKey.Translate();

    /// <summary>
    /// Gets the folder the files are stored in, creating it if it doesn't exist.
    /// </summary>
    public string Folder => GenFilePaths.FolderUnderSaveData(FolderName);

    /// <summary>
    /// Builds the on-disk path of the file named <paramref name="name"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    public string FilePath(string name) => FilePath(Folder, name, Extension);

    /// <summary>
    /// Builds the on-disk path for a file named <paramref name="name"/> with
    /// <paramref name="extension"/> under <paramref name="basePath"/>. Kept separate from
    /// <see cref="FilePath(string)"/> so this is unit-testable without a live save-data folder.
    /// </summary>
    internal static string FilePath(string basePath, string name, string extension) =>
        string.IsNullOrEmpty(name)
            ? throw new ArgumentException("File name must not be empty.", nameof(name))
            : Path.Combine(basePath, name) + extension;

    /// <summary>
    /// Determines whether the file named <paramref name="name"/> exists.
    /// </summary>
    public bool Exists(string name) => File.Exists(FilePath(name));

    /// <summary>
    /// Deletes the file named <paramref name="name"/>, if it exists.
    /// </summary>
    public void Delete(string name)
    {
        var filePath = FilePath(name);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }
    }

    /// <summary>
    /// Gets the names of all saved files, ordered by name.
    /// </summary>
    public List<string> GetNames()
    {
        var directoryInfo = new DirectoryInfo(Folder);
        return !directoryInfo.Exists
            ? []
            :
            [
                .. directoryInfo
                    .GetFiles()
                    .Where(f => f.Extension == Extension)
                    .Select(f => Path.GetFileNameWithoutExtension(f.Name))
                    .OrderBy(n => n),
            ];
    }

    /// <summary>
    /// Gets all saved files with their meta headers loaded, newest first. A file whose header
    /// can't be read is logged and left out.
    /// </summary>
    public List<SaveFileInfo> GetSaveFiles()
    {
        var directoryInfo = new DirectoryInfo(Folder);
        if (!directoryInfo.Exists)
        {
            return [];
        }

        var saves = new List<SaveFileInfo>();
        foreach (
            var file in directoryInfo
                .GetFiles()
                .Where(f => f.Extension == Extension)
                .OrderByDescending(f => f.LastWriteTime)
        )
        {
            try
            {
                var saveFileInfo = new SaveFileInfo(file);
                saveFileInfo.LoadData();
                saves.Add(saveFileInfo);
            }
            catch (Exception ex)
            {
                ColonyManagerReduxMod.Instance.LogError(
                    "Exception loading " + file.Name + ": " + ex
                );
            }
        }

        return saves;
    }

    /// <summary>
    /// Saves the given jobs to the file named <paramref name="name"/>. A job whose
    /// <see cref="ManagerJob.PreExport"/> or <see cref="ManagerJob.PostExport"/> throws is logged
    /// and still saved. On failure, the error is shown to the player in an error dialog, and an
    /// existing file of that name is left as it was.
    /// </summary>
    /// <returns>Whether the file was saved.</returns>
    public bool Save(Manager manager, string name, IEnumerable<ManagerJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(jobs);

        var exportJobs = jobs.ToList();
        using var transfer = new TransferScribing(manager);
        string? tempPath = null;
        try
        {
            var filePath = FilePath(name);
            tempPath = filePath + TempExtension;
            ScribeFileUtility.Save(
                tempPath,
                RootNodeName,
                () =>
                {
                    foreach (var job in exportJobs)
                    {
                        RunExportHook(job.PreExport, nameof(ManagerJob.PreExport));
                    }
                    try
                    {
                        Scribe_Collections.Look(ref exportJobs, "jobs", LookMode.Deep);
                    }
                    finally
                    {
                        foreach (var job in exportJobs)
                        {
                            RunExportHook(job.PostExport, nameof(ManagerJob.PostExport));
                        }
                    }
                }
            );
            File.Copy(tempPath, filePath, overwrite: true);
            File.Delete(tempPath);
            return true;
        }
        catch (Exception ex)
        {
            DeleteTempFile(tempPath);
            GenUI.ErrorDialog(
                "ProblemSavingFile".Translate(Path.Combine(Folder, name + Extension), ex.ToString())
            );
            return false;
        }
    }

    /// <summary>
    /// The extension appended to a file's path while it is being written.
    /// </summary>
    private const string TempExtension = ".tmp";

    private static void RunExportHook(Action hook, string hookName)
    {
        try
        {
            hook();
        }
        catch (Exception ex)
        {
            ColonyManagerReduxMod.Instance.LogException(
                $"ManagerJob caused exception during {hookName}",
                ex
            );
        }
    }

    private static void DeleteTempFile(string? tempPath)
    {
        if (tempPath == null || !File.Exists(tempPath))
        {
            return;
        }
        try
        {
            File.Delete(tempPath);
        }
        catch (Exception ex)
        {
            ColonyManagerReduxMod.Instance.LogException(
                $"Failed to delete temporary file '{tempPath}'",
                ex
            );
        }
    }

    /// <summary>
    /// Loads (but does not apply) the jobs in the file named <paramref name="name"/> and passes
    /// them to <paramref name="onLoaded"/>. If the file was saved with a different mod list, the
    /// player is first asked to confirm loading it, and <paramref name="onLoaded"/> only runs
    /// once they do. Jobs that can't be loaded, such as those of a mod that isn't active, are left
    /// out, and a message tells the player how many. If loading the file fails, the error is
    /// logged and passed to <paramref name="onFailed"/> instead.
    /// </summary>
    public void Load(
        Manager manager,
        string name,
        Action<List<ManagerJob>> onLoaded,
        Action<Exception>? onFailed = null
    )
    {
        ArgumentNullException.ThrowIfNull(onLoaded);

        LoadAndCountLeftOut(
            manager,
            name,
            (jobs, leftOutCount) =>
            {
                ShowLeftOutMessage(name, leftOutCount);
                onLoaded(jobs);
            },
            onFailed
        );
    }

    /// <summary>
    /// Tells the player that <paramref name="count"/> jobs of the file named
    /// <paramref name="name"/> were left out, if there are any.
    /// </summary>
    internal void ShowLeftOutMessage(string name, int count)
    {
        if (count > 0)
        {
            Messages.Message(
                LanguageData.Templates.JobsLeftOut(count, FileTypeLabel, name),
                MessageTypeDefOf.CautionInput
            );
        }
    }

    /// <summary>
    /// As <see cref="Load"/>, but passes the number of jobs that were left out to
    /// <paramref name="onLoaded"/> instead of telling the player.
    /// </summary>
    internal void LoadAndCountLeftOut(
        Manager manager,
        string name,
        Action<List<ManagerJob>, int> onLoaded,
        Action<Exception>? onFailed
    )
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(onLoaded);

        void Fail(Exception ex)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Exception while loading {FileTypeLabel} '{name}': {ex}"
            );
            onFailed?.Invoke(ex);
        }

        string filePath;
        try
        {
            filePath = FilePath(name);
        }
        catch (ArgumentException ex)
        {
            Fail(ex);
            return;
        }

        ScribeModMismatchUtility.LoadWithModMismatchConfirmation(
            filePath,
            LanguageData.Templates.ModMismatchHeader(FileTypeLabel, name),
            () =>
            {
                List<ManagerJob> jobs = [];
                var leftOutCount = 0;
                try
                {
                    using var transfer = new TransferScribing(manager);
                    ScribeFileUtility.Load(
                        filePath,
                        () => leftOutCount = ManagerJobScribe.LookJobs(ref jobs, "jobs", manager)
                    );
                    leftOutCount += jobs.RemoveAll(job => job == null);
                }
                catch (Exception ex)
                {
                    Fail(ex);
                    return;
                }

                onLoaded(jobs, leftOutCount);
            }
        );
    }

    /// <summary>
    /// Turns off the manager's same-map and same-game scribing for its lifetime, restoring the
    /// previous values on dispose.
    /// </summary>
    private readonly struct TransferScribing : IDisposable
    {
        private readonly Manager _manager;
        private readonly bool _previousSameMapData;
        private readonly bool _previousSameGameData;

        public TransferScribing(Manager manager)
        {
            _manager = manager;
            _previousSameMapData = manager.ScribeSameMapData;
            _previousSameGameData = manager.ScribeSameGameData;
            manager.ScribeSameMapData = false;
            manager.ScribeSameGameData = false;
        }

        public void Dispose()
        {
            _manager.ScribeSameMapData = _previousSameMapData;
            _manager.ScribeSameGameData = _previousSameGameData;
        }
    }
}
