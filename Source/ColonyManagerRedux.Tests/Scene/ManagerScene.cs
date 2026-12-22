// ManagerScene.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using RimWorld.Planet;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Shared, disposable scene for in-game manager tests. Everything a test adds through it is
/// removed again on dispose, since all <c>Playing</c> fixtures share one map. For the scene's
/// lifetime, every manager's settings and default job settings are freshly made instances, the
/// global settings jobs read hold a freshly made <see cref="Settings"/>' values, and no manager is
/// disabled, so tests don't depend on the settings saved in the mod's config. The learning helper
/// is off and nothing it teaches has been learned. The scene draws
/// random numbers from its own state, seeded per run and test (<see cref="TestScene.UseOwnRand()"/>),
/// so colonists and animals differ between runs and a failure repeats with the same run seed.
/// </summary>
internal sealed class ManagerScene : TestScene
{
    private readonly List<Zone> _zones = [];
    private readonly List<Area> _areas = [];
    private readonly List<string> _templates = [];
    private readonly List<(Map Map, MapParent Parent)> _extraMaps = [];
    private readonly HashSet<ManagerLog> _logsBefore;

    public Manager Manager { get; }

    public ManagerScene(Map? map = null)
        : base(map ?? Find.CurrentMap)
    {
        Manager = Manager.For(Map);

        Expect.IsTrue(
            Manager.JobTracker.HasNoJobs,
            "The previous test left manager jobs behind on the shared map."
        );
        _logsBefore = [.. Logs()];

#pragma warning disable CA2000 // The scene disposes it.
        var pins = new StateRestorer();
#pragma warning restore CA2000
        OnDispose(pins.Dispose);
        PinSettings(pins);
        LearningHelperPins.PinOff(pins);

        PathData.MarkStale(Map);
        // The counts otherwise still include what the previous test had in storage.
        Map.resourceCounter.UpdateResourceCounts();
        UseOwnRand();
    }

    /// <summary>
    /// Gives every manager freshly made settings and default job settings, sets the global
    /// settings jobs read to a freshly made <see cref="Settings"/>' values and disables no manager,
    /// all until <paramref name="restorer"/> is disposed.
    /// </summary>
    public static void PinSettings(StateRestorer restorer)
    {
        ArgumentNullException.ThrowIfNull(restorer);
        void Set<T>(Func<T> get, Action<T> set, T value)
        {
            restorer.Set(get, set, value);
        }

        var settings = ColonyManagerReduxMod.Settings;
        var fresh = new Settings();
        Set(
            () => settings._managerDefaultSettings,
            v => settings._managerDefaultSettings = v,
            fresh._managerDefaultSettings
        );
        Set(
            () => settings._managerSettings,
            v => settings._managerSettings = v,
            fresh._managerSettings
        );
        Set(
            () => settings.DefaultUpdateIntervalTicks,
            v => settings.DefaultUpdateIntervalTicks = v,
            fresh.DefaultUpdateIntervalTicks
        );
        Set(
            () => settings.DefaultTargetCount,
            v => settings.DefaultTargetCount = v,
            fresh.DefaultTargetCount
        );
        Set(
            () => settings.DefaultCountAllOnMap,
            v => settings.DefaultCountAllOnMap = v,
            fresh.DefaultCountAllOnMap
        );
        Set(
            () => settings.DefaultCountInstalledBuildings,
            v => settings.DefaultCountInstalledBuildings = v,
            fresh.DefaultCountInstalledBuildings
        );
        Set(
            () => settings.DefaultShouldCheckReachable,
            v => settings.DefaultShouldCheckReachable = v,
            fresh.DefaultShouldCheckReachable
        );
        Set(
            () => settings.DefaultUsePathBasedDistance,
            v => settings.DefaultUsePathBasedDistance = v,
            fresh.DefaultUsePathBasedDistance
        );
        Set(
            () => settings.NewJobsAreImmediatelyOutdated,
            v => settings.NewJobsAreImmediatelyOutdated = v,
            fresh.NewJobsAreImmediatelyOutdated
        );
        Set(
            () => settings.NewJobsShouldBeResourceLocked,
            v => settings.NewJobsShouldBeResourceLocked = v,
            fresh.NewJobsShouldBeResourceLocked
        );
        Set(
            () => settings.RecordHistoricalData,
            v => settings.RecordHistoricalData = v,
            fresh.RecordHistoricalData
        );
        Set(
            () => settings._maxDesignationsPerJob,
            v => settings._maxDesignationsPerJob = v,
            fresh._maxDesignationsPerJob
        );
        Set(
            () => settings.JobTimeLimitHours,
            v => settings.JobTimeLimitHours = v,
            fresh.JobTimeLimitHours
        );
        Set(
            () => settings.CustomUpdateIntervalTickList,
            v => settings.CustomUpdateIntervalTickList = v,
            fresh.CustomUpdateIntervalTickList
        );
        Set(
            () => settings.OperationsPerTick,
            v => settings.OperationsPerTick = v,
            fresh.OperationsPerTick
        );
        Set(
            () => settings.TicksBetweenOperations,
            v => settings.TicksBetweenOperations = v,
            fresh.TicksBetweenOperations
        );
        // With advanced performance settings off, the per-coroutine overrides are ignored.
        Set(
            () => settings.ShowAdvancedPerformanceSettings,
            v => settings.ShowAdvancedPerformanceSettings = v,
            fresh.ShowAdvancedPerformanceSettings
        );
        var disabledManagers = settings.DisabledManagers;
        Set(
            () => [.. disabledManagers],
            v =>
            {
                disabledManagers.Clear();
                disabledManagers.UnionWith(v);
            },
            (HashSet<ManagerDef>)[]
        );
    }

    /// <summary>
    /// The scene's own default settings for<paramref name="managerDefName"/>'s jobs, which a
    /// test can change freely: they are thrown away on dispose.
    /// </summary>
    public static T DefaultSettings<T>(string managerDefName)
        where T : ManagerDefaultSettings =>
        ColonyManagerReduxMod.Settings.ManagerDefaultSettingsFor<T>(
            DefDatabase<ManagerDef>.GetNamed(managerDefName)
        )!;

    /// <summary>A log for <paramref name="job"/> that counts as having done work.</summary>
    public static ManagerLog NewLog(ManagerJob job) => new(job) { _workDone = true };

    /// <summary>
    /// Refreshes the map's resource counts and the job's trigger count, then has the manager run
    /// <paramref name="job"/> to completion.
    /// </summary>
    public void RunJob(ManagerJob job)
    {
        Map.resourceCounter.UpdateResourceCounts();
        if (job.Trigger is Trigger_Threshold trigger)
        {
            _ = trigger.GetCurrentCount(cached: false);
        }
        job.Untouch();
        RunToCompletion(Manager.TryDoWork());
    }

    private IEnumerable<ManagerLog> Logs() =>
        Manager.CompsOfType<IJobLogger>().SelectMany(l => l.Logs);

    /// <summary>Logs added to the manager's job loggers since the scene was created.</summary>
    public IEnumerable<ManagerLog> NewLogs => Logs().Where(l => !_logsBefore.Contains(l));

    /// <summary>
    /// Creates a job of <typeparamref name="T"/> through the tracker, so it is deleted again on
    /// dispose.
    /// </summary>
    public T AddJob<T>(bool managed = true)
        where T : ManagerJob
    {
        var job = ActivatorUtility.CreateInstance<T>(typeof(T), Manager);
        return Register(job, managed);
    }

    /// <summary>
    /// Creates a real job through <see cref="ManagerDefMaker"/>.
    /// </summary>
    public T AddJob<T>(string managerDefName, bool managed = true)
        where T : ManagerJob
    {
        var def = DefDatabase<ManagerDef>.GetNamed(managerDefName);
        var job = (T)ManagerDefMaker.MakeManagerJob(def, Manager)!;
        return Register(job, managed);
    }

    /// <summary>
    /// Adds an already-made job to the tracker and this scene's clean-up list.
    /// </summary>
    public T Register<T>(T job, bool managed = true)
        where T : ManagerJob
    {
        job.IsManaged = managed;
        Manager.JobTracker.Add(job);
        return job;
    }

    /// <summary>Remembers a template name so dispose deletes its file.</summary>
    public string NewTemplateName(string suffix = "")
    {
        var name = "CMRTest-" + suffix + Guid.NewGuid().ToString("N");
        _templates.Add(name);
        return name;
    }

    /// <summary>Spawns a thing and removes it again on dispose.</summary>
    public Thing SpawnThing(ThingDef def, IntVec3 cell, int count = 1, ThingDef? stuff = null) =>
        Spawn(def, cell, stuff, count);

    /// <summary>Spawns a free colonist and removes it again on dispose.</summary>
    public Pawn SpawnColonist(IntVec3 cell) => SpawnColonist((IntVec3?)cell);

    /// <summary>
    /// Spawns a colonist whose managing speed isn't disabled; starting the managing job on any
    /// other colonist logs an error.
    /// </summary>
    public Pawn SpawnManagingColonist(IntVec3 cell) =>
        SpawnColonist(cell, accept: p => !ManagerStatDefOf.ManagingSpeed.Worker.IsDisabledFor(p));

    /// <summary>
    /// Spawns an animal of <paramref name="kind"/> (wild unless <paramref name="faction"/> is
    /// given) and removes it again on dispose.
    /// </summary>
    public Pawn SpawnAnimal(PawnKindDef kind, IntVec3 cell, Faction? faction = null) =>
        SpawnPawn(PawnGenerator.GeneratePawn(kind, faction), cell);

    /// <summary>
    /// Spawns a dead animal of <paramref name="kind"/> and removes its corpse again on dispose.
    /// </summary>
    public Corpse SpawnCorpse(PawnKindDef kind, IntVec3 cell)
    {
        var pawn = SpawnPawn(PawnGenerator.GeneratePawn(kind, null), cell);
        pawn.Kill(null);
        return pawn.Corpse;
    }

    /// <summary>Spawns a colony-owned building and removes it again on dispose.</summary>
    public Building SpawnBuilding(ThingDef def, IntVec3 cell)
    {
        var building = (Building)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        building.SetFactionDirect(Faction.OfPlayer);
        return Spawn(building, cell);
    }

    /// <summary>Creates a stockpile zone over <paramref name="cells"/>.</summary>
    public Zone_Stockpile AddStockpile(IEnumerable<IntVec3> cells)
    {
        var stockpile = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, Map.zoneManager);
        Map.zoneManager.RegisterZone(stockpile);
        foreach (var cell in cells)
        {
            stockpile.AddCell(cell);
        }
        stockpile.settings.filter.SetAllowAll(null);
        _zones.Add(stockpile);
        return stockpile;
    }

    /// <summary>Creates a growing zone with the given label over <paramref name="cells"/>.</summary>
    public Zone_Growing AddGrowingZone(string label, IEnumerable<IntVec3> cells)
    {
        var zone = new Zone_Growing(Map.zoneManager);
        Map.zoneManager.RegisterZone(zone);
        zone.label = label;
        foreach (var cell in cells)
        {
            zone.AddCell(cell);
        }
        _zones.Add(zone);
        return zone;
    }

    /// <summary>Creates an allowed area with the given label over <paramref name="cells"/>, if any.</summary>
    public Area_Allowed AddArea(string label, IEnumerable<IntVec3>? cells = null)
    {
        _ = Map.areaManager.TryMakeNewAllowed(out var area);
        area.SetLabel(label);
        foreach (var cell in cells ?? [])
        {
            area[cell] = true;
        }
        _areas.Add(area);
        return area;
    }

    /// <summary>Fogs <paramref name="cell"/> until dispose, without vanilla's fog side effects.</summary>
    public void Fog(IntVec3 cell)
    {
        var fogGrid = Map.fogGrid.fogGrid;
        var index = Map.cellIndices.CellToIndex(cell);
        Set(() => fogGrid.IsSet(index), v => fogGrid.Set(index, v), true);
    }

    /// <summary>Moves the game clock forward until dispose, without running the ticks in between.</summary>
    public void SkipTicks(int ticks)
    {
        var tickManager = Find.TickManager;
        Set(
            () => tickManager.TicksGame,
            tickManager.DebugSetTicksGame,
            tickManager.TicksGame + ticks
        );
    }

    /// <summary>A block of cells near the map centre, for placing things away from map edges.</summary>
    public IEnumerable<IntVec3> Cells(int width, int height, int offsetX = 0, int offsetZ = 0)
    {
        var origin = Map.Center + new IntVec3(offsetX, 0, offsetZ);
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < height; z++)
            {
                yield return origin + new IntVec3(x, 0, z);
            }
        }
    }

    /// <summary>
    /// Generates a small extra player map without wild animals on its own world tile and removes it
    /// again on dispose.
    /// The map is a player home (a settlement named <paramref name="settlementName"/>) when that
    /// is given, otherwise a camp, which isn't one.
    /// </summary>
    public Map AddExtraMap(string? settlementName = null)
    {
        PlanetTile tile = default;
        var found = false;
        for (var i = 0; i < Find.WorldGrid.TilesCount && !found; i++)
        {
            var candidate = new PlanetTile(i, Find.WorldGrid.Surface);
            if (
                !Find.World.Impassable(candidate)
                && !Find.WorldObjects.AnyWorldObjectAt(candidate)
                && Find.WorldGrid[candidate].PrimaryBiome.canBuildBase
                && !HasRoad(candidate)
            )
            {
                tile = candidate;
                found = true;
            }
        }
        Expect.IsTrue(found, "No free world tile for an extra map.");

        MapParent parent;
        if (settlementName != null)
        {
            var settlement = (Settlement)
                WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
            settlement.Name = settlementName;
            parent = settlement;
        }
        else
        {
            parent = (MapParent)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Camp);
        }
        parent.Tile = tile;
        parent.SetFaction(Faction.OfPlayer);
        Find.WorldObjects.Add(parent);
        var map = AnimalFreeMapGenerator.Generate(new IntVec3(50, 1, 50), parent);
        _extraMaps.Add((map, parent));
        return map;
    }

    /// <summary>
    /// Whether a road crosses <paramref name="tile"/>. Road generation logs an error when a small
    /// map has no valid road exit.
    /// </summary>
    private static bool HasRoad(PlanetTile tile)
    {
        List<PlanetTile> neighbors = [];
        Find.WorldGrid.GetTileNeighbors(tile, neighbors);
        return neighbors.Any(n => Find.WorldGrid.GetRoadDef(tile, n) != null);
    }

    /// <summary>
    /// Runs a coroutine to completion without needing game ticks.
    /// </summary>
    /// <exception cref="AggregateException">
    /// Thrown if the coroutine, or a coroutine started while it ran, threw.
    /// </exception>
    public static void RunToCompletion(Coroutine? coroutine)
    {
        if (RunToCompletionAllowingExceptions(coroutine) is { } exceptions)
        {
            throw new AggregateException("A coroutine threw an exception", exceptions);
        }
    }

    /// <summary>
    /// Runs a coroutine to completion without needing game ticks, for tests that throw inside
    /// coroutines on purpose.
    /// </summary>
    /// <returns>
    /// The exceptions thrown by the coroutine and the coroutines started while it ran, or
    /// <see langword="null"/> if none threw.
    /// </returns>
    public static List<Exception>? RunToCompletionAllowingExceptions(Coroutine? coroutine)
    {
        List<Exception>? exceptions = null;
        coroutine?.RunImmediatelyToCompletion(out exceptions);
        return exceptions;
    }

    /// <summary>Runs <paramref name="action"/> and returns the errors it logged.</summary>
    public static List<string> CaptureErrors(Action action) => LogCapture.Errors(action);

    protected override void CleanUp()
    {
        Manager.JobTracker.CancelRun("the test is over");
        foreach (var job in Manager.JobTracker.Jobs.ToList())
        {
            Manager.JobTracker.Delete(job);
        }

        foreach (var zone in _zones.Where(Map.zoneManager.AllZones.Contains))
        {
            zone.Delete();
        }
        _zones.Clear();

        foreach (var area in _areas.Where(Map.areaManager.AllAreas.Contains))
        {
            area.Delete();
        }
        _areas.Clear();

        foreach (var name in _templates)
        {
            ManagerJobTemplates.DeleteTemplate(name);
        }
        _templates.Clear();

        foreach (var (map, parent) in _extraMaps)
        {
            Current.Game.DeinitAndRemoveMap(map, notifyPlayer: false);
            Find.WorldObjects.Remove(parent);
        }
        _extraMaps.Clear();
    }
}
