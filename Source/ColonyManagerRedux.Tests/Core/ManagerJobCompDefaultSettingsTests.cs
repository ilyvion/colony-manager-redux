// ManagerJobCompDefaultSettingsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Job comp default settings: how a job type's <see cref="ManagerDefaultSettings"/> makes, keeps
/// and loads them, and the config errors for <see cref="ManagerJobCompProperties.defaultSettingsClass"/>.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerJobCompDefaultSettingsTests
{
    internal sealed class TestDefaultSettings : ManagerDefaultSettings
    {
        public override void DoTabContents(Rect inRect) { }
    }

    internal sealed class TestCompDefaultSettings : ManagerJobCompDefaultSettings
    {
        public bool WasPostMade;
        public int Value;

        public override void PostMake() => WasPostMade = true;

        public override void ExposeData() => Scribe_Values.Look(ref Value, "value");

        public override float DoSettingsContents(Vector2 position, float width) => 0f;
    }

    internal sealed class OtherCompDefaultSettings : ManagerJobCompDefaultSettings
    {
        public override float DoSettingsContents(Vector2 position, float width) => 0f;
    }

    private sealed class ThrowingCompDefaultSettings : ManagerJobCompDefaultSettings
    {
        public override void PostMake() =>
            throw new InvalidOperationException("PostMake failed on purpose");

        public override float DoSettingsContents(Vector2 position, float width) => 0f;
    }

    private abstract class AbstractCompDefaultSettings : ManagerJobCompDefaultSettings;

    private sealed class FirstComp : ManagerJobComp;

    private sealed class SecondComp : ManagerJobComp;

    private static ManagerDef MakeDef(
        Type? defaultSettingsClass,
        params ManagerJobCompProperties[] comps
    ) =>
        new()
        {
            defName = "CMRTest_" + Guid.NewGuid().ToString("N"),
            managerDefaultSettingsClass = defaultSettingsClass,
            jobComps = [.. comps],
        };

    private static ManagerJobCompProperties Comp(Type compClass, Type? defaultSettingsClass) =>
        new() { compClass = compClass, defaultSettingsClass = defaultSettingsClass };

    // Making

    [Test]
    public static void MadeDefaultSettingsHoldAMadeEntryForEachCompThatNamesOne()
    {
        var withDefaults = Comp(typeof(FirstComp), typeof(TestCompDefaultSettings));
        var withoutDefaults = Comp(typeof(SecondComp), null);
        var def = MakeDef(typeof(TestDefaultSettings), withDefaults, withoutDefaults);

        var settings = ManagerDefMaker.MakeManagerDefaultSettings(def)!;

        Expect.AreEqual(1, settings.CompDefaultSettings.Count);
        var entry = settings.CompDefaultSettingsFor(withDefaults) as TestCompDefaultSettings;
        Expect.IsNotNull(entry);
        Expect.ReferencesAreEqual(withDefaults, entry!.Props);
        Expect.IsTrue(entry.WasPostMade);
        Expect.IsNull(settings.CompDefaultSettingsFor(withoutDefaults));
    }

    [Test]
    [ErrorsAllowed("Could not create", "PostMake failed on purpose")]
    public static void CompDefaultSettingsThatThrowWhenMadeAreLoggedAndLeftOut()
    {
        var throwing = Comp(typeof(FirstComp), typeof(ThrowingCompDefaultSettings));
        var working = Comp(typeof(SecondComp), typeof(TestCompDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), throwing, working);

        ManagerDefaultSettings? settings = null;
        var errors = ManagerScene.CaptureErrors(() =>
            settings = ManagerDefMaker.MakeManagerDefaultSettings(def)
        );

        Expect.IsNotEmpty(errors);
        Expect.IsNull(settings!.CompDefaultSettingsFor(throwing));
        Expect.IsNotNull(settings.CompDefaultSettingsFor(working));
    }

    // Reconciling

    [Test]
    public static void EnsureKeepsMatchingEntriesDropsUnnamedOnesAndMakesMissingOnes()
    {
        var kept = Comp(typeof(FirstComp), typeof(TestCompDefaultSettings));
        var missing = Comp(typeof(SecondComp), typeof(OtherCompDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), kept, missing);
        var settings = new TestDefaultSettings { Def = def };
        var existing = new TestCompDefaultSettings { Value = 42 };
        settings._compDefaultSettings = [new UnnamedCompDefaultSettings(), existing, null!];

        settings.EnsureCompDefaultSettings();

        Expect.AreEqual(2, settings.CompDefaultSettings.Count);
        Expect.ReferencesAreEqual(existing, settings.CompDefaultSettingsFor(kept));
        Expect.ReferencesAreEqual(kept, existing.Props);
        Expect.AreEqual(42, existing.Value);
        Expect.IsFalse(existing.WasPostMade, "A kept entry is not made again.");
        Expect.IsTrue(settings.CompDefaultSettingsFor(missing) is OtherCompDefaultSettings);
    }

    // A comp default settings class that no comp of the def names.
    private sealed class UnnamedCompDefaultSettings : ManagerJobCompDefaultSettings
    {
        public override float DoSettingsContents(Vector2 position, float width) => 0f;
    }

    // Loading

    private static ManagerDefaultSettings? RoundTrip(ManagerDefaultSettings settings)
    {
        var loaded = new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings>();
        ScribeRoundTrip.Run(
            new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings> { Value = settings },
            loaded
        );
        return loaded.Value;
    }

    [Test]
    public static void ASavedEntryOfAClassNoModDefinesIsDroppedWithoutAnError()
    {
        var def = DefDatabase<ManagerDef>.GetNamed("CM_HuntingManager");
        var settings = ManagerDefMaker.MakeManagerDefaultSettings(def)!;
        var document = new XmlDocument { XmlResolver = null };
        var saved = ScribeRoundTrip
            .Save(new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings> { Value = settings })
            .TrimStart('\uFEFF');
        using (
            var reader = XmlReader.Create(
                new StringReader(saved),
                new XmlReaderSettings { XmlResolver = null }
            )
        )
        {
            document.Load(reader);
        }
        var list = document.SelectSingleNode("//value/compDefaultSettings")!;
        var unknown = document.CreateElement("li");
        unknown.SetAttribute("Class", "CMRTest.NoSuchClass");
        unknown.InnerXml = "<value>1</value>";
        _ = list.AppendChild(unknown);

        var loaded = new ScribeRoundTrip.DeepHarness<ManagerDefaultSettings>();
        var errors = ManagerScene.CaptureErrors(() =>
            ScribeRoundTrip.Load(document.OuterXml, loaded)
        );

        Expect.IsEmpty(errors);
        Expect.IsNotNull(loaded.Value);
        Expect.IsFalse(loaded.Value!.CompDefaultSettings.Any(s => s == null));
        Expect.AreEqual(
            def.jobComps.Count(c => c.defaultSettingsClass != null),
            loaded.Value.CompDefaultSettings.Count
        );
    }

    [Test]
    public static void SettingsSavedWithoutCompDefaultSettingsLoadWithTheMadeOnes()
    {
        var def = DefDatabase<ManagerDef>.GetNamed("CM_HuntingManager");
        var settings = ManagerDefMaker.MakeManagerDefaultSettings(def)!;
        settings._compDefaultSettings = null!;

        var loaded = RoundTrip(settings);

        Expect.IsNotNull(loaded);
        Expect.AreEqual(
            def.jobComps.Count(c => c.defaultSettingsClass != null),
            loaded!.CompDefaultSettings.Count
        );
    }

    // Config errors

    private static List<string> ConfigErrors(ManagerDef def, ManagerJobCompProperties props) =>
        [.. props.ConfigErrors(def)];

    [Test]
    public static void ValidDefaultSettingsClassProducesNoErrors()
    {
        var props = Comp(typeof(FirstComp), typeof(TestCompDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), props);

        Expect.IsEmpty(ConfigErrors(def, props));
    }

    [Test]
    public static void DefaultSettingsClassOfTheWrongTypeIsReported()
    {
        var props = Comp(typeof(FirstComp), typeof(TestDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), props);

        Expect.IsTrue(
            ConfigErrors(def, props)
                .Any(e =>
                    e.Contains(
                        "is not a subclass of ManagerJobCompDefaultSettings",
                        StringComparison.Ordinal
                    )
                ),
            string.Join("; ", ConfigErrors(def, props))
        );
    }

    [Test]
    public static void AbstractDefaultSettingsClassIsReported()
    {
        var props = Comp(typeof(FirstComp), typeof(AbstractCompDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), props);

        Expect.IsTrue(
            ConfigErrors(def, props).Any(e => e.Contains("is abstract", StringComparison.Ordinal)),
            string.Join("; ", ConfigErrors(def, props))
        );
    }

    [Test]
    public static void DefaultSettingsClassWithoutAManagerDefaultSettingsClassIsNotAnError()
    {
        var props = Comp(typeof(FirstComp), typeof(TestCompDefaultSettings));
        var def = MakeDef(null, props);

        Expect.IsEmpty(ConfigErrors(def, props));
    }

    [Test]
    public static void TwoCompsWithTheSameDefaultSettingsClassAreReported()
    {
        var first = Comp(typeof(FirstComp), typeof(TestCompDefaultSettings));
        var second = Comp(typeof(SecondComp), typeof(TestCompDefaultSettings));
        var def = MakeDef(typeof(TestDefaultSettings), first, second);

        Expect.IsTrue(
            ConfigErrors(def, first)
                .Any(e => e.Contains("same defaultSettingsClass", StringComparison.Ordinal)),
            string.Join("; ", ConfigErrors(def, first))
        );
    }
}
