// ManagerJobComp.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Abstract base class for manager job components in Colony Manager Redux.
/// </summary>
public abstract class ManagerJobComp
{
#pragma warning disable CS8618 // Set by ManagerJob.Initialize on creation/scribing

    /// <summary>
    /// Gets the parent <see cref="ManagerJob"/> for this component.
    /// </summary>
    public ManagerJob Parent { get; internal set; }

    /// <summary>
    /// Gets the properties for this manager job component.
    /// </summary>
    public ManagerJobCompProperties Props { get; private set; }

#pragma warning restore CS8618

    internal void InitializeInt(ManagerJobCompProperties props)
    {
        Props = props;
        Initialize();
    }

    /// <summary>
    /// Called when the component is initialized; override to perform custom initialization logic.
    /// </summary>
    protected internal virtual void Initialize() { }

    /// <summary>
    /// Called once on a newly made job, after <see cref="ManagerJob.PostMake"/>, but not on a job
    /// that is loaded or imported; override to apply <see cref="DefaultSettings"/>.
    /// </summary>
    protected internal virtual void PostMake() { }

    /// <summary>
    /// Gets this comp's default settings from the parent job type's
    /// <see cref="ManagerDefaultSettings"/>, or null if
    /// <see cref="ManagerJobCompProperties.defaultSettingsClass"/> is not set.
    /// </summary>
    public ManagerJobCompDefaultSettings? DefaultSettings =>
        ColonyManagerReduxMod
            .Settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(Parent.Def)
            ?.CompDefaultSettingsFor(Props);

    /// <summary>
    /// Called every tick to update the component; override to implement custom ticking logic.
    /// </summary>
    protected internal virtual void CompTick() { }

    /// <summary>
    /// Called to expose data for saving/loading; override to implement custom serialization logic.
    /// </summary>
    protected internal virtual void PostExposeData() { }

    /// <summary>
    /// Called before rendering a section in the UI; override to perform custom pre-render logic.
    /// </summary>
    /// <param name="sectionColumn">The column of the section being rendered.</param>
    /// <param name="section">The name of the section being rendered.</param>
    /// <param name="position">The position vector for rendering, passed by reference.</param>
    /// <param name="width">The width available for rendering.</param>
    protected internal virtual void PreRenderSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width
    ) { }

    /// <summary>
    /// Called after rendering a section in the UI; override to perform custom post-render logic.
    /// </summary>
    /// <param name="sectionColumn">The column of the section being rendered.</param>
    /// <param name="section">The name of the section being rendered.</param>
    /// <param name="position">The position vector for rendering, passed by reference.</param>
    /// <param name="width">The width available for rendering.</param>
    protected internal virtual void PostRenderSection(
        string sectionColumn,
        string section,
        ref Vector2 position,
        float width
    ) { }

    /// <summary>
    /// Called before rendering the contents of a section in the UI; override to perform custom prefix rendering logic.
    /// </summary>
    /// <param name="sectionColumn">The column of the section being rendered.</param>
    /// <param name="section">The name of the section being rendered.</param>
    /// <param name="job">The manager job associated with this component.</param>
    /// <param name="position">The position vector for rendering.</param>
    /// <param name="width">The width available for rendering.</param>
    /// <returns>The height used by the prefix rendering.</returns>
    protected internal virtual float RenderSectionPrefix(
        string sectionColumn,
        string section,
        ManagerJob job,
        Vector2 position,
        float width
    ) =>
        // Default implementation does nothing
        0f;

    /// <summary>
    /// Called after rendering the contents of a section in the UI; override to perform custom postfix rendering logic.
    /// </summary>
    /// <param name="sectionColumn">The column of the section being rendered.</param>
    /// <param name="section">The name of the section being rendered.</param>
    /// <param name="job">The manager job associated with this component.</param>
    /// <param name="position">The position vector for rendering.</param>
    /// <param name="width">The width available for rendering.</param>
    /// <returns>The height used by the postfix rendering.</returns>
    protected internal virtual float RenderSectionPostfix(
        string sectionColumn,
        string section,
        ManagerJob job,
        Vector2 position,
        float width
    ) =>
        // Default implementation does nothing
        0f;

    /// <inheritdoc/>
    public override string ToString() => string.Concat(GetType().Name, "(parent=", Parent, ")");

    /// <summary>
    /// Called to finalize initialization of the manager job comp (called from MapComponent).
    /// </summary>
    protected internal virtual void FinalizeInit() { }

    /// <summary>
    /// Called when an area is removed from the map, after the parent job's own
    /// <see cref="ManagerJob.Notify_AreaRemoved"/>; override to drop references to it.
    /// </summary>
    /// <param name="area">The area that was removed.</param>
    protected internal virtual void Notify_AreaRemoved(Area area) { }
}
