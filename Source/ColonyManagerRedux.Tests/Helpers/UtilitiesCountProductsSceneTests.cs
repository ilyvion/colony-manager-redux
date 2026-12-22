// UtilitiesCountProductsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="Utilities"/>' product counting against real things, stockpiles and the resource counter.
/// The pure predicates it uses are covered elsewhere; these tests check the wiring between them.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class UtilitiesCountProductsSceneTests
{
    private static ThingFilter FilterFor(ThingDef def)
    {
        var filter = new ThingFilter();
        filter.SetDisallowAll();
        filter.SetAllow(def, true);
        return filter;
    }

    private static int Count(
        ManagerScene scene,
        ThingDef def,
        Zone_Stockpile? stockpile = null,
        bool countAllOnMap = false
    )
    {
        scene.Map.resourceCounter.UpdateResourceCounts();
        return scene.Map.CountProducts(FilterFor(def), stockpile, countAllOnMap);
    }

    private static IEnumerable<IntVec3> StockCells(ManagerScene scene) => scene.Cells(5, 5);

    private static IntVec3 OutsideCell(ManagerScene scene) =>
        scene.Cells(1, 1, offsetX: 20).First();

    private static Func<
        Map,
        ThingFilter,
        Boxed<int>,
        Zone_Stockpile?,
        bool,
        bool,
        Coroutine
    > CountsFiveThenThrows(Exception failure) =>
        (_, _, count, _, _, _) => CountFiveThenThrow(count, failure);

    private static Coroutine CountFiveThenThrow(Boxed<int> count, Exception failure)
    {
        count.Value = 5;
        yield return ResumeImmediately.Singleton;
        throw failure;
    }

    [Test]
    [WarningsAllowed("caused exception on coroutine")]
    [ErrorsAllowed("Counting products on map .* failed")]
    public static void FailedCountThrowsInsteadOfReturningThePartialCount()
    {
        using var scene = new ManagerScene();
        InvalidOperationException failure = new("Count failed on purpose");

        AggregateException? thrown = null;
        var errors = ManagerScene.CaptureErrors(() =>
        {
            try
            {
                _ = Utilities.CountProductsUsing(
                    CountsFiveThenThrows(failure),
                    scene.Map,
                    FilterFor(ThingDefOf.Steel),
                    null,
                    false,
                    false
                );
            }
            catch (AggregateException e)
            {
                thrown = e;
            }
        });

        Expect.IsTrue(thrown?.InnerExceptions.Contains(failure) == true);
        Expect.IsTrue(
            errors.Any(e => e.Contains("Count failed on purpose", StringComparison.Ordinal))
        );
    }

    [Test]
    [WarningsAllowed("caused exception on coroutine")]
    public static void FailedTryCountReturnsTheFailureWithoutThrowingOrLogging()
    {
        using var scene = new ManagerScene();
        InvalidOperationException failure = new("Count failed on purpose");

        var succeeded = true;
        var count = -1;
        AggregateException? returned = null;
        var errors = ManagerScene.CaptureErrors(() =>
            succeeded = Utilities.TryCountProductsUsing(
                CountsFiveThenThrows(failure),
                scene.Map,
                FilterFor(ThingDefOf.Steel),
                null,
                false,
                false,
                out count,
                out returned
            )
        );

        Expect.IsFalse(succeeded);
        Expect.AreEqual(0, count);
        Expect.IsTrue(returned?.InnerExceptions.Contains(failure) == true);
        Expect.IsFalse(
            errors.Any(e => e.Contains("Count failed on purpose", StringComparison.Ordinal))
        );
    }

    [Test]
    public static void ResourceInStockpileIsCountedOnceWithAndWithoutCountAllOnMap()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.Steel);
        _ = scene.AddStockpile(StockCells(scene));
        _ = scene.SpawnThing(ThingDefOf.Steel, StockCells(scene).First(), 40);

        Expect.AreEqual(before + 40, Count(scene, ThingDefOf.Steel));
        Expect.AreEqual(before + 40, Count(scene, ThingDefOf.Steel, countAllOnMap: true));
    }

    [Test]
    public static void ResourceOutsideStorageIsOnlyCountedWithCountAllOnMap()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.Steel);
        _ = scene.SpawnThing(ThingDefOf.Steel, OutsideCell(scene), 30);

        Expect.AreEqual(before, Count(scene, ThingDefOf.Steel));
        Expect.AreEqual(before + 30, Count(scene, ThingDefOf.Steel, countAllOnMap: true));
    }

    [Test]
    public static void ResourceInAndOutsideStorageIsNeverDoubleCounted()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.Steel);
        _ = scene.AddStockpile(StockCells(scene));
        _ = scene.SpawnThing(ThingDefOf.Steel, StockCells(scene).First(), 40);
        _ = scene.SpawnThing(ThingDefOf.Steel, OutsideCell(scene), 30);

        Expect.AreEqual(before + 40, Count(scene, ThingDefOf.Steel));
        Expect.AreEqual(before + 70, Count(scene, ThingDefOf.Steel, countAllOnMap: true));
    }

    [Test]
    public static void NonResourceInStockpileIsCountedAndOutsideOnlyWithCountAllOnMap()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        _ = scene.AddStockpile(StockCells(scene));
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, StockCells(scene).First());
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, OutsideCell(scene));

        Expect.AreEqual(before + 1, Count(scene, ThingDefOf.MeleeWeapon_Knife));
        Expect.AreEqual(
            before + 2,
            Count(scene, ThingDefOf.MeleeWeapon_Knife, countAllOnMap: true)
        );
    }

    [Test]
    public static void StockpileRestrictsCountToThatZone()
    {
        using var scene = new ManagerScene();
        var zoneA = scene.AddStockpile(scene.Cells(3, 3));
        var zoneB = scene.AddStockpile(scene.Cells(3, 3, offsetX: 6));
        _ = scene.SpawnThing(ThingDefOf.Steel, scene.Cells(1, 1).First(), 25);
        _ = scene.SpawnThing(ThingDefOf.Steel, scene.Cells(1, 1, offsetX: 6).First(), 60);

        Expect.AreEqual(25, Count(scene, ThingDefOf.Steel, zoneA));
        Expect.AreEqual(60, Count(scene, ThingDefOf.Steel, zoneB));
        Expect.AreEqual(25, Count(scene, ThingDefOf.Steel, zoneA, countAllOnMap: true));
    }

    [Test]
    public static void ForbiddenThingsAreNotCounted()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        _ = scene.AddStockpile(StockCells(scene));
        var cells = StockCells(scene).ToList();
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[0]);
        var forbidden = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[1]);
        forbidden.SetForbidden(true, warnOnFail: false);

        Expect.AreEqual(before + 1, Count(scene, ThingDefOf.MeleeWeapon_Knife));
    }

    [Test]
    public static void FoggedThingsAreNotCounted()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        _ = scene.AddStockpile(StockCells(scene));
        var cells = StockCells(scene).ToList();
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[0]);
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[1]);
        scene.Fog(cells[1]);
        Expect.AreEqual(before + 1, Count(scene, ThingDefOf.MeleeWeapon_Knife));
    }

    [Test]
    public static void QualityRangeFiltersThings()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(StockCells(scene));
        var cells = StockCells(scene).ToList();
        var awful = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[0]);
        var good = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[1]);
        awful
            .TryGetComp<CompQuality>()
            .SetQuality(QualityCategory.Awful, ArtGenerationContext.Colony);
        good.TryGetComp<CompQuality>()
            .SetQuality(QualityCategory.Good, ArtGenerationContext.Colony);

        var filter = FilterFor(ThingDefOf.MeleeWeapon_Knife);
        filter.AllowedQualityLevels = new QualityRange(
            QualityCategory.Good,
            QualityCategory.Legendary
        );
        var count = scene.Map.CountProducts(filter);

        var allQualities = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        Expect.AreEqual(allQualities - 1, count);
    }

    [Test]
    public static void HitPointsPercentFiltersThings()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(StockCells(scene));
        var cells = StockCells(scene).ToList();
        var damaged = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[0]);
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[1]);
        damaged.HitPoints = damaged.MaxHitPoints / 2;

        var filter = FilterFor(ThingDefOf.MeleeWeapon_Knife);
        filter.AllowedHitPointsPercents = new FloatRange(0.9f, 1f);
        var count = scene.Map.CountProducts(filter);

        Expect.AreEqual(Count(scene, ThingDefOf.MeleeWeapon_Knife) - 1, count);
    }

    [Test]
    public static void UntrackedHitPointsStillCountWithTheDefaultRange()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        _ = scene.AddStockpile(StockCells(scene));
        var thing = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, StockCells(scene).First());
        thing.HitPoints = -1;

        Expect.AreEqual(before + 1, Count(scene, ThingDefOf.MeleeWeapon_Knife));
    }

    [Test]
    public static void CountingAcrossManyYieldsMatchesTheNumberOfThings()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.MeleeWeapon_Knife);
        _ = scene.AddStockpile(StockCells(scene));
        foreach (var cell in StockCells(scene))
        {
            _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cell);
        }

        Expect.AreEqual(before + 25, Count(scene, ThingDefOf.MeleeWeapon_Knife));
    }

    [Test]
    public static void StockpileCountsEveryAllowedDefInItAndNoOthers()
    {
        using var scene = new ManagerScene();
        var zone = scene.AddStockpile(StockCells(scene));
        var cells = StockCells(scene).ToList();
        _ = scene.SpawnThing(ThingDefOf.Steel, cells[0], 40);
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, cells[1]);
        _ = scene.SpawnThing(ThingDefOf.WoodLog, cells[2], 50);
        _ = scene.SpawnThing(ThingDefOf.Steel, OutsideCell(scene), 30);

        var filter = FilterFor(ThingDefOf.Steel);
        filter.SetAllow(ThingDefOf.MeleeWeapon_Knife, true);

        Expect.AreEqual(41, scene.Map.CountProducts(filter, zone));
        Expect.AreEqual(41, scene.Map.CountProducts(filter, zone, countAllOnMap: true));
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void ThingsChangingWhileTheCountIsPausedDoNotBreakIt(bool inStockpile)
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.ShowAdvancedPerformanceSettings,
            v => settings.ShowAdvancedPerformanceSettings = v,
            false
        );
        scene.Set(() => settings.OperationsPerTick, v => settings.OperationsPerTick = v, 1);
        var zone = scene.AddStockpile(StockCells(scene));
        var knives = StockCells(scene)
            .Select(c => scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, c))
            .ToList();

        using var counting = scene
            .Map.CountProductsCoroutine(
                FilterFor(ThingDefOf.MeleeWeapon_Knife),
                new Boxed<int>(),
                inStockpile ? zone : null
            )
            .GetEnumerator();
        Expect.IsTrue(counting.MoveNext());
        foreach (var knife in knives.Skip(1))
        {
            knife.Destroy();
        }
        _ = scene.SpawnThing(ThingDefOf.MeleeWeapon_Knife, StockCells(scene).Last());

        while (counting.MoveNext()) { }
    }

    [Test]
    public static void NullArgumentsThrowWhenTheCoroutineStarts()
    {
        using var scene = new ManagerScene();
        var filter = FilterFor(ThingDefOf.Steel);

        _ = Expect.Throws<ArgumentNullException>(() =>
            Utilities
                .CountProductsCoroutine(null!, filter, new Boxed<int>())
                .GetEnumerator()
                .MoveNext()
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Utilities
                .CountProductsCoroutine(scene.Map, null!, new Boxed<int>())
                .GetEnumerator()
                .MoveNext()
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Utilities.CountProductsCoroutine(scene.Map, filter, null!).GetEnumerator().MoveNext()
        );
    }

    [Test]
    public static void NullThingDefInTheFilterIsSkipped()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.Steel);
        _ = scene.AddStockpile(StockCells(scene));
        _ = scene.SpawnThing(ThingDefOf.Steel, StockCells(scene).First(), 40);
        var filter = FilterFor(ThingDefOf.Steel);
        // Not reachable through ThingFilter's own API, but a report showed it can happen.
        _ = filter.allowedDefs.Add(null);
        scene.Map.resourceCounter.UpdateResourceCounts();

        Expect.AreEqual(before + 40, scene.Map.CountProducts(filter));
        Expect.AreEqual(before + 40, scene.Map.CountProducts(filter, countAllOnMap: true));
    }

    private static MinifiedThing SpawnPackedBed(
        ManagerScene scene,
        IntVec3 cell,
        QualityCategory quality = QualityCategory.Normal
    )
    {
        var bed = ThingMaker.MakeThing(ThingDefOf.Bed, GenStuff.DefaultStuffFor(ThingDefOf.Bed));
        bed.TryGetComp<CompQuality>().SetQuality(quality, ArtGenerationContext.Colony);
        return scene.Spawn(bed.MakeMinified(), cell);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void AllowAllFilterCountsAPackedBuildingOnceWithoutLoggingAnError(
        bool countAllOnMap
    )
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(StockCells(scene));
        var filter = new ThingFilter();
        filter.SetAllowAll(null);
        Expect.IsTrue(filter.Allows(ThingDefOf.MinifiedThing));
        // Vanilla logs its error about looking up MinifiedThing only once per session, under this
        // key, so an earlier test could otherwise hide it from this one.
        _ = Log.usedKeys.Remove(1927834012);

        var before = 0;
        var after = 0;
        var errors = ManagerScene.CaptureErrors(() =>
        {
            before = scene.Map.CountProducts(filter, countAllOnMap: countAllOnMap);
            _ = SpawnPackedBed(scene, StockCells(scene).First());
            after = scene.Map.CountProducts(filter, countAllOnMap: countAllOnMap);
        });

        Expect.IsFalse(errors.Any(e => e.Contains("MinifiedThing", StringComparison.Ordinal)));
        Expect.AreEqual(before + 1, after);
    }

    [Test]
    public static void PackedBuildingIsCountedAsTheBuildingInIt()
    {
        using var scene = new ManagerScene();
        var before = Count(scene, ThingDefOf.Bed);
        var beforeOnMap = Count(scene, ThingDefOf.Bed, countAllOnMap: true);
        var otherBefore = Count(scene, ThingDefOf.MeleeWeapon_Knife, countAllOnMap: true);
        var zone = scene.AddStockpile(StockCells(scene));
        _ = SpawnPackedBed(scene, StockCells(scene).First());
        _ = SpawnPackedBed(scene, OutsideCell(scene));

        Expect.AreEqual(before + 1, Count(scene, ThingDefOf.Bed));
        Expect.AreEqual(beforeOnMap + 2, Count(scene, ThingDefOf.Bed, countAllOnMap: true));
        Expect.AreEqual(1, Count(scene, ThingDefOf.Bed, zone));
        Expect.AreEqual(
            otherBefore,
            Count(scene, ThingDefOf.MeleeWeapon_Knife, countAllOnMap: true)
        );
        Expect.AreEqual(0, Count(scene, ThingDefOf.MeleeWeapon_Knife, zone));
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void PackedBuildingIsFilteredByTheQualityAndHitPointsOfTheBuildingInIt(
        bool inStockpile
    )
    {
        using var scene = new ManagerScene();
        var filter = FilterFor(ThingDefOf.Bed);
        filter.AllowedQualityLevels = new QualityRange(
            QualityCategory.Good,
            QualityCategory.Legendary
        );
        filter.AllowedHitPointsPercents = new FloatRange(0.9f, 1f);
        var zone = scene.AddStockpile(StockCells(scene));
        var countedZone = inStockpile ? zone : null;
        var before = scene.Map.CountProducts(filter, countedZone);
        var cells = StockCells(scene).ToList();
        _ = SpawnPackedBed(scene, cells[0], QualityCategory.Good);
        _ = SpawnPackedBed(scene, cells[1], QualityCategory.Awful);
        var damaged = SpawnPackedBed(scene, cells[2], QualityCategory.Good).InnerThing;
        damaged.HitPoints = damaged.MaxHitPoints / 2;

        Expect.AreEqual(before + 1, scene.Map.CountProducts(filter, countedZone));
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void PackedBuildingsDisappearingWhileTheCountIsPausedAreNotCounted(
        bool inStockpile
    )
    {
        using var scene = new ManagerScene();
        var settings = ColonyManagerReduxMod.Settings;
        scene.Set(
            () => settings.ShowAdvancedPerformanceSettings,
            v => settings.ShowAdvancedPerformanceSettings = v,
            false
        );
        scene.Set(() => settings.OperationsPerTick, v => settings.OperationsPerTick = v, 1);
        var zone = scene.AddStockpile(StockCells(scene));
        var beds = StockCells(scene).Take(5).Select(c => SpawnPackedBed(scene, c)).ToList();

        Boxed<int> count = new();
        using var counting = scene
            .Map.CountProductsCoroutine(FilterFor(ThingDefOf.Bed), count, inStockpile ? zone : null)
            .GetEnumerator();
        while (count.Value == 0 && counting.MoveNext()) { }
        var countWhenPaused = count.Value;
        Expect.IsTrue(countWhenPaused > 0);
        foreach (var bed in beds)
        {
            bed.Destroy();
        }

        while (counting.MoveNext()) { }

        Expect.AreEqual(countWhenPaused, count.Value);
    }

    // Spawning a building that can't overlap zones takes its cells out of the stockpile.
    private static void LetBedsStandInStockpiles(ManagerScene scene) =>
        scene.Set(
            () => ThingDefOf.Bed.canOverlapZones,
            v => ThingDefOf.Bed.canOverlapZones = v,
            true
        );

    [Test]
    public static void InstalledBuildingCoveringSeveralStockpileCellsIsCountedOnce()
    {
        using var scene = new ManagerScene();
        LetBedsStandInStockpiles(scene);
        var zone = scene.AddStockpile(StockCells(scene));
        var bed = scene.SpawnThing(ThingDefOf.Bed, StockCells(scene).ElementAt(12));
        Expect.AreEqual(2, bed.OccupiedRect().Count(zone.ContainsCell));

        Expect.AreEqual(1, Count(scene, ThingDefOf.Bed, zone, countAllOnMap: true));
        Expect.AreEqual(1, CountBeds(scene, zone, false, countInstalledBuildings: true));
        Expect.AreEqual(0, CountBeds(scene, zone, true, countInstalledBuildings: false));
    }

    private static int CountBeds(
        ManagerScene scene,
        Zone_Stockpile? stockpile,
        bool countAllOnMap,
        bool countInstalledBuildings
    )
    {
        scene.Map.resourceCounter.UpdateResourceCounts();
        return scene.Map.CountProducts(
            FilterFor(ThingDefOf.Bed),
            stockpile,
            countAllOnMap,
            countInstalledBuildings
        );
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void InstalledBuildingsAreOnlyCountedWhenAskedFor(bool countAllOnMap)
    {
        using var scene = new ManagerScene();
        LetBedsStandInStockpiles(scene);
        _ = scene.AddStockpile(StockCells(scene));
        var without = CountBeds(scene, null, countAllOnMap, countInstalledBuildings: false);
        var with = CountBeds(scene, null, countAllOnMap, countInstalledBuildings: true);

        _ = scene.SpawnThing(ThingDefOf.Bed, StockCells(scene).ElementAt(12));
        _ = scene.SpawnThing(ThingDefOf.Bed, OutsideCell(scene));
        _ = SpawnPackedBed(scene, StockCells(scene).First());

        Expect.AreEqual(
            without + 1,
            CountBeds(scene, null, countAllOnMap, countInstalledBuildings: false)
        );
        Expect.AreEqual(
            with + 3,
            CountBeds(scene, null, countAllOnMap, countInstalledBuildings: true)
        );
    }

    private static void ResetCountedResources(Map map)
    {
        ResourceCounter.ResetDefs();
        map.resourceCounter.ResetResourceCounts();
        map.resourceCounter.UpdateResourceCounts();
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void InstalledBuildingsThatAreResourcesFollowTheSameSetting(bool countAllOnMap)
    {
        using var scene = new ManagerScene();
        LetBedsStandInStockpiles(scene);
        // Runs after the bed's own value is brought back.
        scene.OnDispose(() => ResetCountedResources(scene.Map));
        scene.Set(
            () => ThingDefOf.Bed.resourceReadoutPriority,
            v => ThingDefOf.Bed.resourceReadoutPriority = v,
            ResourceCountPriority.Middle
        );
        ResetCountedResources(scene.Map);
        Expect.IsTrue(ThingDefOf.Bed.CountAsResource);
        _ = scene.AddStockpile(StockCells(scene));
        var without = CountBeds(scene, null, countAllOnMap, countInstalledBuildings: false);
        var with = CountBeds(scene, null, countAllOnMap, countInstalledBuildings: true);

        _ = scene.SpawnThing(ThingDefOf.Bed, StockCells(scene).ElementAt(12));
        _ = scene.SpawnThing(ThingDefOf.Bed, OutsideCell(scene));

        Expect.AreEqual(
            without,
            CountBeds(scene, null, countAllOnMap, countInstalledBuildings: false)
        );
        Expect.AreEqual(
            with + 2,
            CountBeds(scene, null, countAllOnMap, countInstalledBuildings: true)
        );
    }
}
