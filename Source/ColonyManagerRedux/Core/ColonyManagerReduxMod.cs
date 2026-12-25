// ColonyManagerReduxMod.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// The main mod class for Colony Manager Redux.
/// </summary>
public partial class ColonyManagerReduxMod
{
    partial void Construct()
    {
        _ = PatchAll();
        LoadSettingsWhenFinished<Settings>();
    }

    /// <inheritdoc/>
    public override void LogDebug(string message) => base.LogDebug($"[Debug] {message}");

    /// <inheritdoc/>
    public override void LogDebug(Func<string> produceMsg)
    {
        ArgumentNullException.ThrowIfNull(produceMsg);
        base.LogDebug(() => $"[Debug] {produceMsg()}");
    }
}
