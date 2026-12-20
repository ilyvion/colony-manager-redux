// TDEnhancementPackAreaFilterSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Tests;
using DevTools.Testing;
using TD_Enhancement_Pack;

namespace ColonyManagerRedux.TDEnhancementPack.Tests;

/// <summary>
/// The area selectors' lists with TD Enhancement Pack's 'area for types' marks, through the
/// registered <see cref="AreaFilterDef"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TDEnhancementPackAreaFilterSceneTests
{
    private static void SetAreaForTypes(ManagerScene scene, bool value) =>
        scene.Set(
            () => TD_Enhancement_Pack.Mod.settings.areaForTypes,
            v => TD_Enhancement_Pack.Mod.settings.areaForTypes = v,
            value
        );

    private static Area_Allowed AddMarkedArea(
        ManagerScene scene,
        string label,
        Func<MapComponent_AreaOrder, HashSet<Area>> mark
    )
    {
        var area = scene.AddArea(label);
        var set = mark(scene.Map.GetComponent<MapComponent_AreaOrder>());
        _ = set.Add(area);
        scene.OnDispose(() => set.Remove(area));
        return area;
    }

    private static Area_Allowed AddNotForColonists(ManagerScene scene) =>
        AddMarkedArea(scene, "CMRTest-notForColonists", c => c.notForColonists);

    private static Area_Allowed AddNotForAnimals(ManagerScene scene) =>
        AddMarkedArea(scene, "CMRTest-notForAnimals", c => c.notForAnimals);

    private static bool Lists(ManagerScene scene, AreaPurpose purpose, Area area) =>
        AreaFilters.AssignableAreas(scene.Map, purpose).Contains(area);

    [Test]
    public static void TheFilterIsRegistered() =>
        Expect.IsTrue(
            DefDatabase<AreaFilterDef>.AllDefsListForReading.Any(d =>
                d.Filter is AreaFilter_TDEnhancementPack
            )
        );

    [Test]
    public static void AnAreaNotForColonistsIsHiddenFromColonistSelectors()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, true);
        var area = AddNotForColonists(scene);

        Expect.IsFalse(Lists(scene, AreaPurpose.Colonists, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Animals, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Any, area));
    }

    [Test]
    public static void AnAreaNotForAnimalsIsHiddenFromAnimalSelectors()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, true);
        var area = AddNotForAnimals(scene);

        Expect.IsFalse(Lists(scene, AreaPurpose.Animals, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Colonists, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Any, area));
    }

    [Test]
    public static void AnAreaNotForMechsIsListedEverywhere()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, true);
        var area = AddMarkedArea(scene, "CMRTest-notForMechs", c => c.notForMechs);

        Expect.IsTrue(Lists(scene, AreaPurpose.Colonists, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Animals, area));
    }

    [Test]
    public static void AnUnmarkedAreaIsListedEverywhere()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, true);
        var area = scene.AddArea("CMRTest-unmarked");

        Expect.IsTrue(Lists(scene, AreaPurpose.Colonists, area));
        Expect.IsTrue(Lists(scene, AreaPurpose.Animals, area));
    }

    [Test]
    public static void NothingIsHiddenWhileAreaForTypesIsOff()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, false);
        var notForColonists = AddNotForColonists(scene);
        var notForAnimals = AddNotForAnimals(scene);

        Expect.IsTrue(Lists(scene, AreaPurpose.Colonists, notForColonists));
        Expect.IsTrue(Lists(scene, AreaPurpose.Animals, notForAnimals));
    }

    [Test]
    public static void AHiddenAreaThatIsSelectedIsStillListed()
    {
        using var scene = new ManagerScene();
        SetAreaForTypes(scene, true);
        var area = AddNotForColonists(scene);

        Expect.IsTrue(
            AreaFilters
                .AssignableAreas(scene.Map, AreaPurpose.Colonists, a => a == area)
                .Contains(area)
        );
    }
}
