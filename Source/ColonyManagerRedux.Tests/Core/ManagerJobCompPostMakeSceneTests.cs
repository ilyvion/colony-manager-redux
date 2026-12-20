// ManagerJobCompPostMakeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using static ColonyManagerRedux.Tests.ManagerJobCompDefaultSettingsTests;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="ManagerJobComp.PostMake"/> on newly made jobs, and the comp's
/// <see cref="ManagerJobComp.DefaultSettings"/>.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobCompPostMakeSceneTests
{
    private sealed class RecordingComp : ManagerJobComp
    {
        public int PostMakeCount;
        public ManagerJobCompDefaultSettings? DefaultSettingsSeenInPostMake;

        protected internal override void PostMake()
        {
            PostMakeCount++;
            DefaultSettingsSeenInPostMake = DefaultSettings;
        }
    }

    private sealed class ThrowingPostMakeComp : ManagerJobComp
    {
        protected internal override void PostMake() =>
            throw new InvalidOperationException("PostMake failed on purpose");
    }

    private static ManagerDef MakeDef(params ManagerJobCompProperties[] comps) =>
        new()
        {
            defName = "CMRTest_" + Guid.NewGuid().ToString("N"),
            managerJobClass = typeof(TestManagerJobA),
            managerDefaultSettingsClass = typeof(TestDefaultSettings),
            jobComps = [.. comps],
        };

    // The scene's own default settings list, so the def's entry is thrown away on dispose.
    private static ManagerDefaultSettings RegisterDefaultSettings(ManagerDef def)
    {
        var settings = ManagerDefMaker.MakeManagerDefaultSettings(def)!;
        ColonyManagerReduxMod.Settings._managerDefaultSettings.Add(settings);
        return settings;
    }

    [Test]
    public static void NewJobCallsCompPostMakeOnceWithItsDefaultSettingsAvailable()
    {
        using var scene = new ManagerScene();
        var props = new ManagerJobCompProperties
        {
            compClass = typeof(RecordingComp),
            defaultSettingsClass = typeof(TestCompDefaultSettings),
        };
        var def = MakeDef(props);
        var defaultSettings = RegisterDefaultSettings(def);

        var job = scene.Manager.NewJob<TestManagerJobA>(def);

        var comp = job.CompOfType<RecordingComp>()!;
        Expect.AreEqual(1, comp.PostMakeCount);
        Expect.ReferencesAreEqual(
            defaultSettings.CompDefaultSettingsFor(props),
            comp.DefaultSettingsSeenInPostMake
        );
        Expect.IsNotNull(comp.DefaultSettingsSeenInPostMake);
    }

    [Test]
    public static void CompWithoutADefaultSettingsClassHasNoDefaultSettings()
    {
        using var scene = new ManagerScene();
        var def = MakeDef(new ManagerJobCompProperties { compClass = typeof(RecordingComp) });
        _ = RegisterDefaultSettings(def);

        var job = scene.Manager.NewJob<TestManagerJobA>(def);

        var comp = job.CompOfType<RecordingComp>()!;
        Expect.AreEqual(1, comp.PostMakeCount);
        Expect.IsNull(comp.DefaultSettings);
    }

    [Test]
    public static void CompOfAJobTypeWithoutJobDefaultsHasNoDefaultSettings()
    {
        using var scene = new ManagerScene();
        var def = MakeDef(
            new ManagerJobCompProperties
            {
                compClass = typeof(RecordingComp),
                defaultSettingsClass = typeof(TestCompDefaultSettings),
            }
        );
        def.managerDefaultSettingsClass = null;

        var job = scene.Manager.NewJob<TestManagerJobA>(def);

        var comp = job.CompOfType<RecordingComp>()!;
        Expect.AreEqual(1, comp.PostMakeCount);
        Expect.IsNull(comp.DefaultSettingsSeenInPostMake);
    }

    [Test]
    [ErrorsAllowed("PostMake failed on purpose")]
    public static void CompThatThrowsInPostMakeIsLoggedAndTheJobAndOtherCompsAreStillMade()
    {
        using var scene = new ManagerScene();
        var def = MakeDef(
            new ManagerJobCompProperties { compClass = typeof(ThrowingPostMakeComp) },
            new ManagerJobCompProperties { compClass = typeof(RecordingComp) }
        );

        TestManagerJobA? job = null;
        var errors = ManagerScene.CaptureErrors(() =>
            job = scene.Manager.NewJob<TestManagerJobA>(def)
        );

        Expect.IsNotEmpty(errors);
        Expect.IsNotNull(job);
        Expect.AreEqual(1, job!.CompOfType<RecordingComp>()!.PostMakeCount);
    }
}
