// ManagerSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ManagerScene"/> gives its jobs freshly made default settings, so no scene test
/// depends on the defaults saved in the mod's config.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerSceneTests
{
    private static ManagerDef MiningDef => DefDatabase<ManagerDef>.GetNamed("CM_MiningManager");

    private static ManagerDefaultSettings_Mining LiveMiningDefaults =>
        ColonyManagerReduxMod.Settings.ManagerDefaultSettingsFor<ManagerDefaultSettings_Mining>(
            MiningDef
        )!;

    [Test]
    public static void SceneJobsTakeFreshDefaultsRatherThanTheSavedOnes()
    {
        var fresh = (ManagerDefaultSettings_Mining)
            ManagerDefMaker.MakeManagerDefaultSettings(MiningDef)!;
        var live = LiveMiningDefaults;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => live.DefaultCheckRoofSupport,
            v => live.DefaultCheckRoofSupport = v,
            !fresh.DefaultCheckRoofSupport
        );
        restorer.Set(
            () => live.DefaultCountChunkProducts,
            v => live.DefaultCountChunkProducts = v,
            !fresh.DefaultCountChunkProducts
        );

        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Mining>("CM_MiningManager");

        Expect.AreEqual(fresh.DefaultCheckRoofSupport, job.CheckRoofSupport);
        Expect.AreEqual(fresh.DefaultCountChunkProducts, job.CountChunkProducts);
    }

    [Test]
    public static void DisposingTheSceneBringsBackTheSavedDefaults()
    {
        var live = LiveMiningDefaults;

        using (new ManagerScene())
        {
            Expect.IsFalse(
                ReferenceEquals(live, LiveMiningDefaults),
                "The scene still uses the saved defaults."
            );
        }

        Expect.IsTrue(
            ReferenceEquals(live, LiveMiningDefaults),
            "The saved defaults weren't brought back."
        );
    }
}
