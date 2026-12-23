// ManagerDefaultSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Base class for a manager's default job settings, rendered in the Job Defaults tab's
/// right-hand panel for the selected job type.
/// </summary>
[HotSwappable]
public abstract class ManagerDefaultSettings : IExposable, IManagerDefOwnedSettings
{
#pragma warning disable CS8618 // Set by ManagerDefMaker
    private ManagerDef def;

    /// <summary>
    /// Gets the manager definition associated with these default settings.
    /// </summary>
    public ManagerDef Def
    {
        get => def;
        internal set => def = value;
    }
#pragma warning restore CS8618

    /// <summary>
    /// Called after the default settings object is created.
    /// </summary>
    public virtual void PostMake() { }

    /// <summary>
    /// Copies values out of <paramref name="legacy"/>, the old per-job
    /// <see cref="ManagerSettings"/> instance that held this job's default-value settings before
    /// they moved to a dedicated <see cref="ManagerDefaultSettings"/> subclass, so a save written
    /// by an older version of the mod doesn't lose them. Returns whether <paramref name="legacy"/>
    /// was of the expected legacy type for this settings class.
    /// </summary>
    /// <param name="legacy">The deserialized legacy settings instance to migrate from.</param>
    public virtual bool MigrateFrom(ManagerSettings legacy) => false;

    private DefaultTarget? targetOverride;
    private ScaledTargetFields? _targetOverrideFields;

    /// <summary>
    /// Gets or sets the target this job type's new jobs give their threshold trigger instead of
    /// <see cref="Settings.DefaultTarget"/>, or null to use that.
    /// </summary>
    public DefaultTarget? TargetOverride
    {
        get => targetOverride;
        set => targetOverride = value;
    }

    /// <summary>
    /// Gets the target this job type's new jobs give their threshold trigger:
    /// <see cref="TargetOverride"/> if set, otherwise <see cref="Settings.DefaultTarget"/>.
    /// </summary>
    public DefaultTarget DefaultTarget =>
        targetOverride ?? ColonyManagerReduxMod.Settings.DefaultTarget;

    /// <summary>
    /// Draws a toggle for <see cref="TargetOverride"/> and, while it's on, the override's settings.
    /// Call it from a section of <see cref="DoTabContents"/> if this job type's jobs have a
    /// <see cref="Trigger_Threshold"/> as their <see cref="ManagerJob.Trigger"/>.
    /// </summary>
    /// <param name="pos">The position to draw at.</param>
    /// <param name="width">The width to draw in.</param>
    /// <returns>The height drawn.</returns>
    public float DrawTargetOverride(Vector2 pos, float width)
    {
        var start = pos;
        var overridden = targetOverride != null;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.ManagerSettings.TargetOverride.Self,
            LanguageData.ManagerSettings.TargetOverride.Tip,
            ref overridden
        );
        if (overridden != (targetOverride != null))
        {
            targetOverride = overridden
                ? ColonyManagerReduxMod.Settings.DefaultTarget.Copy()
                : null;
        }
        if (targetOverride != null)
        {
            _targetOverrideFields ??= new($"{def.defName}_TargetOverride");
            pos.y += targetOverride.Draw(pos, width, _targetOverrideFields);
        }
        return pos.y - start.y;
    }

    private List<ManagerJobCompDefaultSettings> _compDefaultSettings = [];

    /// <summary>
    /// Gets the default settings of this job type's comps, one for each comp whose
    /// <see cref="ManagerJobCompProperties.defaultSettingsClass"/> is set.
    /// </summary>
    public IReadOnlyList<ManagerJobCompDefaultSettings> CompDefaultSettings => _compDefaultSettings;

    /// <summary>
    /// Gets the default settings of the comp with the properties <paramref name="props"/>, or
    /// null if it has none.
    /// </summary>
    /// <param name="props">The comp's properties.</param>
    public ManagerJobCompDefaultSettings? CompDefaultSettingsFor(ManagerJobCompProperties props) =>
        _compDefaultSettings.Find(s => s.Props == props);

    /// <inheritdoc/>
    public virtual void ExposeData()
    {
        Scribe_Defs.Look(ref def, "def");
        Scribe_Deep.Look(ref targetOverride, "targetOverride");

        Settings.RemoveEntriesOfUnknownClass<ManagerJobCompDefaultSettings>("compDefaultSettings");
        Scribe_Collections.Look(ref _compDefaultSettings, "compDefaultSettings", LookMode.Deep);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _compDefaultSettings ??= [];
            EnsureCompDefaultSettings();
        }
    }

    /// <summary>
    /// Pairs each comp of <see cref="Def"/> that names a default settings class with an entry of
    /// that class, making the missing ones and removing the entries no comp names.
    /// </summary>
    internal void EnsureCompDefaultSettings()
    {
        if (def == null)
        {
            return;
        }

        List<ManagerJobCompDefaultSettings> ensured = [];
        foreach (var props in def.jobComps.Where(p => p.defaultSettingsClass != null))
        {
            var existing = _compDefaultSettings.Find(s =>
                s != null && s.GetType() == props.defaultSettingsClass
            );
            if (existing != null)
            {
                existing.Props = props;
                ensured.Add(existing);
            }
            else if (MakeCompDefaultSettings(props) is { } made)
            {
                ensured.Add(made);
            }
        }
        _compDefaultSettings = ensured;
    }

    private ManagerJobCompDefaultSettings? MakeCompDefaultSettings(ManagerJobCompProperties props)
    {
        try
        {
            var settings = ActivatorUtility.CreateInstance<ManagerJobCompDefaultSettings>(
                props.defaultSettingsClass
            );
            settings.Props = props;
            settings.PostMake();
            return settings;
        }
        catch (Exception err)
        {
            ColonyManagerReduxMod.Instance.LogError(
                $"Could not create {nameof(ManagerJobCompDefaultSettings)} instance of "
                    + $"{props.defaultSettingsClass} for {def.defName} because it threw an "
                    + $"exception: \n{err}"
            );
            return null;
        }
    }

    /// <summary>
    /// Draws a section for each of <see cref="CompDefaultSettings"/>. Call it inside the section
    /// column that <see cref="DoTabContents"/> draws, after this job type's own sections.
    /// </summary>
    /// <param name="position">The position in the section column, moved past what is drawn.</param>
    /// <param name="width">The width of the section column.</param>
    public void DoCompDefaultSettings(ref Vector2 position, float width)
    {
        foreach (var compDefaultSettings in _compDefaultSettings)
        {
            Widgets_Section.Section(
                compDefaultSettings,
                ref position,
                width,
                DrawCompDefaultSettings,
                compDefaultSettings.Header,
                HashCode.Combine(def, compDefaultSettings.GetType())
            );
        }
    }

    private static float DrawCompDefaultSettings(
        ManagerJobCompDefaultSettings settings,
        Vector2 position,
        float width
    ) => settings.DoSettingsContents(position, width);

    /// <summary>
    /// Draws the default settings for this manager's job type.
    /// </summary>
    /// <param name="inRect">The rectangle in which to draw.</param>
    public abstract void DoTabContents(Rect inRect);
}
