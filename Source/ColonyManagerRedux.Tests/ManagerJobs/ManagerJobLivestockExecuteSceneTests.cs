// ManagerJobLivestockExecuteSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Tests.ManagerJobLivestockSceneTests;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The execute phase of <see cref="ManagerJob_Livestock"/> with animals that changed since the
/// gather phase, which can be up to a day earlier.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobLivestockExecuteSceneTests
{
    private static bool ExecuteCulling(ManagerJob_Livestock job, Pawn animal, ManagerLog log)
    {
        var workDone = new Boxed<bool>();
        ManagerScene.RunToCompletion(
            job.ExecuteCullingJobs(
                log,
                job.CullingStrategyAction,
                new LivestockWorkData { AnimalsToCull = [(animal, AgeAndSex.AdultFemale, 1, 1)] },
                workDone
            )
        );
        return workDone.Value;
    }

    [Test]
    public static void CullingMarksAnAnimalThatIsStillThere()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);

        Expect.IsTrue(ExecuteCulling(job, animal, ManagerScene.NewLog(job)));
        Expect.IsNotNull(
            scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter)
        );
    }

    // Marking an animal twice logs an error, which fails the test.
    [Test]
    public static void CullingSkipsAnAnimalThePlayerMarked()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var log = ManagerScene.NewLog(job);
        _ = Designate(scene, animal, DesignationDefOf.Slaughter);

        Expect.IsFalse(ExecuteCulling(job, animal, log));
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void CullingSkipsAnAnimalThatLeftTheMap()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var log = ManagerScene.NewLog(job);
        animal.DeSpawn();

        Expect.IsFalse(ExecuteCulling(job, animal, log));
        Expect.IsEmpty(log.Details);
        Expect.IsNull(
            scene.Map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter)
        );
        animal.Destroy();
    }

    [Test]
    public static void CullingSkipsAnAnimalThatIsNoLongerTheColonys()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var log = ManagerScene.NewLog(job);
        animal.SetFaction(null);

        Expect.IsFalse(ExecuteCulling(job, animal, log));
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void AreaRestrictionsSkipAnAnimalThatLeftTheMap()
    {
        using var scene = new ManagerScene();
        var job = NewJob(scene);
        var animal = Tame(scene, 0);
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>();
        animal.DeSpawn();

        ManagerScene.RunToCompletion(
            job.ExecuteAreaRestrictions(
                log,
                new LivestockWorkData { AreasToSet = [(animal, null, AreaAssignReason.Restrict)] },
                workDone
            )
        );

        Expect.IsFalse(workDone.Value);
        Expect.IsEmpty(log.Details);
        animal.Destroy();
    }
}
