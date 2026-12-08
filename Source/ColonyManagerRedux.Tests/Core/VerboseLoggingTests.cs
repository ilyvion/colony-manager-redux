// VerboseLoggingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ColonyManagerReduxMod"/>'s verbose logging follows RimWorld's own verbose logging
/// toggle (<see cref="Prefs.LogVerbose"/>).
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class VerboseLoggingTests
{
    private static void WithLogVerbose(bool logVerbose, Action action)
    {
        var original = Prefs.LogVerbose;
        try
        {
            Prefs.LogVerbose = logVerbose;
            action();
        }
        finally
        {
            Prefs.LogVerbose = original;
        }
    }

    private static bool LogContains(string marker) =>
        Log.Messages.Any(m => m.text.Contains(marker, StringComparison.Ordinal));

    private static string NewMarker() => $"VerboseLoggingTests-{Guid.NewGuid():N}";

    [Test]
    public static void StringMessageIsLoggedWhenVanillaVerboseLoggingIsOn()
    {
        var marker = NewMarker();

        WithLogVerbose(true, () => ColonyManagerReduxMod.Instance.LogVerboseMessage(marker));

        Expect.IsTrue(LogContains(marker));
    }

    [Test]
    public static void StringMessageIsNotLoggedWhenVanillaVerboseLoggingIsOff()
    {
        var marker = NewMarker();

        WithLogVerbose(false, () => ColonyManagerReduxMod.Instance.LogVerboseMessage(marker));

        Expect.IsFalse(LogContains(marker));
    }

    [Test]
    public static void ProducedMessageIsLoggedWhenVanillaVerboseLoggingIsOn()
    {
        var marker = NewMarker();
        var produced = false;

        WithLogVerbose(
            true,
            () =>
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                {
                    produced = true;
                    return marker;
                })
        );

        Expect.IsTrue(produced);
        Expect.IsTrue(LogContains(marker));
    }

    [Test]
    public static void MessageIsNotProducedWhenVanillaVerboseLoggingIsOff()
    {
        var produced = false;

        WithLogVerbose(
            false,
            () =>
                ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                {
                    produced = true;
                    return NewMarker();
                })
        );

        Expect.IsFalse(produced);
    }
}
