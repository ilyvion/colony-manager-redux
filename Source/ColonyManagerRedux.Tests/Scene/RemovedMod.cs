// RemovedMod.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Makes saved data refer to defs of a mod that is no longer active, and checks what loading it
/// logs.
/// </summary>
internal static class RemovedMod
{
    /// <summary>The name of a def that isn't loaded.</summary>
    public const string DefName = "RemovedMod_Def";

    /// <summary>
    /// Renames every saved reference to <paramref name="from"/> in <paramref name="xml"/>, which
    /// must have at least one.
    /// </summary>
    public static string Rename(string xml, string from, string to = DefName)
    {
        var saved = $">{from}<";
        Expect.IsTrue(xml.Contains(saved, StringComparison.Ordinal), $"{from} was saved");
        return xml.Replace(saved, $">{to}<", StringComparison.Ordinal);
    }

    /// <summary>Runs <paramref name="load"/> and returns the warnings and errors it logs.</summary>
    public static List<(string Message, LogType Type)> Problems(Action load) =>
        [.. LogCapture.Run(load).Where(m => m.Type != LogType.Log)];

    /// <summary>Runs <paramref name="load"/>, which must log no warnings or errors.</summary>
    public static void ExpectNoProblems(Action load) =>
        Expect.AreEqual("", string.Join(" | ", Problems(load).Select(m => m.Message)));

    /// <summary>
    /// Runs <paramref name="load"/>, which must log one warning, with each of
    /// <paramref name="mentions"/> in it, and no errors.
    /// </summary>
    public static void ExpectOneWarning(Action load, params string[] mentions)
    {
        var problems = Problems(load);
        var all = string.Join(" | ", problems.Select(m => m.Message));
        Expect.AreEqual(1, problems.Count, all);
        Expect.IsTrue(problems.All(m => m.Type == LogType.Warning), all);
        foreach (var mention in mentions)
        {
            Expect.IsTrue(all.Contains(mention, StringComparison.Ordinal), $"{mention}: {all}");
        }
    }
}
