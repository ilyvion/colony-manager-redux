// DefaultTargetTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="DefaultTarget"/>, the job types' <see cref="ManagerDefaultSettings.TargetOverride"/>
/// and the scaler settings a default target holds, outside a game.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class DefaultTargetTests
{
    private static ManagerDef MiningDef => DefDatabase<ManagerDef>.GetNamed("CM_MiningManager");

    private static ThingDef MuffaloRace => PawnKindDefOf.Muffalo.race;

    private static DefaultTarget ScaledByMuffalo()
    {
        var target = new DefaultTarget
        {
            TargetCount = 42,
            TargetPerUnit = 2.5f,
            TargetBase = 10,
        };
        target.ScaleWith(TargetScalerDefOf.CM_TargetScaler_TamedAnimals);
        ((TargetScaler_TamedAnimals)target.Scaler).SelectRace(MuffaloRace);
        return target;
    }

    private static void ExpectScaledByMuffalo(DefaultTarget target)
    {
        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, target.TargetMode);
        Expect.AreEqual(42, target.TargetCount);
        Expect.AreEqual(2.5f, target.TargetPerUnit);
        Expect.AreEqual(10, target.TargetBase);
        var scaler = target.Scaler as TargetScaler_TamedAnimals;
        Expect.IsNotNull(scaler, "The scaler is still one of tamed animals.");
        Expect.AreEqual(TargetScaler_TamedAnimals.AnimalSelection.Race, scaler!.Selection);
        Expect.ReferencesAreEqual(MuffaloRace, scaler.Race);
    }

    [Test]
    public static void ANewDefaultTargetIsAFixedFiveHundredThatWouldScaleWithColonists()
    {
        var target = new DefaultTarget();

        Expect.AreEqual(Trigger_Threshold.TargetModes.Fixed, target.TargetMode);
        Expect.AreEqual(500, target.TargetCount);
        Expect.ReferencesAreEqual(TargetScalerDefOf.CM_TargetScaler_Colonists, target.Scaler.def);
    }

    [Test]
    public static void SwitchingModesKeepsTheOtherValues()
    {
        var target = ScaledByMuffalo();

        target.TargetMode = Trigger_Threshold.TargetModes.Fixed;
        target.TargetMode = Trigger_Threshold.TargetModes.Scaled;

        ExpectScaledByMuffalo(target);
    }

    [Test]
    public static void AScaledTargetRoundTripsWithItsScalersSettings()
    {
        var loaded = new DefaultTarget();

        ScribeRoundTrip.Run(ScaledByMuffalo(), loaded);

        ExpectScaledByMuffalo(loaded);
    }

    [Test]
    public static void ACopyHasTheSameValuesAndItsOwnScaler()
    {
        var original = ScaledByMuffalo();

        var copy = original.Copy();

        ExpectScaledByMuffalo(copy);
        Expect.IsFalse(
            ReferenceEquals(original.Scaler, copy.Scaler),
            "The copy shares the original's scaler."
        );
        ((TargetScaler_TamedAnimals)copy.Scaler).SelectAll();
        ExpectScaledByMuffalo(original);
    }

    [Test]
    public static void ACopiedScalerKeepsItsSettings()
    {
        var colonists = (TargetScaler_Colonists)
            TargetScalerDefOf.CM_TargetScaler_Colonists.MakeScaler();
        colonists.CountsPrisoners = true;
        var beds = (TargetScaler_Beds)TargetScalerDefOf.CM_TargetScaler_Beds.MakeScaler();
        beds.Counted = TargetScaler_Beds.BedKinds.Prisoner;

        var colonistsCopy = (TargetScaler_Colonists)colonists.Copy();
        var bedsCopy = (TargetScaler_Beds)beds.Copy();

        Expect.IsTrue(colonistsCopy.CountsPrisoners);
        Expect.IsFalse(colonistsCopy.CountsGuests);
        Expect.AreEqual(TargetScaler_Beds.BedKinds.Prisoner, bedsCopy.Counted);
        Expect.ReferencesAreEqual(colonists.def, colonistsCopy.def);
    }

    [Test]
    public static void WithoutAMapTheRaceMenuOffersEveryAnimalRace()
    {
        var scaler = (TargetScaler_TamedAnimals)
            TargetScalerDefOf.CM_TargetScaler_TamedAnimals.MakeScaler();

        var races = scaler.RacesInMenu(null).ToList();

        Expect.IsTrue(races.Contains(MuffaloRace), "Muffalo are offered.");
        Expect.IsFalse(races.Contains(ThingDefOf.Human), "Humans are offered.");
        Expect.IsTrue(
            scaler.ConfigMenuChoices(null).Contains(MuffaloRace.LabelCap.ToString()),
            "The menu's choices include muffalo."
        );
    }

    [Test]
    public static IEnumerator AScaledTargetDrawsWithoutAMap()
    {
        var target = ScaledByMuffalo();
        var fields = new ScaledTargetFields("DefaultTargetTests");

        yield return UiSmoke.Draw(
            rect => _ = target.Draw(rect.position, rect.width, fields),
            "a default target scaling with tamed animals"
        );
    }

    private static readonly List<Rect> _rows = [];

    private static void RecordRow(Rect rect) => _rows.Add(rect);

    private static ScopedMethodHook RecordRowsOf(
        Type type,
        string method,
        params Type[] parameters
    ) =>
        new(
            AccessTools.Method(type, method, parameters),
            prefix: new HarmonyMethod(typeof(DefaultTargetTests), nameof(RecordRow))
        );

    // Past bug: the menu buttons and fields of a scaled target touched each other.
    [TestCase("CM_TargetScaler_Colonists")]
    [TestCase("CM_TargetScaler_TamedAnimals")]
    [TestCase("CM_TargetScaler_Beds")]
    public static IEnumerator TheRowsOfAScaledTargetAreApartAndWithinItsHeight(string scaler)
    {
        var target = new DefaultTarget();
        target.ScaleWith(DefDatabase<TargetScalerDef>.GetNamed(scaler));
        var fields = new ScaledTargetFields("DefaultTargetTests");
        using var menus = RecordRowsOf(
            typeof(TargetScaler),
            nameof(TargetScaler.DrawMenuRow),
            typeof(Rect),
            typeof(float),
            typeof(string),
            typeof(string),
            typeof(string)
        );
        using var fieldRows = RecordRowsOf(
            typeof(ScaledTargetFields),
            nameof(ScaledTargetFields.Draw),
            typeof(Rect),
            typeof(IScaledTarget),
            typeof(float)
        );
        using var toggles = RecordRowsOf(
            typeof(Utilities),
            nameof(Utilities.DrawToggle),
            typeof(Rect),
            typeof(string),
            typeof(TipSignal),
            typeof(bool).MakeByRefType(),
            typeof(bool),
            typeof(float),
            typeof(float),
            typeof(GameFont),
            typeof(bool),
            typeof(bool)
        );
        var bottom = 0f;

        yield return UiSmoke.Draw(
            rect =>
            {
                _rows.Clear();
                bottom = rect.y + target.Draw(rect.position, rect.width, fields);
            },
            $"a default target scaling with {scaler}"
        );

        Expect.AreEqual(2 + target.Scaler.ConfigRows, _rows.Count);
        for (var i = 1; i < _rows.Count; i++)
        {
            Expect.IsTrue(
                _rows[i].y > _rows[i - 1].yMax,
                $"row {i} starts at {_rows[i].y}, below the end of the one above it "
                    + $"at {_rows[i - 1].yMax}"
            );
        }
        Expect.IsTrue(
            bottom >= _rows[^1].yMax,
            $"the height drawn ends at {bottom}, the last row at {_rows[^1].yMax}"
        );
    }

    [Test]
    public static void AJobTypeWithoutAnOverrideUsesTheSharedTarget()
    {
        var settings = new Settings();
        var mining = settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!;

        Expect.IsNull(mining.TargetOverride);
        Expect.ReferencesAreEqual(
            ColonyManagerReduxMod.Settings.DefaultTarget,
            mining.DefaultTarget
        );
    }

    [Test]
    public static void AJobTypesOverrideRoundTripsWithTheSettings()
    {
        var saved = new Settings();
        saved.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride =
            ScaledByMuffalo();

        var loaded = new Settings();
        ScribeRoundTrip.Run(saved, loaded);

        var mining = loaded.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!;
        Expect.IsNotNull(mining.TargetOverride, "The override was loaded.");
        ExpectScaledByMuffalo(mining.TargetOverride!);
        Expect.IsNull(
            loaded
                .ManagerDefaultSettingsFor<ManagerDefaultSettings>(
                    DefDatabase<ManagerDef>.GetNamed("CM_HuntingManager")
                )!
                .TargetOverride,
            "Hunting got an override it didn't have."
        );
    }

    [TestCase(false)]
    [TestCase(true)]
    [WarningsAllowed(RemovedModScaler.Warning)]
    public static void DefaultTargetsScaledByARemovedModsScalerLoadScaledWithColonistsWithoutErrors(
        bool classIsLoaded
    )
    {
        var saved = new Settings { DefaultTarget = ScaledByMuffalo() };
        saved.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride =
            ScaledByMuffalo();
        var xml = RemovedModScaler.ReplaceScalersIn(
            ScribeRoundTrip.Save(saved),
            classIsLoaded,
            expectedCount: 2
        );

        var loaded = new Settings();
        var errors = LogCapture.Errors(() => ScribeRoundTrip.Load(xml, loaded));

        Expect.AreEqual("", string.Join("\n", errors));
        var mining = loaded.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!;
        Expect.IsNotNull(mining.TargetOverride, "The override was loaded.");
        foreach (var target in new[] { loaded.DefaultTarget, mining.TargetOverride! })
        {
            Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, target.TargetMode);
            Expect.AreEqual(42, target.TargetCount);
            Expect.AreEqual(2.5f, target.TargetPerUnit);
            Expect.AreEqual(10, target.TargetBase);
            Expect.ReferencesAreEqual(
                TargetScalerDefOf.CM_TargetScaler_Colonists,
                target.Scaler.def
            );
        }
    }

    [Test]
    [WarningsAllowed("no longer loaded")]
    public static void DefaultTargetsAndTheirCopiesKeepARaceOfAnInactiveMod()
    {
        var saved = new Settings { DefaultTarget = ScaledByMuffalo() };
        saved.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride =
            ScaledByMuffalo();
        var xml = RemovedMod.Rename(ScribeRoundTrip.Save(saved), MuffaloRace.defName);

        var withoutMod = new Settings();
        ScribeRoundTrip.Load(xml, withoutMod);
        withoutMod.DefaultTarget = withoutMod.DefaultTarget.Copy();
        xml = RemovedMod.Rename(
            ScribeRoundTrip.Save(withoutMod),
            RemovedMod.DefName,
            MuffaloRace.defName
        );
        var loaded = new Settings();
        ScribeRoundTrip.Load(xml, loaded);

        ExpectScaledByMuffalo(loaded.DefaultTarget);
        ExpectScaledByMuffalo(
            loaded.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride!
        );
    }

    [Test]
    public static void ResettingAJobTypesDefaultsRemovesItsOverride()
    {
        var settings = new Settings();
        settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride =
            ScaledByMuffalo();

        settings.ResetManagerDefaultSettings(MiningDef);

        Expect.IsNull(
            settings.ManagerDefaultSettingsFor<ManagerDefaultSettings>(MiningDef)!.TargetOverride
        );
    }
}
