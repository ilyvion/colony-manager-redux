// DefaultTarget.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// The target a new <see cref="Trigger_Threshold"/> starts with: a fixed count, or an amount per
/// unit its <see cref="Scaler"/> counts plus a base amount (see
/// <see cref="Trigger_Threshold.TargetModes"/>). The shared one is
/// <see cref="Settings.DefaultTarget"/>; a job type can override it with
/// <see cref="ManagerDefaultSettings.TargetOverride"/>.
/// </summary>
public sealed class DefaultTarget : IExposable, IScaledTarget
{
    /// <summary>
    /// The fixed target count of a newly made default target.
    /// </summary>
    public const int InitialTargetCount = 500;

    private Trigger_Threshold.TargetModes targetMode;
    private int targetCount = InitialTargetCount;
    private float targetPerUnit = 1f;
    private int targetBase;
    private TargetScaler? scaler;

    /// <summary>
    /// Gets or sets how the target is set. Switching modes changes none of the other values.
    /// </summary>
    public Trigger_Threshold.TargetModes TargetMode
    {
        get => targetMode;
        set => targetMode = value;
    }

    /// <summary>
    /// Gets whether the target scales with what <see cref="Scaler"/> counts.
    /// </summary>
    public bool IsScaled => targetMode == Trigger_Threshold.TargetModes.Scaled;

    /// <summary>
    /// Gets or sets the target count in <see cref="Trigger_Threshold.TargetModes.Fixed"/> mode.
    /// Negative values are clamped to 0.
    /// </summary>
    public int TargetCount
    {
        get => targetCount;
        set => targetCount = Trigger_Threshold.ClampTargetCount(value);
    }

    /// <inheritdoc cref="Trigger_Threshold.TargetPerUnit"/>
    public float TargetPerUnit
    {
        get => targetPerUnit;
        set => targetPerUnit = Trigger_Threshold.ClampTargetPerUnit(value);
    }

    /// <inheritdoc cref="Trigger_Threshold.TargetBase"/>
    public int TargetBase
    {
        get => targetBase;
        set => targetBase = Trigger_Threshold.ClampTargetCount(value);
    }

    /// <summary>
    /// Gets or sets what a scaled target is multiplied by, with its own settings; colonists by
    /// default. Each new trigger gets its own <see cref="TargetScaler.Copy"/> of it.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown if the value is null.</exception>
    public TargetScaler Scaler
    {
        get => scaler ??= TargetScalerDefOf.CM_TargetScaler_Colonists.MakeScaler();
        set => scaler = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Scales the target with a new scaler of <paramref name="def"/>, unless it already does.
    /// </summary>
    public void ScaleWith(TargetScalerDef def)
    {
        ArgumentNullException.ThrowIfNull(def);
        if (Scaler.def != def)
        {
            Scaler = def.MakeScaler();
        }
        targetMode = Trigger_Threshold.TargetModes.Scaled;
    }

    /// <summary>
    /// Makes a default target with the same values and a copy of <see cref="Scaler"/>.
    /// </summary>
    public DefaultTarget Copy() =>
        new()
        {
            targetMode = targetMode,
            targetCount = targetCount,
            targetPerUnit = targetPerUnit,
            targetBase = targetBase,
            scaler = Scaler.Copy(),
        };

    // The manager of the map on screen, which scaler settings that list what's on a map use; null
    // outside a game.
    private static Manager? CurrentManager =>
        Current.ProgramState == ProgramState.Playing && Find.CurrentMap is { } map
            ? Manager.For(map)
            : null;

    /// <summary>
    /// Draws a menu to choose <see cref="TargetMode"/> and <see cref="Scaler"/>, then a slider for
    /// the fixed target or the amount and base fields, the scaler's own settings and, in a game,
    /// what the target comes to on the map on screen.
    /// </summary>
    /// <param name="pos">The position to draw at.</param>
    /// <param name="width">The width to draw in.</param>
    /// <param name="fields">The amount and base fields, kept by the caller.</param>
    /// <returns>The height drawn.</returns>
    public float Draw(Vector2 pos, float width, ScaledTargetFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var start = pos;
        var manager = CurrentManager;
        var inset = new Vector2(pos.x + Margin, pos.y);
        var insetWidth = width - (2 * Margin);
        var labelWidth = LabelWidth;

        DrawModeMenuRow(new Rect(inset.x, inset.y, insetWidth, ListEntryHeight), labelWidth);
        pos.y += ListEntryHeight;

        if (!IsScaled)
        {
            Settings.DrawIntSliderConfig(
                targetCount,
                v => TargetCount = v,
                DefaultMaxUpperThreshold,
                ref pos,
                width,
                SliderHeight,
                LanguageData.ManagerSettings.TargetCount(targetCount)
            );
            return pos.y - start.y;
        }

        inset.y = pos.y;
        fields.Draw(new Rect(inset.x, inset.y, insetWidth, ListEntryHeight), this, labelWidth);
        inset.y += ListEntryHeight;

        Scaler.DrawConfig(ref inset, insetWidth, ListEntryHeight, 0f, labelWidth, manager);

        if (manager != null)
        {
            var count = Scaler.Count(manager);
            var formulaRect = new Rect(inset.x, inset.y, insetWidth, ListEntryHeight);
            inset.y += ListEntryHeight;
            IlyvionWidgets.Label(
                formulaRect,
                Trigger_Threshold.FormatScaledFormula(
                    targetPerUnit,
                    Scaler.FormulaCountLabel(manager, count),
                    count,
                    targetBase
                ),
                TextAnchor.MiddleLeft
            );
            TooltipHandler.TipRegion(formulaRect, LanguageData.Threshold.Scaled.FormulaTip);
        }

        return inset.y - start.y;
    }

    // the width of the label column of the mode menu, the amount field and the scaler's rows
    private float LabelWidth =>
        Mathf.Ceil(
            Scaler
                .ConfigLabels.Select(label => Text.CalcSize(label).x)
                .Append(Text.CalcSize((string)LanguageData.Threshold.TargetMode.Self).x)
                .Append(ScaledTargetFields.AmountLabelWidth(this))
                .Max()
        );

    private void DrawModeMenuRow(Rect rect, float labelWidth)
    {
        var current = IsScaled
            ? (string)LanguageData.Threshold.TargetMode.Per(Scaler.def.label)
            : (string)LanguageData.Threshold.TargetMode.Fixed;
        var tooltip = IsScaled
            ? $"{LanguageData.Threshold.TargetMode.Tip}\n\n{Scaler.Description}"
            : (string)LanguageData.Threshold.TargetMode.Tip;
        if (
            !TargetScaler.DrawMenuRow(
                rect,
                labelWidth,
                LanguageData.Threshold.TargetMode.Self,
                current,
                tooltip
            )
        )
        {
            return;
        }

        List<FloatMenuOption> options =
        [
            new(
                LanguageData.Threshold.TargetMode.Fixed,
                () => targetMode = Trigger_Threshold.TargetModes.Fixed
            ),
        ];
        foreach (var def in TargetScalerDef.AllInOrder)
        {
            options.Add(
                new(LanguageData.Threshold.TargetMode.Per(def.label), () => ScaleWith(def))
            );
        }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    /// <inheritdoc/>
    public void ExposeData()
    {
        Scribe_Values.Look(ref targetMode, "targetMode");
        Scribe_Values.Look(ref targetCount, "count", InitialTargetCount);
        Scribe_Values.Look(ref targetPerUnit, "targetPerUnit", 1f);
        Scribe_Values.Look(ref targetBase, "targetBase");
        Scribe_Deep.Look(ref scaler, "targetScaler");

        if (Scribe.mode == LoadSaveMode.LoadingVars && scaler != null && scaler.def == null)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                "The target scaler of a default target is no longer loaded; "
                    + "scaling it with colonists instead."
            );
            scaler = null;
        }
    }
}
