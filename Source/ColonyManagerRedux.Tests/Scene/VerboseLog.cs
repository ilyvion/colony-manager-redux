// VerboseLog.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Runs code with RimWorld's verbose logging forced on or off and inspects the resulting log.
/// </summary>
internal static class VerboseLog
{
    public static void With(bool logVerbose, Action action)
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => Prefs.LogVerbose, v => Prefs.LogVerbose = v, logVerbose);
        action();
    }

    public static bool Contains(string text) =>
        Log.Messages.Any(m => m.text.Contains(text, StringComparison.Ordinal));

    public static string NewMarker(string prefix) => $"{prefix}-{Guid.NewGuid():N}";
}
