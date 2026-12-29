// CompProperties_AAAAManagerJob.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.AAAA.Core;

internal sealed class CompProperties_AAAAManagerJob : ManagerJobCompProperties
{
    public List<AAAAManagerJobCompFieldProperties> fields = [];

    // The job tab draws the "all areas" toggle in a section of its own after this section;
    // no toggle when unset.
    [NoTranslate]
    public string? allAreasSectionColumn;

    [NoTranslate]
    public string? allAreasAfterSection;

    public CompProperties_AAAAManagerJob()
    {
        compClass = typeof(AAAAManagerJobComp);
        defaultSettingsClass = typeof(AAAAManagerJobCompDefaultSettings);
    }

    public override IEnumerable<string> ConfigErrors(ManagerDef parentDef)
    {
        foreach (var error in base.ConfigErrors(parentDef))
        {
            yield return error;
        }

        if (
            string.IsNullOrEmpty(allAreasSectionColumn)
            != string.IsNullOrEmpty(allAreasAfterSection)
        )
        {
            yield return $"{nameof(allAreasSectionColumn)} and {nameof(allAreasAfterSection)} must be set together.";
        }

        foreach (var field in fields)
        {
            foreach (var error in field.ConfigErrors(parentDef.managerJobClass))
            {
                yield return error;
            }
        }

        // Check if any of the fields have the same jobAreaFieldName
        var duplicateJobAreaFieldNames = fields
            .GroupBy(f => f.jobAreaFieldName)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        foreach (var duplicate in duplicateJobAreaFieldNames)
        {
            yield return $"Duplicate jobAreaFieldName found: '{duplicate}'.";
        }

        // Check if any of the fields have the same scribeLabelPrefix
        var duplicateScribeLabelPrefixes = fields
            .GroupBy(f => f.scribeLabelPrefix)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        foreach (var duplicate in duplicateScribeLabelPrefixes)
        {
            yield return $"Duplicate {nameof(AAAAManagerJobCompFieldProperties.scribeLabelPrefix)} found: '{duplicate}'.";
        }
    }
}

internal sealed class AAAAManagerJobCompFieldProperties
{
    [NoTranslate]
    public string sectionColumn;

    [NoTranslate]
    public string section;

    [NoTranslate]
    public string scribeLabelPrefix;

    [NoTranslate]
    public string jobAreaFieldName;

    [NoTranslate]
    public string hideIfFieldWithNameIsFalse;

    [NoTranslate]
    public string hideIfFieldWithNameIsTrue;

    // The toggle is shown only while this job field's value, as text, is showIfFieldValue.
    [NoTranslate]
    public string showIfFieldWithName;

    [NoTranslate]
    public string showIfFieldValue;

    [NoTranslate]
    public string toggleLabelKey = LanguageData.Keys.AAAA.UseEvacuation.Self;

    [NoTranslate]
    public string toggleTooltipKey = LanguageData.Keys.AAAA.UseEvacuation.Tip;

    public bool defaultValue;

    internal static bool IsSupportedJobAreaFieldType(Type fieldType) =>
        fieldType == typeof(Area) || typeof(ICollection<Area>).IsAssignableFrom(fieldType);

    internal static bool IsSupportedJobBooleanFieldType(Type fieldType) =>
        fieldType == typeof(bool);

    /// <param name="jobClass">The parent def's job class to resolve the named fields against;
    /// the names go unchecked when it is null.</param>
    public IEnumerable<string> ConfigErrors(Type? jobClass)
    {
        if (string.IsNullOrEmpty(sectionColumn))
        {
            yield return $"{nameof(sectionColumn)} is not set.";
        }

        if (string.IsNullOrEmpty(section))
        {
            yield return $"{nameof(section)} is not set.";
        }

        if (string.IsNullOrEmpty(jobAreaFieldName))
        {
            yield return $"{nameof(jobAreaFieldName)} is not set.";
        }
        else if (
            JobFieldError(
                jobClass,
                nameof(jobAreaFieldName),
                jobAreaFieldName,
                IsSupportedJobAreaFieldType,
                "Area or ICollection<Area>"
            )
            is string error
        )
        {
            yield return error;
        }

        if (string.IsNullOrEmpty(scribeLabelPrefix))
        {
            yield return $"{nameof(scribeLabelPrefix)} is not set.";
        }

        if (
            !string.IsNullOrEmpty(hideIfFieldWithNameIsFalse)
            && JobBooleanMemberError(
                jobClass,
                nameof(hideIfFieldWithNameIsFalse),
                hideIfFieldWithNameIsFalse
            )
                is string falseError
        )
        {
            yield return falseError;
        }

        if (
            !string.IsNullOrEmpty(hideIfFieldWithNameIsTrue)
            && JobBooleanMemberError(
                jobClass,
                nameof(hideIfFieldWithNameIsTrue),
                hideIfFieldWithNameIsTrue
            )
                is string trueError
        )
        {
            yield return trueError;
        }

        if (string.IsNullOrEmpty(showIfFieldWithName) != string.IsNullOrEmpty(showIfFieldValue))
        {
            yield return $"{nameof(showIfFieldWithName)} and {nameof(showIfFieldValue)} must be set together.";
        }
        else if (!string.IsNullOrEmpty(showIfFieldWithName) && jobClass != null)
        {
            var showIfField = AccessTools.Field(jobClass, showIfFieldWithName);
            if (showIfField == null)
            {
                yield return $"{nameof(showIfFieldWithName)} '{showIfFieldWithName}' is not a field on {jobClass}.";
            }
            else if (
                showIfField.FieldType.IsEnum
                && !Enum.GetNames(showIfField.FieldType).Contains(showIfFieldValue)
            )
            {
                yield return $"{nameof(showIfFieldValue)} '{showIfFieldValue}' is not a value of "
                    + $"{showIfField.FieldType.Name}, the type of {nameof(showIfFieldWithName)} "
                    + $"'{showIfFieldWithName}' on {jobClass}.";
            }
        }
    }

    /// <summary>The instance property getter a hide-if setting names, used when the job class
    /// has no field by that name.</summary>
    internal static MethodInfo? JobPropertyGetter(Type jobClass, string name) =>
        AccessTools.PropertyGetter(jobClass, name) is { IsStatic: false } getter ? getter : null;

    private static string? JobBooleanMemberError(
        Type? jobClass,
        string propertyName,
        string memberName
    )
    {
        if (jobClass == null)
        {
            return null;
        }

        var memberType =
            AccessTools.Field(jobClass, memberName)?.FieldType
            ?? JobPropertyGetter(jobClass, memberName)?.ReturnType;
        return memberType == null
                ? $"{propertyName} '{memberName}' is not a field or property on {jobClass}."
            : IsSupportedJobBooleanFieldType(memberType) ? null
            : $"{propertyName} '{memberName}' on {jobClass} is of type {memberType.Name}, "
                + "but it must be bool.";
    }

    private static string? JobFieldError(
        Type? jobClass,
        string propertyName,
        string fieldName,
        Func<Type, bool> isSupportedType,
        string supportedTypes
    )
    {
        if (jobClass == null)
        {
            return null;
        }

        var field = AccessTools.Field(jobClass, fieldName);
        return field == null ? $"{propertyName} '{fieldName}' is not a field on {jobClass}."
            : isSupportedType(field.FieldType) ? null
            : $"{propertyName} '{fieldName}' on {jobClass} is of type {field.FieldType.Name}, "
                + $"but it must be {supportedTypes}.";
    }
}
