// MissingDefEntriesExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Saves and loads def collections in the mod settings with <see cref="MissingDefEntries"/>,
/// logging the entries that are kept for defs that aren't loaded as a verbose message.
/// </summary>
internal static class MissingDefEntriesExtensions
{
    public static void LookSettings<T>(
        this MissingDefEntries entries,
        ref HashSet<T> defs,
        string label
    )
        where T : Def => entries.Look(ref defs, label, missing => LogKept(label, missing));

    public static void LookSettings<TDef, TValue>(
        this MissingDefEntries entries,
        ref Dictionary<TDef, TValue> values,
        string label,
        LookMode valueLookMode
    )
        where TDef : Def =>
        entries.Look(ref values, label, valueLookMode, missing => LogKept(label, missing));

    private static void LogKept(string label, IReadOnlyList<string> missing) =>
        ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
            $"Keeping the {label} settings of defs that aren't loaded for when they are: "
            + string.Join(", ", missing)
        );
}
