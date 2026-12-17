// Utilities_TargetList.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Draws the refresh and lock-to-map buttons shown above a manager tab's list of targets.
/// </summary>
internal static class Utilities_TargetList
{
    internal const string RefreshTargetsTipKey = LanguageData.Keys.Common.RefreshTargets.Tip;
    internal const string TargetsLockedToMapTipKey = LanguageData
        .Keys
        .Common
        .TargetsLockedToMap
        .Tip;
    internal const string TargetsUnlockedTipKey = LanguageData.Keys.Common.TargetsUnlocked.Tip;

    internal static string LockToMapTipKey(bool lockedToMap) =>
        lockedToMap ? TargetsLockedToMapTipKey : TargetsUnlockedTipKey;

    /// <summary>
    /// Gets the rect of the rightmost button in the header of a target list column whose content
    /// starts at <paramref name="position"/> and is <paramref name="width"/> wide.
    /// </summary>
    internal static Rect RefreshButtonRect(Vector2 position, float width) =>
        new(
            position.x + width - SmallIconSize - (2 * Margin),
            position.y + Margin,
            SmallIconSize,
            SmallIconSize
        );

    /// <summary>
    /// Gets the rect of the lock-to-map button, which sits to the left of the refresh button.
    /// </summary>
    internal static Rect LockToMapButtonRect(Vector2 position, float width)
    {
        var refreshRect = RefreshButtonRect(position, width);
        return new Rect(
            refreshRect.x - (SmallIconSize + 1) - (2 * Margin),
            refreshRect.y,
            SmallIconSize + 1,
            SmallIconSize
        );
    }

    /// <summary>
    /// Draws the refresh and lock-to-map buttons in the header of a target list column.
    /// </summary>
    /// <returns>Which of the two buttons was clicked.</returns>
    internal static (bool refresh, bool toggleLock) DrawHeaderButtons(
        Vector2 position,
        float width,
        bool lockedToMap
    ) =>
        (
            DrawRefreshTargetsButton(RefreshButtonRect(position, width)),
            DrawLockToMapButton(LockToMapButtonRect(position, width), lockedToMap)
        );

    /// <returns>True if the button was clicked.</returns>
    internal static bool DrawRefreshTargetsButton(Rect rect)
    {
        TooltipHandler.TipRegionByKey(rect, RefreshTargetsTipKey);
        return Widgets.ButtonImage(rect, Resources.Refresh, Color.grey);
    }

    /// <returns>True if the button was clicked.</returns>
    internal static bool DrawLockToMapButton(Rect rect, bool lockedToMap)
    {
        TooltipHandler.TipRegionByKey(rect, LockToMapTipKey(lockedToMap));
        return Widgets.ButtonImage(
            rect,
            lockedToMap ? Resources.PadlockClosed : Resources.PadlockOpen,
            Color.grey
        );
    }
}
