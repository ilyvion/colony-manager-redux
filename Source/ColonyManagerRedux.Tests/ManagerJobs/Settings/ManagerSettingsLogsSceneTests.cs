// ManagerSettingsLogsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Draws the Logs settings and checks what a player can change there.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerSettingsLogsSceneTests
{
    private static readonly List<string> _tooltips = [];
    private static bool _drawing;
    private static bool _clickPending;

    private static void ClickOnce(ref bool __result)
    {
        if (_drawing && _clickPending)
        {
            _clickPending = false;
            __result = true;
        }
    }

    private static void RecordTooltip(TipSignal tip)
    {
        if (_drawing && tip.text != null)
        {
            _tooltips.Add(tip.text);
        }
    }

    // draws the settings, clicking their first toggle once
    private static IEnumerator DrawAndClickToggle(ManagerSettings_Logs settings)
    {
        using var clickHook = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible)),
            postfix: new HarmonyMethod(typeof(ManagerSettingsLogsSceneTests), nameof(ClickOnce))
        );
        _clickPending = true;
        yield return UiSmoke.Draw(
            rect =>
            {
                _drawing = true;
                try
                {
                    _ = settings.DrawLogSettings(rect.position, rect.width);
                }
                finally
                {
                    _drawing = false;
                }
            },
            "the Logs settings"
        );
        _clickPending = false;
    }

    [Test]
    public static IEnumerator ShowLogsWithNoWorkDoneCanBeTurnedOffAndOnAgain()
    {
        using var scene = new ManagerScene();
        var settings = new ManagerSettings_Logs { ShowLogsWithNoWorkDone = true };

        yield return DrawAndClickToggle(settings);
        Expect.IsFalse(settings.ShowLogsWithNoWorkDone, "a click turns the setting off");

        yield return DrawAndClickToggle(settings);
        Expect.IsTrue(settings.ShowLogsWithNoWorkDone, "another click turns it on again");
    }

    [Test]
    public static IEnumerator ShowLogsWithNoWorkDoneTooltipQuotesTheNoWorkMessage()
    {
        using var scene = new ManagerScene();
        var settings = new ManagerSettings_Logs();
        using var tooltipHook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(typeof(ManagerSettingsLogsSceneTests), nameof(RecordTooltip))
        );
        _tooltips.Clear();

        yield return DrawAndClickToggle(settings);

        string noWorkMessage = LanguageData.Logs.NoWorkDone;
        Expect.IsTrue(
            _tooltips.Any(t => t.Contains(noWorkMessage, StringComparison.Ordinal)),
            $"a tooltip quotes '{noWorkMessage}'"
        );
    }

    [Test]
    public static IEnumerator HeightDoesNotDependOnWhereTheSettingsAreDrawn()
    {
        using var scene = new ManagerScene();
        var settings = new ManagerSettings_Logs();
        var heightAtTop = 0f;
        var heightFurtherDown = 0f;

        yield return UiSmoke.Draw(
            rect =>
            {
                heightAtTop = settings.DrawLogSettings(Vector2.zero, rect.width);
                heightFurtherDown = settings.DrawLogSettings(new Vector2(0f, 200f), rect.width);
            },
            "the Logs settings at two positions"
        );

        Expect.AreEqual(heightAtTop, heightFurtherDown);
    }
}
