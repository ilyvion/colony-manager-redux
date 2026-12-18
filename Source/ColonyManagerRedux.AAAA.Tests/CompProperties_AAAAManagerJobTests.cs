// CompProperties_AAAAManagerJobTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.AAAA.Core;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.AAAA.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CompProperties_AAAAManagerJobTests
{
    private static AAAAManagerJobCompFieldProperties FieldProps(
        string jobAreaFieldName,
        string scribeLabelPrefix = "cmrTest",
        string? hideIfFieldWithNameIsFalse = null,
        string? hideIfFieldWithNameIsTrue = null
    ) =>
        new()
        {
            sectionColumn = "CMRTest.Column",
            section = "CMRTest.Section",
            scribeLabelPrefix = scribeLabelPrefix,
            jobAreaFieldName = jobAreaFieldName,
            hideIfFieldWithNameIsFalse = hideIfFieldWithNameIsFalse!,
            hideIfFieldWithNameIsTrue = hideIfFieldWithNameIsTrue!,
        };

    private static List<string> ConfigErrors(
        Type? managerJobClass,
        params AAAAManagerJobCompFieldProperties[] fields
    )
    {
        var props = new CompProperties_AAAAManagerJob { fields = [.. fields] };
        var def = new ManagerDef
        {
            defName = "CMRTest_AAAAManager",
            managerJobClass = managerJobClass,
            jobComps = [props],
        };
        return [.. props.ConfigErrors(def)];
    }

    private static bool AnyErrorMentions(List<string> errors, params string[] parts) =>
        errors.Any(e => parts.All(p => e.Contains(p, StringComparison.Ordinal)));

    [Test]
    public static void MissingScribeLabelPrefixErrorNamesTheRealField()
    {
        var errors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(nameof(ManagerJob_Forestry.LoggingArea), scribeLabelPrefix: "")
        );

        Expect.IsTrue(errors.Contains("scribeLabelPrefix is not set."), string.Join("; ", errors));
    }

    [Test]
    public static void DuplicateScribeLabelPrefixErrorNamesTheRealField()
    {
        var errors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(nameof(ManagerJob_Forestry.LoggingArea), scribeLabelPrefix: "dup"),
            FieldProps(nameof(ManagerJob_Forestry.ClearAreas), scribeLabelPrefix: "dup")
        );

        Expect.IsTrue(
            errors.Contains("Duplicate scribeLabelPrefix found: 'dup'."),
            string.Join("; ", errors)
        );
    }

    [Test]
    public static void FieldsMatchingTheJobClassProduceNoErrors()
    {
        var forestryErrors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(nameof(ManagerJob_Forestry.LoggingArea), scribeLabelPrefix: "logging"),
            FieldProps(
                nameof(ManagerJob_Forestry.ClearAreas),
                scribeLabelPrefix: "clear",
                hideIfFieldWithNameIsTrue: nameof(ManagerJob_Forestry.InvertLoggingArea)
            )
        );
        var livestockErrors = ConfigErrors(
            typeof(ManagerJob_Livestock),
            FieldProps(
                nameof(ManagerJob_Livestock.TameArea),
                hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.TryTameMore)
            )
        );

        Expect.IsEmpty(forestryErrors);
        Expect.IsEmpty(livestockErrors);
    }

    [Test]
    public static void MissingJobAreaFieldIsReported()
    {
        var errors = ConfigErrors(typeof(ManagerJob_Forestry), FieldProps("CMRTestNoSuchField"));

        Expect.IsTrue(
            AnyErrorMentions(errors, "jobAreaFieldName", "'CMRTestNoSuchField'"),
            string.Join("; ", errors)
        );
    }

    [Test]
    public static void WrongTypedJobAreaFieldIsReported()
    {
        var errors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(nameof(ManagerJob_Forestry.InvertLoggingArea))
        );

        Expect.IsTrue(
            AnyErrorMentions(
                errors,
                "jobAreaFieldName",
                $"'{nameof(ManagerJob_Forestry.InvertLoggingArea)}'",
                nameof(Boolean)
            ),
            string.Join("; ", errors)
        );
    }

    [Test]
    public static void MissingHideIfFieldWithNameIsFalseFieldIsReported()
    {
        var errors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(
                nameof(ManagerJob_Forestry.LoggingArea),
                hideIfFieldWithNameIsFalse: "CMRTestNoSuchField"
            )
        );

        Expect.IsTrue(
            AnyErrorMentions(errors, "hideIfFieldWithNameIsFalse", "'CMRTestNoSuchField'"),
            string.Join("; ", errors)
        );
    }

    [Test]
    public static void WrongTypedHideIfFieldWithNameIsTrueFieldIsReported()
    {
        var errors = ConfigErrors(
            typeof(ManagerJob_Forestry),
            FieldProps(
                nameof(ManagerJob_Forestry.ClearAreas),
                hideIfFieldWithNameIsTrue: nameof(ManagerJob_Forestry.LoggingArea)
            )
        );

        Expect.IsTrue(
            AnyErrorMentions(
                errors,
                "hideIfFieldWithNameIsTrue",
                $"'{nameof(ManagerJob_Forestry.LoggingArea)}'",
                nameof(Area)
            ),
            string.Join("; ", errors)
        );
    }

    [Test]
    public static void FieldNamesAreNotResolvedWithoutAJobClass()
    {
        var errors = ConfigErrors(
            null,
            FieldProps("CMRTestNoSuchField", hideIfFieldWithNameIsFalse: "CMRTestNoSuchField")
        );

        Expect.IsEmpty(errors);
    }
}
