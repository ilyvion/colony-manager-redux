// ManagerDef.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Definition for a manager job, including job, tab, settings, and icon configuration.
/// </summary>
public class ManagerDef : Def
{
    /// <summary>
    /// The order in which this manager appears in the UI.
    /// </summary>
    public int order;

    /// <summary>
    /// The type of the manager job class.
    /// </summary>
    public Type? managerJobClass;

    /// <summary>
    /// The type of the manager tab class. Required: must be a non-abstract subclass of
    /// <see cref="ManagerTab"/> that no other <see cref="ManagerDef"/> uses.
    /// </summary>
    public Type managerTabClass = typeof(ManagerTab);

    /// <summary>
    /// The type of the manager settings class.
    /// </summary>
    public Type? managerSettingsClass;

    /// <summary>
    /// The type of the manager default settings class, responsible for rendering this manager's
    /// default job settings in the Job Defaults tab.
    /// </summary>
    public Type? managerDefaultSettingsClass;

    /// <summary>
    /// The list of job component properties for this manager.
    /// </summary>
    public List<ManagerJobCompProperties> jobComps = [];

    /// <summary>
    /// The list of manager component properties for this manager.
    /// </summary>
    public List<ManagerCompProperties> managerComps = [];

    /// <summary>
    /// The icon area where this manager's tab appears.
    /// </summary>
    public IconArea iconArea = IconArea.Middle;

    /// <summary>
    /// The icon texture for this manager tab.
    /// </summary>
    [Unsaved(false)]
    public Texture2D icon = BaseContent.BadTex;

    /// <summary>
    /// The path to the icon texture for this manager tab.
    /// </summary>
    [NoTranslate]
    public string iconPath = "UI/Icons/CMR_Hammer";

    /// <summary>
    /// The learning helper lesson about this manager's tab, shown when the player opens the tab
    /// until they know it.
    /// </summary>
    public ConceptDef? managerTabConceptDef;

    /// <summary>
    /// How important <see cref="managerTabConceptDef"/> is. The learning helper holds back
    /// <see cref="OpportunityType.GoodToKnow"/> lessons while it already shows several others.
    /// </summary>
    public OpportunityType managerTabConceptOpportunityType = OpportunityType.GoodToKnow;

    /// <inheritdoc/>
    public override void PostLoad()
    {
        if (!iconPath.NullOrEmpty())
        {
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                icon = ContentFinder<Texture2D>.Get(iconPath);
            });
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var item in base.ConfigErrors())
        {
            yield return item;
        }

        foreach (
            var item in ValidateManagerDefTypes(
                managerJobClass,
                managerTabClass,
                managerSettingsClass,
                managerDefaultSettingsClass
            )
        )
        {
            yield return item;
        }

        foreach (
            var item in ValidateUniqueManagerTabClass(
                this,
                DefDatabase<ManagerDef>.AllDefsListForReading
            )
        )
        {
            yield return item;
        }

        foreach (var comp in jobComps)
        {
            foreach (var item in comp.ConfigErrors(this))
            {
                yield return item;
            }
        }

        foreach (var comp in managerComps)
        {
            foreach (var item in comp.ConfigErrors(this))
            {
                yield return item;
            }
        }
    }

    /// <summary>
    /// Validates that <paramref name="managerJobClass"/>, <paramref name="managerTabClass"/>,
    /// <paramref name="managerSettingsClass"/> and <paramref name="managerDefaultSettingsClass"/>
    /// are null (where allowed) or non-abstract subclasses of the expected base types, yielding a
    /// config-error string for each violation. Kept separate from
    /// <see cref="ConfigErrors"/> so this is unit-testable without a live <see cref="Def"/>.
    /// </summary>
    internal static IEnumerable<string> ValidateManagerDefTypes(
        Type? managerJobClass,
        Type? managerTabClass,
        Type? managerSettingsClass,
        Type? managerDefaultSettingsClass = null
    )
    {
        if (managerJobClass != null)
        {
            if (!typeof(ManagerJob).IsAssignableFrom(managerJobClass))
            {
                yield return $"{nameof(managerJobClass)} is not a subclass of {nameof(ManagerJob)}";
            }
            else if (managerJobClass.IsAbstract)
            {
                yield return $"{nameof(managerJobClass)} {managerJobClass} is abstract";
            }
        }

        if (managerTabClass == null)
        {
            yield return $"{nameof(managerTabClass)} is null";
        }
        else if (!typeof(ManagerTab).IsAssignableFrom(managerTabClass))
        {
            yield return $"{nameof(managerTabClass)} is not a subclass of {nameof(ManagerTab)}";
        }
        else if (managerTabClass.IsAbstract)
        {
            yield return $"{nameof(managerTabClass)} {managerTabClass} is abstract; set it to "
                + $"a non-abstract subclass of {nameof(ManagerTab)}";
        }

        if (managerSettingsClass != null)
        {
            if (!typeof(ManagerSettings).IsAssignableFrom(managerSettingsClass))
            {
                yield return $"{nameof(managerSettingsClass)} is not a subclass of {nameof(ManagerSettings)}";
            }
            else if (managerSettingsClass.IsAbstract)
            {
                yield return $"{nameof(managerSettingsClass)} {managerSettingsClass} is abstract";
            }
        }

        if (managerDefaultSettingsClass != null)
        {
            if (!typeof(ManagerDefaultSettings).IsAssignableFrom(managerDefaultSettingsClass))
            {
                yield return $"{nameof(managerDefaultSettingsClass)} is not a subclass of {nameof(ManagerDefaultSettings)}";
            }
            else if (managerDefaultSettingsClass.IsAbstract)
            {
                yield return $"{nameof(managerDefaultSettingsClass)} {managerDefaultSettingsClass} is abstract";
            }
        }
    }

    /// <summary>
    /// Yields a config error if any def in <paramref name="allDefs"/> other than
    /// <paramref name="def"/> uses the same <see cref="managerTabClass"/>, since a manager holds
    /// one tab per tab class and looks tabs up by their type.
    /// </summary>
    internal static IEnumerable<string> ValidateUniqueManagerTabClass(
        ManagerDef def,
        IEnumerable<ManagerDef> allDefs
    )
    {
        if (def.managerTabClass == null)
        {
            yield break;
        }

        var sharingDefs = allDefs
            .Where(other => other != def && other.managerTabClass == def.managerTabClass)
            .Select(other => other.defName)
            .ToList();
        if (sharingDefs.Count > 0)
        {
            yield return $"{nameof(managerTabClass)} {def.managerTabClass} is also used by "
                + $"{string.Join(", ", sharingDefs)}; each {nameof(ManagerDef)} needs its own "
                + $"{nameof(ManagerTab)} subclass";
        }
    }
}

/// <summary>
/// Specifies the area of the UI where a manager tab icon appears.
/// </summary>
public enum IconArea
{
    /// <summary>
    /// The left icon area.
    /// </summary>
    Left = 0,

    /// <summary>
    /// The middle icon area.
    /// </summary>
    Middle = 1,

    /// <summary>
    /// The right icon area.
    /// </summary>
    Right = 2,
}
