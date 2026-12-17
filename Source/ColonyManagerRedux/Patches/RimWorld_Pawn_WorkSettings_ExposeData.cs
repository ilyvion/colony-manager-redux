// RimWorld_Pawn_WorkSettings_ExposeData.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

[HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.ExposeData))]
internal static class RimWorld_Pawn_WorkSettings_ExposeData
{
    // The count has to come from the XML: vanilla pads or trims the loaded list to the current
    // number of work types.
    internal static void Prefix(out int __state) =>
        __state =
            Scribe.mode == LoadSaveMode.LoadingVars
                ? Scribe.loader.curXmlParent?["priorities"]?["vals"]?.ChildNodes.Count ?? -1
                : -1;

    internal static void Postfix(Pawn_WorkSettings __instance, int __state)
    {
        if (
            __state >= 0
            && __instance.priorities != null
            && TradingWorkTypePriorities.IsSavedWithoutTradingWorkType(__state)
        )
        {
            TradingWorkTypePriorities.InsertTradingEntry(__instance.priorities.values);
        }
    }
}
