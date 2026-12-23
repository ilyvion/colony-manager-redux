// GameSaveLoadSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Manager state through a real save and load of the whole game. The fixture generates a world of
/// its own, and runs after the other <c>Playing</c> fixtures, so
/// none needs the shared one generated again after it.
/// </summary>
[TestFixture(TestType.Playing)]
[ExecutionPriority(DevTools.Testing.Priority.Last)]
internal sealed class GameSaveLoadSceneTests : IWorldGeneration
{
    private const string SaveName = "ColonyManagerRedux_GameSaveLoadSceneTests";
    private const int LoadTimeoutSeconds = 120;
    private const int MaxTicks = 5000;
    private const int HuntingTarget = 37;
    private const string DatabaseDefName = "CM_ManagerDatabase";
    private const string HuntingGroundsLabel = "CMRTest hunting grounds";

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    // What was set up before saving, for finding it again in the loaded game.
    private sealed record Saved(
        int HuntingLoadID,
        int ForestryLoadID,
        int NextManagerJobID,
        (int Count, int Target)[] HuntingHistory,
        int PawnID,
        int StationID,
        float WorkDone,
        float WorkNeeded,
        byte[]? DatabaseBytes
    );

    [Test]
    public static IEnumerator ManagerStateSurvivesSavingAndLoadingTheGame()
    {
        using var restorer = new StateRestorer();
        ManagerScene.PinSettings(restorer);
        restorer.Set(
            () => DebugSettings.enableStoryteller,
            v => DebugSettings.enableStoryteller = v,
            false
        );
        restorer.Set(
            () => DebugSettings.enableRandomMentalStates,
            v => DebugSettings.enableRandomMentalStates = v,
            false
        );
        // Only the test advances time, before saving and after loading.
        restorer.Set(() => Prefs.PauseOnLoad, v => Prefs.PauseOnLoad = v, true);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        try
        {
            Saved? saved = null;
            yield return SetUpAndSave(s => saved = s);
            if (saved == null)
            {
                yield break;
            }

            var loaded = new Boxed<bool>(false);
            yield return LoadGame(SaveName, loaded);
            if (!loaded.Value)
            {
                yield break;
            }

            yield return CheckLoaded(saved);
        }
        finally
        {
            File.Delete(GenFilePaths.FilePathForSavedGame(SaveName));
        }
    }

    /// <summary>
    /// Loads a save and waits until the game is being played, or fails the test and leaves
    /// <paramref name="loaded"/> false.
    /// </summary>
    internal static IEnumerator LoadGame(string saveName, Boxed<bool> loaded)
    {
        GameDataSaveLoader.LoadGame(saveName);
        var loading = Stopwatch.StartNew();
        while (
            Current.ProgramState != ProgramState.Playing || LongEventHandler.AnyEventNowOrWaiting
        )
        {
            if (loading.Elapsed.TotalSeconds > LoadTimeoutSeconds)
            {
                Test.Fail("Timed out loading the save.");
                yield break;
            }
            yield return null;
        }
        loaded.Value = true;
    }

    private static IEnumerator SetUpAndSave(Action<Saved> done)
    {
        var map = Find.CurrentMap;
        var manager = Manager.For(map);

        var (hunting, forestry) = AddJobs(manager, map);
        var huntingHistory = RecordHistory(hunting);
        var databaseBytes = AddDatabase(manager, map);
        var (pawn, station) = StartManagingColonist(map);
        var driver = (JobDriver_ManagingAtManagingStation)pawn.jobs.curDriver;

        yield return TestScene.TickUntil(
            () => driver.phase is JobDriverPhase.Working && driver.workDone > 0,
            MaxTicks,
            () => $"the managing driver is working with some work done; it is {driver.phase}"
        );
        if (driver.phase is not JobDriverPhase.Working)
        {
            yield break;
        }

        GameDataSaveLoader.SaveGame(SaveName);

        done(
            new Saved(
                hunting.LoadID,
                forestry.LoadID,
                manager._nextManagerJobID,
                huntingHistory,
                pawn.thingIDNumber,
                station.thingIDNumber,
                driver.workDone,
                driver.workNeeded,
                databaseBytes
            )
        );
    }

    private static (ManagerJob_Hunting Hunting, ManagerJob_Forestry Forestry) AddJobs(
        Manager manager,
        Map map
    )
    {
        var hunting = AddJob<ManagerJob_Hunting>(manager, "CM_HuntingManager");
        hunting.TriggerThreshold.TargetCount = HuntingTarget;
        _ = map.areaManager.TryMakeNewAllowed(out var huntingGrounds);
        huntingGrounds.SetLabel(HuntingGroundsLabel);
        huntingGrounds[map.Center] = true;
        hunting.HuntingGrounds = huntingGrounds;
        hunting.Untouch();

        var forestry = AddJob<ManagerJob_Forestry>(manager, "CM_ForestryManager");
        forestry.IsSuspended = true;
        return (hunting, forestry);
    }

    private static (int Count, int Target)[] RecordHistory(ManagerJob job)
    {
        var history = job.CompOfType<CompManagerJobHistory>()!.History;
        var counts = Enumerable.Range(1, history.ChapterCount).ToArray();
        history.Update(Find.TickManager.TicksGame, counts, [.. counts.Select(c => c * 10)]);
        return [.. history._chapters.Select(c => c.Last(Period.Day))];
    }

    // The manager database is Odyssey's.
    private static byte[]? AddDatabase(Manager manager, Map map)
    {
        if (DefDatabase<ThingDef>.GetNamedSilentFail(DatabaseDefName) is not { } databaseDef)
        {
            return null;
        }
        var database = Spawn(databaseDef, map.Center + new IntVec3(10, 0, 10), map);
        var bytes = Verse_WorldComponent_GravshipController_InitiateTakeoff.SerializeJobs(manager);
        database.TryGetComp<CompManagerDatabase>().JobTransferData = bytes;
        return bytes;
    }

    private static (Pawn Pawn, Thing Station) StartManagingColonist(Map map)
    {
        var station = Spawn(
            DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot"),
            map.Center + new IntVec3(0, 0, 4),
            map
        );
        var pawn = TestScene.GeneratePawn(
            PawnKindDefOf.Colonist,
            Faction.OfPlayer,
            p =>
                !ManagerStatDefOf.ManagingSpeed.Worker.IsDisabledFor(p)
                && !p.skills.GetSkill(SkillDefOf.Intellectual).TotallyDisabled
        );
        _ = GenSpawn.Spawn(pawn, station.InteractionCell, map);
        TestScene.SetTimetableToAnything(pawn);
        WorkGiverManageSceneTests.StartManaging(pawn, station);
        return (pawn, station);
    }

    private static IEnumerator CheckLoaded(Saved saved)
    {
        var map = Find.CurrentMap;
        var manager = Manager.For(map);

        Expect.AreEqual(saved.NextManagerJobID, manager._nextManagerJobID, "Next manager job ID");
        var jobs = manager.JobTracker.Jobs.ToList();
        Expect.AreEqual(2, jobs.Count, "Loaded job count");
        if (jobs is not [ManagerJob_Hunting hunting, ManagerJob_Forestry forestry])
        {
            Test.Fail(
                $"The loaded jobs are {string.Join(", ", jobs.Select(j => j.GetType().Name))}."
            );
            yield break;
        }

        CheckJobs(saved, manager, hunting, forestry);
        CheckDatabase(saved, manager);
        yield return CheckManagingCarriesOn(saved, map, hunting);
    }

    private static void CheckJobs(
        Saved saved,
        Manager manager,
        ManagerJob_Hunting hunting,
        ManagerJob_Forestry forestry
    )
    {
        Expect.AreEqual(saved.HuntingLoadID, hunting.LoadID, "Hunting load ID");
        Expect.AreEqual(saved.ForestryLoadID, forestry.LoadID, "Forestry load ID");
        Expect.IsTrue(hunting.Manager == manager, "The hunting job belongs to the loaded manager.");
        Expect.IsTrue(hunting.IsManaged, "The hunting job is managed.");
        Expect.IsFalse(hunting.IsSuspended, "The hunting job is not suspended.");
        Expect.IsTrue(forestry.IsSuspended, "The forestry job is suspended.");
        Expect.AreEqual(HuntingTarget, hunting.TriggerThreshold.TargetCount, "Hunting target");
        Expect.IsTrue(
            hunting.TriggerThreshold.Job == hunting,
            "The hunting trigger belongs to the loaded job."
        );
        Expect.AreEqual(
            HuntingGroundsLabel,
            hunting.HuntingGrounds?.Label,
            "The hunting grounds area"
        );
        Expect.IsTrue(
            hunting.HuntingGrounds?.Map == manager.map,
            "The hunting grounds area is the loaded map's."
        );

        var history = hunting.CompOfType<CompManagerJobHistory>()!.History;
        Expect.That(
            () =>
                history
                    ._chapters.Select(c => c.Last(Period.Day))
                    .SequenceEqual(saved.HuntingHistory),
            "The hunting job's history is what was recorded before saving."
        );
    }

    private static void CheckDatabase(Saved saved, Manager manager)
    {
        if (saved.DatabaseBytes is not { } databaseBytes)
        {
            return;
        }
        var database = manager
            .map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed(DatabaseDefName))
            .Single();
        var comp = database.TryGetComp<CompManagerDatabase>();
        Expect.That(
            () => comp.JobTransferData?.SequenceEqual(databaseBytes) == true,
            "The manager database holds the bytes it was saved with."
        );
        var transferred = Verse_WorldComponent_GravshipController_LandingEnded.LoadJobs(
            comp,
            manager
        );
        Expect.That(
            () => transferred is [ManagerJob_Hunting, ManagerJob_Forestry],
            "The manager database's jobs load from the saved bytes."
        );
    }

    private static IEnumerator CheckManagingCarriesOn(
        Saved saved,
        Map map,
        ManagerJob_Hunting hunting
    )
    {
        var pawn = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p =>
            p.thingIDNumber == saved.PawnID
        );
        if (pawn?.jobs.curDriver is not JobDriver_ManagingAtManagingStation driver)
        {
            Test.Fail($"The colonist isn't managing after loading; its job is {pawn?.CurJobDef}.");
            yield break;
        }
        Expect.AreEqual(saved.StationID, pawn.CurJob.targetA.Thing?.thingIDNumber, "Station");
        // Loading the game runs one tick, in which the driver's first tick starts a new run, since
        // a run isn't saved, and goes on from the saved work done.
        Expect.AreEqual(saved.WorkNeeded, driver.workNeeded, "Work needed");
        var executeGate =
            saved.WorkNeeded * JobDriver_ManagingAtManagingStation.GatherPhaseFraction;
        Expect.IsTrue(
            driver.workDone > saved.WorkDone && driver.workDone < executeGate,
            $"Work done carries on from the saved {saved.WorkDone}; it is {driver.workDone}."
        );
        Expect.IsTrue(
            driver.phase is JobDriverPhase.Working { Run.IsExecuting: false },
            $"The driver starts a new run; it is {driver.phase}."
        );

        // Skips the rest of the colonist's managing timer, which takes thousands of ticks.
        driver.workDone = executeGate - 1;
        var loadedTick = Find.TickManager.TicksGame;
        yield return TestScene.TickUntil(
            () => hunting._lastActionTick >= loadedTick,
            MaxTicks,
            () =>
                $"the colonist finishes managing the hunting job; its job is {pawn.CurJobDef}"
                + $" and the driver is {(pawn.jobs.curDriver as JobDriver_ManagingAtManagingStation)?.phase}"
        );
    }

    private static T AddJob<T>(Manager manager, string managerDefName)
        where T : ManagerJob
    {
        var job = (T)
            ManagerDefMaker.MakeManagerJob(
                DefDatabase<ManagerDef>.GetNamed(managerDefName),
                manager
            )!;
        job.IsManaged = true;
        manager.JobTracker.Add(job);
        return job;
    }

    private static Thing Spawn(ThingDef def, IntVec3 cell, Map map)
    {
        var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        thing.SetFactionDirect(Faction.OfPlayer);
        return GenSpawn.Spawn(thing, cell, map);
    }
}
