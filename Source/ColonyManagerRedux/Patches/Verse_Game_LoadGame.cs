// Verse_Game_LoadGame.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

[HarmonyPatch(typeof(Game), nameof(Game.LoadGame))]
internal static class Verse_Game_LoadGame
{
    internal static void Prefix() => CompManagerJobHistory.ResetRecordingState();
}
