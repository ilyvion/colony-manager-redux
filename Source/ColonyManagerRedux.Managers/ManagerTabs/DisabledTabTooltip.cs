// DisabledTabTooltip.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

internal static class DisabledTabTooltip
{
    /// <summary>The tooltip of a disabled tab's icon: its label and why it is disabled.</summary>
    internal static string Text(string tabLabel, string disabledReason) =>
        tabLabel + " " + "ColonyManagerRedux.Common.TabDisabledBecause".Translate(disabledReason);
}
