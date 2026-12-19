// NiceBillTabManagedBillSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using ColonyManagerRedux.NiceBillTab.Patches;
using ColonyManagerRedux.Tests;
using DevTools.Testing;
using NiceBillTab;

namespace ColonyManagerRedux.NiceBillTab.Tests;

/// <summary>
/// The Nice Bill Tab helpers' answers for a bill a production job manages and for one it doesn't.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class NiceBillTabManagedBillSceneTests
{
    private static readonly ThingDef Stove = DefDatabase<ThingDef>.GetNamed("FueledStove");
    private static readonly RecipeDef Recipe = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");

    private static Building_WorkTable AddStove(ManagerScene scene) =>
        (Building_WorkTable)scene.SpawnBuilding(Stove, scene.Cells(1, 1, offsetX: -10).First());

    private static Bill_Production ManagedBill(ManagerScene scene)
    {
        var stove = AddStove(scene);
        var job = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        job.Recipe = Recipe;
        job.TriggerThreshold.TargetCount = 30;
        scene.RunJob(job);
        var bill = stove.billStack.Bills.OfType<Bill_Production>().Single();
        Expect.ReferencesAreEqual(
            job,
            ManagerJob_Production.FindManagingJob(bill),
            "The production job manages the bill"
        );
        return bill;
    }

    private static Bill_Production UnmanagedBill(ManagerScene scene)
    {
        var bill = new Bill_Production(Recipe, null);
        AddStove(scene).billStack.AddBill(bill);
        return bill;
    }

    private static void SetHoveredBill(ManagerScene scene, Bill bill) =>
        scene.Set(
            () => ITab_Bills_FillTab_Patch.HoveredBill,
            v => ITab_Bills_FillTab_Patch.HoveredBill = v,
            bill
        );

    private static FloatMenuOption CopyOption() => new("CopyBillTip".Translate(), () => { });

    private static FloatMenuOption PasteHereOption() => new("PasteBillHere".Translate(), () => { });

    [Test]
    public static void UnmanagedSelectedBillHidesAManagedSelection()
    {
        using var scene = new ManagerScene();
        var selection = new RecipeSelection { SelectedBill = ManagedBill(scene) };

        Expect.IsNull(NiceBillTab_TabBillsDrawer_DrawIngredients.UnmanagedSelectedBill(selection));
    }

    [Test]
    public static void UnmanagedSelectedBillPassesAnUnmanagedBillThrough()
    {
        using var scene = new ManagerScene();
        var bill = UnmanagedBill(scene);
        var selection = new RecipeSelection { SelectedBill = bill };

        Expect.ReferencesAreEqual(
            bill,
            NiceBillTab_TabBillsDrawer_DrawIngredients.UnmanagedSelectedBill(selection)
        );
    }

    [Test]
    public static void MadeFromStuffUnlessManagedHidesTheMaterialMenuOfAManagedSelection()
    {
        using var scene = new ManagerScene();
        var selection = new RecipeSelection { SelectedBill = ManagedBill(scene) };
        var stuffed = new ThingDef { stuffCategories = [StuffCategoryDefOf.Metallic] };

        Expect.IsFalse(
            NiceBillTab_TabBillsDrawer_DrawRecipeInfo.MadeFromStuffUnlessManaged(stuffed, selection)
        );
    }

    [Test]
    public static void MadeFromStuffUnlessManagedShowsTheMaterialMenuOfAnUnmanagedBill()
    {
        using var scene = new ManagerScene();
        var selection = new RecipeSelection { SelectedBill = UnmanagedBill(scene) };
        var stuffed = new ThingDef { stuffCategories = [StuffCategoryDefOf.Metallic] };

        Expect.IsTrue(
            NiceBillTab_TabBillsDrawer_DrawRecipeInfo.MadeFromStuffUnlessManaged(stuffed, selection)
        );
    }

    [Test]
    public static void BillMenuOfAManagedBillLeavesOutCopying()
    {
        using var scene = new ManagerScene();
        SetHoveredBill(scene, ManagedBill(scene));
        var pasteHere = PasteHereOption();
        var options = new List<FloatMenuOption> { CopyOption(), pasteHere };

        Expect.IsTrue(NiceBillTab_TabBillsDrawer_DrawBillQueue.AnyBillMenuOption(options));
        Expect.AreEqual(1, options.Count);
        Expect.ReferencesAreEqual(pasteHere, options.Single());
    }

    [Test]
    public static void BillMenuOfAManagedBillWithOnlyCopyingIsNotOpened()
    {
        using var scene = new ManagerScene();
        SetHoveredBill(scene, ManagedBill(scene));
        var options = new List<FloatMenuOption> { CopyOption() };

        Expect.IsFalse(NiceBillTab_TabBillsDrawer_DrawBillQueue.AnyBillMenuOption(options));
    }

    [Test]
    public static void BillMenuOfAnUnmanagedBillKeepsCopying()
    {
        using var scene = new ManagerScene();
        SetHoveredBill(scene, UnmanagedBill(scene));
        var options = new List<FloatMenuOption> { CopyOption(), PasteHereOption() };

        Expect.IsTrue(NiceBillTab_TabBillsDrawer_DrawBillQueue.AnyBillMenuOption(options));
        Expect.AreEqual(2, options.Count);
    }

    [Test]
    public static void PasteSettingsIsNotOfferedForAManagedBill()
    {
        using var scene = new ManagerScene();
        var bill = ManagedBill(scene);

        Expect.IsFalse(
            NiceBillTab_TabBillsDrawer_DrawBillQueue.CanPasteIntoUnlessManaged(bill, _ => true)
        );
    }

    [Test]
    public static void PasteSettingsFollowsBetterWorkbenchManagementForAnUnmanagedBill()
    {
        using var scene = new ManagerScene();
        var bill = UnmanagedBill(scene);

        Expect.IsTrue(
            NiceBillTab_TabBillsDrawer_DrawBillQueue.CanPasteIntoUnlessManaged(bill, _ => true)
        );
        Expect.IsFalse(
            NiceBillTab_TabBillsDrawer_DrawBillQueue.CanPasteIntoUnlessManaged(bill, _ => false)
        );
    }
}
