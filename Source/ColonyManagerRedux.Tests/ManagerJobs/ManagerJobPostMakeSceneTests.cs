// ManagerJobPostMakeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using Task = ColonyManagerRedux.Managers.ManagerJob_Mining.Task;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// A new job takes each of its manager's default settings in <see cref="ManagerJob.PostMake"/>.
/// Every default is set to a value other than its initial one, so a default that isn't applied
/// leaves the job on its own initial value.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobPostMakeSceneTests
{
    private static (ManagerScene Scene, TSettings Defaults) Scene<TSettings>(string managerDefName)
        where TSettings : ManagerDefaultSettings
    {
        var scene = new ManagerScene();
        return (scene, ManagerScene.DefaultSettings<TSettings>(managerDefName));
    }

    private static TJob NewJob<TJob>(ManagerScene scene, string managerDefName)
        where TJob : ManagerJob
    {
        var job = scene.AddJob<TJob>(managerDefName);
        job.PostMake();
        return job;
    }

    [Test]
    public static void HuntingTakesItsDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Hunting>("CM_HuntingManager");
        using var _ = scene;
        defaults.DefaultTargetResource = ManagerJob_Hunting.HuntingTargetResource.Leather;
        defaults.DefaultSyncFilterAndAllowed = false;
        defaults.DefaultUnforbidCorpses = false;
        defaults.DefaultUnforbidAllCorpses = false;
        defaults.DefaultUnforbidHumanCorpses = true;
        defaults.DefaultUseKillForMe = true;

        var job = NewJob<ManagerJob_Hunting>(scene, "CM_HuntingManager");

        Expect.AreEqual(ManagerJob_Hunting.HuntingTargetResource.Leather, job.TargetResource);
        Expect.IsFalse(job.SyncFilterAndAllowed);
        Expect.IsFalse(job.UnforbidCorpses);
        Expect.IsFalse(job.UnforbidAllCorpses);
        Expect.IsTrue(job.UnforbidHumanCorpses);
        Expect.IsTrue(job.UseKillForMe);
    }

    [Test]
    public static void HuntingTakesItsMeatDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Hunting>("CM_HuntingManager");
        using var _ = scene;
        defaults.DefaultAllowHumanLikeMeat = true;
        defaults.DefaultAllowInsectMeat = true;
        defaults.DefaultAllowTwistedMeat = true;

        var job = NewJob<ManagerJob_Hunting>(scene, "CM_HuntingManager");

        var filter = job.TriggerThreshold.ThresholdFilter;
        Expect.IsTrue(ManagerJob_Hunting.HumanLikeMeatDefs.Count > 0, "Has human-like meats");
        foreach (var def in ManagerJob_Hunting.HumanLikeMeatDefs)
        {
            Expect.IsTrue(filter.Allows(def), $"Allows {def.defName}");
        }
        Expect.IsTrue(
            filter.Allows(DefDatabase<ThingDef>.GetNamed("Meat_Megaspider")),
            "Allows insect meat"
        );
        if (ModsConfig.AnomalyActive)
        {
            Expect.IsTrue(
                filter.Allows(DefDatabase<ThingDef>.GetNamed("Meat_Twisted")),
                "Allows twisted meat"
            );
        }
    }

    [Test]
    public static void ForestryTakesItsDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Forestry>("CM_ForestryManager");
        using var _ = scene;
        defaults.DefaultForestryJobType = ManagerJob_Forestry.ForestryJobType.ClearArea;
        defaults.DefaultAllowSaplings = true;
        defaults.DefaultSyncFilterAndAllowed = false;

        var job = NewJob<ManagerJob_Forestry>(scene, "CM_ForestryManager");

        Expect.AreEqual(ManagerJob_Forestry.ForestryJobType.ClearArea, job.Type);
        Expect.IsTrue(job.AllowSaplings);
        Expect.IsFalse(job.SyncFilterAndAllowed);
    }

    [Test]
    public static void ForagingTakesItsDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Foraging>("CM_ForagingManager");
        using var _ = scene;
        defaults.DefaultSyncFilterAndAllowed = false;
        defaults.DefaultForceFullyMature = true;

        var job = NewJob<ManagerJob_Foraging>(scene, "CM_ForagingManager");

        Expect.IsFalse(job.SyncFilterAndAllowed);
        Expect.IsTrue(job.ForceFullyMature);
    }

    [Test]
    public static void TradingTakesItsDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Trading>("CM_TradingManager");
        using var _ = scene;
        defaults.DefaultMode = TradeMode.AutoTrade;
        defaults.DefaultReserveSilver = 123;
        defaults.DefaultExcludeImpairedPawns = false;
        defaults.DefaultSendAutoTradeLetter = true;

        var job = NewJob<ManagerJob_Trading>(scene, "CM_TradingManager");

        Expect.AreEqual(TradeMode.AutoTrade, job.Mode);
        Expect.AreEqual(123, job.ReserveSilver);
        Expect.IsFalse(job.ExcludeImpairedPawns);
        Expect.IsTrue(job.SendAutoTradeLetter);
    }

    [Test]
    public static void MiningTakesItsDefaults()
    {
        var (scene, defaults) = Scene<ManagerDefaultSettings_Mining>("CM_MiningManager");
        using var _ = scene;
        defaults.DefaultSyncFilterAndAllowed = false;
        defaults.DefaultAllowMining = false;
        defaults.DefaultTakeOwnershipOfMiningJobs = true;
        defaults.DefaultControlDeepDrills = true;
        defaults.DefaultCountChunkProducts = false;
        defaults.DefaultHaulMapChunks = false;
        defaults.DefaultHaulMinedChunks = false;
        defaults.DefaultDeconstructBuildings = true;
        defaults.DefaultDeconstructAncientDangerWhenFogged = true;
        defaults.DefaultCheckRoofSupport = false;
        defaults.DefaultCheckRoofSupportAdvanced = true;
        defaults.DefaultCheckRoomDivision = false;
        defaults.DefaultMineThickRoofs = false;
        defaults.DefaultTaskPriorityOrder = [Task.HaulChunks, Task.DeconstructBuildings, Task.Mine];

        var job = NewJob<ManagerJob_Mining>(scene, "CM_MiningManager");

        Expect.IsFalse(job.SyncFilterAndAllowed);
        Expect.IsFalse(job.AllowMining);
        Expect.IsTrue(job.TakeOwnershipOfMiningJobs);
        Expect.IsTrue(job.ControlDeepDrills);
        Expect.IsFalse(job.CountChunkProducts);
        Expect.IsFalse(job.HaulMapChunks);
        Expect.IsFalse(job.HaulMinedChunks);
        Expect.IsTrue(job.DeconstructBuildings);
        Expect.IsTrue(job.DeconstructAncientDangerWhenFogged);
        Expect.IsFalse(job.CheckRoofSupport);
        Expect.IsTrue(job.CheckRoofSupportAdvanced);
        Expect.IsFalse(job.CheckRoomDivision);
        Expect.IsFalse(job.MineThickRoofs);
        Expect.AreEqual(
            "HaulChunks,DeconstructBuildings,Mine",
            string.Join(",", job.TaskPriorityOrder)
        );
    }
}
