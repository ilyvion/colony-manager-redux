// ManagerJobCompDefaultSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Base class for a job comp's default settings, which new jobs of the parent job type start
/// from. Named by <see cref="ManagerJobCompProperties.defaultSettingsClass"/>, kept inside the
/// parent job type's <see cref="ManagerDefaultSettings"/>, and drawn as a section of its own in
/// the Job Defaults tab.
/// </summary>
[HotSwappable]
public abstract class ManagerJobCompDefaultSettings : IExposable
{
#pragma warning disable CS8618 // Set by ManagerDefaultSettings when made or loaded
    /// <summary>
    /// Gets the properties of the job comp these default settings belong to.
    /// </summary>
    public ManagerJobCompProperties Props { get; internal set; }
#pragma warning restore CS8618

    /// <summary>
    /// Gets the header of the section these default settings are drawn in, or an empty string
    /// for none.
    /// </summary>
    public virtual string Header => "";

    /// <summary>
    /// Called after the default settings object is created, once <see cref="Props"/> is set.
    /// </summary>
    public virtual void PostMake() { }

    /// <inheritdoc/>
    public virtual void ExposeData() { }

    /// <summary>
    /// Draws the default settings inside their section.
    /// </summary>
    /// <param name="position">The top-left corner to draw at.</param>
    /// <param name="width">The width available.</param>
    /// <returns>The height used.</returns>
    public abstract float DoSettingsContents(Vector2 position, float width);
}
