// UtilitiesToggleLabelRectTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UtilitiesToggleLabelRectTests
{
    private static readonly Rect Row = new(100f, 50f, 300f, ListEntryHeight);

    [Test]
    public static void LabelEndsLeftOfTheCheckbox()
    {
        var labelRect = Utilities.ToggleLabelRect(
            Row,
            SmallIconSize,
            Margin,
            false,
            float.PositiveInfinity
        );

        var checkboxXMin = Row.xMax - SmallIconSize - Margin;
        Expect.AreEqual(checkboxXMin - (Margin / 2f), labelRect.xMax);
        Expect.AreEqual(Row.xMin, labelRect.xMin);
        Expect.AreEqual(Row.yMin, labelRect.yMin);
        Expect.AreEqual(Row.height, labelRect.height);
    }

    [Test]
    public static void LabelEndsLeftOfTheExpensiveIcon()
    {
        var labelRect = Utilities.ToggleLabelRect(
            Row,
            SmallIconSize,
            Margin,
            true,
            float.PositiveInfinity
        );

        var expensiveXMin = Row.xMax - (2 * (SmallIconSize + Margin));
        Expect.AreEqual(expensiveXMin - (Margin / 2f), labelRect.xMax);
    }

    // DrawToggleDefList passes the leftmost extra icon's x (e.g. the Hunting tab's claw,
    // venerated and no-target-resource icons), so long labels don't run under those icons.
    [Test]
    public static void LabelEndsLeftOfTheGivenLabelXMax()
    {
        var extraIconsXMin = Row.xMax - 80f;

        var labelRect = Utilities.ToggleLabelRect(
            Row,
            SmallIconSize,
            Margin,
            false,
            extraIconsXMin
        );

        Expect.AreEqual(extraIconsXMin - (Margin / 2f), labelRect.xMax);
    }

    [Test]
    public static void ALabelXMaxRightOfTheCheckboxDoesNotWidenTheLabel()
    {
        var labelRect = Utilities.ToggleLabelRect(Row, SmallIconSize, Margin, false, Row.xMax);

        var checkboxXMin = Row.xMax - SmallIconSize - Margin;
        Expect.AreEqual(checkboxXMin - (Margin / 2f), labelRect.xMax);
    }
}
