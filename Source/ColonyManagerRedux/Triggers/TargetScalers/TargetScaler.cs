// TargetScaler.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;

namespace ColonyManagerRedux;

/// <summary>
/// What a scaled threshold target (see <see cref="Trigger_Threshold.TargetModes.Scaled"/>) is
/// multiplied by: a count of something on the job's map, such as its colonists or beds. Registered
/// with a <see cref="TargetScalerDef"/>; each scaled trigger has its own instance, which holds the
/// player's choices for it (such as which animals count) and is saved with the trigger.
/// </summary>
public abstract class TargetScaler : IExposable
{
    /// <summary>
    /// How many ticks <see cref="Count"/> caches its count by default.
    /// </summary>
    public const int UpdateInterval = GenTicks.TicksPerRealSecond;

    /// <summary>
    /// The def this scaler was made from.
    /// </summary>
#pragma warning disable CA1051 // Visible instance fields: def fields are the RimWorld convention.
    public TargetScalerDef def = null!;
#pragma warning restore CA1051

    private CachedValue<int>? _count;
    private Manager? _countedManager;

    /// <summary>
    /// Gets the count on <paramref name="manager"/>'s map that the target is multiplied by,
    /// cached for <see cref="UpdateInterval"/> ticks, since counting usually walks a list of
    /// things on the map. Override it to cache the count some other way.
    /// </summary>
    public virtual int Count(Manager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if (_count == null || _countedManager != manager)
        {
            _countedManager = manager;
            _count = new(() => CountNow(manager), UpdateInterval);
        }
        return _count.Value;
    }

    /// <summary>
    /// Counts, without caching, what the target is multiplied by on
    /// <paramref name="manager"/>'s map.
    /// </summary>
    protected abstract int CountNow(Manager manager);

    /// <summary>
    /// Makes the next <see cref="Count"/> count again. Call it when a setting that changes the
    /// count changes.
    /// </summary>
    public virtual void Invalidate() => _count?.Invalidate();

    /// <summary>
    /// Gets the name of one counted unit, such as "colonist", for the amount's label ("Per
    /// colonist"). <see cref="Def.label"/> by default.
    /// </summary>
    public virtual string UnitLabel => def.label;

    /// <summary>
    /// Gets the name of several counted units, such as "colonists".
    /// <see cref="TargetScalerDef.PluralLabel"/> by default.
    /// </summary>
    public virtual string UnitLabelPlural => def.PluralLabel;

    /// <summary>
    /// Describes <paramref name="count"/> units briefly, such as "7 colonists", for a target's
    /// label.
    /// </summary>
    public virtual string CountLabel(Manager manager, int count) =>
        LanguageData.Threshold.Scaled.CountOf(count, count == 1 ? UnitLabel : UnitLabelPlural);

    /// <summary>
    /// Describes <paramref name="count"/> units in full, such as "10 (7 colonists, 3 prisoners)",
    /// for the target's calculation. <see cref="CountLabel"/> by default.
    /// </summary>
    public virtual string FormulaCountLabel(Manager manager, int count) =>
        CountLabel(manager, count);

    /// <summary>
    /// Gets a description of what is counted, for a tooltip. <see cref="Def.description"/> by
    /// default.
    /// </summary>
    public virtual string Description => def.description;

    /// <summary>
    /// Gets the number of rows <see cref="DrawConfig"/> draws for the scaler's own settings.
    /// </summary>
    public virtual int ConfigRows => 0;

    /// <summary>
    /// Gets the labels <see cref="DrawConfig"/> draws in its label column, so the column can be
    /// made wide enough for them.
    /// </summary>
    public virtual IEnumerable<string> ConfigLabels => [];

    /// <summary>
    /// Gets the choices of the menus <see cref="DrawConfig"/> draws, so their buttons can be made
    /// wide enough for them.
    /// </summary>
    /// <param name="manager">
    /// The manager of the trigger's job, or null for a <see cref="DefaultTarget"/> outside a game.
    /// </param>
    public virtual IEnumerable<string> ConfigMenuChoices(Manager? manager) => [];

    /// <summary>
    /// Draws <see cref="ConfigRows"/> rows of the scaler's own settings, such as which animals
    /// count, each <paramref name="entryHeight"/> high with <paramref name="rowGap"/> below it.
    /// Call <see cref="Invalidate"/> when a setting that changes the count changes.
    /// </summary>
    /// <param name="pos">The position to draw at, moved below what's drawn.</param>
    /// <param name="width">The width to draw in.</param>
    /// <param name="entryHeight">The height of each row.</param>
    /// <param name="rowGap">The space below each row.</param>
    /// <param name="labelWidth">
    /// The width of the label column of a row with a label and a control, such as
    /// <see cref="DrawMenuRow"/>'s.
    /// </param>
    /// <param name="manager">
    /// The manager of the trigger's job; for a <see cref="DefaultTarget"/>, that of the map on
    /// screen, or null outside a game.
    /// </param>
    public virtual void DrawConfig(
        ref Vector2 pos,
        float width,
        float entryHeight,
        float rowGap,
        float labelWidth,
        Manager? manager
    ) { }

    /// <summary>
    /// Draws a row with <paramref name="label"/> in its first <paramref name="labelWidth"/> and a
    /// button showing <paramref name="buttonText"/> in the rest.
    /// </summary>
    /// <returns>Whether the button was clicked.</returns>
    public static bool DrawMenuRow(
        Rect rect,
        float labelWidth,
        string label,
        string buttonText,
        string tooltip
    )
    {
        var labelRect = new Rect(rect.x, rect.y, labelWidth, rect.height);
        var buttonRect = new Rect(
            labelRect.xMax + Margin,
            rect.y,
            rect.width - labelWidth - Margin,
            rect.height
        );
        IlyvionWidgets.Label(labelRect, label, tooltip, TextAnchor.MiddleLeft);
        TooltipHandler.TipRegion(buttonRect, tooltip);
        return Widgets.ButtonText(buttonRect, buttonText);
    }

    /// <summary>
    /// Makes a scaler with the same def and settings, which counts on its own, for a new trigger
    /// that starts from a <see cref="DefaultTarget"/>. Copies every field as it is; override it to
    /// copy settings held in a mutable object, such as a list, and call this.
    /// </summary>
    public virtual TargetScaler Copy()
    {
        var copy = (TargetScaler)MemberwiseClone();
        copy._count = null;
        copy._countedManager = null;
        return copy;
    }

    /// <summary>
    /// Saves and loads the scaler's def. Overrides save their own settings too, and call this.
    /// </summary>
    public virtual void ExposeData() => Scribe_Defs.Look(ref def, "def");

    /// <summary>
    /// Saves and loads the scaler of a threshold or default target. While loading, a scaler whose
    /// class or def isn't loaded, such as one from a mod that is no longer active, becomes null
    /// with a warning.
    /// </summary>
    /// <param name="scaler">The scaler to save or load.</param>
    /// <param name="describeOwner">Names what the scaler belongs to, for the warning.</param>
    internal static void Look(ref TargetScaler? scaler, Func<string> describeOwner)
    {
        const string Label = "targetScaler";

        var isUnknown = false;
        if (
            Scribe.mode == LoadSaveMode.LoadingVars
            && Scribe.loader.curXmlParent?[Label] is { } node
            && (Settings.IsOfUnknownClass<TargetScaler>(node) || HasUnknownDef(node))
        )
        {
            _ = Scribe.loader.curXmlParent.RemoveChild(node);
            isUnknown = true;
        }

        Scribe_Deep.Look(ref scaler, Label);

        if (Scribe.mode != LoadSaveMode.LoadingVars)
        {
            return;
        }

        if (scaler is { def: null })
        {
            scaler = null;
            isUnknown = true;
        }
        if (isUnknown)
        {
            ColonyManagerReduxMod.Instance.LogWarning(
                $"The target scaler of {describeOwner()} is no longer loaded; "
                    + "scaling its target with colonists instead."
            );
        }
    }

    /// <summary>
    /// Gets whether <paramref name="node"/>, a saved scaler, names a def that isn't loaded.
    /// </summary>
    private static bool HasUnknownDef(XmlElement node) =>
        node["def"] is { } defNode
        && DefDatabase<TargetScalerDef>.GetNamedSilentFail(
            BackCompatibility.BackCompatibleDefName(
                typeof(TargetScalerDef),
                defNode.InnerText,
                forDefInjections: false,
                defNode
            )
        ) == null;
}
