// TriggerThresholdTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TriggerThresholdTests
{
    [Test]
    public static void LowerThanPassesWhenCountBelowTarget() =>
        Expect.AreEqual(false, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.LowerThan, 5, 10));

    [Test]
    public static void LowerThanFailsWhenCountAtTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.LowerThan, 10, 10));

    [Test]
    public static void LowerThanFailsWhenCountAboveTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.LowerThan, 15, 10));

    [Test]
    public static void EqualsPassesWhenCountMatchesTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.Equals, 10, 10));

    [Test]
    public static void EqualsFailsWhenCountDiffersFromTarget() =>
        Expect.AreEqual(false, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.Equals, 9, 10));

    [Test]
    public static void HigherThanPassesWhenCountAboveTarget() =>
        Expect.AreEqual(
            false,
            Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.HigherThan, 15, 10)
        );

    [Test]
    public static void HigherThanFailsWhenCountAtTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.HigherThan, 10, 10));

    [Test]
    public static void HigherThanFailsWhenCountBelowTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.HigherThan, 5, 10));

    [Test]
    public static void NotEqualsPassesWhenCountDiffersFromTarget() =>
        Expect.AreEqual(true, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.NotEquals, 9, 10));

    [Test]
    public static void NotEqualsFailsWhenCountMatchesTarget() =>
        Expect.AreEqual(false, Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.NotEquals, 10, 10));

    [Test]
    public static void UnrecognizedOperatorReturnsNull() =>
        Expect.IsTrue(Trigger_Threshold.Evaluate((Trigger_Threshold.Ops)999, 10, 10) == null);

    [Test]
    public static void LowerThanDirectiveIsIncreaseWhenCountBelowTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Increase,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.LowerThan, 5, 10)
        );

    [Test]
    public static void LowerThanDirectiveIsHoldWhenCountAtTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.LowerThan, 10, 10)
        );

    [Test]
    public static void LowerThanDirectiveIsHoldWhenCountAboveTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.LowerThan, 15, 10)
        );

    [Test]
    public static void EqualsDirectiveIsIncreaseWhenCountBelowTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Increase,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.Equals, 9, 10)
        );

    [Test]
    public static void EqualsDirectiveIsHoldWhenCountAtTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.Equals, 10, 10)
        );

    [Test]
    public static void EqualsDirectiveIsDecreaseWhenCountAboveTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Decrease,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.Equals, 11, 10)
        );

    [Test]
    public static void HigherThanDirectiveIsHoldWhenCountBelowTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.HigherThan, 5, 10)
        );

    [Test]
    public static void HigherThanDirectiveIsHoldWhenCountAtTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.HigherThan, 10, 10)
        );

    [Test]
    public static void HigherThanDirectiveIsDecreaseWhenCountAboveTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Decrease,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.HigherThan, 15, 10)
        );

    [Test]
    public static void NotEqualsDirectiveIsHoldWhenCountBelowTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.NotEquals, 9, 10)
        );

    [Test]
    public static void NotEqualsDirectiveIsIncreaseWhenCountAtTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Increase,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.NotEquals, 10, 10)
        );

    [Test]
    public static void NotEqualsDirectiveIsHoldWhenCountAboveTarget() =>
        Expect.AreEqual(
            Trigger_Threshold.Directive.Hold,
            Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.NotEquals, 11, 10)
        );

    [Test]
    public static void NoThresholdIsNeverMetAndAlwaysIncreases()
    {
        foreach (var count in new[] { 0, 9, 10, 11 })
        {
            Expect.AreEqual(
                false,
                Trigger_Threshold.Evaluate(Trigger_Threshold.Ops.NoThreshold, count, 10)
            );
            Expect.AreEqual(
                Trigger_Threshold.Directive.Increase,
                Trigger_Threshold.EvaluateDirective(Trigger_Threshold.Ops.NoThreshold, count, 10)
            );
        }
    }

    [Test]
    public static void UnrecognizedOperatorDirectiveReturnsNull() =>
        Expect.IsTrue(
            Trigger_Threshold.EvaluateDirective((Trigger_Threshold.Ops)999, 10, 10) == null
        );

    [Test]
    public static void MigrateUnsupportedOpKeepsSupportedOp() =>
        Expect.AreEqual(
            Trigger_Threshold.Ops.Equals,
            Trigger_Threshold.MigrateUnsupportedOp(
                Trigger_Threshold.Ops.Equals,
                Trigger_Threshold.AccumulationOnlyOps,
                Trigger_Threshold.Ops.LowerThan
            )
        );

    [Test]
    public static void MigrateUnsupportedOpFallsBackToGivenFallback() =>
        Expect.AreEqual(
            Trigger_Threshold.Ops.LowerThan,
            Trigger_Threshold.MigrateUnsupportedOp(
                Trigger_Threshold.Ops.HigherThan,
                Trigger_Threshold.AccumulationOnlyOps,
                Trigger_Threshold.Ops.LowerThan
            )
        );

    // Regression guard: TargetCount's setter used to accept negative values unchanged, letting a
    // typed "-5" in the manager tab's target-count field flow straight into shortfall/scheduling
    // math that assumes a non-negative count.
    [Test]
    public static void ClampTargetCountClampsNegativeValueToZero() =>
        Expect.AreEqual(0, Trigger_Threshold.ClampTargetCount(-5));

    [Test]
    public static void ClampTargetCountLeavesZeroUnchanged() =>
        Expect.AreEqual(0, Trigger_Threshold.ClampTargetCount(0));

    [Test]
    public static void ClampTargetCountLeavesPositiveValueUnchanged() =>
        Expect.AreEqual(42, Trigger_Threshold.ClampTargetCount(42));

    // Regression guard: a freshly constructed ThingFilter defaults AllowedHitPointsPercents and
    // AllowedQualityLevels to their zeroed struct value (0%-0% hitpoints, no quality levels
    // allowed) rather than "allow everything".
    [Test]
    public static void CreateThresholdFilterAllowsFullHitPointsRange() =>
        Expect.IsTrue(
            Trigger_Threshold.CreateThresholdFilter(() => { }).AllowedHitPointsPercents
                == FloatRange.ZeroToOne
        );

    [Test]
    public static void CreateThresholdFilterAllowsFullQualityRange() =>
        Expect.IsTrue(
            Trigger_Threshold.CreateThresholdFilter(() => { }).AllowedQualityLevels
                == QualityRange.All
        );

    [Test]
    public static void CreateThresholdFilterProducesFilterThatCountsFullHitPointsThing() =>
        Expect.IsTrue(
            Utilities.ShouldCountThing(
                false,
                default,
                true,
                1f,
                Trigger_Threshold.CreateThresholdFilter(() => { })
            )
        );

    [Test]
    public static void TurningAllowAnyThresholdOnResetsTheParentFilter() =>
        Expect.AreEqual(
            (true, false),
            Trigger_Threshold.DecideAllowAnyThresholdChange(false, true)
        );

    [Test]
    public static void TurningAllowAnyThresholdOffDisallowsEverythingOutsideTheParentFilter() =>
        Expect.AreEqual(
            (false, true),
            Trigger_Threshold.DecideAllowAnyThresholdChange(true, false)
        );

    [Test]
    public static void LeavingAllowAnyThresholdUnchangedDoesNothing()
    {
        Expect.AreEqual(
            (false, false),
            Trigger_Threshold.DecideAllowAnyThresholdChange(true, true)
        );
        Expect.AreEqual(
            (false, false),
            Trigger_Threshold.DecideAllowAnyThresholdChange(false, false)
        );
    }

    [TestCase(15f, 7, 10, 115)]
    [TestCase(1.5f, 3, 0, 5)]
    [TestCase(1.1f, 10, 0, 11)]
    [TestCase(0.1f, 30, 0, 3)]
    [TestCase(0f, 5, 3, 3)]
    [TestCase(8f, 0, 10, 10)]
    public static void PerColonistTargetIsTheAmountTimesThePopulationRoundedUpPlusTheBase(
        float perColonist,
        int population,
        int baseCount,
        int expected
    ) =>
        Expect.AreEqual(
            expected,
            Trigger_Threshold.ComputePerColonistTarget(perColonist, population, baseCount)
        );

    [Test]
    public static void PerColonistTargetDoesNotOverflow() =>
        Expect.AreEqual(
            int.MaxValue,
            Trigger_Threshold.ComputePerColonistTarget(1e9f, 1000, int.MaxValue)
        );

    [TestCase(-3f, 0f)]
    [TestCase(1.234f, 1.23f)]
    [TestCase(2.5f, 2.5f)]
    [TestCase(float.NaN, 0f)]
    public static void TargetPerColonistIsNonNegativeAndRoundedToTwoDecimals(
        float value,
        float expected
    ) => Expect.AreEqual(expected, Trigger_Threshold.ClampTargetPerColonist(value));

    [TestCase(70, 7, 10f)]
    [TestCase(80, 7, 11.43f)]
    [TestCase(0, 5, 0f)]
    public static void PerColonistAmountForAFixedTargetIsItsShareOfThePopulation(
        int targetCount,
        int population,
        float expected
    ) =>
        Expect.AreEqual(
            (expected, 0),
            Trigger_Threshold.PerColonistTargetFor(targetCount, population, 3f)
        );

    [Test]
    public static void FixedTargetBecomesTheBaseWhenThereIsNobodyToCount()
    {
        var (perColonist, baseCount) = Trigger_Threshold.PerColonistTargetFor(100, 0, 3f);

        Expect.AreEqual(3f, perColonist);
        Expect.AreEqual(100, baseCount);
        Expect.AreEqual(100, Trigger_Threshold.ComputePerColonistTarget(perColonist, 0, baseCount));
    }

    [TestCase(1000, 7, 0f, 143)]
    [TestCase(1000, 0, 0f, 1000)]
    [TestCase(10, 20, 0f, 1)]
    [TestCase(10, 20, 5.5f, 6)]
    public static void PerColonistSliderReachesTheMaxUpperThresholdAndTheCurrentAmount(
        int maxUpperThreshold,
        int population,
        float current,
        int expected
    ) =>
        Expect.AreEqual(
            expected,
            Trigger_Threshold.PerColonistSliderMax(maxUpperThreshold, population, current)
        );

    [TestCase("1.5", 1.5f)]
    [TestCase("1,5", 1.5f)]
    [TestCase("15", 15f)]
    [TestCase("0", 0f)]
    public static void PerColonistAmountFieldReadsDecimals(string input, float expected)
    {
        Expect.IsTrue(PerColonistTargetFields.TryParseAmount(input, out var amount));
        Expect.AreEqual(expected, amount);
    }

    [TestCase("")]
    [TestCase("-1")]
    [TestCase("abc")]
    [TestCase("1.5.2")]
    public static void PerColonistAmountFieldRejectsWhatIsNotAnAmount(string input) =>
        Expect.IsFalse(PerColonistTargetFields.TryParseAmount(input, out _));

    [TestCase("10", true)]
    [TestCase("0", true)]
    [TestCase("-3", false)]
    [TestCase("1.5", false)]
    [TestCase("", false)]
    public static void PerColonistBaseFieldReadsOnlyWholeNonNegativeNumbers(
        string input,
        bool valid
    ) => Expect.AreEqual(valid, PerColonistTargetFields.TryParseBase(input, out _));

    [Test]
    public static void PerColonistFormulaWithOnlyColonistsShowsTheCalculation() =>
        Expect.AreEqual(
            "Target: 15 × 7 colonists + 10 = 115",
            Trigger_Threshold.FormatPerColonistFormula(15f, 7, null, null, 10)
        );

    [Test]
    public static void PerColonistFormulaWithoutABaseLeavesItOut() =>
        Expect.AreEqual(
            "Target: 1.5 × 3 colonists = 5",
            Trigger_Threshold.FormatPerColonistFormula(1.5f, 3, null, null, 0)
        );

    [Test]
    public static void PerColonistFormulaBreaksDownPrisonersAndGuests() =>
        Expect.AreEqual(
            "Target: 2 × 10 (7 colonists, 2 prisoners, 1 guest) = 20",
            Trigger_Threshold.FormatPerColonistFormula(2f, 7, 2, 1, 0)
        );

    [Test]
    public static void PerColonistFormulaNamesOneOfEachInTheSingular() =>
        Expect.AreEqual(
            "Target: 2 × 3 (1 colonist, 1 prisoner, 1 guest) = 6",
            Trigger_Threshold.FormatPerColonistFormula(2f, 1, 1, 1, 0)
        );

    [TestCase(20f, 3, null, null, 50, "20 × 3 colonists (=60) + 50")]
    [TestCase(1.5f, 3, null, null, 10, "1.5 × 3 colonists (=5) + 10")]
    [TestCase(1.5f, 3, null, null, 0, "1.5 × 3 colonists")]
    [TestCase(4f, 1, null, null, 0, "4 × 1 colonist")]
    [TestCase(2f, 7, 2, 1, 5, "2 × 10 people (=20) + 5")]
    [TestCase(2f, 1, 0, null, 0, "2 × 1 person")]
    public static void PerColonistSummarySpellsOutTheCalculation(
        float perColonist,
        int colonists,
        int? prisoners,
        int? guests,
        int baseCount,
        string expected
    ) =>
        Expect.AreEqual(
            expected,
            Trigger_Threshold.FormatPerColonistSummary(
                perColonist,
                colonists,
                prisoners,
                guests,
                baseCount
            )
        );
}
