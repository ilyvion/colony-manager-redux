// Window_TriggerThresholdDetails.cs
// Copyright Karel Kroeze, 2017-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ColonyManagerRedux;

/// <summary>
/// A window for configuring the details of a threshold trigger, including filter, stockpile, and operator.
/// </summary>
[HotSwappable]
public class WindowTriggerThresholdDetails(Trigger_Threshold trigger) : Window
{
    private const string TargetCountControlName = "WindowTriggerThresholdDetails_TargetCount";
    private const float ContentPadding = 6f;

    private string _input = "";
    private float? _width;
    private readonly Trigger_Threshold _trigger = trigger;

    private readonly ThingFilterUI.UIState _uIState = new();

    private readonly ScaledTargetFields _scaledFields = new("WindowTriggerThresholdDetails");

    // the target mode and scaler the width was worked out for
    private (bool Scaled, TargetScaler Scaler)? _widthFor;

    // the window grows by the rows a scaled target adds, so the filter list keeps its size, and
    // widens if a choice of the target's menus wouldn't fit its button
    /// <inheritdoc/>
    public override Vector2 InitialSize =>
        new(
            Width,
            500f
                + (
                    _trigger.HasThreshold
                        ? (_trigger.TargetModeConfigRows - 1) * (Margin + Constants.ListEntryHeight)
                        : 0f
                )
        );

    private float Width
    {
        get
        {
            var widthFor = (_trigger.IsScaled, _trigger.Scaler);
            if (_width == null || _widthFor != widthFor)
            {
                _widthFor = widthFor;
                _width = Mathf.Max(
                    300f,
                    _trigger.TargetModeConfigMinWidth + (2 * ContentPadding) + (2 * Margin)
                );
            }
            return _width.Value;
        }
    }

    /// <inheritdoc/>
    public override void DoWindowContents(Rect inRect)
    {
        var size = InitialSize;
        if (
            !Mathf.Approximately(windowRect.width, size.x)
            || !Mathf.Approximately(windowRect.height, size.y)
        )
        {
            windowRect.size = size;
            windowRect.x = Mathf.Clamp(windowRect.x, 0f, Math.Max(0f, UI.screenWidth - size.x));
            windowRect.y = Mathf.Clamp(windowRect.y, 0f, Math.Max(0f, UI.screenHeight - size.y));
        }

        var zoneRectHeight = StockpileGUI.SelectorsHeight(_trigger.Job.Manager.map);
        var drawScaledTarget = _trigger.HasThreshold && _trigger.IsScaled;
        var targetModeRows = _trigger.HasThreshold ? _trigger.TargetModeConfigRows : 0;

        // set up rects
        var filterRect = new Rect(inRect.ContractedBy(ContentPadding));
        filterRect.height -= (2 * Margin) + zoneRectHeight + Constants.ListEntryHeight;
        filterRect.height -= targetModeRows * (Margin + Constants.ListEntryHeight);
        var zoneRect = new Rect(
            filterRect.xMin,
            filterRect.yMax + Margin,
            filterRect.width,
            zoneRectHeight
        );
        var buttonRect = new Rect(
            filterRect.xMin,
            zoneRect.yMax + Margin,
            _trigger.HasThreshold ? (filterRect.width - Margin) / 2f : filterRect.width,
            Constants.ListEntryHeight
        );

        // draw thingfilter
        ThingFilterUI.DoThingFilterConfigWindow(
            filterRect,
            _uIState,
            _trigger.ThresholdFilter,
            _trigger.ParentFilter
        );
        if (Event.current.type == EventType.Layout)
        {
            // For whatever reason, Rimworld adds a 90 pixel margin to the bottom of the filter
            // list in ThingFilterUI.DoThingFilterConfigWindow.
            // We don't want that, so let's remove it again.
            ThingFilterUI.viewHeight -= 90f;
        }

        // draw zone selector
        var stockpile = _trigger.Stockpile;
        _ = StockpileGUI.DoStockpileSelectors(
            zoneRect.position,
            zoneRect.width,
            ref stockpile,
            _trigger.Job.Manager
        );
        _trigger.Stockpile = stockpile;

        // draw operator button
        if (Widgets.ButtonText(buttonRect, _trigger.OpString))
        {
            var list = new List<FloatMenuOption>();
            if (_trigger.SupportsOp(Trigger_Threshold.Ops.LowerThan))
            {
                list.Add(
                    new(
                        LanguageData.Threshold.LowerThan.Self,
                        () => _trigger.Op = Trigger_Threshold.Ops.LowerThan
                    )
                );
            }
            if (_trigger.SupportsOp(Trigger_Threshold.Ops.Equals))
            {
                list.Add(
                    new(
                        LanguageData.Threshold.EqualTo.Self,
                        () => _trigger.Op = Trigger_Threshold.Ops.Equals
                    )
                );
            }
            if (_trigger.SupportsOp(Trigger_Threshold.Ops.NotEquals))
            {
                list.Add(
                    new(
                        LanguageData.Threshold.NotEqualTo.Self,
                        () => _trigger.Op = Trigger_Threshold.Ops.NotEquals
                    )
                );
            }
            if (_trigger.SupportsOp(Trigger_Threshold.Ops.HigherThan))
            {
                list.Add(
                    new(
                        LanguageData.Threshold.GreaterThan.Self,
                        () => _trigger.Op = Trigger_Threshold.Ops.HigherThan
                    )
                );
            }
            if (_trigger.SupportsOp(Trigger_Threshold.Ops.NoThreshold))
            {
                list.Add(
                    new(
                        LanguageData.Threshold.NoThreshold.Self,
                        () => _trigger.Op = Trigger_Threshold.Ops.NoThreshold
                    )
                );
            }
            Find.WindowStack.Add(new FloatMenu(list));
        }
        string? opTooltip = null;
        opTooltip = _trigger.Op switch
        {
            Trigger_Threshold.Ops.LowerThan => (string)
                LanguageData.Threshold.LowerThan.Tip(_trigger.TargetCount),
            Trigger_Threshold.Ops.Equals => (string)
                LanguageData.Threshold.EqualTo.Tip(_trigger.TargetCount),
            Trigger_Threshold.Ops.NotEquals => (string)
                LanguageData.Threshold.NotEqualTo.Tip(_trigger.TargetCount),
            Trigger_Threshold.Ops.HigherThan => (string)
                LanguageData.Threshold.GreaterThan.Tip(_trigger.TargetCount),
            Trigger_Threshold.Ops.NoThreshold => (string)LanguageData.Threshold.NoThreshold.Tip,
            _ => "Unknown operator",
        };
        TooltipHandler.TipRegion(buttonRect, opTooltip);

        if (drawScaledTarget)
        {
            // the target count is computed, so its field shows the result without editing it
            var targetRect = buttonRect;
            targetRect.x = buttonRect.xMax + Margin;
            IlyvionWidgets.Label(
                targetRect,
                _trigger.TargetCount.ToString(CultureInfo.InvariantCulture),
                _trigger.ScaledFormula,
                TextAnchor.MiddleCenter
            );
        }
        else if (_trigger.HasThreshold)
        {
            // move operator button canvas for count input
            var countRect = buttonRect;
            countRect.x = buttonRect.xMax + Margin;
            DrawTargetCountInput(countRect, opTooltip);
        }

        if (_trigger.HasThreshold)
        {
            var pos = new Vector2(filterRect.xMin, buttonRect.yMax + Margin);
            _trigger.DrawTargetModeConfig(
                ref pos,
                filterRect.width,
                Constants.ListEntryHeight,
                Margin,
                _scaledFields
            );
        }

        // close on enter
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
        {
            Event.current.Use();
            _ = Find.WindowStack.TryRemove(this);
        }
    }

    private void DrawTargetCountInput(Rect rect, string tooltip)
    {
        // if the field isn't being edited, re-sync it from the trigger so it picks up
        // changes made elsewhere (e.g. the slider drawn on the main tab) instead of
        // silently overwriting them with a stale cached value below
        if (GUI.GetNameOfFocusedControl() != TargetCountControlName)
        {
            _input = _trigger.TargetCount.ToString(CultureInfo.InvariantCulture);
        }

        // if current input is invalid color the element red
        var oldColor = GUI.color;
        if (int.TryParse(_input, out var value))
        {
            _trigger.TargetCount = value;
            if (_trigger.TargetCount > _trigger.MaxUpperThreshold)
            {
                _trigger.MaxUpperThreshold = _trigger.TargetCount;
            }
        }
        else
        {
            GUI.color = new Color(1f, 0f, 0f);
        }

        // draw the input field
        _input = Widgets_TextField.TextField(rect, _input, TargetCountControlName);
        TooltipHandler.TipRegion(rect, tooltip);
        GUI.color = oldColor;
    }

    /// <inheritdoc/>
    public override void PreOpen()
    {
        base.PreOpen();
        _input = _trigger.TargetCount.ToString(CultureInfo.InvariantCulture);
        ManagerLessons.Notify_ThresholdDetailsOpened();
    }
}
