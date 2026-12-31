// TradingWorkTypePriorities.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;

namespace ColonyManagerRedux;

/// <summary>
/// Vanilla saves a pawn's work priorities as a list indexed by <see cref="WorkTypeDef"/> index, so
/// in a save written before the <c>ManagedTrading</c> work type existed, every work type after it
/// is one entry early. These helpers put a disabled <c>ManagedTrading</c> entry back in its place.
/// </summary>
internal static class TradingWorkTypePriorities
{
    /// <summary>
    /// The value saved with a pawn's work settings when its priorities have a
    /// <c>ManagedTrading</c> entry. Saves made with version 0.31.0 or earlier don't have it, whether
    /// or not they have the entry.
    /// </summary>
    private const string MarkerName = "ColonyManagerRedux_HasTradingWorkType";

    /// <summary>
    /// Marks the work settings being saved as having a <c>ManagedTrading</c> entry.
    /// </summary>
    internal static void SaveMarker()
    {
        var hasTradingWorkType = true;
        Scribe_Values.Look(ref hasTradingWorkType, MarkerName);
    }

    /// <summary>
    /// Whether the priorities in the saved work settings <paramref name="workSettings"/> were
    /// written before the <c>ManagedTrading</c> work type existed.
    /// </summary>
    internal static bool IsSavedWithoutTradingWorkType(XmlNode? workSettings)
    {
        // The count has to come from the XML: vanilla pads or trims the loaded list to the current
        // number of work types.
        var priorities = workSettings?["priorities"];
        return priorities?["vals"] is { } values
            && values.ChildNodes.Count == DefDatabase<WorkTypeDef>.DefCount - 1
            && workSettings![MarkerName] == null
            // Set by the Keyed Job Priorities mod, which saves priorities by def name.
            && !priorities.HasAttribute("IsKeyed")
            && !AnyWorkTypeFromModAddedSinceSave(ScribeMetaHeaderUtility.loadedModIdsList);
    }

    /// <summary>
    /// Whether a mod that isn't in <paramref name="savedModIds"/> has a work type, which then
    /// accounts for the save having fewer of them. False if the save's mods aren't known.
    /// </summary>
    private static bool AnyWorkTypeFromModAddedSinceSave(List<string>? savedModIds) =>
        savedModIds != null
        && DefDatabase<WorkTypeDef>.AllDefsListForReading.Any(workType =>
            workType.modContentPack is { } mod
            && !savedModIds.Any(id =>
                WithoutSteamPostfix(id)
                    .Equals(WithoutSteamPostfix(mod.PackageId), StringComparison.OrdinalIgnoreCase)
            )
        );

    // A mod's package id has the postfix only while a local copy of the mod is installed too.
    private static string WithoutSteamPostfix(string packageId) =>
        packageId.EndsWith(ModMetaData.SteamModPostfix, StringComparison.OrdinalIgnoreCase)
            ? packageId[..^ModMetaData.SteamModPostfix.Length]
            : packageId;

    /// <summary>
    /// Inserts a disabled <c>ManagedTrading</c> entry at its index in <paramref name="values"/>,
    /// moving every later entry up by one, and keeps the list one entry per work type.
    /// </summary>
    internal static void InsertTradingEntry(List<int> values)
    {
        values.Insert(ManagerWorkTypeDefOf.ManagedTrading.index, 0);
        var defCount = DefDatabase<WorkTypeDef>.DefCount;
        while (values.Count > defCount)
        {
            values.RemoveLast();
        }
        while (values.Count < defCount)
        {
            values.Add(0);
        }
    }

    /// <summary>
    /// Undoes the shift a save written before the <c>ManagedTrading</c> work type existed got when
    /// it was loaded without the load-time fix, for every pawn in <paramref name="pawns"/> that has
    /// work priorities. Returns how many pawns were changed.
    /// </summary>
    internal static int Repair(IEnumerable<Pawn> pawns) =>
        ChangePriorities(pawns, _ => true, InsertTradingEntry);

    /// <summary>
    /// Undoes the shift of a save that got a second <c>ManagedTrading</c> entry when it was loaded
    /// after a mod added one work type, for every pawn in <paramref name="pawns"/> that has work
    /// priorities. The second entry is disabled, so pawns that have <c>ManagedTrading</c> enabled
    /// are left alone. Returns how many pawns were changed.
    /// </summary>
    internal static int RepairSecondTradingEntry(IEnumerable<Pawn> pawns) =>
        ChangePriorities(
            pawns,
            values => values[ManagerWorkTypeDefOf.ManagedTrading.index] == 0,
            values =>
            {
                values.RemoveAt(ManagerWorkTypeDefOf.ManagedTrading.index);
                values.Add(0);
            }
        );

    private static int ChangePriorities(
        IEnumerable<Pawn> pawns,
        Predicate<List<int>> shouldChange,
        Action<List<int>> change
    )
    {
        var repaired = 0;
        foreach (var pawn in pawns)
        {
            var workSettings = pawn.workSettings;
            if (workSettings?.priorities == null || !shouldChange(workSettings.priorities.values))
            {
                continue;
            }

            change(workSettings.priorities.values);
            workSettings.Notify_DisabledWorkTypesChanged();
            workSettings.Notify_UseWorkPrioritiesChanged();
            repaired++;
        }
        return repaired;
    }

    /// <summary>All pawns in the current game that can have work priorities.</summary>
    internal static IEnumerable<Pawn> AllPawnsInGame =>
        PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead;
}
