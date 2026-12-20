// CompManagerStationSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>The gizmos a spawned manager station yields.</summary>
[TestFixture(TestType.Playing)]
internal sealed class CompManagerStationSceneTests
{
    private const string RunLabel = "DEV: Run manager job";
    private const string RunningLabel = "DEV: Running manager job...";

    [Test]
    public static void WithoutDevGizmosOnlyTheOpenManagerTabCommandIsShown()
    {
        using var scene = new ManagerScene();
        SetShowDevGizmos(scene, false);
        var comp = SpawnStation(scene);

        var gizmos = comp.CompGetGizmosExtra().ToList();

        Expect.AreEqual(1, gizmos.Count);
        ExpectOpenManagerTabCommand(gizmos[0]);
    }

    [Test]
    public static void WithDevGizmosTheRunManagerJobCommandIsAlsoShown()
    {
        using var scene = new ManagerScene();
        SetShowDevGizmos(scene, true);
        var comp = SpawnStation(scene);

        var gizmos = comp.CompGetGizmosExtra().ToList();

        Expect.AreEqual(2, gizmos.Count);
        ExpectOpenManagerTabCommand(gizmos[0]);
        var run = (Command_Action)gizmos[1];
        Expect.AreEqual(RunLabel, run.defaultLabel);
        Expect.IsFalse(run.Disabled);
    }

    [Test]
    public static void TheRunManagerJobCommandIsDisabledUntilItsRunCompletes()
    {
        using var scene = new ManagerScene();
        SetShowDevGizmos(scene, true);
        var job = scene.AddJob<TestManagerJobA>();
        job.Untouch();
        var comp = SpawnStation(scene);

        RunCommand(comp).action();

        var running = RunCommand(comp);
        Expect.AreEqual(RunningLabel, running.defaultLabel);
        Expect.IsTrue(running.Disabled);

        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();
        for (var i = 0; i < 100 && RunCommand(comp).Disabled; i++)
        {
            coroutines.GameComponentTick();
        }

        Expect.AreEqual(1, job.ExecuteCount, "The run executed the job.");
        var finished = RunCommand(comp);
        Expect.AreEqual(RunLabel, finished.defaultLabel);
        Expect.IsFalse(finished.Disabled);
    }

    // DebugSettings.ShowDevGizmos is dev mode and god mode together. Prefs.data is written
    // directly, since the Prefs.DevMode setter saves the prefs file.
    private static void SetShowDevGizmos(ManagerScene scene, bool value)
    {
        var prefs = Prefs.data;
        scene.Set(() => prefs.devMode, v => prefs.devMode = v, true);
        scene.Set(() => DebugSettings.godMode, v => DebugSettings.godMode = v, value);
        Expect.AreEqual(value, DebugSettings.ShowDevGizmos);
    }

    private static CompManagerStation SpawnStation(ManagerScene scene) =>
        scene
            .SpawnBuilding(
                DefDatabase<ThingDef>.GetNamed("CM_ManagerStation"),
                scene.Map.Center + new IntVec3(5, 0, 0)
            )
            .GetComp<CompManagerStation>();

    private static Command_Action RunCommand(CompManagerStation comp) =>
        (Command_Action)comp.CompGetGizmosExtra().ElementAt(1);

    private static void ExpectOpenManagerTabCommand(Gizmo gizmo)
    {
        var command = (Command_Action)gizmo;
        Expect.AreEqual<string>(
            LanguageData.ManagerStation.OpenManagerTab.Self,
            command.defaultLabel
        );
        Expect.AreEqual<string>(
            LanguageData.ManagerStation.OpenManagerTab.Tip,
            command.defaultDesc
        );
        Expect.AreEqual(Resources.ManagerTab_Gizmo, command.icon);
    }
}
