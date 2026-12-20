// UiSmoke.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Opens windows in the live game and lets them draw a few frames, for smoke tests of IMGUI code.
/// A draw that throws fails the test: <see cref="Window"/> logs the exception as an error.
/// </summary>
internal static class UiSmoke
{
    /// <summary>Completed repaint passes a window must draw.</summary>
    public const int RepaintsToDraw = 3;

    private const int MaxFrames = 300;

    private static Window? _watched;
    private static int _repaints;

    private static void CountRepaint(Window __instance)
    {
        if (__instance == _watched && Event.current.type == EventType.Repaint)
        {
            _repaints++;
        }
    }

    /// <summary>
    /// Opens <paramref name="window"/> with <paramref name="open"/>, waits until it has drawn
    /// <see cref="RepaintsToDraw"/> repaint passes without throwing, and closes it again.
    /// </summary>
    public static IEnumerator DrawWindow(Window window, Action open, string what)
    {
        _watched = window;
        _repaints = 0;
        using var hook = new ScopedMethodHook(
            AccessTools.Method(window.GetType(), nameof(Window.DoWindowContents)),
            postfix: new HarmonyMethod(typeof(UiSmoke), nameof(CountRepaint))
        );
        try
        {
            open();
            for (var frame = 0; frame < MaxFrames && _repaints < RepaintsToDraw; frame++)
            {
                yield return null;
            }
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            _watched = null;
        }

        Expect.IsTrue(
            _repaints >= RepaintsToDraw,
            $"{what} drew {RepaintsToDraw} frames without throwing (it drew {_repaints})"
        );
    }

    /// <summary>
    /// Draws <paramref name="draw"/> as the contents of a plain window for a few frames.
    /// </summary>
    public static IEnumerator Draw(Action<Rect> draw, string what)
    {
        var window = new HostWindow(draw);
        return DrawWindow(window, () => Find.WindowStack.Add(window), what);
    }

    private sealed class HostWindow(Action<Rect> draw) : Window
    {
        public override Vector2 InitialSize => new(900f, 700f);

        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
