// ScaledTargetFields.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// A target whose amount per unit and base amount <see cref="ScaledTargetFields"/> edits.
/// </summary>
internal interface IScaledTarget
{
    float TargetPerUnit { get; set; }
    int TargetBase { get; set; }
    TargetScaler Scaler { get; }
}

/// <summary>
/// Text fields for a scaled threshold target's amount per unit and base amount (see
/// <see cref="Trigger_Threshold.TargetModes.Scaled"/>). Keep one instance per place they're
/// drawn, since it holds what's being typed.
/// </summary>
/// <param name="controlNamePrefix">
/// Prefix for the fields' control names, unique to the place they're drawn.
/// </param>
public sealed class ScaledTargetFields(string controlNamePrefix)
{
    private readonly string _amountControlName = controlNamePrefix + "_ScaledAmount";
    private readonly string _baseControlName = controlNamePrefix + "_ScaledBase";
    private string _amountInput = "";
    private string _baseInput = "";

    /// <summary>
    /// Draws both fields side by side in <paramref name="rect"/>, each after its label. A field
    /// whose text isn't a valid amount turns red and leaves the trigger as it is.
    /// </summary>
    public void Draw(Rect rect, Trigger_Threshold trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        Draw(rect, (IScaledTarget)trigger);
    }

    private void Draw(Rect rect, IScaledTarget trigger)
    {
        var half = (rect.width - Margin) / 2f;
        var amountRect = new Rect(rect.x, rect.y, half, rect.height);
        var baseRect = new Rect(amountRect.xMax + Margin, rect.y, half, rect.height);
        SplitLabelAndField(
            amountRect,
            Math.Min(AmountLabelWidth(trigger), half / 2f),
            out var amountLabelRect,
            out var amountFieldRect
        );
        SplitLabelAndField(
            baseRect,
            Math.Min(LabelWidth(LanguageData.Threshold.Scaled.Base.Self), half / 2f),
            out var baseLabelRect,
            out var baseFieldRect
        );
        Draw(amountLabelRect, amountFieldRect, baseLabelRect, baseFieldRect, trigger);
    }

    /// <summary>
    /// Draws the amount field's label in the first <paramref name="amountLabelWidth"/> of
    /// <paramref name="rect"/>, so it lines up with other labels in a column of that width, and
    /// both fields with the base field's label between them in the rest.
    /// </summary>
    internal void Draw(Rect rect, IScaledTarget trigger, float amountLabelWidth)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        var baseLabelWidth = LabelWidth(LanguageData.Threshold.Scaled.Base.Self);
        var fieldWidth = (rect.width - amountLabelWidth - baseLabelWidth - (3 * Margin)) / 2f;
        var amountLabelRect = new Rect(rect.x, rect.y, amountLabelWidth, rect.height);
        var amountFieldRect = new Rect(
            amountLabelRect.xMax + Margin,
            rect.y,
            fieldWidth,
            rect.height
        );
        var baseLabelRect = new Rect(
            amountFieldRect.xMax + Margin,
            rect.y,
            baseLabelWidth,
            rect.height
        );
        var baseFieldRect = new Rect(baseLabelRect.xMax + Margin, rect.y, fieldWidth, rect.height);
        Draw(amountLabelRect, amountFieldRect, baseLabelRect, baseFieldRect, trigger);
    }

    // the amount field's label, which names the unit the trigger's scaler counts
    private static string AmountLabel(IScaledTarget trigger) =>
        LanguageData.Threshold.Scaled.Amount.Self(trigger.Scaler.UnitLabel);

    /// <summary>
    /// The width the amount field's label needs for <paramref name="trigger"/>'s scaler.
    /// </summary>
    internal static float AmountLabelWidth(IScaledTarget trigger) =>
        LabelWidth(AmountLabel(trigger));

    private static float LabelWidth(string label) => Mathf.Ceil(Text.CalcSize(label).x);

    private static void SplitLabelAndField(
        Rect rect,
        float labelWidth,
        out Rect labelRect,
        out Rect fieldRect
    )
    {
        labelRect = new Rect(rect.x, rect.y, labelWidth, rect.height);
        fieldRect = new Rect(
            labelRect.xMax + (Margin / 2f),
            rect.y,
            rect.width - labelWidth - (Margin / 2f),
            rect.height
        );
    }

    private void Draw(
        Rect amountLabelRect,
        Rect amountFieldRect,
        Rect baseLabelRect,
        Rect baseFieldRect,
        IScaledTarget trigger
    )
    {
        if (GUI.GetNameOfFocusedControl() != _amountControlName)
        {
            _amountInput = trigger.TargetPerUnit.ToString("0.##", CultureInfo.InvariantCulture);
        }
        if (GUI.GetNameOfFocusedControl() != _baseControlName)
        {
            _baseInput = trigger.TargetBase.ToString(CultureInfo.InvariantCulture);
        }

        var unit = trigger.Scaler.UnitLabel;
        var amountValid = TryParseAmount(_amountInput, out var amount);
        if (amountValid)
        {
            trigger.TargetPerUnit = amount;
        }
        _amountInput = DrawField(
            amountLabelRect,
            amountFieldRect,
            AmountLabel(trigger),
            LanguageData.Threshold.Scaled.Amount.Tip(unit),
            _amountInput,
            _amountControlName,
            amountValid
        );

        var baseValid = TryParseBase(_baseInput, out var baseCount);
        if (baseValid)
        {
            trigger.TargetBase = baseCount;
        }
        _baseInput = DrawField(
            baseLabelRect,
            baseFieldRect,
            LanguageData.Threshold.Scaled.Base.Self,
            LanguageData.Threshold.Scaled.Base.Tip(trigger.Scaler.UnitLabelPlural),
            _baseInput,
            _baseControlName,
            baseValid
        );
    }

    private static string DrawField(
        Rect labelRect,
        Rect fieldRect,
        string label,
        string tooltip,
        string input,
        string controlName,
        bool valid
    )
    {
        IlyvionWidgets.Label(labelRect, label, tooltip, TextAnchor.MiddleLeft);

        var oldColor = GUI.color;
        if (!valid)
        {
            GUI.color = new Color(1f, 0f, 0f);
        }
        var result = Widgets_TextField.TextField(fieldRect, input, controlName);
        GUI.color = oldColor;
        TooltipHandler.TipRegion(fieldRect, tooltip);
        return result;
    }

    /// <summary>
    /// Reads a non-negative amount per unit, with either a point or a comma before the decimals.
    /// </summary>
    internal static bool TryParseAmount(string input, out float amount) =>
        float.TryParse(
            input.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out amount
        ) && !float.IsInfinity(amount);

    /// <summary>
    /// Reads a non-negative whole base amount.
    /// </summary>
    internal static bool TryParseBase(string input, out int baseCount) =>
        int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out baseCount);
}
