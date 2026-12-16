// ManagerDefTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ManagerDefTests
{
    private sealed class ValidTab(Manager manager) : ManagerTab(manager);

    private sealed class OtherValidTab(Manager manager) : ManagerTab(manager);

    private sealed class ValidSettings : ManagerSettings
    {
        public override void DoTabContents(Rect inRect) { }
    }

    private sealed class ValidDefaultSettings : ManagerDefaultSettings
    {
        public override void DoTabContents(Rect inRect) { }
    }

    private static IEnumerable<string> Validate(
        Type? managerJobClass = null,
        Type? managerTabClass = null,
        Type? managerSettingsClass = null,
        Type? managerDefaultSettingsClass = null
    ) =>
        ManagerDef.ValidateManagerDefTypes(
            managerJobClass,
            managerTabClass,
            managerSettingsClass,
            managerDefaultSettingsClass
        );

    [Test]
    public static void AllValidTypesProduceNoErrors() =>
        Expect.IsEmpty(
            Validate(
                typeof(TestManagerJobA),
                typeof(ValidTab),
                typeof(ValidSettings),
                typeof(ValidDefaultSettings)
            )
        );

    [Test]
    public static void NullManagerJobClassIsValid() =>
        Expect.IsEmpty(
            Validate(null, typeof(ValidTab), typeof(ValidSettings), typeof(ValidDefaultSettings))
        );

    [Test]
    public static void NonManagerJobTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(
                    typeof(object),
                    typeof(ValidTab),
                    typeof(ValidSettings),
                    typeof(ValidDefaultSettings)
                )
                .Count()
        );

    [Test]
    public static void AbstractManagerJobTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(
                    typeof(ManagerJob),
                    typeof(ValidTab),
                    typeof(ValidSettings),
                    typeof(ValidDefaultSettings)
                )
                .Count()
        );

    [Test]
    public static void NullManagerTabClassProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, null, typeof(ValidSettings), typeof(ValidDefaultSettings)).Count()
        );

    [Test]
    public static void NonManagerTabTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(object), typeof(ValidSettings), typeof(ValidDefaultSettings))
                .Count()
        );

    [Test]
    public static void AbstractManagerTabTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(ManagerTab), typeof(ValidSettings), typeof(ValidDefaultSettings))
                .Count()
        );

    [Test]
    public static void DefaultManagerTabClassProducesError() =>
        Expect.AreEqual(
            1,
            Validate(
                    null,
                    new ManagerDef().managerTabClass,
                    typeof(ValidSettings),
                    typeof(ValidDefaultSettings)
                )
                .Count()
        );

    [Test]
    public static void NullManagerSettingsClassIsValid() =>
        Expect.IsEmpty(Validate(null, typeof(ValidTab), null, typeof(ValidDefaultSettings)));

    [Test]
    public static void NonManagerSettingsTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(ValidTab), typeof(object), typeof(ValidDefaultSettings)).Count()
        );

    [Test]
    public static void AbstractManagerSettingsTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(ValidTab), typeof(ManagerSettings), typeof(ValidDefaultSettings))
                .Count()
        );

    [Test]
    public static void NullManagerDefaultSettingsClassIsValid() =>
        Expect.IsEmpty(Validate(null, typeof(ValidTab), typeof(ValidSettings), null));

    [Test]
    public static void NonManagerDefaultSettingsTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(ValidTab), typeof(ValidSettings), typeof(object)).Count()
        );

    [Test]
    public static void AbstractManagerDefaultSettingsTypeProducesError() =>
        Expect.AreEqual(
            1,
            Validate(null, typeof(ValidTab), typeof(ValidSettings), typeof(ManagerDefaultSettings))
                .Count()
        );

    [Test]
    public static void AllInvalidTypesProduceFourErrors() =>
        Expect.AreEqual(4, Validate(typeof(object), null, typeof(object), typeof(object)).Count());

    private static ManagerDef MakeDef(string defName, Type managerTabClass) =>
        new() { defName = defName, managerTabClass = managerTabClass };

    [Test]
    public static void UniqueManagerTabClassesProduceNoErrors()
    {
        var a = MakeDef("DefAlpha", typeof(ValidTab));
        var b = MakeDef("DefBeta", typeof(OtherValidTab));

        Expect.IsEmpty(ManagerDef.ValidateUniqueManagerTabClass(a, [a, b]));
    }

    [Test]
    public static void SharedManagerTabClassProducesErrorNamingTheOtherDef()
    {
        var a = MakeDef("DefAlpha", typeof(ValidTab));
        var b = MakeDef("DefBeta", typeof(ValidTab));
        var c = MakeDef("DefGamma", typeof(OtherValidTab));

        var errors = ManagerDef.ValidateUniqueManagerTabClass(a, [a, b, c]).ToList();

        Expect.AreEqual(1, errors.Count);
        Expect.IsTrue(
            errors[0].Contains("DefBeta", StringComparison.Ordinal),
            $"Error should name DefBeta: {errors[0]}"
        );
        Expect.IsFalse(
            errors[0].Contains("DefGamma", StringComparison.Ordinal),
            $"Error should not name DefGamma: {errors[0]}"
        );
    }
}
