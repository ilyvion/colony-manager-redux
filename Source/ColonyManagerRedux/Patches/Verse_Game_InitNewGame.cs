// Verse_Game_InitNewGame.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

[HarmonyPatch(typeof(Game), nameof(Game.InitNewGame))]
internal static class Verse_Game_InitNewGame
{
    internal static void Prefix() => CompManagerJobHistory.ResetRecordingState();
}
