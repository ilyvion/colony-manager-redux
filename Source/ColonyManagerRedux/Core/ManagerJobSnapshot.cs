// ManagerJobSnapshot.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// A job's settings at one moment, for finding out whether the player has changed them since. It
/// consists of what exporting the job writes and its
/// <see cref="ManagerJob.SettingsLeftOutOfExport"/>.
/// </summary>
internal sealed class ManagerJobSnapshot
{
    private readonly byte[] _export;
    private readonly List<object?> _settingsLeftOutOfExport;

    private ManagerJobSnapshot(byte[] export, List<object?> settingsLeftOutOfExport)
    {
        _export = export;
        _settingsLeftOutOfExport = settingsLeftOutOfExport;
    }

    /// <summary>
    /// Takes a snapshot of <paramref name="job"/>, or returns null if the job can't be exported or
    /// the game is being saved or loaded.
    /// </summary>
    internal static ManagerJobSnapshot? TryTake(ManagerJob job)
    {
        // Starting to export would abort a save or load in progress.
        if (Scribe.mode != LoadSaveMode.Inactive)
        {
            return null;
        }

        try
        {
            return new(ManagerJobCopy.Export(job), [.. job.SettingsLeftOutOfExport]);
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogException(
                $"Could not take a snapshot of the settings of {job.GetUniqueLoadID()}",
                err
            );
            return null;
        }
    }

    internal bool Equals(ManagerJobSnapshot? other) =>
        other != null
        && _export.SequenceEqual(other._export)
        && _settingsLeftOutOfExport.SequenceEqual(other._settingsLeftOutOfExport);
}
