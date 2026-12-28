// NewGameHistoryResetTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Starting a new game or loading a save resets the static history recording state of
/// <see cref="CompManagerJobHistory"/>, whether or not the game has any manager jobs.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class NewGameHistoryResetTests
{
    private static void ExpectResetBy(Action prefix)
    {
        var wasRecording = CompManagerJobHistory._isRecordingHistory;
        var queued = CompManagerJobHistory._queuedToRecord;
        try
        {
            CompManagerJobHistory._isRecordingHistory = true;
            CompManagerJobHistory._queuedToRecord = 3;

            prefix();

            Expect.IsFalse(CompManagerJobHistory._isRecordingHistory, "recording flag");
            Expect.AreEqual(0, CompManagerJobHistory._queuedToRecord, "queued count");
        }
        finally
        {
            CompManagerJobHistory._isRecordingHistory = wasRecording;
            CompManagerJobHistory._queuedToRecord = queued;
        }
    }

    private static void ExpectPrefixInstalled(string gameMethod, Type patchClass)
    {
        var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(Game), gameMethod)!);
        Expect.IsTrue(
            info != null && info.Prefixes.Any(p => p.PatchMethod.DeclaringType == patchClass),
            $"{patchClass.Name} prefix installed on Game.{gameMethod}"
        );
    }

    [Test]
    public static void InitNewGameResetsTheRecordingState()
    {
        ExpectPrefixInstalled(nameof(Game.InitNewGame), typeof(Verse_Game_InitNewGame));
        ExpectResetBy(Verse_Game_InitNewGame.Prefix);
    }

    [Test]
    public static void LoadGameResetsTheRecordingState()
    {
        ExpectPrefixInstalled(nameof(Game.LoadGame), typeof(Verse_Game_LoadGame));
        ExpectResetBy(Verse_Game_LoadGame.Prefix);
    }
}
