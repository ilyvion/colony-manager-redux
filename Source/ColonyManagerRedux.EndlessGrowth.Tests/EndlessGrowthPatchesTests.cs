// EndlessGrowthPatchesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.EndlessGrowth.Patches;
using ColonyManagerRedux.Managers;
using DevTools.Testing;
using SlimeSenpai.EndlessGrowth;

namespace ColonyManagerRedux.EndlessGrowth.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class EndlessGrowthPatchesTests
{
    /// <summary>
    /// Sets Endless Growth's state that <see cref="CommonPatches.GetMaxLevelForBill"/> reads, and
    /// gives <see cref="CommonPatches.CheckMaxLevel"/> an empty bill list to raise; registers
    /// putting the original state back through <paramref name="onDispose"/>.
    /// </summary>
    internal static void SetEndlessGrowthState(
        Action<Action> onDispose,
        int maxLevel,
        int gapForMaxBill,
        int maxPawnLevel
    )
    {
        var settings = EndlessGrowthMod.settings;
        var originalMaxLevel = settings.maxLevel;
        var originalGapForMaxBill = settings.gapForMaxBill;
        var originalMaxPawnLevel = CommonPatches.maxPawnLevel;
        var originalBillLists = CommonPatches.billLists;
        onDispose(() =>
        {
            settings.maxLevel = originalMaxLevel;
            settings.gapForMaxBill = originalGapForMaxBill;
            CommonPatches.maxPawnLevel = originalMaxPawnLevel;
            CommonPatches.billLists = originalBillLists;
        });

        settings.maxLevel = maxLevel;
        settings.gapForMaxBill = gapForMaxBill;
        CommonPatches.maxPawnLevel = maxPawnLevel;
        CommonPatches.billLists = [];
    }

    [Test]
    public static void CheckMaxLevelIsPatched()
    {
        var info = Harmony.GetPatchInfo(
            AccessTools.Method(typeof(CommonPatches), nameof(CommonPatches.CheckMaxLevel))!
        );

        Expect.IsNotNull(info);
        if (info == null)
        {
            return;
        }
        Expect.IsTrue(
            info.Prefixes.Any(p =>
                p.PatchMethod.DeclaringType
                == typeof(EndlessGrowth_CommonPatches_CheckMaxLevel_Patches)
            ),
            "prefix installed"
        );
        Expect.IsTrue(
            info.Postfixes.Any(p =>
                p.PatchMethod.DeclaringType
                == typeof(EndlessGrowth_CommonPatches_CheckMaxLevel_Patches)
            ),
            "postfix installed"
        );
    }

    [Test]
    public static void MaxAllowedSkillLevelFollowsTheHighestPawnLevel()
    {
        using var restorer = new StateRestorer();
        SetEndlessGrowthState(
            restorer.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 150
        );

        Expect.AreEqual(170, ManagerJob_Production.MaxAllowedSkillLevel());

        CommonPatches.maxPawnLevel = 200;

        Expect.AreEqual(220, ManagerJob_Production.MaxAllowedSkillLevel());
    }

    [Test]
    public static void MaxAllowedSkillLevelFollowsAConfiguredMaximum()
    {
        using var restorer = new StateRestorer();
        SetEndlessGrowthState(
            restorer.OnDispose,
            maxLevel: 50,
            gapForMaxBill: 20,
            maxPawnLevel: 150
        );

        Expect.AreEqual(50, ManagerJob_Production.MaxAllowedSkillLevel());
    }

    /// <summary>
    /// With no game there are no maps to walk, so the postfix must return without throwing.
    /// </summary>
    [Test]
    public static void RaisingTheCapAtTheMainMenuSucceeds()
    {
        using var restorer = new StateRestorer();
        SetEndlessGrowthState(
            restorer.OnDispose,
            maxLevel: -1,
            gapForMaxBill: 20,
            maxPawnLevel: 80
        );

        CommonPatches.CheckMaxLevel(130);

        Expect.AreEqual(150, CommonPatches.GetMaxLevelForBill());
    }
}
