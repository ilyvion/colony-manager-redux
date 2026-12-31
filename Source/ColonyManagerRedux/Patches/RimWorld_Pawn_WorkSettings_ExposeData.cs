// RimWorld_Pawn_WorkSettings_ExposeData.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

[HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.ExposeData))]
internal static class RimWorld_Pawn_WorkSettings_ExposeData
{
    internal static void Prefix(out bool __state) =>
        __state =
            Scribe.mode == LoadSaveMode.LoadingVars
            && TradingWorkTypePriorities.IsSavedWithoutTradingWorkType(Scribe.loader.curXmlParent);

    internal static void Postfix(Pawn_WorkSettings __instance, bool __state)
    {
        if (__instance.priorities == null)
        {
            return;
        }

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            TradingWorkTypePriorities.SaveMarker();
        }
        else if (__state)
        {
            TradingWorkTypePriorities.InsertTradingEntry(__instance.priorities.values);
        }
    }
}
