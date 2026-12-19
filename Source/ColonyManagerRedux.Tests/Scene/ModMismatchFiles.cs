// ModMismatchFiles.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Tests;

/// <summary>Rewrites the meta header of a saved manager job file.</summary>
internal static class ModMismatchFiles
{
    public const string NotRunningModId = "cmrtest.notrunning";
    public const string NotRunningModName = "CMR Test Not Running";

    /// <summary>
    /// Adds a mod that isn't running to the front of the meta header's mod list in the file at
    /// <paramref name="path"/>, so its mod list no longer matches the active mods.
    /// </summary>
    public static void AddNotRunningMod(string path)
    {
        var text = File.ReadAllText(path);
        text = InsertFirstListItem(text, "modIds", NotRunningModId);
        text = InsertFirstListItem(text, "modSteamIds", "0");
        text = InsertFirstListItem(text, "modNames", NotRunningModName);
        File.WriteAllText(path, text);
    }

    private static string InsertFirstListItem(string xml, string listNode, string item)
    {
        var openTag = $"<{listNode}>";
        var index = xml.IndexOf(openTag, StringComparison.Ordinal);
        return index < 0
            ? throw new InvalidOperationException($"No <{listNode}> in the file's meta header")
            : xml.Insert(index + openTag.Length, $"<li>{item}</li>");
    }
}
