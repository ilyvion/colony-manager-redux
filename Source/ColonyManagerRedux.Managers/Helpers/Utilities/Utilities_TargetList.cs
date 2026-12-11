// Utilities_TargetList.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

/// <summary>
/// Draws the refresh and lock-to-map buttons shown above a manager tab's list of targets.
/// </summary>
internal static class Utilities_TargetList
{
    internal const string RefreshTargetsTipKey = "ColonyManagerRedux.Common.RefreshTargets.Tip";
    internal const string TargetsLockedToMapTipKey =
        "ColonyManagerRedux.Common.TargetsLockedToMap.Tip";
    internal const string TargetsUnlockedTipKey = "ColonyManagerRedux.Common.TargetsUnlocked.Tip";

    internal static string LockToMapTipKey(bool lockedToMap) =>
        lockedToMap ? TargetsLockedToMapTipKey : TargetsUnlockedTipKey;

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
