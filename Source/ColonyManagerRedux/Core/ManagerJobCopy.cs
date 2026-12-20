// ManagerJobCopy.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Makes a new, unmanaged job from an existing job's settings, the way exporting and importing it
/// would: without its same-game and same-map data, with areas matched by label.
/// </summary>
internal static class ManagerJobCopy
{
    private const string RootNodeName = "ManagerJobCopy";
    private const string JobNodeName = "job";

    /// <summary>
    /// Copies <paramref name="job"/> into a new job of the same manager. The copy is not managed
    /// and not added to the manager's jobs.
    /// </summary>
    /// <exception cref="InvalidOperationException">The copy could not be loaded.</exception>
    internal static T Copy<T>(T job)
        where T : ManagerJob
    {
        ArgumentNullException.ThrowIfNull(job);

        var manager = job.Manager;
        var previousSameMapData = manager.ScribeSameMapData;
        var previousSameGameData = manager.ScribeSameGameData;
        manager.ScribeSameMapData = false;
        manager.ScribeSameGameData = false;
        try
        {
            var copy = Load(Save(job), manager);
            return copy as T
                ?? throw new InvalidOperationException(
                    $"Copying {job} produced {copy?.GetType().Name ?? "nothing"} instead of a {typeof(T).Name}."
                );
        }
        finally
        {
            manager.ScribeSameMapData = previousSameMapData;
            manager.ScribeSameGameData = previousSameGameData;
        }
    }

    private static byte[] Save(ManagerJob job)
    {
        using var stream = new MemoryStream();
        CustomStreamScribeSaver.InitSaving(stream, RootNodeName, useIndentation: false);
        try
        {
            RunExportHook(job.PreExport, nameof(ManagerJob.PreExport));
            try
            {
                Scribe_Deep.Look(ref job, JobNodeName);
            }
            finally
            {
                RunExportHook(job.PostExport, nameof(ManagerJob.PostExport));
            }
            Scribe.saver.FinalizeSaving();
        }
        catch
        {
            Scribe.ForceStop();
            throw;
        }
        return stream.ToArray();
    }

    private static ManagerJob? Load(byte[] data, Manager manager)
    {
        using var stream = new MemoryStream(data);
        using var reader = new StreamReader(stream);
        ManagerJob? copy = null;
        CustomStreamReaderScribeLoader.InitLoading(reader);
        try
        {
            Scribe_Deep.Look(ref copy, JobNodeName, manager);
            Scribe.loader.FinalizeLoading();
        }
        catch
        {
            Scribe.ForceStop();
            throw;
        }
        return copy;
    }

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
}
