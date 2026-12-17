// TradingWorkTypePriorities.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Vanilla saves a pawn's work priorities as a list indexed by <see cref="WorkTypeDef"/> index, so
/// in a save written before the <c>ManagedTrading</c> work type existed, every work type after it
/// is one entry early. These helpers put a disabled <c>ManagedTrading</c> entry back in its place.
/// </summary>
internal static class TradingWorkTypePriorities
{
    /// <summary>
    /// Whether a saved priority list of <paramref name="savedCount"/> entries was written before
    /// the <c>ManagedTrading</c> work type existed.
    /// </summary>
    internal static bool IsSavedWithoutTradingWorkType(int savedCount) =>
        savedCount == DefDatabase<WorkTypeDef>.DefCount - 1;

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
    internal static int Repair(IEnumerable<Pawn> pawns)
    {
        var repaired = 0;
        foreach (var pawn in pawns)
        {
            var workSettings = pawn.workSettings;
            if (workSettings?.priorities == null)
            {
                continue;
            }

            InsertTradingEntry(workSettings.priorities.values);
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
