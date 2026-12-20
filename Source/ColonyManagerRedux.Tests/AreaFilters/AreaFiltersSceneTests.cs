// AreaFiltersSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.Playing)]
internal sealed class AreaFiltersSceneTests
{
    private sealed class HideForPurpose(Area? hiddenArea, AreaPurpose hiddenFor) : AreaFilter
    {
        public List<AreaPurpose> AskedFor { get; } = [];

        public override bool Allows(Area area, AreaPurpose purpose)
        {
            AskedFor.Add(purpose);
            return area != hiddenArea || purpose != hiddenFor;
        }
    }

    private static List<Area> Assignable(
        ManagerScene scene,
        AreaPurpose purpose,
        IReadOnlyList<AreaFilter> filters,
        Predicate<Area>? isSelected = null
    ) => AreaFilters.AssignableAreas(scene.Map.areaManager.AllAreas, purpose, filters, isSelected);

    [Test]
    public static void WithoutFiltersEveryAssignableAreaIsListed()
    {
        using var scene = new ManagerScene();
        var a = scene.AddArea("CMRTest-a");
        var b = scene.AddArea("CMRTest-b");

        var areas = Assignable(scene, AreaPurpose.Colonists, []);

        Expect.IsTrue(areas.Contains(a));
        Expect.IsTrue(areas.Contains(b));
        Expect.IsFalse(areas.Any(x => !x.AssignableAsAllowed()));
    }

    [Test]
    public static void AFilterHidesAnAreaForItsPurpose()
    {
        using var scene = new ManagerScene();
        var shown = scene.AddArea("CMRTest-shown");
        var hidden = scene.AddArea("CMRTest-hidden");

        var areas = Assignable(
            scene,
            AreaPurpose.Animals,
            [new HideForPurpose(hidden, AreaPurpose.Animals)]
        );

        Expect.IsTrue(areas.Contains(shown));
        Expect.IsFalse(areas.Contains(hidden));
    }

    [Test]
    public static void AFilterLeavesAnAreaForOtherPurposes()
    {
        using var scene = new ManagerScene();
        var area = scene.AddArea("CMRTest-area");
        var filter = new HideForPurpose(area, AreaPurpose.Animals);

        Expect.IsTrue(Assignable(scene, AreaPurpose.Colonists, [filter]).Contains(area));
        Expect.IsTrue(Assignable(scene, AreaPurpose.Any, [filter]).Contains(area));
    }

    [Test]
    public static void FiltersAreAskedWithTheSelectorsPurpose()
    {
        using var scene = new ManagerScene();
        _ = scene.AddArea("CMRTest-area");
        var filter = new HideForPurpose(null, AreaPurpose.Any);

        _ = Assignable(scene, AreaPurpose.Colonists, [filter]);

        Expect.IsTrue(filter.AskedFor.Count > 0);
        Expect.IsTrue(filter.AskedFor.All(p => p == AreaPurpose.Colonists));
    }

    [Test]
    public static void AnAreaHiddenByAnyFilterIsNotListed()
    {
        using var scene = new ManagerScene();
        var a = scene.AddArea("CMRTest-a");
        var b = scene.AddArea("CMRTest-b");

        var areas = Assignable(
            scene,
            AreaPurpose.Colonists,
            [
                new HideForPurpose(a, AreaPurpose.Colonists),
                new HideForPurpose(b, AreaPurpose.Colonists),
            ]
        );

        Expect.IsFalse(areas.Contains(a));
        Expect.IsFalse(areas.Contains(b));
    }

    [Test]
    public static void ASelectedAreaIsListedEvenWhenHidden()
    {
        using var scene = new ManagerScene();
        var hidden = scene.AddArea("CMRTest-hidden");

        var areas = Assignable(
            scene,
            AreaPurpose.Colonists,
            [new HideForPurpose(hidden, AreaPurpose.Colonists)],
            a => a == hidden
        );

        Expect.IsTrue(areas.Contains(hidden));
    }

    [Test]
    public static void AreasKeepTheMapsOrder()
    {
        using var scene = new ManagerScene();
        _ = scene.AddArea("CMRTest-a");
        _ = scene.AddArea("CMRTest-b");
        var expected = scene.Map.areaManager.AllAreas.Where(a => a.AssignableAsAllowed()).ToList();

        var areas = Assignable(scene, AreaPurpose.Colonists, []);

        Expect.IsTrue(expected.SequenceEqual(areas));
    }
}
