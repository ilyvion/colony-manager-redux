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

    private const string SavedDef = "<def>RemovedMod_TargetScaler_Turrets</def>";

    private const string SavedScaler =
        "<targetScaler Class=\"RemovedMod.TargetScaler_Turrets\">" + SavedDef + "</targetScaler>";

    /// <summary>
    /// Replaces each of the <paramref name="expectedCount"/> scalers saved in
    /// <paramref name="xml"/> with one whose def isn't loaded.
    /// </summary>
    /// <param name="xml">The saved data.</param>
    /// <param name="classIsLoaded">
    /// Whether the scaler keeps its loaded class, or gets one no loaded assembly defines.
    /// </param>
    /// <param name="expectedCount">The number of scalers saved in the data.</param>
    public static string ReplaceScalersIn(string xml, bool classIsLoaded, int expectedCount = 1)
    {
        var count = 0;
        var replaced = Regex.Replace(
            xml,
            @"<targetScaler\b.*?</targetScaler>",
            scaler =>
            {
                count++;
                if (!classIsLoaded)
                {
                    return SavedScaler;
                }
                var withUnknownDef = Regex.Replace(scaler.Value, "<def>.*?</def>", SavedDef);
                Expect.IsTrue(
                    withUnknownDef.Contains(SavedDef, StringComparison.Ordinal),
                    scaler.Value
                );
                return withUnknownDef;
            },
            RegexOptions.Singleline
        );
        Expect.AreEqual(expectedCount, count, "Saved scalers replaced");
        return replaced;
    }
}
