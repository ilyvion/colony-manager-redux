// Verse_Pawn_GetInspectString.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers.Patches;

/// <summary>
/// Says in the inspect pane that an animal is marked for trade, and what marked it.
/// </summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetInspectString))]
internal static class Verse_Pawn_GetInspectString
{
    private static void Postfix(Pawn __instance, ref string __result)
    {
        if (
            !__instance.RaceProps.Animal
            || !__instance.Spawned
            || __instance.Map.designationManager.DesignationOn(
                __instance,
                ManagerDesignationDefOf.CMR_TradeAnimal
            ) == null
        )
        {
            return;
        }

        string line = LanguageData.Livestock.MarkedForTrade;
        // The inspect pane logs an error for empty lines.
        __result = __result.NullOrEmpty() ? line : $"{__result}\n{line}";
    }
}
