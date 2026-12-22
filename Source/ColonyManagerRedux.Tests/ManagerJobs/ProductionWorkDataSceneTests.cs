// ProductionWorkDataSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;
using ProductionWorkData = ColonyManagerRedux.Managers.ManagerJob_Production.ProductionWorkData;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Saving and loading a Production plan, and executing it again from the top, as happens after
/// loading a save made in the middle of it.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ProductionWorkDataSceneTests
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

    private static Building_WorkTable[] AddStoves(ManagerScene scene, int count) =>
        [.. Enumerable.Range(0, count).Select(i => AddStove(scene, i))];

    private static Bill_Production BillOn(Building_WorkTable table) =>
        (Bill_Production)table.billStack.Bills.Single();

    // Everything about a table's bills that executing a plan can change.
    private static List<string> BillStates(IEnumerable<Building_WorkTable> tables) =>
        [
            .. tables.SelectMany(t =>
                t.billStack.Bills.OfType<Bill_Production>()
                    .Select(b =>
                        string.Join(
                            "|",
                            t.GetUniqueLoadID(),
                            b.GetUniqueLoadID(),
                            b.repeatMode.defName,
                            b.repeatCount,
                            b.suspended,
                            b.allowedSkillRange,
                            b.ingredientSearchRadius,
                            b.GetStoreMode().defName,
                            string.Join(
                                ",",
                                b.ingredientFilter.AllowedThingDefs.Select(d => d.defName)
                                    .OrderBy(n => n, StringComparer.Ordinal)
                            )
                        )
                    )
            ),
        ];

    private static void ExpectSecondExecuteDoesNothing(
        ManagerJob_Production job,
        Building_WorkTable[] tables,
        ProductionWorkData data,
        int expectedDetails,
        Action? inBetween = null
    )
    {
        var log = ManagerScene.NewLog(job);
        var workDone = new Boxed<bool>(false);
        WorkDataChecks.Execute(job, log, data, workDone);
        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the first time");
        Expect.IsTrue(workDone.Value);
        inBetween?.Invoke();
        var billsBefore = BillStates(tables);
        var managedBefore = job.ManagedBills.ToList();

        WorkDataChecks.Execute(job, log, data, workDone);

        Expect.AreEqual(expectedDetails, log.Details.Count(), "Details after the second time");
        Expect.That(
            () => billsBefore.SequenceEqual(BillStates(tables)),
            "The bills are the same after the second time"
        );
        Expect.That(
            () => managedBefore.SequenceEqual(job.ManagedBills),
            "The job's managed bills are the same after the second time"
        );
    }

    // Saving and loading

    [Test]
    public static void ThePlanSurvivesSavingAndLoading()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 9);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var bills = stoves.Select(BillOn).ToArray();
        var data = new ProductionWorkData
        {
            OutOfScopeBillsToRemove = [bills[0]],
            WorkTablesNeedingNewBill = [stoves[0], stoves[1]],
            BillsToActivate = [bills[1]],
            BillsToSuspend = [bills[2]],
            BillsNeedingSkillRangeUpdate = [bills[3], bills[4]],
            BillsNeedingIngredientRadiusUpdate = [bills[4]],
            BillsNeedingStoreModeUpdate = [bills[5]],
            BillsNeedingIngredientFilterUpdate = [bills[6]],
            BillsNeedingForeverMode = [bills[7]],
            MaintainStockTablesNeedingNewBill = [(stoves[2], 11), (stoves[3], 22)],
            BillsNeedingRepeatCountUpdate = [(bills[8], 33), (bills[0], 0)],
        };

        var loaded = WorkDataChecks.RoundTrip(scene, data, [.. stoves, .. bills]);

        void ExpectSame<T>(Func<ProductionWorkData, List<T>> list, string name)
        {
            Expect.IsTrue(list(data).Count > 0, "Saving leaves the plan as it is");
            Expect.That(() => list(data).SequenceEqual(list(loaded)), name);
        }
        ExpectSame(d => d.OutOfScopeBillsToRemove, "The bills to remove");
        ExpectSame(d => d.WorkTablesNeedingNewBill, "The tables to add bills to");
        ExpectSame(d => d.BillsToActivate, "The bills to resume");
        ExpectSame(d => d.BillsToSuspend, "The bills to suspend");
        ExpectSame(d => d.BillsNeedingSkillRangeUpdate, "The bills to set a skill range on");
        ExpectSame(d => d.BillsNeedingIngredientRadiusUpdate, "The bills to set a radius on");
        ExpectSame(d => d.BillsNeedingStoreModeUpdate, "The bills to set a store mode on");
        ExpectSame(d => d.BillsNeedingIngredientFilterUpdate, "The bills to set ingredients on");
        ExpectSame(d => d.BillsNeedingForeverMode, "The bills to repeat forever");
        ExpectSame(d => d.MaintainStockTablesNeedingNewBill, "The tables with a repeat count");
        ExpectSame(d => d.BillsNeedingRepeatCountUpdate, "The bills to set a repeat count on");
    }

    [Test]
    public static void WhatIsGoneWhenSavingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 3);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var (deleted, onDestroyedStove, kept) = (
            BillOn(stoves[0]),
            BillOn(stoves[1]),
            BillOn(stoves[2])
        );
        stoves[0].billStack.Delete(deleted);
        stoves[1].Destroy();

        var loaded = WorkDataChecks.RoundTrip(
            scene,
            new ProductionWorkData
            {
                DeadBillsToForget = [deleted],
                BillsToSuspend = [deleted, onDestroyedStove, kept],
                BillsNeedingRepeatCountUpdate = [(deleted, 1), (onDestroyedStove, 2), (kept, 3)],
                WorkTablesNeedingNewBill = [stoves[1], stoves[2]],
                MaintainStockTablesNeedingNewBill = [(stoves[1], 4), (stoves[2], 5)],
            },
            stoves[2],
            kept
        );

        Expect.IsEmpty(loaded.DeadBillsToForget);
        Expect.ReferencesAreEqual(kept, loaded.BillsToSuspend.Single());
        Expect.AreEqual((kept, 3), loaded.BillsNeedingRepeatCountUpdate.Single());
        Expect.ReferencesAreEqual(stoves[2], loaded.WorkTablesNeedingNewBill.Single());
        Expect.AreEqual((stoves[2], 5), loaded.MaintainStockTablesNeedingNewBill.Single());
    }

    [Test]
    [WarningsAllowed("Could not resolve reference")]
    [ErrorsAllowed("Could not resolve reference")]
    public static void WhatIsMissingAfterLoadingIsLeftOutOfThePlan()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 2);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var (missing, kept) = (BillOn(stoves[0]), BillOn(stoves[1]));
        var saved = new ScribeRoundTrip.DeepHarness<ProductionWorkData>
        {
            Value = new()
            {
                BillsToSuspend = [missing, kept],
                BillsNeedingRepeatCountUpdate = [(missing, 1), (kept, 2)],
                WorkTablesNeedingNewBill = [.. stoves],
                MaintainStockTablesNeedingNewBill = [(stoves[0], 3), (stoves[1], 4)],
            },
        };
        var xml = ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(scene.Manager, saved, [.. stoves, missing, kept])
        );

        var loaded = new ScribeRoundTrip.DeepHarness<ProductionWorkData>();
        ScribeRoundTrip.Load(
            xml,
            new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded, stoves[1], kept)
        );

        Expect.ReferencesAreEqual(kept, loaded.Value!.BillsToSuspend.Single());
        Expect.AreEqual((kept, 2), loaded.Value.BillsNeedingRepeatCountUpdate.Single());
        Expect.ReferencesAreEqual(stoves[1], loaded.Value.WorkTablesNeedingNewBill.Single());
        Expect.AreEqual((stoves[1], 4), loaded.Value.MaintainStockTablesNeedingNewBill.Single());
    }

    // Executing twice

    [Test]
    public static void AddingBillsThatRunForeverAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 2);

        ExpectSecondExecuteDoesNothing(
            AddProductionJob(scene),
            stoves,
            new ProductionWorkData { WorkTablesNeedingNewBill = [.. stoves] },
            expectedDetails: 2
        );
        Expect.All(stoves, s => s.billStack.Count == 1);
    }

    [Test]
    public static void AddingBillsWithARepeatCountAgainKeepsWhatHasBeenProducedSince()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 2);

        ExpectSecondExecuteDoesNothing(
            AddProductionJob(scene),
            stoves,
            new ProductionWorkData
            {
                MaintainStockTablesNeedingNewBill = [(stoves[0], 5), (stoves[1], 4)],
            },
            expectedDetails: 2,
            inBetween: () => BillOn(stoves[0]).repeatCount--
        );
        Expect.AreEqual(4, BillOn(stoves[0]).repeatCount);
        Expect.AreEqual(4, BillOn(stoves[1]).repeatCount);
    }

    [Test]
    public static void ANewBillThePlayerDeletedIsNotAddedAgain()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 2);

        ExpectSecondExecuteDoesNothing(
            AddProductionJob(scene),
            stoves,
            new ProductionWorkData
            {
                WorkTablesNeedingNewBill = [stoves[0]],
                MaintainStockTablesNeedingNewBill = [(stoves[1], 4)],
            },
            expectedDetails: 2,
            inBetween: () =>
            {
                foreach (var stove in stoves)
                {
                    stove.billStack.Delete(BillOn(stove));
                }
            }
        );
        Expect.All(stoves, s => s.billStack.Count == 0);
    }

    [Test]
    public static void SettingARepeatCountAgainKeepsWhatHasBeenProducedSince()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 1);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var bill = BillOn(stoves[0]);

        ExpectSecondExecuteDoesNothing(
            job,
            stoves,
            new ProductionWorkData { BillsNeedingRepeatCountUpdate = [(bill, 7)] },
            expectedDetails: 1,
            inBetween: () => bill.repeatCount--
        );
        Expect.AreEqual(6, bill.repeatCount);
    }

    [Test]
    public static void ChangingBillsAgainDoesNothing()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 3);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var (removed, resumed, suspended) = (
            BillOn(stoves[0]),
            BillOn(stoves[1]),
            BillOn(stoves[2])
        );
        resumed.suspended = true;
        job.AllowedSkillRange = new IntRange(3, 9);
        job.IngredientSearchRadius = 42f;
        job.StoreMode = BillStoreModeDefOf.DropOnFloor;
        _ = job.AllowedIngredients.Remove(job.AllowedIngredients.First());

        ExpectSecondExecuteDoesNothing(
            job,
            stoves,
            new ProductionWorkData
            {
                OutOfScopeBillsToRemove = [removed],
                BillsNeedingForeverMode = [resumed],
                BillsToActivate = [resumed],
                BillsToSuspend = [suspended],
                BillsNeedingSkillRangeUpdate = [resumed],
                BillsNeedingIngredientRadiusUpdate = [resumed],
                BillsNeedingStoreModeUpdate = [resumed],
                BillsNeedingIngredientFilterUpdate = [resumed],
            },
            expectedDetails: 8
        );
        Expect.AreEqual(0, stoves[0].billStack.Count);
        Expect.IsFalse(resumed.suspended);
        Expect.AreEqual(BillRepeatModeDefOf.Forever, resumed.repeatMode);
        Expect.AreEqual(42f, resumed.ingredientSearchRadius);
        Expect.IsTrue(suspended.suspended);
    }

    [Test]
    public static void BillsThePlayerSuspendedOrResumedSinceStayThatWay()
    {
        using var scene = new ManagerScene();
        var stoves = AddStoves(scene, 2);
        var job = AddProductionJob(scene);
        scene.RunJob(job);
        var (resumed, suspended) = (BillOn(stoves[0]), BillOn(stoves[1]));
        resumed.suspended = true;

        ExpectSecondExecuteDoesNothing(
            job,
            stoves,
            new ProductionWorkData { BillsToActivate = [resumed], BillsToSuspend = [suspended] },
            expectedDetails: 2,
            inBetween: () => (resumed.suspended, suspended.suspended) = (true, false)
        );
        Expect.IsTrue(resumed.suspended);
        Expect.IsFalse(suspended.suspended);
    }
}
