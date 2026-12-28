// AAAAManagerJobCompSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ColonyManagerRedux.AAAA.Core;
using ColonyManagerRedux.AAAA.Patches;
using ColonyManagerRedux.Managers;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using seekiworks_AllowedAreaAutomaticAdapter;
using ScribeRoundTrip = ColonyManagerRedux.Tests.ScribeRoundTrip;

namespace ColonyManagerRedux.AAAA.Tests;

/// <summary>
/// The evacuation area swap and the AAAA watcher postfixes against real manager jobs and areas.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class AAAAManagerJobCompSceneTests
{
    // AAAA's suffix is a regex ending in '$'; the label it matches is the unescaped rest.
    private static Area_Allowed AddSafeArea(ManagerScene scene, string label) =>
        scene.AddArea(label + Regex.Unescape(Utility.GetSuffix.TrimEnd('$')));

    private static AAAAManagerJobCompField Field(
        ManagerJob job,
        string jobAreaFieldName,
        bool enabled = true,
        string? hideIfFieldWithNameIsFalse = null,
        string? hideIfFieldWithNameIsTrue = null,
        string? showIfFieldWithName = null,
        string? showIfFieldValue = null
    )
    {
        var field = new AAAAManagerJobCompField(
            job,
            new AAAAManagerJobCompFieldProperties
            {
                sectionColumn = "CMRTest.Column",
                section = "CMRTest.Section",
                scribeLabelPrefix = "cmrTest",
                jobAreaFieldName = jobAreaFieldName,
                hideIfFieldWithNameIsFalse = hideIfFieldWithNameIsFalse!,
                hideIfFieldWithNameIsTrue = hideIfFieldWithNameIsTrue!,
                showIfFieldWithName = showIfFieldWithName!,
                showIfFieldValue = showIfFieldValue!,
                defaultValue = enabled,
            }
        );
        field.Initialize();
        return field;
    }

    // Single Area field

    [Test]
    public static void DangerModeSwapsAreaToTheSafeAreaAndNormalModeRestoresIt()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-Home");
        var safe = AddSafeArea(scene, "CMRTest-Home");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(safe, job.HuntingGrounds);

        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    [Test]
    public static void MissingSafeAreaLeavesTheAreaUnchangedAndRestoreStillWorks()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-NoSafe");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(home, job.HuntingGrounds);

        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    [Test]
    public static void AreaLabelWithRegexMetacharactersIsMatchedLiterally()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest a.b*c (1)");
        _ = AddSafeArea(scene, "CMRTest aXbXXXc X1X");
        var safe = AddSafeArea(scene, "CMRTest a.b*c (1)");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        field.AllowedAreaChangeDangerMode();

        Expect.ReferencesAreEqual(safe, job.HuntingGrounds);
    }

    [Test]
    public static void DisabledFieldDoesNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-Disabled");
        _ = AddSafeArea(scene, "CMRTest-Disabled");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds), enabled: false);

        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    [Test]
    public static void TurningTheToggleOffDuringDangerModeStillRestoresTheArea()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-ToggledOff");
        _ = AddSafeArea(scene, "CMRTest-ToggledOff");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        field.AllowedAreaChangeDangerMode();
        field._useAAAAEvacuation = false;
        field.AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    [Test]
    public static void HiddenFieldIsLeftAloneByDangerMode()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var pen = scene.AddArea("CMRTest-HiddenPen");
        _ = AddSafeArea(scene, "CMRTest-HiddenPen");
        job.RestrictArea[0] = pen;
        job.RestrictToArea = false;
        var field = Field(
            job,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.RestrictToArea)
        );

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(pen, job.RestrictArea[0]);

        job.RestrictToArea = true;
        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(pen, job.RestrictArea[0]);
    }

    [Test]
    public static void FieldHiddenDuringDangerModeIsStillRestored()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var pen = scene.AddArea("CMRTest-LaterHiddenPen");
        var safe = AddSafeArea(scene, "CMRTest-LaterHiddenPen");
        job.RestrictArea[0] = pen;
        job.RestrictToArea = true;
        var field = Field(
            job,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.RestrictToArea)
        );

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(safe, job.RestrictArea[0]);

        job.RestrictToArea = false;
        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(pen, job.RestrictArea[0]);
    }

    [Test]
    public static void DangerModeLeavesTheRestrictionAreasOfAnimalsThatCannotBeRestrictedAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var pen = scene.AddArea("CMRTest-CowPen");
        _ = AddSafeArea(scene, "CMRTest-CowPen");
        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Cow");
        job.RestrictToArea = true;
        job.RestrictArea[0] = pen;
        var comp = job.CompsOfType<AAAAManagerJobComp>().Single();
        comp
            .Fields.Single(f =>
                f.Props.jobAreaFieldName == nameof(ManagerJob_Livestock.RestrictArea)
            )
            .UseAAAAEvacuation = true;

        comp.AllowedAreaChangeDangerMode();

        Expect.ReferencesAreEqual(pen, job.RestrictArea[0]);
    }

    [Test]
    public static void TurningTheToggleOffDuringDangerModeLeavesNoStaleSnapshotForTheNextCycle()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var home = scene.AddArea("CMRTest-Stale");
        var safe = AddSafeArea(scene, "CMRTest-Stale");
        _ = job.ClearAreas.Add(home);
        var field = Field(job, nameof(ManagerJob_Forestry.ClearAreas));

        field.AllowedAreaChangeDangerMode();
        field._useAAAAEvacuation = false;
        field.AllowedAreaChangeNormalMode();
        field._useAAAAEvacuation = true;
        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeNormalMode();

        Expect.AreEqual(1, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(home));
        Expect.IsFalse(job.ClearAreas.Contains(safe));
    }

    [Test]
    public static void TurningTheToggleOnDuringDangerModeLeavesTheAreasAloneUntilTheNextCycle()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var home = scene.AddArea("CMRTest-ToggledOn");
        var safe = AddSafeArea(scene, "CMRTest-ToggledOn");
        job.RestrictArea[0] = home;
        var field = Field(job, nameof(ManagerJob_Livestock.RestrictArea), enabled: false);

        field.AllowedAreaChangeDangerMode();
        field._useAAAAEvacuation = true;
        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, job.RestrictArea[0]);

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(safe, job.RestrictArea[0]);
        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, job.RestrictArea[0]);
    }

    [Test]
    public static void NormalModeWithoutADangerModeSnapshotLeavesASingleAreaAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-NoSnapshotSingle");
        job.HuntingGrounds = home;

        Field(job, nameof(ManagerJob_Hunting.HuntingGrounds)).AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    [Test]
    public static void NormalModeWithoutADangerModeSnapshotLeavesACollectionAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var home = scene.AddArea("CMRTest-NoSnapshot");
        _ = job.ClearAreas.Add(home);

        Field(job, nameof(ManagerJob_Forestry.ClearAreas)).AllowedAreaChangeNormalMode();
        Field(job, nameof(ManagerJob_Forestry.ClearAreas), enabled: false)
            .AllowedAreaChangeNormalMode();

        Expect.AreEqual(1, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(home));
    }

    [Test]
    public static void NormalModeWithoutADangerModeSnapshotLeavesAnArrayAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var home = scene.AddArea("CMRTest-NoSnapshotPen");
        job.RestrictArea[0] = home;

        Field(job, nameof(ManagerJob_Livestock.RestrictArea)).AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.RestrictArea[0]);
    }

    [Test]
    public static void DangerModeTwiceInARowStillRestoresTheOriginalSingleArea()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-TwiceSingle");
        _ = AddSafeArea(scene, "CMRTest-TwiceSingle");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    // Collection and array fields

    [Test]
    public static void DangerModeTwiceInARowStillRestoresTheOriginalArray()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var home = scene.AddArea("CMRTest-TwicePen");
        _ = AddSafeArea(scene, "CMRTest-TwicePen");
        job.RestrictArea[0] = home;
        var field = Field(job, nameof(ManagerJob_Livestock.RestrictArea));

        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeNormalMode();

        Expect.ReferencesAreEqual(home, job.RestrictArea[0]);
    }

    [Test]
    public static void DangerModeTwiceInARowStillRestoresTheOriginalCollection()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var homeA = scene.AddArea("CMRTest-TwiceA");
        var homeB = scene.AddArea("CMRTest-TwiceB");
        var safeA = AddSafeArea(scene, "CMRTest-TwiceA");
        _ = job.ClearAreas.Add(homeA);
        _ = job.ClearAreas.Add(homeB);
        var field = Field(job, nameof(ManagerJob_Forestry.ClearAreas));

        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeDangerMode();
        field.AllowedAreaChangeNormalMode();

        Expect.AreEqual(2, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(homeA));
        Expect.IsTrue(job.ClearAreas.Contains(homeB));
        Expect.IsFalse(job.ClearAreas.Contains(safeA));
    }

    [Test]
    public static void DangerModeSwapsEveryAreaInACollectionAndNormalModeRestoresThem()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var homeA = scene.AddArea("CMRTest-A");
        var homeB = scene.AddArea("CMRTest-B");
        var safeA = AddSafeArea(scene, "CMRTest-A");
        _ = job.ClearAreas.Add(homeA);
        _ = job.ClearAreas.Add(homeB);
        var field = Field(job, nameof(ManagerJob_Forestry.ClearAreas));

        field.AllowedAreaChangeDangerMode();

        // An area without a safe counterpart stays as it is.
        Expect.AreEqual(2, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(safeA));
        Expect.IsTrue(job.ClearAreas.Contains(homeB));
        Expect.IsFalse(job.ClearAreas.Contains(homeA));

        field.AllowedAreaChangeNormalMode();

        Expect.AreEqual(2, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(homeA));
        Expect.IsTrue(job.ClearAreas.Contains(homeB));
    }

    [Test]
    public static void DangerModeSwapsAnAreaArrayInPlace()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var home = scene.AddArea("CMRTest-Pen");
        var safe = AddSafeArea(scene, "CMRTest-Pen");
        var array = job.RestrictArea;
        array[0] = home;
        var field = Field(job, nameof(ManagerJob_Livestock.RestrictArea));

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(array, job.RestrictArea);
        Expect.ReferencesAreEqual(safe, array[0]);

        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, array[0]);
    }

    // Borrows the Logs manager's def, which has no job comps.
    private sealed class TestAreaArrayJob : ManagerJob
    {
        public Area?[] TestAreas = new Area?[1];

        public TestAreaArrayJob(Manager manager)
            : base(manager)
        {
            _def = DefDatabase<ManagerDef>.GetNamed("CM_LogsManager");
        }

        public override IEnumerable<string> Targets => [];

        public override WorkTypeDef? WorkTypeDef => null;

        public override void CleanUp(ManagerLog? jobLog = null) { }
    }

    private const string SnapshotLengthWarning = "snapshot of .* areas, but the array now has";

    // Danger mode snapshots the one-entry array, then the job gets a longer one.
    private static (
        AAAAManagerJobCompField field,
        TestAreaArrayJob job,
        Area home,
        Area safe,
        Area extra,
        List<string> warnings,
        Exception? thrown
    ) RestoreIntoALongerArray(ManagerScene scene, string label)
    {
        var job = scene.AddJob<TestAreaArrayJob>();
        var home = scene.AddArea(label);
        var safe = AddSafeArea(scene, label);
        var extra = scene.AddArea(label + "-Extra");
        job.TestAreas[0] = home;
        var field = Field(job, nameof(TestAreaArrayJob.TestAreas));

        field.AllowedAreaChangeDangerMode();
        job.TestAreas = [safe, extra];

        Exception? thrown = null;
        List<string> warnings =
        [
            .. LogCapture
                .Run(() =>
                {
                    try
                    {
                        field.AllowedAreaChangeNormalMode();
                        field.AllowedAreaChangeNormalMode();
                    }
                    catch (ArgumentOutOfRangeException ex)
                    {
                        thrown = ex;
                    }
                })
                .Where(m => m.Type == LogType.Warning)
                .Select(m => m.Message),
        ];
        return (field, job, home, safe, extra, warnings, thrown);
    }

    [Test]
    [WarningsAllowed(SnapshotLengthWarning)]
    public static void ArraySnapshotShorterThanTheArrayRestoresTheSharedPositionsAndWarnsOnce()
    {
        using var scene = new ManagerScene();
        var (_, job, home, _, extra, warnings, thrown) = RestoreIntoALongerArray(
            scene,
            "CMRTest-ShortSnapshot"
        );

        Expect.IsNull(thrown, $"Restore threw: {thrown}");
        Expect.ReferencesAreEqual(home, job.TestAreas[0]);
        Expect.ReferencesAreEqual(extra, job.TestAreas[1]);
        Expect.AreEqual(1, warnings.Count, string.Join("\n", warnings));
        Expect.IsTrue(Regex.IsMatch(warnings.FirstOrDefault() ?? "", SnapshotLengthWarning));
    }

    [Test]
    [WarningsAllowed(SnapshotLengthWarning)]
    public static void ArraySnapshotShorterThanTheArrayIsClearedForTheNextDangerMode()
    {
        using var scene = new ManagerScene();
        var (field, job, home, safe, extra, _, _) = RestoreIntoALongerArray(
            scene,
            "CMRTest-ShortSnapshotCleared"
        );
        job.TestAreas = [home, extra];

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(safe, job.TestAreas[0]);

        field.AllowedAreaChangeNormalMode();
        Expect.ReferencesAreEqual(home, job.TestAreas[0]);
        Expect.ReferencesAreEqual(extra, job.TestAreas[1]);
    }

    // Borrows the Logs manager's def, which has no job comps.
    private sealed class TestAreaCollectionJob : ManagerJob
    {
        public ICollection<Area?> TestAreas = [];

        public TestAreaCollectionJob(Manager manager)
            : base(manager)
        {
            _def = DefDatabase<ManagerDef>.GetNamed("CM_LogsManager");
        }

        public override IEnumerable<string> Targets => [];

        public override WorkTypeDef? WorkTypeDef => null;

        public override void CleanUp(ManagerLog? jobLog = null) { }
    }

    // Danger mode swaps homeA for safeA; the restore then fails after re-adding homeA.
    private static (
        AAAAManagerJobCompField field,
        TestAreaCollectionJob job,
        List<Area?> backing,
        Area homeA,
        Area homeB,
        Area safeA,
        string errors
    ) FailRestorePartway(ManagerScene scene, string labelPrefix)
    {
        var job = scene.AddJob<TestAreaCollectionJob>();
        var homeA = scene.AddArea(labelPrefix + "A");
        var homeB = scene.AddArea(labelPrefix + "B");
        var safeA = AddSafeArea(scene, labelPrefix + "A");
        job.TestAreas.Add(homeA);
        job.TestAreas.Add(homeB);
        var field = Field(job, nameof(TestAreaCollectionJob.TestAreas));

        field.AllowedAreaChangeDangerMode();
        var backing = job.TestAreas.ToList();
        job.TestAreas = new FlakyCollection<Area?>(backing, failAfter: 1, failOnce: true);

        var errors = CaptureErrors(() => field.AllowedAreaChangeNormalMode());
        return (field, job, backing, homeA, homeB, safeA, errors);
    }

    [Test]
    [ErrorsAllowed("Error while restoring job area")]
    public static void FailedCollectionRestoreRollsBackToTheSafeAreas()
    {
        using var scene = new ManagerScene();
        var (_, _, backing, homeA, homeB, safeA, errors) = FailRestorePartway(
            scene,
            "CMRTest-FailedRestore"
        );

        Expect.AreEqual(2, backing.Count);
        Expect.IsTrue(backing.Contains(safeA));
        Expect.IsTrue(backing.Contains(homeB));
        Expect.IsFalse(backing.Contains(homeA));
        Expect.IsTrue(errors.Contains("Error while restoring job area", StringComparison.Ordinal));
        Expect.IsFalse(errors.Contains("changing job area", StringComparison.Ordinal));
    }

    [Test]
    [ErrorsAllowed("Error while restoring job area")]
    public static void FailedCollectionRestoreKeepsTheSnapshotForTheNextNormalMode()
    {
        using var scene = new ManagerScene();
        var (field, job, backing, homeA, homeB, safeA, _) = FailRestorePartway(
            scene,
            "CMRTest-RetryRestore"
        );

        job.TestAreas = backing;
        field.AllowedAreaChangeNormalMode();

        Expect.AreEqual(2, job.TestAreas.Count);
        Expect.IsTrue(job.TestAreas.Contains(homeA));
        Expect.IsTrue(job.TestAreas.Contains(homeB));
        Expect.IsFalse(job.TestAreas.Contains(safeA));
    }

    // Misconfigured fields

    private static string CaptureErrors(Action action) =>
        string.Join("\n", LogCapture.Errors(action));

    [Test]
    [ErrorsAllowed("Could not find field")]
    public static void UnknownAreaFieldIsReportedByNameAndLeavesTheJobAlone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-Unknown");
        job.HuntingGrounds = home;
        AAAAManagerJobCompField field = null!;

        var errors = CaptureErrors(() => field = Field(job, "CMRTestNoSuchField"));

        Expect.IsTrue(errors.Contains("'CMRTestNoSuchField'", StringComparison.Ordinal));

        field.AllowedAreaChangeDangerMode();
        Expect.ReferencesAreEqual(home, job.HuntingGrounds);
    }

    // The job's fields are looked up once, when the field is initialized, not on every use.
    [Test]
    [ErrorsAllowed("Could not find field")]
    public static void UnknownAreaFieldIsNotLookedUpAgainOnUse()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        AAAAManagerJobCompField field = null!;
        _ = CaptureErrors(() => field = Field(job, "CMRTestNoSuchField"));

        var errors = CaptureErrors(() =>
        {
            field.AllowedAreaChangeDangerMode();
            field.AllowedAreaChangeNormalMode();
        });

        Expect.AreEqual("", errors);
    }

    [Test]
    [ErrorsAllowed("is of type")]
    public static void WrongTypedBooleanFieldIsReportedUnderItsOwnName()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");

        var errors = CaptureErrors(() =>
            Field(
                job,
                nameof(ManagerJob_Forestry.ClearAreas),
                hideIfFieldWithNameIsFalse: nameof(ManagerJob_Forestry.LoggingArea)
            )
        );

        Expect.IsTrue(
            errors.Contains(
                $"'{nameof(ManagerJob_Forestry.LoggingArea)}'",
                StringComparison.Ordinal
            )
        );
        Expect.IsFalse(
            errors.Contains($"'{nameof(ManagerJob_Forestry.ClearAreas)}'", StringComparison.Ordinal)
        );
    }

    [Test]
    [ErrorsAllowed("is of type")]
    public static void WrongTypedBooleanFieldIsNotLookedUpAgainOnEachFrame()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        AAAAManagerJobCompField field = null!;
        _ = CaptureErrors(() =>
            field = Field(
                job,
                nameof(ManagerJob_Forestry.ClearAreas),
                hideIfFieldWithNameIsFalse: nameof(ManagerJob_Forestry.LoggingArea)
            )
        );
        var pos = Vector2.zero;

        var errors = CaptureErrors(() =>
            field.RenderSectionPostfix("other", "other", ref pos, 100f)
        );

        Expect.AreEqual("", errors);
    }

    // Hide-if fields

    [Test]
    public static void HideIfFalseFieldFollowsTheJobsCurrentValue()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var field = Field(
            job,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.RestrictToArea)
        );

        job.RestrictToArea = false;
        Expect.IsTrue(field.IsHidden());

        job.RestrictToArea = true;
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    public static void HideIfTrueFieldFollowsTheJobsCurrentValue()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var field = Field(
            job,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsTrue: nameof(ManagerJob_Livestock.RestrictToArea)
        );

        job.RestrictToArea = true;
        Expect.IsTrue(field.IsHidden());

        job.RestrictToArea = false;
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    public static void HideIfTrueCanNameABooleanProperty()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var field = Field(
            job,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsTrue: nameof(ManagerJob_Livestock.AnimalsCannotBeRestricted)
        );

        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Cow");
        Expect.IsTrue(field.IsHidden());

        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Husky");
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    [ErrorsAllowed("is of type")]
    public static void WrongTypedHideIfPropertyIsReportedAndLeavesTheToggleShown()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        AAAAManagerJobCompField field = null!;

        var errors = CaptureErrors(() =>
            field = Field(
                job,
                nameof(ManagerJob_Forestry.ClearAreas),
                hideIfFieldWithNameIsTrue: nameof(ManagerJob_Forestry.Type)
            )
        );

        Expect.IsTrue(
            errors.Contains($"'{nameof(ManagerJob_Forestry.Type)}'", StringComparison.Ordinal)
        );
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    public static void ShowIfFieldFollowsTheJobsCurrentValue()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var field = Field(
            job,
            nameof(ManagerJob_Forestry.ClearAreas),
            showIfFieldWithName: "_type",
            showIfFieldValue: nameof(ManagerJob_Forestry.ForestryJobType.ClearArea)
        );

        job.Type = ManagerJob_Forestry.ForestryJobType.Logging;
        Expect.IsTrue(field.IsHidden());

        job.Type = ManagerJob_Forestry.ForestryJobType.ClearArea;
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    [ErrorsAllowed("Could not find field 'CMRTestNoSuchField'")]
    public static void MissingShowIfFieldIsReportedAndLeavesTheToggleShown()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        AAAAManagerJobCompField field = null!;

        var errors = CaptureErrors(() =>
            field = Field(
                job,
                nameof(ManagerJob_Forestry.ClearAreas),
                showIfFieldWithName: "CMRTestNoSuchField",
                showIfFieldValue: "ClearArea"
            )
        );

        Expect.IsTrue(errors.Contains("'CMRTestNoSuchField'", StringComparison.Ordinal));
        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    public static void FieldWithoutHideIfFieldsIsNeverHidden()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var field = Field(job, nameof(ManagerJob_Livestock.RestrictArea));

        Expect.IsFalse(field.IsHidden());
    }

    [Test]
    public static void HideIfFieldReadsItsOwnJobWhenTheAccessorIsShared()
    {
        using var scene = new ManagerScene();
        var shownJob = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var hiddenJob = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        shownJob.RestrictToArea = true;
        hiddenJob.RestrictToArea = false;

        var shown = Field(
            shownJob,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.RestrictToArea)
        );
        var hidden = Field(
            hiddenJob,
            nameof(ManagerJob_Livestock.RestrictArea),
            hideIfFieldWithNameIsFalse: nameof(ManagerJob_Livestock.RestrictToArea)
        );

        Expect.IsFalse(shown.IsHidden());
        Expect.IsTrue(hidden.IsHidden());
    }

    [Test]
    public static void BooleanFieldAccessorIsCompiledOncePerField()
    {
        var fieldInfo = AccessTools.Field(
            typeof(ManagerJob_Livestock),
            nameof(ManagerJob_Livestock.RestrictToArea)
        )!;

        Expect.ReferencesAreEqual(
            AAAAManagerJobCompField.GetBooleanFieldRef(fieldInfo),
            AAAAManagerJobCompField.GetBooleanFieldRef(fieldInfo)
        );
    }

    // Watcher postfixes

    [Test]
    public static void WatcherMethodsArePatchedByThisIntegration()
    {
        var owner = $"{ColonyManagerReduxMod.PackageId}.AAAA";

        foreach (
            var method in new[]
            {
                AccessTools.Method(typeof(Watcher), nameof(Watcher.AllowedAreaChangeDangerMode))!,
                AccessTools.Method(typeof(Watcher), nameof(Watcher.AllowedAreaChangeNormalMode))!,
            }
        )
        {
            var patches = Harmony.GetPatchInfo(method);
            Expect.IsNotNull(patches);
            Expect.IsTrue(patches?.Postfixes.Any(p => p.owner == owner) ?? false, method.Name);
        }
    }

    [Test]
    public static void PostfixesNotifyEveryJobCompOnTheMap()
    {
        using var scene = new ManagerScene();
        var hunting = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var forestry = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var home = scene.AddArea("CMRTest-Watched");
        var safe = AddSafeArea(scene, "CMRTest-Watched");
        hunting.HuntingGrounds = home;
        forestry.LoggingArea = home;
        var comps = new ManagerJob[] { hunting, forestry }
            .SelectMany(j => j.CompsOfType<AAAAManagerJobComp>())
            .ToList();
        Expect.IsNotEmpty(comps, "The integration adds no AAAA comp to the jobs.");
        foreach (var field in comps.SelectMany(c => c.Fields))
        {
            field._useAAAAEvacuation = true;
        }

        AllowedAreaAutomaticAdapter_Watcher_AllowedAreaChangeDangerMode_Patches.Postfix(scene.Map);
        Expect.ReferencesAreEqual(safe, hunting.HuntingGrounds);
        Expect.ReferencesAreEqual(safe, forestry.LoggingArea);

        AllowedAreaAutomaticAdapter_Watcher_AllowedAreaChangeNormalMode_Patches.Postfix(scene.Map);
        Expect.ReferencesAreEqual(home, hunting.HuntingGrounds);
        Expect.ReferencesAreEqual(home, forestry.LoggingArea);
    }

    // Areas deleted during danger mode

    private static void EnableEvacuation(ManagerJob job)
    {
        var comps = job.CompsOfType<AAAAManagerJobComp>().ToList();
        Expect.IsNotEmpty(comps, "The integration adds no AAAA comp to the job.");
        foreach (var field in comps.SelectMany(c => c.Fields))
        {
            field._useAAAAEvacuation = true;
        }
    }

    private static void DangerMode(ManagerScene scene) =>
        AllowedAreaAutomaticAdapter_Watcher_AllowedAreaChangeDangerMode_Patches.Postfix(scene.Map);

    private static void NormalMode(ManagerScene scene) =>
        AllowedAreaAutomaticAdapter_Watcher_AllowedAreaChangeNormalMode_Patches.Postfix(scene.Map);

    [Test]
    public static void SingleAreaDeletedDuringDangerModeIsNotRestored()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-DeletedSingle");
        _ = AddSafeArea(scene, "CMRTest-DeletedSingle");
        job.HuntingGrounds = home;
        EnableEvacuation(job);

        DangerMode(scene);
        home.Delete();
        NormalMode(scene);

        Expect.IsNull(job.HuntingGrounds);
    }

    [Test]
    public static void CollectionAreaDeletedDuringDangerModeIsNotRestored()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var homeA = scene.AddArea("CMRTest-DeletedA");
        var homeB = scene.AddArea("CMRTest-DeletedB");
        var safeA = AddSafeArea(scene, "CMRTest-DeletedA");
        _ = job.ClearAreas.Add(homeA);
        _ = job.ClearAreas.Add(homeB);
        EnableEvacuation(job);

        DangerMode(scene);
        homeA.Delete();
        NormalMode(scene);

        Expect.AreEqual(1, job.ClearAreas.Count);
        Expect.IsTrue(job.ClearAreas.Contains(homeB));
        Expect.IsFalse(job.ClearAreas.Contains(homeA));
        Expect.IsFalse(job.ClearAreas.Contains(safeA));
        Expect.IsFalse(job.ClearAreas.Contains(null!));
    }

    [Test]
    public static void OnlyCollectionAreaDeletedDuringDangerModeStillRestoresTheCollection()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var home = scene.AddArea("CMRTest-DeletedOnly");
        var safe = AddSafeArea(scene, "CMRTest-DeletedOnly");
        _ = job.ClearAreas.Add(home);
        EnableEvacuation(job);

        DangerMode(scene);
        home.Delete();
        NormalMode(scene);

        Expect.AreEqual(0, job.ClearAreas.Count);
        Expect.IsFalse(job.ClearAreas.Contains(safe));
    }

    [Test]
    public static void ArrayAreaDeletedDuringDangerModeIsNotRestoredAndPositionsStayAligned()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var doomed = scene.AddArea("CMRTest-DeletedPen");
        var survivor = scene.AddArea("CMRTest-SurvivingPen");
        _ = AddSafeArea(scene, "CMRTest-DeletedPen");
        job.RestrictArea[0] = doomed;
        job.RestrictArea[1] = survivor;
        EnableEvacuation(job);

        DangerMode(scene);
        doomed.Delete();
        NormalMode(scene);

        Expect.IsNull(job.RestrictArea[0]);
        Expect.ReferencesAreEqual(survivor, job.RestrictArea[1]);
    }

    // Job log

    private static List<string> DangerModeDetails(AAAAManagerJobCompField field)
    {
        List<string> details = [];
        field.AllowedAreaChangeDangerMode(details);
        return details;
    }

    private static List<string> NormalModeDetails(AAAAManagerJobCompField field)
    {
        List<string> details = [];
        field.AllowedAreaChangeNormalMode(details);
        return details;
    }

    private static string Unrestricted => "NoAreaAllowed".Translate();

    private static void ExpectLines(IEnumerable<string> expected, IEnumerable<string> actual)
    {
        List<string> expectedLines = [.. expected];
        List<string> actualLines = [.. actual];
        Expect.IsTrue(
            expectedLines.SequenceEqual(actualLines),
            $"Expected:\n{string.Join("\n", expectedLines)}\nActual:\n{string.Join("\n", actualLines)}"
        );
    }

    private static void ExpectHasLine(List<string> lines, string line) =>
        Expect.IsTrue(lines.Contains(line), $"'{line}' missing from:\n{string.Join("\n", lines)}");

    [Test]
    public static void SingleAreaSwapAndRestoreAreLogged()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-LogSingle");
        var safe = AddSafeArea(scene, "CMRTest-LogSingle");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        ExpectLines(
            [LanguageData.AAAA.Logs.MovedToSafeArea(home.Label, safe.Label).ToString()],
            DangerModeDetails(field)
        );
        ExpectLines(
            [LanguageData.AAAA.Logs.MovedBack(safe.Label, home.Label).ToString()],
            NormalModeDetails(field)
        );
    }

    [Test]
    public static void MissingSafeAreaIsLoggedAndItsRestoreIsNot()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-LogNoSafe");
        job.HuntingGrounds = home;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        ExpectLines(
            [LanguageData.AAAA.Logs.NoSafeArea(home.Label).ToString()],
            DangerModeDetails(field)
        );
        Expect.IsEmpty(NormalModeDetails(field));
    }

    [Test]
    public static void UnrestrictedSingleAreaIsLoggedByTheUnrestrictedLabel()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        job.HuntingGrounds = null;
        var field = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));

        ExpectLines(
            [LanguageData.AAAA.Logs.NoSafeArea(Unrestricted).ToString()],
            DangerModeDetails(field)
        );
    }

    [Test]
    public static void CollectionSwapAndRestoreAreLoggedPerArea()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var homeA = scene.AddArea("CMRTest-LogA");
        var homeB = scene.AddArea("CMRTest-LogB");
        var safeA = AddSafeArea(scene, "CMRTest-LogA");
        _ = job.ClearAreas.Add(homeA);
        _ = job.ClearAreas.Add(homeB);
        var field = Field(job, nameof(ManagerJob_Forestry.ClearAreas));

        var dangerDetails = DangerModeDetails(field);
        Expect.AreEqual(2, dangerDetails.Count, string.Join("\n", dangerDetails));
        ExpectHasLine(
            dangerDetails,
            LanguageData.AAAA.Logs.MovedToSafeArea(homeA.Label, safeA.Label).ToString()
        );
        ExpectHasLine(dangerDetails, LanguageData.AAAA.Logs.NoSafeArea(homeB.Label).ToString());

        ExpectLines(
            [LanguageData.AAAA.Logs.Restored(homeA.Label).ToString()],
            NormalModeDetails(field)
        );
    }

    [Test]
    public static void ArraySwapAndRestoreAreLoggedPerPosition()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<TestAreaArrayJob>();
        var home = scene.AddArea("CMRTest-LogPen");
        var safe = AddSafeArea(scene, "CMRTest-LogPen");
        job.TestAreas[0] = home;
        var field = Field(job, nameof(TestAreaArrayJob.TestAreas));

        ExpectLines(
            [LanguageData.AAAA.Logs.MovedToSafeArea(home.Label, safe.Label).ToString()],
            DangerModeDetails(field)
        );
        ExpectLines(
            [LanguageData.AAAA.Logs.MovedBack(safe.Label, home.Label).ToString()],
            NormalModeDetails(field)
        );
    }

    [Test]
    public static void DisabledOrAlreadySwappedFieldLogsNothing()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-LogQuiet");
        _ = AddSafeArea(scene, "CMRTest-LogQuiet");
        job.HuntingGrounds = home;

        var disabled = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds), enabled: false);
        Expect.IsEmpty(DangerModeDetails(disabled));
        Expect.IsEmpty(NormalModeDetails(disabled));

        var enabled = Field(job, nameof(ManagerJob_Hunting.HuntingGrounds));
        _ = DangerModeDetails(enabled);
        Expect.IsEmpty(DangerModeDetails(enabled));
    }

    [Test]
    public static void ModeChangesAddOneJobLogEntryPerAffectedJob()
    {
        using var scene = new ManagerScene();
        var hunting = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var forestry = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var home = scene.AddArea("CMRTest-LogWatched");
        var safe = AddSafeArea(scene, "CMRTest-LogWatched");
        hunting.HuntingGrounds = home;
        forestry.LoggingArea = home;
        EnableEvacuation(hunting);
        foreach (var field in forestry.CompsOfType<AAAAManagerJobComp>().SelectMany(c => c.Fields))
        {
            field._useAAAAEvacuation = false;
        }

        DangerMode(scene);
        var dangerLogs = scene.NewLogs.ToList();
        Expect.AreEqual(1, dangerLogs.Count, "Only the job with evacuation turned on logs.");
        Expect.IsTrue(dangerLogs[0].IsForJob(hunting));
        Expect.AreEqual(
            LanguageData.AAAA.Logs.DangerMode(hunting.Label).ToString().CapitalizeFirst(),
            dangerLogs[0].JobLabelCap
        );
        ExpectLines(
            [LanguageData.AAAA.Logs.MovedToSafeArea(home.Label, safe.Label).ToString()],
            dangerLogs[0].Details.Select(d => d.Text)
        );

        NormalMode(scene);
        var normalLogs = scene.NewLogs.Except(dangerLogs).ToList();
        Expect.AreEqual(1, normalLogs.Count);
        Expect.IsTrue(normalLogs[0].IsForJob(hunting));
        Expect.AreEqual(
            LanguageData.AAAA.Logs.NormalMode(hunting.Label).ToString().CapitalizeFirst(),
            normalLogs[0].JobLabelCap
        );
        ExpectLines(
            [LanguageData.AAAA.Logs.MovedBack(safe.Label, home.Label).ToString()],
            normalLogs[0].Details.Select(d => d.Text)
        );
    }

    [Test]
    public static void RepeatedJobLogLinesAreMerged()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        for (var i = 0; i < job.RestrictArea.Length; i++)
        {
            job.RestrictArea[i] = null;
        }
        job.RestrictToArea = true;
        EnableEvacuation(job);

        DangerMode(scene);

        var log = scene.NewLogs.Single(l => l.IsForJob(job));
        var details = log.Details.Select(d => d.Text).ToList();
        ExpectLines(details.Distinct(), details);
        ExpectHasLine(details, LanguageData.AAAA.Logs.NoSafeArea(Unrestricted).ToString());
    }

    // Saving and loading during danger mode

    private static T SaveAndLoadDuringDangerMode<T>(ManagerScene scene, T job, params Area[] areas)
        where T : ManagerJob
    {
        EnableEvacuation(job);
        DangerMode(scene);
        return (T)ScribeRoundTrip.RoundTripJobs(scene.Manager, [job], areas).Single();
    }

    private static void NormalMode(ManagerJob job)
    {
        foreach (var comp in job.CompsOfType<AAAAManagerJobComp>())
        {
            comp.AllowedAreaChangeNormalMode();
        }
    }

    [Test]
    public static void SingleAreaSnapshotSurvivesASaveDuringDangerMode()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var home = scene.AddArea("CMRTest-SavedSingle");
        var safe = AddSafeArea(scene, "CMRTest-SavedSingle");
        job.HuntingGrounds = home;

        var loaded = SaveAndLoadDuringDangerMode(scene, job, home, safe);
        Expect.ReferencesAreEqual(safe, loaded.HuntingGrounds);
        NormalMode(loaded);

        Expect.ReferencesAreEqual(home, loaded.HuntingGrounds);
    }

    [Test]
    public static void UnrestrictedSingleAreaSnapshotSurvivesASaveDuringDangerMode()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Hunting>("CM_HuntingManager");
        var safe = AddSafeArea(scene, "NoAreaAllowed".Translate());
        job.HuntingGrounds = null;

        var loaded = SaveAndLoadDuringDangerMode(scene, job, safe);
        Expect.ReferencesAreEqual(safe, loaded.HuntingGrounds);
        NormalMode(loaded);

        Expect.IsNull(loaded.HuntingGrounds);
    }

    [Test]
    public static void CollectionSnapshotSurvivesASaveDuringDangerMode()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Forestry>("CM_ForestryManager");
        var homeA = scene.AddArea("CMRTest-SavedA");
        var homeB = scene.AddArea("CMRTest-SavedB");
        var safeA = AddSafeArea(scene, "CMRTest-SavedA");
        job.Type = ManagerJob_Forestry.ForestryJobType.ClearArea;
        _ = job.ClearAreas.Add(homeA);
        _ = job.ClearAreas.Add(homeB);

        var loaded = SaveAndLoadDuringDangerMode(scene, job, homeA, homeB, safeA);
        Expect.IsTrue(loaded.ClearAreas.Contains(safeA));
        NormalMode(loaded);

        Expect.AreEqual(2, loaded.ClearAreas.Count);
        Expect.IsTrue(loaded.ClearAreas.Contains(homeA));
        Expect.IsTrue(loaded.ClearAreas.Contains(homeB));
        Expect.IsFalse(loaded.ClearAreas.Contains(safeA));
    }

    // The snapshot's empty slots must survive too, or the restore runs off its end.
    [Test]
    public static void ArraySnapshotSurvivesASaveDuringDangerModeWithItsPositions()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var pen = scene.AddArea("CMRTest-SavedPen");
        var otherPen = scene.AddArea("CMRTest-SavedOtherPen");
        var safe = AddSafeArea(scene, "CMRTest-SavedPen");
        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Husky");
        job.RestrictToArea = true;
        job.RestrictArea[0] = pen;
        job.RestrictArea[2] = otherPen;

        var loaded = SaveAndLoadDuringDangerMode(scene, job, pen, otherPen, safe);
        Expect.ReferencesAreEqual(safe, loaded.RestrictArea[0]);
        NormalMode(loaded);

        Expect.ReferencesAreEqual(pen, loaded.RestrictArea[0]);
        Expect.IsNull(loaded.RestrictArea[1]);
        Expect.ReferencesAreEqual(otherPen, loaded.RestrictArea[2]);
    }
}
