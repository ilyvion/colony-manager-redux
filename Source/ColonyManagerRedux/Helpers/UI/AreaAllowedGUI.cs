// AreaAllowedGUI.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using Verse.Sound;

namespace ColonyManagerRedux;

/// <summary>
/// Provides UI helpers for selecting and displaying allowed areas in the manager interface.
/// </summary>
[HotSwappable]
public static class AreaAllowedGUI
{
    /// <summary>
    /// Draws the allowed area selector UI and returns the selected area.
    /// </summary>
    /// <param name="rect">Reference to the rectangle in which to draw.</param>
    /// <param name="currentArea">The currently selected area.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    /// <returns>The newly selected area, or the current area if unchanged.</returns>
    public static Area? DoAllowedAreaSelectors(
        ref Rect rect,
        Area? currentArea,
        int countPerRow,
        Map map,
        float margin = 0
    ) => DoAllowedAreaSelectors(ref rect, currentArea, AreaPurpose.Any, countPerRow, map, margin);

    /// <summary>
    /// Draws the allowed area selector UI and returns the selected area.
    /// </summary>
    /// <param name="rect">Reference to the rectangle in which to draw.</param>
    /// <param name="currentArea">The currently selected area.</param>
    /// <param name="purpose">Who the area is for; see <see cref="AreaFilters"/>.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    /// <returns>The newly selected area, or the current area if unchanged.</returns>
    public static Area? DoAllowedAreaSelectors(
        ref Rect rect,
        Area? currentArea,
        AreaPurpose purpose,
        int countPerRow,
        Map map,
        float margin = 0
    )
    {
        var newArea = currentArea;
        DoAllowedAreaSelectors(ref rect, ref newArea, purpose, countPerRow, map, margin);
        return newArea;
    }

    // RimWorld.AreaAllowedGUI
    /// <summary>
    /// Draws the allowed area selector UI at the specified position and width.
    /// </summary>
    /// <param name="pos">Reference to the position to start drawing.</param>
    /// <param name="width">The width of the selector area.</param>
    /// <param name="area">Reference to the currently selected area.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    public static void DoAllowedAreaSelectors(
        ref Vector2 pos,
        float width,
        ref Area? area,
        int countPerRow,
        Map map,
        float margin = 0
    ) =>
        DoAllowedAreaSelectors(ref pos, width, ref area, AreaPurpose.Any, countPerRow, map, margin);

    /// <summary>
    /// Draws the allowed area selector UI at the specified position and width.
    /// </summary>
    /// <param name="pos">Reference to the position to start drawing.</param>
    /// <param name="width">The width of the selector area.</param>
    /// <param name="area">Reference to the currently selected area.</param>
    /// <param name="purpose">Who the area is for; see <see cref="AreaFilters"/>.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    public static void DoAllowedAreaSelectors(
        ref Vector2 pos,
        float width,
        ref Area? area,
        AreaPurpose purpose,
        int countPerRow,
        Map map,
        float margin = 0
    )
    {
        var rect = new Rect(pos.x, pos.y, width, Constants.ListEntryHeight);
        DoAllowedAreaSelectors(ref rect, ref area, purpose, countPerRow, map, margin);
        pos.y += rect.height;
    }

    /// <summary>
    /// Draws the allowed area selector UI in the specified rectangle.
    /// </summary>
    /// <param name="rect">Reference to the rectangle in which to draw.</param>
    /// <param name="allowedArea">Reference to the currently allowed area.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="lrMargin">Optional left/right margin for the selector area.</param>
    public static void DoAllowedAreaSelectors(
        ref Rect rect,
        ref Area? allowedArea,
        int countPerRow,
        Map map,
        float lrMargin = 0
    ) =>
        DoAllowedAreaSelectors(
            ref rect,
            ref allowedArea,
            AreaPurpose.Any,
            countPerRow,
            map,
            lrMargin
        );

    /// <summary>
    /// Draws the allowed area selector UI in the specified rectangle.
    /// </summary>
    /// <param name="rect">Reference to the rectangle in which to draw.</param>
    /// <param name="allowedArea">Reference to the currently allowed area.</param>
    /// <param name="purpose">Who the area is for; see <see cref="AreaFilters"/>.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="lrMargin">Optional left/right margin for the selector area.</param>
    public static void DoAllowedAreaSelectors(
        ref Rect rect,
        ref Area? allowedArea,
        AreaPurpose purpose,
        int countPerRow,
        Map map,
        float lrMargin = 0
    )
    {
        ArgumentNullException.ThrowIfNull(map);

        if (lrMargin > 0)
        {
            rect.xMin += lrMargin;
            rect.width -= lrMargin * 2;
        }

        var selected = allowedArea;
        var assignableAreas = AreaFilters.AssignableAreas(map, purpose, a => a == selected);
        var areaCount = 1 + assignableAreas.Count;

        var (areaRows, perRow) = ComputeAreaGrid(areaCount, countPerRow);
        countPerRow = perRow;
        rect.height += (areaRows - 1) * Constants.ListEntryHeight;
        var widthPerArea = rect.width / countPerRow;

        Text.WordWrap = false;
        Text.Font = GameFont.Tiny;
        var nullAreaRect = new Rect(rect.x, rect.y, widthPerArea, rect.height / areaRows);
        DoAreaSelector(nullAreaRect, ref allowedArea, null);
        var areaIndex = 1;
        foreach (var area in assignableAreas)
        {
            var xOffset = areaIndex % countPerRow * widthPerArea;
            var yOffset = areaIndex / countPerRow * Constants.ListEntryHeight;
            var areaRect = new Rect(
                rect.x + xOffset,
                rect.y + yOffset,
                widthPerArea,
                rect.height / areaRows
            );
            DoAreaSelector(areaRect, ref allowedArea, area);
            areaIndex++;
        }

        Text.WordWrap = true;
        Text.Font = GameFont.Small;
    }

    /// <summary>
    /// Draws the allowed area selector UI followed by an "invert area" toggle below it.
    /// </summary>
    /// <param name="pos">Reference to the position to start drawing.</param>
    /// <param name="width">The width of the selector area.</param>
    /// <param name="area">Reference to the currently selected area.</param>
    /// <param name="invert">Reference to whether the area should be inverted.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    /// <returns>The total height drawn.</returns>
    public static float DoAllowedAreaSelectorsWithInvert(
        ref Vector2 pos,
        float width,
        ref Area? area,
        ref bool invert,
        int countPerRow,
        Map map,
        float margin = 0
    ) =>
        DoAllowedAreaSelectorsWithInvert(
            ref pos,
            width,
            ref area,
            ref invert,
            AreaPurpose.Any,
            countPerRow,
            map,
            margin
        );

    /// <summary>
    /// Draws the allowed area selector UI followed by an "invert area" toggle below it.
    /// </summary>
    /// <param name="pos">Reference to the position to start drawing.</param>
    /// <param name="width">The width of the selector area.</param>
    /// <param name="area">Reference to the currently selected area.</param>
    /// <param name="invert">Reference to whether the area should be inverted.</param>
    /// <param name="purpose">Who the area is for; see <see cref="AreaFilters"/>.</param>
    /// <param name="countPerRow">Number of areas per row.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="margin">Optional margin for the selector area.</param>
    /// <returns>The total height drawn.</returns>
    public static float DoAllowedAreaSelectorsWithInvert(
        ref Vector2 pos,
        float width,
        ref Area? area,
        ref bool invert,
        AreaPurpose purpose,
        int countPerRow,
        Map map,
        float margin = 0
    )
    {
        var start = pos;
        DoAllowedAreaSelectors(ref pos, width, ref area, purpose, countPerRow, map, margin);
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.InvertArea.Self,
            LanguageData.InvertArea.Tip,
            ref invert
        );
        return pos.y - start.y;
    }

    /// <summary>
    /// Draws the multi-select allowed area selector UI.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw.</param>
    /// <param name="allowedAreas">Reference to the set of allowed areas.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="lrMargin">Optional left/right margin for the selector area.</param>
    public static void DoAllowedAreaSelectorsMC(
        Rect rect,
        ref HashSet<Area> allowedAreas,
        Map map,
        float lrMargin = 0
    ) => DoAllowedAreaSelectorsMC(rect, ref allowedAreas, AreaPurpose.Any, map, lrMargin);

    /// <summary>
    /// Draws the multi-select allowed area selector UI.
    /// </summary>
    /// <param name="rect">The rectangle in which to draw.</param>
    /// <param name="allowedAreas">Reference to the set of allowed areas.</param>
    /// <param name="purpose">Who the areas are for; see <see cref="AreaFilters"/>.</param>
    /// <param name="map">The map containing the areas.</param>
    /// <param name="lrMargin">Optional left/right margin for the selector area.</param>
    public static void DoAllowedAreaSelectorsMC(
        Rect rect,
        ref HashSet<Area> allowedAreas,
        AreaPurpose purpose,
        Map map,
        float lrMargin = 0
    )
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(allowedAreas);

        if (lrMargin > 0)
        {
            rect.xMin += lrMargin;
            rect.width -= lrMargin * 2;
        }

        var selected = allowedAreas;
        var assignableAreas = AreaFilters.AssignableAreas(map, purpose, selected.Contains);
        var areaCount = assignableAreas.Count;
        if (areaCount == 0)
        {
            return;
        }

        var widthPerArea = rect.width / areaCount;
        Text.WordWrap = false;
        Text.Font = GameFont.Tiny;
        var areaIndex = 0;
        foreach (var area in assignableAreas)
        {
            var xOffset = areaIndex * widthPerArea;
            var areaRect = new Rect(rect.x + xOffset, rect.y, widthPerArea, rect.height);
            var status = allowedAreas.Contains(area);
            var newStatus = DoAreaSelector(areaRect, area, status);
            ApplyToggle(allowedAreas, area, status, newStatus);
            areaIndex++;
        }

        Text.WordWrap = true;
        Text.Font = GameFont.Small;
    }

    /// <summary>
    /// The row count and per-row count for laying out <paramref name="areaCountIncludingNone"/>
    /// cells. The per-row count is clamped to between 1 and the cell count.
    /// </summary>
    internal static (int rows, int perRow) ComputeAreaGrid(
        int areaCountIncludingNone,
        int requestedPerRow
    )
    {
        var perRow = Math.Max(1, Math.Min(requestedPerRow, areaCountIncludingNone));
        var rows = Mathf.CeilToInt((float)areaCountIncludingNone / perRow);
        return (rows, perRow);
    }

    /// <summary>
    /// Adds <paramref name="item"/> to <paramref name="set"/> when it went from off to on, removes
    /// it when it went from on to off, and leaves the set alone otherwise.
    /// </summary>
    internal static void ApplyToggle<T>(HashSet<T> set, T item, bool wasOn, bool nowOn)
    {
        if (wasOn == nowOn)
        {
            return;
        }

        _ = nowOn ? set.Add(item) : set.Remove(item);
    }

    private static bool DoAreaSelector(Rect rect, Area area, bool status)
    {
        rect = rect.ContractedBy(1f);
        GUI.DrawTexture(rect, area == null ? BaseContent.GreyTex : area.ColorTexture);
        Text.Anchor = TextAnchor.MiddleLeft;
        var text = AreaUtility.AreaAllowedLabel_Area(area);
        var rect2 = rect;
        rect2.xMin += 3f;
        rect2.yMin += 2f;
        Widgets.Label(rect2, text);
        if (status)
        {
            Widgets.DrawBox(rect, 2);
        }

        if (Mouse.IsOver(rect))
        {
            area?.MarkForDraw();

            if (Widgets.ButtonInvisible(rect))
            {
                SoundDefOf.Designate_DragStandard_Changed.PlayOneShotOnCamera();
                return !status;
            }
        }

        TooltipHandler.TipRegion(rect, text);
        return status;
    }

    // RimWorld.AreaAllowedGUI
    private static void DoAreaSelector(Rect rect, ref Area? areaAllowed, Area? area)
    {
        rect = rect.ContractedBy(1f);
        GUI.DrawTexture(rect, area == null ? BaseContent.GreyTex : area.ColorTexture);
        Text.Anchor = TextAnchor.MiddleLeft;
        var text = AreaUtility.AreaAllowedLabel_Area(area);
        var rect2 = rect;
        rect2.xMin += 3f;
        rect2.yMin += 2f;
        Widgets.Label(rect2, text);
        if (areaAllowed == area)
        {
            Widgets.DrawBox(rect, 2);
        }

        if (Mouse.IsOver(rect))
        {
            area?.MarkForDraw();

            if (Input.GetMouseButton(0) && areaAllowed != area)
            {
                areaAllowed = area;
                SoundDefOf.Designate_DragStandard_Changed.PlayOneShotOnCamera();
            }
        }

        TooltipHandler.TipRegion(rect, text);
    }
}
