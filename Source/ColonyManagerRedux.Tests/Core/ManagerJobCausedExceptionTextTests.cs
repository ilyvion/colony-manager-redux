// ManagerJobCausedExceptionTextTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using DevTools.Testing;
using HarmonyModSettings = HarmonyMod.Settings;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ManagerJob.CausedExceptionText"/> renders the full exception text with the Harmony
/// mod's stack trace caching turned off, and leaves that setting as it found it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobCausedExceptionTextTests
{
    private const string StacktraceCacheReference = "[Ref ";

    [SuppressMessage(
        "Design",
        "CA1032",
        Justification = "Test double; never constructed by callers"
    )]
    [SuppressMessage("Design", "CA1064", Justification = "Test double; never thrown")]
    private sealed class ToStringThrowsException : Exception
    {
        public override string ToString() => throw new InvalidOperationException("ToString");
    }

    private static InvalidOperationException Thrown()
    {
        try
        {
            throw new InvalidOperationException("Job failed");
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    [Test]
    public static void TextHasNoStacktraceCacheReference()
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => HarmonyModSettings.noStacktraceCaching,
            v => HarmonyModSettings.noStacktraceCaching = v,
            false
        );
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.CausedException = Thrown();

        string? text = null;
        Expect.DoesNotThrow(() => text = job.CausedExceptionText, "Getting the text");

        Expect.IsTrue(
            text?.Contains("Job failed", StringComparison.Ordinal) == true,
            $"Text has the message: {text}"
        );
        Expect.IsFalse(
            text?.Contains(StacktraceCacheReference, StringComparison.Ordinal) == true,
            $"Text has no cache reference: {text}"
        );
        Expect.IsFalse(HarmonyModSettings.noStacktraceCaching, "Caching setting is restored");
    }

    [Test]
    public static void TooltipOnlySaysTheJobIsSuspendedWhenItIs()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();

        job.CausedException = Thrown();
        Expect.AreEqual(job.CausedExceptionText, job.CausedExceptionTooltip, "Not suspended");

        job.SuspendForError(Thrown());
        Expect.AreEqual(
            LanguageData.Job.CausedException(job.CausedExceptionText).Resolve(),
            job.CausedExceptionTooltip,
            "Suspended"
        );
    }

    [Test]
    public static void CachingSettingIsRestoredWhenToStringThrows()
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => HarmonyModSettings.noStacktraceCaching,
            v => HarmonyModSettings.noStacktraceCaching = v,
            false
        );
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.CausedException = new ToStringThrowsException();

        _ = Expect.Throws<InvalidOperationException>(
            () => _ = job.CausedExceptionText,
            "ToString's exception propagates"
        );

        Expect.IsFalse(HarmonyModSettings.noStacktraceCaching, "Caching setting is restored");
    }
}
