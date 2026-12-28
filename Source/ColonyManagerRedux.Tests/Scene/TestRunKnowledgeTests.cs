// TestRunKnowledgeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// A test run leaves the learning helper's saved knowledge alone.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class TestRunKnowledgeTests
{
    private static string Path => GenFilePaths.ConceptKnowledgeFilePath;

    private static byte[]? ReadFile() => File.Exists(Path) ? File.ReadAllBytes(Path) : null;

    private static bool SameBytes(byte[]? a, byte[]? b) =>
        a == null || b == null ? a == b : a.SequenceEqual(b);

    [Test]
    public static void SavingKnowledgeDuringATestRunLeavesTheFileAlone()
    {
        var before = ReadFile();
        using var restorer = new StateRestorer();
        restorer.OnDispose(() =>
        {
            if (SameBytes(before, ReadFile()))
            {
                return;
            }
            if (before == null)
            {
                File.Delete(Path);
            }
            else
            {
                File.WriteAllBytes(Path, before);
            }
        });
        var knowledge = PlayerKnowledgeDatabase.data.knowledge;
        var lesson = ManagerConceptDefOf.CMR_JobSetup.defName;
        restorer.Set(() => knowledge[lesson], v => knowledge[lesson] = v, 0.123f);

        PlayerKnowledgeDatabase.Save();

        Expect.IsTrue(
            SameBytes(before, ReadFile()),
            "The knowledge file was written during a test run."
        );
    }

    /// <summary>
    /// Every loaded test assembly has its own copy of <see cref="TestRunKnowledge"/>, so this only
    /// tells one active copy from several in a test plan that loads an integration's tests.
    /// </summary>
    [Test]
    public static void OnlyOneCopyKeepsKnowledgeApart()
    {
        var save = AccessTools.Method(
            typeof(PlayerKnowledgeDatabase),
            nameof(PlayerKnowledgeDatabase.Save)
        )!;

        var guards = Harmony
            .GetPatchInfo(save)!
            .Prefixes.Count(patch =>
                patch.PatchMethod.DeclaringType?.Name == nameof(TestRunKnowledge)
            );

        Expect.AreEqual(1, guards);
    }
}
