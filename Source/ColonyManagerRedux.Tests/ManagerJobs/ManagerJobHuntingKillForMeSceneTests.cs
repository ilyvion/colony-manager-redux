// ManagerJobHuntingKillForMeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// How <see cref="ManagerJob_Hunting"/> marks animals for Kill For Me's animal packs. Runs through
/// the <c>KillForMe</c> test plan.
/// </summary>
[TestFixture(TestType.Playing)]
[LoadIfModsActive("aRandomKiwi.KillForMe")]
internal sealed class ManagerJobHuntingKillForMeSceneTests
{
    private static readonly PawnKindDef Prey = PawnKindDefOf.Muffalo;
    private static readonly PawnKindDef OtherPrey = PawnKindDef.Named("Alpaca");
    private static readonly DesignationDef Kill = DefDatabase<DesignationDef>.GetNamed("KFM_Kill");
    private static readonly DesignationDef DontKill = DefDatabase<DesignationDef>.GetNamed(
        "KFM_DKill"
    );

    private static IntVec3 Slot(ManagerScene scene, int i) =>
        scene.Cells(1, 1, -60 + (i * 3), -40).First();

    private static ManagerJob_Hunting NewJob(
        ManagerScene scene,
        bool useKillForMe,
        PawnKindDef? prey = null
    )
    {
        var job = scene.AddHuntingJob(prey ?? Prey);
        job.UseKillForMe = useKillForMe;
        return job;
    }

    private static Designation? DesignationOn(
        ManagerScene scene,
        Thing thing,
        DesignationDef def
    ) => scene.Map.designationManager.DesignationOn(thing, def);

    private static void Designate(ManagerScene scene, Thing thing, DesignationDef def) =>
        scene.Map.designationManager.AddDesignation(new Designation(thing, def));

    [Test]
    public static void TheIntegrationIsActive()
    {
        Expect.AreEqual(ModIntegrationStatus.Active, ModIntegrations.KillForMe.Status);
        Expect.IsTrue(ManagerJob_Hunting.KillForMeAvailable);
    }

    [Test]
    public static void TheKillDesignationHasTranslatedActionText() =>
        Expect.AreEqual("kill", Kill.ActionText());

    [Test]
    public static void AJobUsingKillForMeMarksAnimalsForPacksOnly()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: true);
        var animal = scene.SpawnAnimal(Prey, Slot(scene, 0));

        scene.RunJob(job);

        Expect.IsNotNull(DesignationOn(scene, animal, Kill));
        Expect.IsNull(DesignationOn(scene, animal, DesignationDefOf.Hunt));
        Expect.AreEqual(1, job.Designations.Count);
    }

    [Test]
    public static void AJobNotUsingKillForMeMarksAnimalsForHuntersOnly()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: false);
        var animal = scene.SpawnAnimal(Prey, Slot(scene, 0));

        scene.RunJob(job);

        Expect.IsNull(DesignationOn(scene, animal, Kill));
        Expect.IsNotNull(DesignationOn(scene, animal, DesignationDefOf.Hunt));
    }

    [Test]
    public static void TwoJobsMarkTheirOwnAnimalsDifferently()
    {
        using var scene = new ManagerScene();
        var hunting = NewJob(scene, useKillForMe: false);
        var killing = NewJob(scene, useKillForMe: true, OtherPrey);
        var hunted = scene.SpawnAnimal(Prey, Slot(scene, 0));
        var killed = scene.SpawnAnimal(OtherPrey, Slot(scene, 1));

        scene.RunJob(hunting);
        scene.RunJob(killing);
        scene.RunJob(hunting);

        Expect.IsNotNull(DesignationOn(scene, hunted, DesignationDefOf.Hunt));
        Expect.IsNull(DesignationOn(scene, hunted, Kill));
        Expect.IsNotNull(DesignationOn(scene, killed, Kill));
        Expect.IsNull(DesignationOn(scene, killed, DesignationDefOf.Hunt));
        Expect.AreEqual(1, hunting.Designations.Count);
        Expect.AreEqual(1, killing.Designations.Count);
    }

    [Test]
    public static void AnAnimalMarkedAsDontKillIsLeftAlone()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: true);
        var animal = scene.SpawnAnimal(Prey, Slot(scene, 0));
        Designate(scene, animal, DontKill);

        scene.RunJob(job);

        Expect.IsNull(DesignationOn(scene, animal, Kill));
        Expect.IsNotNull(DesignationOn(scene, animal, DontKill));
    }

    [Test]
    public static void AnAnimalMarkedForHuntersSinceItWasPlannedIsNotMarkedForPacksToo()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: true);
        var hunted = scene.SpawnAnimal(Prey, Slot(scene, 0));
        var untouched = scene.SpawnAnimal(Prey, Slot(scene, 1));
        var data = new ManagerJob_Hunting.HuntingWorkData
        {
            Kind = ManagerJob_Hunting.HuntingWorkKind.AddDesignations,
            DesignationsToAdd = [(hunted, 1, 1), (untouched, 1, 2)],
        };
        Designate(scene, hunted, DesignationDefOf.Hunt);

        ManagerScene.RunToCompletion(
            job.ExecuteAddDesignations(ManagerScene.NewLog(job), data, new Boxed<bool>(false))
        );

        Expect.IsNull(DesignationOn(scene, hunted, Kill));
        Expect.IsNotNull(DesignationOn(scene, untouched, Kill));
    }

    [Test]
    public static void SwitchingRemovesTheOldMarksAndTheNextRunPlacesNewOnes()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: false);
        var animal = scene.SpawnAnimal(Prey, Slot(scene, 0));

        foreach (var useKillForMe in new[] { true, false })
        {
            var (before, after) = useKillForMe
                ? (DesignationDefOf.Hunt, Kill)
                : (Kill, DesignationDefOf.Hunt);
            scene.RunJob(job);
            Expect.IsNotNull(DesignationOn(scene, animal, before), $"Marked {before.defName}");

            job.UseKillForMe = useKillForMe;
            Expect.IsNull(DesignationOn(scene, animal, before), $"Still marked {before.defName}");
            Expect.IsEmpty(job.Designations);

            scene.RunJob(job);
            Expect.IsNotNull(DesignationOn(scene, animal, after), $"Marked {after.defName}");
            Expect.IsNull(DesignationOn(scene, animal, before), $"Remarked {before.defName}");
        }
    }

    [Test]
    public static void KillMarksCountTowardsTheTargetAndAreRemovedOnceItIsMet()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: true);
        var animal = scene.SpawnAnimal(Prey, Slot(scene, 0));
        scene.RunJob(job);

        var count = new AnyBoxed<int>(0);
        ManagerScene.RunToCompletion(job.GetMeatInDesignationsCoroutine(count));
        Expect.AreEqual(animal.EstimatedMeatCount(), count.Value);

        job.TriggerThreshold.TargetCount = 0;
        scene.RunJob(job);

        Expect.AreEqual(ManagerJobState.Completed, job.JobState);
        Expect.IsNull(DesignationOn(scene, animal, Kill));
    }

    [Test]
    public static IEnumerator TheHuntingTabDrawsTheOption()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene, useKillForMe: true);
        var tab = scene.Manager.Tabs.OfType<ManagerTab_Hunting>().Single();

        yield return UiSmoke.DrawManagerTab(scene, tab, job, "the Hunting tab with Kill For Me");
    }

    [Test]
    public static IEnumerator TheHuntingJobDefaultsDrawTheOption()
    {
        using var scene = new ManagerScene();
        var defaults = ManagerScene.DefaultSettings<ManagerDefaultSettings_Hunting>(
            "CM_HuntingManager"
        );

        yield return UiSmoke.Draw(
            defaults.DoTabContents,
            "the Hunting job defaults with Kill For Me"
        );
    }
}
