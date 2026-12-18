// VenerationCoverageCacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class VenerationCoverageCacheTests
{
    [Test]
    public static void CollectDistinctIdeosKeepsEachIdeoOnceAndReportsColonistsWithoutOne()
    {
        var a = new Ideo();
        var b = new Ideo();
        var ideos = new List<Ideo> { new() };

        var anyWithoutIdeo = VenerationCoverageCache.CollectDistinctIdeos(
            [a, null, b, a, b],
            ideos
        );

        Expect.IsTrue(anyWithoutIdeo);
        Expect.AreEqual(2, ideos.Count);
        Expect.IsTrue(ideos.Contains(a) && ideos.Contains(b));
    }

    [Test]
    public static void CollectDistinctIdeosReportsNoColonistWithoutIdeoWhenAllHaveOne()
    {
        var a = new Ideo();
        var ideos = new List<Ideo>();

        Expect.IsFalse(VenerationCoverageCache.CollectDistinctIdeos([a, a], ideos));
    }

    private static readonly ThingDef VeneratedRace = new() { defName = "VeneratedRace" };
    private static readonly ThingDef OtherRace = new() { defName = "OtherRace" };

    private static void Coverage(
        List<Ideo> ideos,
        bool anyWithoutIdeo,
        HashSet<Ideo> veneratingIdeos,
        out bool atLeastOne,
        out bool all
    ) =>
        VenerationCoverageCache.GetVenerationCoverage(
            ideos,
            anyWithoutIdeo,
            VeneratedRace,
            (ideo, race) => race == VeneratedRace && veneratingIdeos.Contains(ideo),
            out atLeastOne,
            out all
        );

    [Test]
    public static void VenerationCoverageIsAllWhenEveryIdeoVenerates()
    {
        var a = new Ideo();
        var b = new Ideo();

        Coverage([a, b], anyWithoutIdeo: false, [a, b], out var atLeastOne, out var all);

        Expect.IsTrue(atLeastOne);
        Expect.IsTrue(all);
    }

    [Test]
    public static void VenerationCoverageIsSomeWhenOnlyOneIdeoVenerates()
    {
        var a = new Ideo();
        var b = new Ideo();

        Coverage([a, b], anyWithoutIdeo: false, [b], out var atLeastOne, out var all);

        Expect.IsTrue(atLeastOne);
        Expect.IsFalse(all);
    }

    [Test]
    public static void VenerationCoverageIsSomeWhenAColonistHasNoIdeo()
    {
        var a = new Ideo();

        Coverage([a], anyWithoutIdeo: true, [a], out var atLeastOne, out var all);

        Expect.IsTrue(atLeastOne);
        Expect.IsFalse(all);
    }

    [Test]
    public static void VenerationCoverageIsNoneWhenNoIdeoVenerates()
    {
        var a = new Ideo();

        Coverage([a], anyWithoutIdeo: false, [], out var atLeastOne, out _);

        Expect.IsFalse(atLeastOne);
    }

    [Test]
    public static void CacheReadsTheColonistsOnlyOncePerFrame()
    {
        var a = new Ideo();
        var reads = 0;
        var cache = new VenerationCoverageCache(
            () =>
            {
                reads++;
                return [a];
            },
            (ideo, race) => race == VeneratedRace
        );

        cache.GetCoverage(VeneratedRace, frame: 1, out _, out _);
        cache.GetCoverage(OtherRace, frame: 1, out _, out _);
        cache.GetCoverage(VeneratedRace, frame: 1, out _, out _);

        Expect.AreEqual(1, reads);
    }

    [Test]
    public static void CacheReadsTheColonistsAgainOnANewFrame()
    {
        var a = new Ideo();
        var b = new Ideo();
        var colonistIdeos = new List<Ideo?> { a };
        var cache = new VenerationCoverageCache(
            () => colonistIdeos,
            (ideo, race) => ideo == a && race == VeneratedRace
        );

        cache.GetCoverage(VeneratedRace, frame: 1, out _, out var allOnFirstFrame);
        colonistIdeos.Add(b);
        cache.GetCoverage(VeneratedRace, frame: 2, out var atLeastOne, out var all);

        Expect.IsTrue(allOnFirstFrame);
        Expect.IsTrue(atLeastOne);
        Expect.IsFalse(all);
    }

    [Test]
    public static void CacheReportsCoveragePerRace()
    {
        var a = new Ideo();
        var cache = new VenerationCoverageCache(() => [a], (ideo, race) => race == VeneratedRace);

        cache.GetCoverage(VeneratedRace, frame: 1, out var veneratedAtLeastOne, out var all);
        cache.GetCoverage(OtherRace, frame: 1, out var otherAtLeastOne, out _);

        Expect.IsTrue(veneratedAtLeastOne);
        Expect.IsTrue(all);
        Expect.IsFalse(otherAtLeastOne);
    }
}
