// RemovedModScaler.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Puts a target scaler of a mod that is no longer active into saved data.
/// </summary>
internal static class RemovedModScaler
{
    /// <summary>
    /// Matches the warning logged when a scaler whose class or def isn't loaded is replaced.
    /// </summary>
    public const string Warning = "target scaler of .* is no longer loaded";

    private const string SavedScaler =
        "<targetScaler Class=\"RemovedMod.TargetScaler_Turrets\">"
        + "<def>RemovedMod_TargetScaler_Turrets</def>"
        + "</targetScaler>";

    /// <summary>
    /// Replaces each of the <paramref name="expectedCount"/> scalers saved in
    /// <paramref name="xml"/> with one whose class no loaded assembly defines.
    /// </summary>
    public static string ReplaceScalersIn(string xml, int expectedCount = 1)
    {
        var count = 0;
        var replaced = Regex.Replace(
            xml,
            @"<targetScaler\b.*?</targetScaler>",
            _ =>
            {
                count++;
                return SavedScaler;
            },
            RegexOptions.Singleline
        );
        Expect.AreEqual(expectedCount, count, "Saved scalers replaced");
        return replaced;
    }
}
