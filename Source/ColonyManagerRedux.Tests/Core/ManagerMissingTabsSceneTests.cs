// ManagerMissingTabsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Loading a manager whose saved tabs have data of a mod that was removed: a tab of the mod's own,
/// and a job type hidden in the Overview tab.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerMissingTabsSceneTests
{
    private const string RemovedTab =
        "<li Class=\"RemovedMod.ManagerTab_Turrets\"><setting>1</setting></li>";

    private static ManagerTab_Overview Overview(Manager manager) =>
        manager.Tabs.OfType<ManagerTab_Overview>().Single();

    private static ManagerDef Hunting => DefDatabase<ManagerDef>.GetNamed("CM_HuntingManager");

    private static ManagerDef Mining => DefDatabase<ManagerDef>.GetNamed("CM_MiningManager");

    /// <summary>Loads a manager that isn't the map's, which stays as it is.</summary>
    private static Manager Load(ManagerScene scene, string xml)
    {
        var loaded = new Manager(scene.Map);
        RemovedMod.ExpectNoProblems(() => ScribeRoundTrip.Load(xml, loaded));
        return loaded;
    }

    private static string SaveWithHiddenJobTypes(ManagerScene scene, params ManagerDef[] hidden)
    {
        var overview = Overview(scene.Manager);
        scene.Set(() => overview._hiddenJobTypes, v => overview._hiddenJobTypes = v, [.. hidden]);
        return ScribeRoundTrip.Save(scene.Manager);
    }

    [Test]
    public static void ARemovedModsTabIsLeftOutAndTheOthersLoad()
    {
        using var scene = new ManagerScene();
        var xml = SaveWithHiddenJobTypes(scene, Hunting);
        Expect.IsTrue(xml.Contains("<tabs>", StringComparison.Ordinal), xml);

        var loaded = Load(
            scene,
            xml.Replace("<tabs>", "<tabs>" + RemovedTab, StringComparison.Ordinal)
        );

        Expect.AreEqual(scene.Manager.Tabs.Count, loaded.Tabs.Count);
        Expect.That(() => Overview(loaded)._hiddenJobTypes.SequenceEqual([Hunting]));
        _ = Load(scene, ScribeRoundTrip.Save(loaded));
    }

    [Test]
    public static void ARemovedModsHiddenJobTypeIsIgnoredAndHiddenAgainOnceTheModIsBack()
    {
        using var scene = new ManagerScene();
        var xml = RemovedMod.Rename(SaveWithHiddenJobTypes(scene, Hunting, Mining), Mining.defName);

        var loaded = Load(scene, xml);
        Expect.That(() => Overview(loaded)._hiddenJobTypes.SequenceEqual([Hunting]));

        loaded = Load(scene, ScribeRoundTrip.Save(loaded));
        loaded = Load(
            scene,
            RemovedMod.Rename(ScribeRoundTrip.Save(loaded), RemovedMod.DefName, Mining.defName)
        );
        Expect.That(() => Overview(loaded)._hiddenJobTypes.SetEquals([Hunting, Mining]));
    }
}
