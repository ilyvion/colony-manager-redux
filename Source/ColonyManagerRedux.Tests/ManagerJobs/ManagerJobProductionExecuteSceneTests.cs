// ManagerJobProductionExecuteSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Production job's execute phase run against work data from an earlier gather: what it does
/// when the game changed in between, and what it writes to the job log.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerJobProductionExecuteSceneTests
{
    private static readonly ThingDef Stove = DefDatabase<ThingDef>.GetNamed("FueledStove");
    private static readonly RecipeDef Recipe = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static ManagerJob_Production AddProductionJob(ManagerScene scene)
    {
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = Recipe;
        job.TriggerThreshold.TargetCount = 30;
        return job;
    }

    private static Building_WorkTable AddStove(ManagerScene scene, int index) =>
        (Building_WorkTable)
            scene.SpawnBuilding(Stove, scene.Cells(1, 1, offsetX: -10, offsetZ: index * 4).First());

    private static Bill_Production ManagedBillOn(
        ManagerScene scene,
        ManagerJob_Production job,
        Building_WorkTable table
    )
    {
        scene.RunJob(job);
        return job.ManagedBills.Single(b => b.billStack == table.billStack);
    }

    private static bool Execute(
        ManagerJob_Production job,
        ManagerLog log,
        ManagerJob_Production.ProductionWorkData data
    )
    {
        var workDone = new Boxed<bool>(false);
        ManagerScene.RunToCompletion(job.ExecuteJobDataCoroutine(log, data, workDone));
        return workDone.Value;
    }

    private static string BillText(string key, Bill_Production bill, Thing table) =>
        $"ColonyManagerRedux.Production.Logs.{key}".Translate(bill.recipe.LabelCap, table.LabelCap);

    [Test]
    public static void TablesNoLongerSpawnedGetNoNewBill()
    {
        using var scene = new ManagerScene();
        var forever = AddStove(scene, 0);
        var maintainStock = AddStove(scene, 1);
        var job = AddProductionJob(scene);
        var log = ManagerScene.NewLog(job);
        var data = new ManagerJob_Production.ProductionWorkData();
        data.WorkTablesNeedingNewBill.Add(forever);
        data.MaintainStockTablesNeedingNewBill.Add((maintainStock, 5));
        forever.DeSpawn();
        maintainStock.Destroy();

        var workDone = Execute(job, log, data);

        Expect.IsEmpty(forever.billStack.Bills);
        Expect.IsEmpty(maintainStock.billStack.Bills);
        Expect.IsEmpty(job.ManagedBills);
        Expect.IsFalse(workDone);
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void BillsDeletedSinceTheGatherAreLeftAlone()
    {
        using var scene = new ManagerScene();
        var stove = AddStove(scene, 0);
        var job = AddProductionJob(scene);
        var bill = ManagedBillOn(scene, job, stove);
        var originalRepeatCount = bill.repeatCount;
        var originalSkillRange = bill.allowedSkillRange;
        var originalRadius = bill.ingredientSearchRadius;
        var originalStoreMode = bill.GetStoreMode();
        job.AllowedSkillRange = new IntRange(3, 9);
        job.IngredientSearchRadius = 42f;
        job.StoreMode = BillStoreModeDefOf.DropOnFloor;
        var log = ManagerScene.NewLog(job);
        var data = new ManagerJob_Production.ProductionWorkData();
        data.BillsToSuspend.Add(bill);
        data.BillsNeedingRepeatCountUpdate.Add((bill, originalRepeatCount + 7));
        data.BillsNeedingSkillRangeUpdate.Add(bill);
        data.BillsNeedingIngredientRadiusUpdate.Add(bill);
        data.BillsNeedingStoreModeUpdate.Add(bill);
        data.BillsNeedingIngredientFilterUpdate.Add(bill);
        stove.billStack.Delete(bill);

        var workDone = Execute(job, log, data);

        Expect.IsFalse(bill.suspended);
        Expect.AreEqual(originalRepeatCount, bill.repeatCount);
        Expect.AreEqual(originalSkillRange, bill.allowedSkillRange);
        Expect.AreEqual(originalRadius, bill.ingredientSearchRadius);
        Expect.ReferencesAreEqual(originalStoreMode, bill.GetStoreMode());
        Expect.IsFalse(workDone);
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void BillsOnDestroyedTablesAreNotResumed()
    {
        using var scene = new ManagerScene();
        var stove = AddStove(scene, 0);
        var job = AddProductionJob(scene);
        var bill = ManagedBillOn(scene, job, stove);
        bill.suspended = true;
        var log = ManagerScene.NewLog(job);
        var data = new ManagerJob_Production.ProductionWorkData();
        data.BillsToActivate.Add(bill);
        stove.Destroy();

        var workDone = Execute(job, log, data);

        Expect.IsTrue(bill.suspended);
        Expect.IsFalse(workDone);
        Expect.IsEmpty(log.Details);
    }

    [Test]
    public static void EveryBillChangeIsLogged()
    {
        using var scene = new ManagerScene();
        var stove = AddStove(scene, 0);
        var other = AddStove(scene, 1);
        var job = AddProductionJob(scene);
        var bill = ManagedBillOn(scene, job, stove);
        var otherBill = job.ManagedBills.Single(b => b.billStack == other.billStack);
        job.AllowedSkillRange = new IntRange(3, 9);
        job.IngredientSearchRadius = 42f;
        job.StoreMode = BillStoreModeDefOf.DropOnFloor;
        var log = ManagerScene.NewLog(job);
        var data = new ManagerJob_Production.ProductionWorkData();
        data.OutOfScopeBillsToRemove.Add(otherBill);
        data.BillsNeedingRepeatCountUpdate.Add((bill, 7));
        data.BillsToActivate.Add(bill);
        data.BillsToSuspend.Add(bill);
        data.BillsNeedingSkillRangeUpdate.Add(bill);
        data.BillsNeedingIngredientRadiusUpdate.Add(bill);
        data.BillsNeedingStoreModeUpdate.Add(bill);
        data.BillsNeedingIngredientFilterUpdate.Add(bill);

        var workDone = Execute(job, log, data);

        Expect.IsTrue(workDone);
        var expected = new string[]
        {
            BillText("BillRemoved", otherBill, other),
            "ColonyManagerRedux.Production.Logs.BillRepeatCountSet".Translate(
                bill.recipe.LabelCap,
                stove.LabelCap,
                7
            ),
            BillText("BillResumed", bill, stove),
            BillText("BillSuspended", bill, stove),
            "ColonyManagerRedux.Production.Logs.BillSkillRangeSet".Translate(
                bill.recipe.LabelCap,
                stove.LabelCap,
                new IntRange(3, 9).ToString()
            ),
            "ColonyManagerRedux.Production.Logs.BillIngredientRadiusSet".Translate(
                bill.recipe.LabelCap,
                stove.LabelCap,
                42f.ToString("F0", CultureInfo.InvariantCulture)
            ),
            "ColonyManagerRedux.Production.Logs.BillStoreModeSet".Translate(
                bill.recipe.LabelCap,
                stove.LabelCap,
                string.Format(
                    CultureInfo.InvariantCulture,
                    BillStoreModeDefOf.DropOnFloor.LabelCap,
                    ""
                )
            ),
            BillText("BillIngredientsSet", bill, stove),
        }.ToList();
        var actual = log.Details.Select(d => d.Text).ToList();
        Expect.AreEqual(expected.Count, actual.Count);
        foreach (var text in expected)
        {
            Expect.That(() => actual.Contains(text), $"The log has the detail '{text}'");
        }
    }
}
