// Verse_GameDataSaveLoader_SaveGame.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Cancels paused runs whose job has been edited before the game is saved. Finding out whether a job
/// has been edited uses Scribe, so it can't be done during the save, and the settings from before the
/// edit aren't saved.
/// </summary>
[HarmonyPatch(typeof(GameDataSaveLoader), nameof(GameDataSaveLoader.SaveGame))]
internal static class Verse_GameDataSaveLoader_SaveGame
{
    internal static void Prefix()
    {
        foreach (var map in Find.Maps)
        {
            map.GetComponent<Manager>()?.JobTracker.CancelEditedRun();
        }
    }
}
