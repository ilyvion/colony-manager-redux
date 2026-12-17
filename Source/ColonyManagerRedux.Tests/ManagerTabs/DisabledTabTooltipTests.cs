// DisabledTabTooltipTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DisabledTabTooltipTests
{
    [Test]
    public static void LabelAndReasonAreSeparatedByASpace() =>
        // The overview and logs tabs once glued the label to the reason ("Hunting(disabled: …)").
        Expect.AreEqual(
            "Hunting "
                + "ColonyManagerRedux.Common.TabDisabledBecause".Translate("no research").RawText,
            DisabledTabTooltip.Text("Hunting", "no research")
        );
}
