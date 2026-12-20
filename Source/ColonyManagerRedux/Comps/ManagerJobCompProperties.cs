// ManagerJobCompProperties.cs
// Copyright (c) 2024–2025 Alexander Krivács Schrøder

namespace ColonyManagerRedux;

/// <summary>
/// Properties for a manager job component, including its type and validation logic.
/// </summary>
public class ManagerJobCompProperties
{
    /// <summary>
    /// The type of the component class for this job component.
    /// </summary>
    [TranslationHandle]
    public Type? compClass;

    /// <summary>
    /// The type of this comp's default settings class, a subclass of
    /// <see cref="ManagerJobCompDefaultSettings"/> drawn in the Job Defaults tab for the parent job
    /// type; null for none. Only used when the parent <see cref="ManagerDef"/> has a
    /// <see cref="ManagerDef.managerDefaultSettingsClass"/>, which holds it.
    /// </summary>
    public Type? defaultSettingsClass;

    /// <summary>
    /// Returns configuration errors for this job component in the context of the specified parent definition.
    /// </summary>
    /// <param name="parentDef">The parent <see cref="ManagerDef"/> to validate against.</param>
    /// <returns>An enumerable of error messages, if any.</returns>
    public virtual IEnumerable<string> ConfigErrors(ManagerDef parentDef)
    {
        ArgumentNullException.ThrowIfNull(parentDef);

        if (compClass == null)
        {
            yield return "compClass is null";
        }
        if (!typeof(ManagerJobComp).IsAssignableFrom(compClass))
        {
            yield return $"{nameof(compClass)} is not a subclass of {nameof(ManagerJobComp)}";
        }
        for (var i = 0; i < parentDef.jobComps.Count; i++)
        {
            if (parentDef.jobComps[i] != this && parentDef.jobComps[i].compClass == compClass)
            {
                yield return "two job comps with same compClass: " + compClass;
            }
        }

        if (defaultSettingsClass == null)
        {
            yield break;
        }
        if (!typeof(ManagerJobCompDefaultSettings).IsAssignableFrom(defaultSettingsClass))
        {
            yield return $"{nameof(defaultSettingsClass)} is not a subclass of {nameof(ManagerJobCompDefaultSettings)}";
        }
        else if (defaultSettingsClass.IsAbstract)
        {
            yield return $"{nameof(defaultSettingsClass)} {defaultSettingsClass} is abstract";
        }
        for (var i = 0; i < parentDef.jobComps.Count; i++)
        {
            if (
                parentDef.jobComps[i] != this
                && parentDef.jobComps[i].defaultSettingsClass == defaultSettingsClass
            )
            {
                yield return "two job comps with same defaultSettingsClass: "
                    + defaultSettingsClass;
            }
        }
    }
}
