// GravshipJobTransferSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml.Linq;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Manager job that records the transfer hooks it receives and can be told to fail in them.
/// </summary>
internal sealed class TestTransferJob(Manager manager) : TestManagerJob(manager)
{
    public List<string> Calls { get; } = [];
    public bool NonTransferable { get; set; }
    public bool ThrowOnPreExport { get; set; }
    public bool ThrowOnExposeData { get; set; }

    /// <summary>
    /// Makes saving write an invalid XML node name, which fails the whole file.
    /// </summary>
    public bool BreakWriterOnExposeData { get; set; }
    public bool ThrowOnPreImport { get; set; }
    public bool InTrackerDuringPreImport { get; private set; }
    public bool InTrackerDuringPostImport { get; private set; }
    public int TrackerJobCountDuringPreImport { get; private set; }

    public bool UnusedAutoCreated { get; set; }

    public override bool IsTransferable => !NonTransferable;

    public override bool IsUnusedAutoCreatedJob => UnusedAutoCreated;

    public override void PreExport()
    {
        Calls.Add(nameof(PreExport));
        if (ThrowOnPreExport)
        {
            throw new InvalidOperationException("PreExport failed on purpose");
        }
    }

    public override void PostExport() => Calls.Add(nameof(PostExport));

    public override void ExposeData()
    {
        if (ThrowOnExposeData && Scribe.mode == LoadSaveMode.Saving)
        {
            throw new InvalidOperationException("ExposeData failed on purpose");
        }
        if (BreakWriterOnExposeData && Scribe.mode == LoadSaveMode.Saving)
        {
            _ = Scribe.saver.EnterNode("not a valid node name");
        }
        base.ExposeData();
    }

    public override void PreImport()
    {
        Calls.Add(nameof(PreImport));
        InTrackerDuringPreImport = Manager.JobTracker.HasJob(this);
        TrackerJobCountDuringPreImport = Manager.JobTracker.Jobs.Count();
        if (ThrowOnPreImport)
        {
            throw new InvalidOperationException("PreImport failed on purpose");
        }
    }

    public override void PostImport()
    {
        Calls.Add(nameof(PostImport));
        InTrackerDuringPostImport = Manager.JobTracker.HasJob(this);
    }
}

/// <summary>
/// The job export at gravship takeoff, the load and apply steps at landing, and how the manager
/// database component carries the bytes through a save.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class GravshipJobTransferSceneTests
{
    private const string PreExportError = "during PreExport";
    private const string SerializeError = "Failed to serialize job list";
    private const string LoadError = "Failed to load job list";
    private const string ImportError = "while being imported";

    private static CompManagerDatabase? MakeDatabaseComp(out Thing? thing)
    {
        var def = DefDatabase<ThingDef>.GetNamedSilentFail("CM_ManagerDatabase");
        if (def == null)
        {
            thing = null;
            return null;
        }
        thing = ThingMaker.MakeThing(def);
        return thing.TryGetComp<CompManagerDatabase>();
    }

    private static CompManagerDatabase RequireComp()
    {
        var comp = MakeDatabaseComp(out _);
        Expect.IsNotNull(comp, "Odyssey's manager database def must be present.");
        return comp!;
    }

    private static TestTransferJob AddJob(ManagerScene scene) => scene.Register(NewJob(scene));

    private static TestTransferJob NewJob(ManagerScene scene) => new(scene.Manager);

    private static List<ManagerJob> Load(byte[] bytes, Manager manager)
    {
        var comp = RequireComp();
        comp.JobTransferData = bytes;
        return Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(comp, manager);
    }

    private static List<ManagerJob> ExportAndLoad(ManagerScene scene) =>
        Load(
            Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager),
            scene.Manager
        );

    private static void Apply(
        GravshipLandingAction action,
        ManagerScene scene,
        List<ManagerJob> local,
        List<ManagerJob> gravship,
        Action? ask = null
    ) =>
        Verse_WorldComponent_GravshipController_LandingEnded.ApplyLandingAction(
            action,
            scene.Manager,
            local,
            gravship,
            ask ?? (() => { })
        );

    // GRAV-1

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void OnlyTransferableJobsAreExported()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);
        var skipped = AddJob(scene);
        skipped.NonTransferable = true;

        var loaded = ExportAndLoad(scene);

        Expect.AreEqual(1, loaded.Count);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void PowerJobIsExportedDuringTakeoff()
    {
        using var scene = new ManagerScene();
        _ = scene.AddJob<ManagerJob_Power>("CM_PowerManager");

        var loaded = ExportAndLoad(scene);

        Expect.AreEqual(1, loaded.Count);
        Expect.IsTrue(loaded[0] is ManagerJob_Power);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void UnusedAutoCreatedPowerJobLandsUnusedAndNotConflicting()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        job.AutoCreated = true;

        var loaded = ExportAndLoad(scene);

        Expect.IsTrue(loaded.Single().IsUnusedAutoCreatedJob);
        Expect.AreEqual(
            0,
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount(loaded)
        );
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void TradingJobFindsItsStockAreaByNameOnTheLandingMap()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        var departureArea = scene.AddArea("CMRTest-stock");
        job.StockArea = departureArea;

        var bytes = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(
            scene.Manager
        );
        // The landing map has its own area of the same name, with a different load ID.
        departureArea.SetLabel("CMRTest-departed");
        var landingArea = scene.AddArea("CMRTest-stock");
        var loaded = (ManagerJob_Trading)Load(bytes, scene.Manager).Single();

        Expect.ReferencesAreEqual(landingArea, loaded.StockArea);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void TradingJobWithoutAStockAreaLandsWithoutOne()
    {
        using var scene = new ManagerScene();
        _ = scene.AddJob<ManagerJob_Trading>("CM_TradingManager");
        _ = scene.AddArea("CMRTest-stock");

        var loaded = (ManagerJob_Trading)ExportAndLoad(scene).Single();

        Expect.IsNull(loaded.StockArea);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void LivestockJobsExportedTogetherEachKeepTheirOwnRestrictionAreas()
    {
        using var scene = new ManagerScene();
        var muffaloArea = scene.AddArea("CMRTest-muffalo");
        var cowArea = scene.AddArea("CMRTest-cow");
        AddLivestockJob(scene, PawnKindDefOf.Muffalo, muffaloArea);
        AddLivestockJob(scene, DefDatabase<PawnKindDef>.GetNamed("Cow"), cowArea);

        var loaded = ExportAndLoad(scene).Cast<ManagerJob_Livestock>().ToList();

        Expect.AreEqual(2, loaded.Count);
        foreach (var job in loaded)
        {
            var expected =
                job.TriggerPawnKind.pawnKind == PawnKindDefOf.Muffalo ? muffaloArea : cowArea;
            foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
            {
                Expect.ReferencesAreEqual(expected, job.RestrictArea[(int)ageAndSex]);
            }
        }
    }

    private static void AddLivestockJob(ManagerScene scene, PawnKindDef kind, Area area)
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.TriggerPawnKind.pawnKind = kind;
        job.RestrictToArea = true;
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            job.RestrictArea[(int)ageAndSex] = area;
        }
    }

    // An exported reference to a trader can't be resolved on landing, and the warning that logs
    // fails the test.
    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void TradingJobLeavesItsSuppressedTradersBehind()
    {
        using var scene = new TradeScene();
        var ship = scene.AddTradeShip((ThingDefOf.Steel, 10));
        var trader = scene.AddCaravanTraderAtTravelDestination((ThingDefOf.Steel, 10));
        scene.Job.MarkSuppressed(ship);
        scene.Job.MarkSuppressed(trader);

        var loaded = (ManagerJob_Trading)ExportAndLoad(scene.Scene).Single();

        Expect.IsFalse(loaded.IsSuppressed(ship));
        Expect.IsFalse(loaded.IsSuppressed(trader));
        Expect.IsTrue(scene.Job.IsSuppressed(ship), "Exporting leaves the original job alone.");
        Expect.IsTrue(scene.Job.IsSuppressed(trader), "Exporting leaves the original job alone.");
    }

    [Test]
    public static void PreAndPostExportRunOncePerExportedJob()
    {
        using var scene = new ManagerScene();
        var exported = AddJob(scene);
        var skipped = AddJob(scene);
        skipped.NonTransferable = true;

        _ = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager);

        Expect.AreEqual(2, exported.Calls.Count);
        Expect.AreEqual(nameof(ManagerJob.PreExport), exported.Calls[0]);
        Expect.AreEqual(nameof(ManagerJob.PostExport), exported.Calls[1]);
        Expect.AreEqual(0, skipped.Calls.Count);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    [ErrorsAllowed(PreExportError)]
    public static void ThrowingPreExportIsLoggedAndTheJobIsStillWritten()
    {
        using var scene = new ManagerScene();
        var job = AddJob(scene);
        job.ThrowOnPreExport = true;

        var loaded = ExportAndLoad(scene);

        Expect.AreEqual(1, loaded.Count);
        Expect.IsTrue(job.Calls.Contains(nameof(ManagerJob.PostExport)));
    }

    [Test]
    [ErrorsAllowed(SerializeError, "ExposeData failed on purpose")]
    public static void ScribeStateIsRestoredWhenAJobThrowsWhileScribing()
    {
        using var scene = new ManagerScene();
        AddJob(scene).ThrowOnExposeData = true;

        _ = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager);

        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void ScribeStateIsRestoredAfterAnExport()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);

        _ = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager);

        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void ExportRestoresThePreviousSameMapDataFlag()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);
        scene.Manager.ScribeSameMapData = false;
        try
        {
            _ = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(
                scene.Manager
            );

            Expect.IsFalse(scene.Manager.ScribeSameMapData);
        }
        finally
        {
            scene.Manager.ScribeSameMapData = true;
        }
    }

    [Test]
    public static void ExportedBytesAreExactlyTheXmlDocument()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);

        var bytes = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(
            scene.Manager
        );

        Expect.IsTrue(bytes.Length > 0);
        Expect.IsTrue(bytes[^1] != 0, "Exported data ends in a NUL byte.");
        Expect.IsFalse(Array.IndexOf(bytes, (byte)0) >= 0, "Exported data contains NUL bytes.");
        using var stream = new MemoryStream(bytes);
        var document = XDocument.Load(stream);
        Expect.IsNotNull(document.Root);
    }

    // GRAV-2

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void ExportedJobsLoadBackWithTheirManager()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);
        _ = AddJob(scene);

        var loaded = ExportAndLoad(scene);

        Expect.AreEqual(2, loaded.Count);
        Expect.IsTrue(loaded.All(j => j is TestTransferJob));
        Expect.IsTrue(loaded.All(j => ReferenceEquals(j.Manager, scene.Manager)));
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void ExportingNoJobsLoadsBackAnEmptyList()
    {
        using var scene = new ManagerScene();

        var loaded = ExportAndLoad(scene);

        Expect.IsNotNull(loaded);
        Expect.AreEqual(0, loaded.Count);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void LoadingClearsTheTransferDataAndRestoresScribeState()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);
        var comp = RequireComp();
        comp.JobTransferData =
            Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager);

        _ = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(comp, scene.Manager);

        Expect.IsNull(comp.JobTransferData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    [ErrorsAllowed(LoadError, "XmlException", "root level", "Exception")]
    public static void LoadingGarbageImportsNothingAndCleansUp()
    {
        using var scene = new ManagerScene();
        var comp = RequireComp();
        comp.JobTransferData = System.Text.Encoding.UTF8.GetBytes("this is not xml");

        var loaded = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(
            comp,
            scene.Manager
        );

        Expect.AreEqual(0, loaded.Count);
        Expect.IsNull(comp.JobTransferData);
        Expect.IsTrue(scene.Manager.ScribeSameMapData);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void LoadingRestoresThePreviousSameMapDataFlag()
    {
        using var scene = new ManagerScene();
        _ = AddJob(scene);
        var comp = RequireComp();
        comp.JobTransferData =
            Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(scene.Manager);
        scene.Manager.ScribeSameMapData = false;
        try
        {
            _ = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(comp, scene.Manager);

            Expect.IsFalse(scene.Manager.ScribeSameMapData);
        }
        finally
        {
            scene.Manager.ScribeSameMapData = true;
        }
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    [ErrorsAllowed(LoadError, "XmlException", "root level", "Exception")]
    public static void FailedLoadLogsUnderLandingEnded()
    {
        using var scene = new ManagerScene();
        var comp = RequireComp();
        comp.JobTransferData = System.Text.Encoding.UTF8.GetBytes("this is not xml");
        var messages = ManagerScene.CaptureErrors(() =>
            _ = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(comp, scene.Manager)
        );

        Expect.IsTrue(
            messages.Any(m =>
                m.Contains(
                    $"GravshipController.LandingEnded: {LoadError}",
                    StringComparison.Ordinal
                )
            ),
            string.Join("\n", messages)
        );
    }

    [Test]
    public static void ImportAddsJobsBetweenPreAndPostImport()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);

        Apply(GravshipLandingAction.Import, scene, [], [job]);

        Expect.AreEqual(2, job.Calls.Count);
        Expect.AreEqual(nameof(ManagerJob.PreImport), job.Calls[0]);
        Expect.AreEqual(nameof(ManagerJob.PostImport), job.Calls[1]);
        Expect.IsFalse(job.InTrackerDuringPreImport);
        Expect.IsTrue(job.InTrackerDuringPostImport);
    }

    [Test]
    [ErrorsAllowed(ImportError, "PreImport failed on purpose")]
    public static void ImportContinuesWithTheNextJobWhenOneThrows()
    {
        using var scene = new ManagerScene();
        var broken = NewJob(scene);
        broken.ThrowOnPreImport = true;
        var fine = NewJob(scene);

        Apply(GravshipLandingAction.Import, scene, [], [broken, fine]);

        Expect.IsFalse(scene.Manager.JobTracker.HasJob(broken));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(fine));
    }

    [Test]
    public static void KeepLocalOnlyLeavesTheTrackerUntouched()
    {
        using var scene = new ManagerScene();
        var local = AddJob(scene);
        var gravship = NewJob(scene);

        Apply(GravshipLandingAction.KeepLocalOnly, scene, [local], [gravship]);

        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(local));
        Expect.AreEqual(0, local.CleanUpCount);
        Expect.AreEqual(0, gravship.Calls.Count);
    }

    [Test]
    public static void KeepGravshipOnlyDeletesLocalJobsWithCleanUpAndImportsTheRest()
    {
        using var scene = new ManagerScene();
        var local = AddJob(scene);
        var gravship = NewJob(scene);

        Apply(GravshipLandingAction.KeepGravshipOnly, scene, [local], [gravship]);

        Expect.IsFalse(scene.Manager.JobTracker.HasJob(local));
        Expect.AreEqual(1, local.CleanUpCount);
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship));
    }

    [Test]
    public static void AskLeavesTheTrackerUntouchedAndAsksOnce()
    {
        using var scene = new ManagerScene();
        var local = AddJob(scene);
        var gravship = NewJob(scene);
        var asked = 0;

        Apply(GravshipLandingAction.Ask, scene, [local], [gravship], () => asked++);

        Expect.AreEqual(1, asked);
        Expect.AreEqual(1, scene.Manager.JobTracker.Jobs.Count());
        Expect.AreEqual(0, gravship.Calls.Count);
    }

    [Test]
    public static void ImportingAPowerJobOverALocalOneLeavesOnlyTheImportedJob()
    {
        using var scene = new ManagerScene();
        var local = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        var imported = (ManagerJob_Power)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed("CM_PowerManager"),
                scene.Manager
            )!;

        Apply(GravshipLandingAction.Import, scene, [local], [imported]);

        Expect.AreEqual(1, scene.Manager.JobTracker.JobsOfType<ManagerJob_Power>().Count());
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(imported));
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(local));
    }

    [Test]
    public static void PowerTabSelectsTheJobThatReplacedTheSelectedOne()
    {
        using var scene = new ManagerScene();
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Power>().Single();
        var previousSelected = tab.Selected;
        var research = DefDatabase<ResearchProjectDef>.GetNamed("PowerManagement");
        var progress = Find.ResearchManager.progress;
        var hadProgress = progress.TryGetValue(research, out var previousProgress);
        try
        {
            progress[research] = research.Cost;
            var local = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
            tab.Selected = local;
            var gravship = (ManagerJob_Power)
                ManagerDefMaker.MakeManagerJob(
                    DefDatabase<ManagerDef>.GetNamed("CM_PowerManager"),
                    scene.Manager
                )!;

            Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

            Expect.ReferencesAreEqual(gravship, tab.SelectedJob);
        }
        finally
        {
            if (hadProgress)
            {
                progress[research] = previousProgress;
            }
            else
            {
                _ = progress.Remove(research);
            }
            tab.Selected = previousSelected;
        }
    }

    [Test]
    public static void UnusedAutoCreatedJobsDoNotConflict()
    {
        using var scene = new ManagerScene();
        var autoCreated = AddJob(scene);
        autoCreated.UnusedAutoCreated = true;

        Expect.AreEqual(
            0,
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount([autoCreated])
        );
    }

    [Test]
    public static void OtherLocalJobsStillConflictNextToAnUnusedAutoCreatedOne()
    {
        using var scene = new ManagerScene();
        var autoCreated = AddJob(scene);
        autoCreated.UnusedAutoCreated = true;
        var regular = AddJob(scene);

        Expect.AreEqual(
            1,
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount([
                autoCreated,
                regular,
            ])
        );
    }

    [Test]
    public static void LaunchWarningIgnoresUnusedAutoCreatedAndNonTransferableJobs()
    {
        using var scene = new ManagerScene();
        var autoCreated = NewJob(scene);
        autoCreated.UnusedAutoCreated = true;
        var nonTransferable = NewJob(scene);
        nonTransferable.NonTransferable = true;

        Expect.AreEqual(
            0,
            RimWorld_GravshipUtility_PreLaunchConfirmation.LeftBehindJobCount([
                autoCreated,
                nonTransferable,
            ])
        );
    }

    [Test]
    public static void LaunchWarningCountsUsedTransferableJobs()
    {
        using var scene = new ManagerScene();
        var autoCreated = NewJob(scene);
        autoCreated.UnusedAutoCreated = true;
        var regular = NewJob(scene);

        Expect.AreEqual(
            1,
            RimWorld_GravshipUtility_PreLaunchConfirmation.LeftBehindJobCount([
                autoCreated,
                regular,
            ])
        );
    }

    [Test]
    public static void ImportReplacesAnUnusedAutoCreatedLocalJobOfTheSameType()
    {
        using var scene = new ManagerScene();
        var autoCreated = AddJob(scene);
        autoCreated.UnusedAutoCreated = true;
        var gravship = NewJob(scene);

        Apply(GravshipLandingAction.Import, scene, [autoCreated], [gravship]);

        Expect.IsFalse(scene.Manager.JobTracker.HasJob(autoCreated));
        Expect.AreEqual(1, autoCreated.CleanUpCount);
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship));
        Expect.AreEqual(
            0,
            gravship.TrackerJobCountDuringPreImport,
            "The local job was still there when the gravship's job was imported."
        );
    }

    [Test]
    public static void ImportKeepsAnUnusedAutoCreatedLocalJobWithNoGravshipJobOfItsType()
    {
        using var scene = new ManagerScene();
        var autoCreated = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        autoCreated.AutoCreated = true;
        var gravship = NewJob(scene);

        Apply(GravshipLandingAction.Import, scene, [autoCreated], [gravship]);

        Expect.IsTrue(scene.Manager.JobTracker.HasJob(autoCreated));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship));
    }

    [Test]
    public static void ImportKeepsARegularLocalJobOfTheSameType()
    {
        using var scene = new ManagerScene();
        var local = AddJob(scene);
        var gravship = NewJob(scene);

        Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

        Expect.IsTrue(scene.Manager.JobTracker.HasJob(local));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship));
    }

    // Conflict dialogs

    private static T TakeWindow<T>()
        where T : Window
    {
        var window =
            Find.WindowStack.Windows.OfType<T>().LastOrDefault()
            ?? throw new InvalidOperationException($"{typeof(T).Name} was not opened.");
        _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        return window;
    }

    private static Dialog_GravshipJobConflict AskPlayer(
        ManagerScene scene,
        List<ManagerJob> local,
        List<ManagerJob> gravship
    )
    {
        Verse_WorldComponent_GravshipController_LandingEnded.AskPlayer(
            scene.Manager,
            local,
            gravship
        );
        return TakeWindow<Dialog_GravshipJobConflict>();
    }

    private static Dialog_GravshipJobPicker OpenPicker(
        ManagerScene scene,
        List<ManagerJob> local,
        List<ManagerJob> gravship
    )
    {
        AskPlayer(scene, local, gravship).ChooseIndividuallyAction();
        return TakeWindow<Dialog_GravshipJobPicker>();
    }

    private static TestTransferJob UnusedAutoCreated(TestTransferJob job)
    {
        job.UnusedAutoCreated = true;
        return job;
    }

    [Test]
    public static void ConflictDialogCountsOnlyConflictingJobs()
    {
        using var scene = new ManagerScene();
        var localAutoCreated = UnusedAutoCreated(AddJob(scene));
        var local = AddJob(scene);
        var gravship = NewJob(scene);
        var gravshipAutoCreated = UnusedAutoCreated(NewJob(scene));

        var dialog = AskPlayer(scene, [localAutoCreated, local], [gravship, gravshipAutoCreated]);

        Expect.AreEqual(1, dialog.LocalJobCount, "local job count");
        Expect.AreEqual(1, dialog.GravshipJobCount, "gravship job count");
    }

    [Test]
    public static void KeepBothReplacesAnUnusedAutoCreatedLocalJobOfTheSameType()
    {
        using var scene = new ManagerScene();
        var localAutoCreated = UnusedAutoCreated(AddJob(scene));
        var local = AddJob(scene);
        var gravship = NewJob(scene);

        AskPlayer(scene, [localAutoCreated, local], [gravship]).KeepBothJobsAction();

        Expect.IsFalse(scene.Manager.JobTracker.HasJob(localAutoCreated));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(local));
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship));
    }

    [Test]
    public static void PickerLeavesOutUnusedAutoCreatedJobs()
    {
        using var scene = new ManagerScene();
        var localAutoCreated = UnusedAutoCreated(AddJob(scene));
        var local = AddJob(scene);
        var gravship = NewJob(scene);
        var gravshipAutoCreated = UnusedAutoCreated(NewJob(scene));

        var picker = OpenPicker(scene, [localAutoCreated, local], [gravship, gravshipAutoCreated]);

        Expect.IsTrue(picker.LocalJobs.SequenceEqual([local]), "local jobs listed");
        Expect.IsTrue(picker.GravshipJobs.SequenceEqual([gravship]), "gravship jobs listed");
    }

    [Test]
    public static void PickerImportsHiddenGravshipJobsAndReplacesHiddenLocalOnes()
    {
        using var scene = new ManagerScene();
        var localAutoCreated = UnusedAutoCreated(AddJob(scene));
        var local = AddJob(scene);
        var gravship = NewJob(scene);
        var gravshipAutoCreated = UnusedAutoCreated(NewJob(scene));

        var picker = OpenPicker(scene, [localAutoCreated, local], [gravship, gravshipAutoCreated]);
        picker.OnConfirm([], [gravship]);

        Expect.IsFalse(scene.Manager.JobTracker.HasJob(localAutoCreated), "local auto-created");
        Expect.IsFalse(scene.Manager.JobTracker.HasJob(local), "unpicked local");
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship), "picked gravship");
        Expect.IsTrue(
            scene.Manager.JobTracker.HasJob(gravshipAutoCreated),
            "gravship auto-created"
        );
    }

    [Test]
    public static void PickerKeepsAHiddenLocalJobWithNoImportedJobOfItsType()
    {
        using var scene = new ManagerScene();
        var localAutoCreated = scene.AddJob<ManagerJob_Power>("CM_PowerManager");
        localAutoCreated.AutoCreated = true;
        var local = AddJob(scene);
        var gravship = NewJob(scene);

        var picker = OpenPicker(scene, [localAutoCreated, local], [gravship]);
        picker.OnConfirm([local], [gravship]);

        Expect.IsTrue(scene.Manager.JobTracker.HasJob(localAutoCreated), "local auto-created");
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(local), "picked local");
        Expect.IsTrue(scene.Manager.JobTracker.HasJob(gravship), "picked gravship");
    }

    // Trading jobs

    private static ManagerJob_Trading NewTradingJob(
        ManagerScene scene,
        TradeEntry[]? sell = null,
        TradeEntry[]? buy = null
    )
    {
        var job = (ManagerJob_Trading)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed("CM_TradingManager"),
                scene.Manager
            )!;
        job.SellEntries.AddRange(sell ?? []);
        job.BuyEntries.AddRange(buy ?? []);
        return job;
    }

    private static TradeEntry Sell(ThingDef def, int count) =>
        new(def, TradeDirection.Sell) { Count = count };

    private static TradeEntry Buy(ThingDef def, int count) =>
        new(def, TradeDirection.Buy) { Count = count };

    private static void ExpectOnlyTradingJob(ManagerScene scene, ManagerJob_Trading expected) =>
        Expect.ReferencesAreEqual(
            expected,
            scene.Manager.JobTracker.JobsOfType<ManagerJob_Trading>().Single()
        );

    [Test]
    public static void LocalTradingJobKeepsItsEntriesAndSettingsAndGainsNewTargets()
    {
        using var scene = new ManagerScene();
        var steel = Sell(ThingDefOf.Steel, 100);
        var local = scene.Register(NewTradingJob(scene, sell: [steel]));
        local.Mode = TradeMode.PreTrade;
        local.ReserveSilver = 123;
        var wood = Sell(ThingDefOf.WoodLog, 50);
        var medicine = Buy(ThingDefOf.MedicineIndustrial, 20);
        var gravship = NewTradingJob(scene, sell: [wood], buy: [medicine]);
        gravship.Mode = TradeMode.AutoTrade;
        gravship.ReserveSilver = 456;

        Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

        ExpectOnlyTradingJob(scene, local);
        Expect.IsTrue(local.SellEntries.SequenceEqual([steel, wood]));
        Expect.IsTrue(local.BuyEntries.SequenceEqual([medicine]));
        Expect.AreEqual(TradeMode.PreTrade, local.Mode);
        Expect.AreEqual(123, local.ReserveSilver);
    }

    [Test]
    public static void MergingTradingJobsSkipsTargetsTheLocalJobTradesInEitherDirection()
    {
        using var scene = new ManagerScene();
        var steel = Sell(ThingDefOf.Steel, 100);
        var wood = Buy(ThingDefOf.WoodLog, 50);
        var local = scene.Register(NewTradingJob(scene, sell: [steel], buy: [wood]));
        var gravship = NewTradingJob(
            scene,
            sell: [Sell(ThingDefOf.Steel, 10), Sell(ThingDefOf.WoodLog, 10)],
            buy: [Buy(ThingDefOf.Steel, 500)]
        );

        Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

        ExpectOnlyTradingJob(scene, local);
        Expect.IsTrue(local.SellEntries.SequenceEqual([steel]));
        Expect.IsTrue(local.BuyEntries.SequenceEqual([wood]));
    }

    [Test]
    public static void MergingTradingJobsKeepsEveryGravshipEntryForANewTarget()
    {
        using var scene = new ManagerScene();
        var steel = Sell(ThingDefOf.Steel, 100);
        var local = scene.Register(NewTradingJob(scene, sell: [steel]));
        var sellWood = Sell(ThingDefOf.WoodLog, 200);
        var sellMoreWood = Sell(ThingDefOf.WoodLog, 300);
        var buyWood = Buy(ThingDefOf.WoodLog, 50);
        var gravship = NewTradingJob(scene, sell: [sellWood, sellMoreWood], buy: [buyWood]);

        Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

        Expect.IsTrue(local.SellEntries.SequenceEqual([steel, sellWood, sellMoreWood]));
        Expect.IsTrue(local.BuyEntries.SequenceEqual([buyWood]));
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void ReturningToTheSameMapDoesNotDuplicateTradeEntries()
    {
        using var scene = new ManagerScene();
        var local = scene.Register(
            NewTradingJob(
                scene,
                sell: [Sell(ThingDefOf.Steel, 100)],
                buy: [Buy(ThingDefOf.WoodLog, 50)]
            )
        );

        Apply(GravshipLandingAction.Import, scene, [local], ExportAndLoad(scene));

        ExpectOnlyTradingJob(scene, local);
        Expect.AreEqual(1, local.SellEntries.Count);
        Expect.AreEqual(1, local.BuyEntries.Count);
    }

    [Test]
    public static void EmptyGravshipTradingJobDoesNotReplaceALocalOneWithEntries()
    {
        using var scene = new ManagerScene();
        var steel = Sell(ThingDefOf.Steel, 100);
        var local = scene.Register(NewTradingJob(scene, sell: [steel]));

        Apply(GravshipLandingAction.Import, scene, [local], [NewTradingJob(scene)]);

        ExpectOnlyTradingJob(scene, local);
        Expect.IsTrue(local.SellEntries.SequenceEqual([steel]));
    }

    [Test]
    public static void EmptyGravshipTradingJobDoesNotReplaceALocalOneThatSellsCulledLivestock()
    {
        using var scene = new ManagerScene();
        var livestock = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        livestock.TriggerPawnKind.pawnKind = PawnKindDefOf.Muffalo;
        livestock.CullingStrategy = ManagerJob_Livestock.LivestockCullingStrategy.Trade;
        var local = scene.Register(NewTradingJob(scene));

        Apply(GravshipLandingAction.Import, scene, [livestock, local], [NewTradingJob(scene)]);

        ExpectOnlyTradingJob(scene, local);
    }

    [Test]
    public static void GravshipTradingJobReplacesAnEmptyLocalOne()
    {
        using var scene = new ManagerScene();
        var local = scene.Register(NewTradingJob(scene));
        var gravship = NewTradingJob(scene, sell: [Sell(ThingDefOf.Steel, 100)]);

        Apply(GravshipLandingAction.Import, scene, [local], [gravship]);

        ExpectOnlyTradingJob(scene, gravship);
    }

    [Test]
    public static void TradingJobConflictsOnlyOnceItHasEntries()
    {
        using var scene = new ManagerScene();
        var job = scene.Register(NewTradingJob(scene));
        job.ReserveSilver = 123;
        job.Touch();

        Expect.AreEqual(
            0,
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount([job])
        );

        job.BuyEntries.Add(Buy(ThingDefOf.Steel, 100));

        Expect.AreEqual(
            1,
            Verse_WorldComponent_GravshipController_LandingEnded.ConflictingJobCount([job])
        );
    }

    [Test]
    public static void LandingDoesNotAskWhenEitherSideOnlyHasAnEmptyTradingJob()
    {
        using var scene = new ManagerScene();
        var empty = NewTradingJob(scene);
        var filled = NewTradingJob(scene, sell: [Sell(ThingDefOf.Steel, 100)]);

        Expect.AreEqual(GravshipLandingAction.Import, AlwaysAskAction([empty], [filled]));
        Expect.AreEqual(GravshipLandingAction.Import, AlwaysAskAction([filled], [empty]));
        Expect.AreEqual(GravshipLandingAction.Ask, AlwaysAskAction([filled], [filled]));
    }

    private static GravshipLandingAction AlwaysAskAction(
        List<ManagerJob> local,
        List<ManagerJob> gravship
    ) =>
        Verse_WorldComponent_GravshipController_LandingEnded.DetermineLandingAction(
            local,
            gravship,
            GravshipJobConflictResolution.AlwaysAsk
        );

    [Test]
    public static void TradingTabSelectsTheJobThatReplacedTheSelectedOne()
    {
        using var scene = new ManagerScene();
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Trading>().Single();
        var previousSelected = tab.Selected;
        try
        {
            var local = scene.Register(NewTradingJob(scene));
            tab.PreOpen();
            Expect.ReferencesAreEqual(local, tab.Selected);
            var gravship = NewTradingJob(scene, sell: [Sell(ThingDefOf.Steel, 100)]);

            Apply(GravshipLandingAction.Import, scene, [local], [gravship]);
            tab.PreOpen();

            Expect.ReferencesAreEqual(gravship, tab.Selected);
        }
        finally
        {
            tab.Selected = previousSelected;
        }
    }

    // GRAV-6

    private sealed class CompHarness(CompManagerDatabase comp) : IExposable
    {
        public void ExposeData() => comp.PostExposeData();
    }

    private static byte[]? RoundTripComp(byte[]? data)
    {
        var source = RequireComp();
        source.JobTransferData = data;
        var target = RequireComp();
        ScribeRoundTrip.Run(new CompHarness(source), new CompHarness(target));
        return target.JobTransferData;
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void NullTransferDataStaysNull() => Expect.IsNull(RoundTripComp(null));

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void SmallTransferDataRoundTrips()
    {
        byte[] data = [0, 1, 2, 3, 255, 128];

        var loaded = RoundTripComp(data);

        Expect.IsNotNull(loaded);
        Expect.IsTrue(data.AsSpan().SequenceEqual(loaded));
    }

    [Test]
    [LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
    public static void LargeTransferDataRoundTripsWithoutAliasing()
    {
        var data = new byte[100 * 1024];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i * 31);
        }
        var expected = (byte[])data.Clone();

        var loaded = RoundTripComp(data);
        data[0]++;

        Expect.IsNotNull(loaded);
        Expect.IsTrue(expected.AsSpan().SequenceEqual(loaded));
    }
}
