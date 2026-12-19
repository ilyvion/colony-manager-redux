// DebugLoggingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ColonyManagerReduxMod"/>'s debug logging marks its messages with a <c>[Debug]</c>
/// prefix and only builds them in dev mode.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class DebugLoggingTests
{
    private static string NewMarker() => $"DebugLoggingTests-{Guid.NewGuid():N}";

    private static bool HasDebugMessage(List<string> log, string marker) =>
        log.Any(m => m.EndsWith($"[Debug] {marker}", StringComparison.Ordinal));

    [Test]
    public static void StringMessageIsLoggedWithDebugPrefixInDevMode()
    {
        var marker = NewMarker();

        var log = LogCapture.Run(
            false,
            true,
            () => ColonyManagerReduxMod.Instance.LogDebug(marker)
        );

        Expect.IsTrue(HasDebugMessage(log, marker));
    }

    [Test]
    public static void ProducedMessageIsLoggedWithDebugPrefixInDevMode()
    {
        var marker = NewMarker();

        var log = LogCapture.Run(
            false,
            true,
            () => ColonyManagerReduxMod.Instance.LogDebug(() => marker)
        );

        Expect.IsTrue(HasDebugMessage(log, marker));
    }

    [Test]
    public static void MessageIsNotProducedOutsideDevMode()
    {
        var produced = false;

        var log = LogCapture.Run(
            false,
            false,
            () =>
                ColonyManagerReduxMod.Instance.LogDebug(() =>
                {
                    produced = true;
                    return NewMarker();
                })
        );

        Expect.IsFalse(produced);
        Expect.IsFalse(log.Any(m => m.Contains("DebugLoggingTests-", StringComparison.Ordinal)));
    }
}
