// ManagerTabHuntingTooltipTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The butcher body part yields <see cref="ManagerTab_Hunting.GetAnimalKindTooltip"/> lists.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerTabHuntingTooltipTests
{
    private static PawnKindDef KindWithButcherPart(
        bool allowMale,
        bool allowFemale,
        string? labelMale,
        string? labelFemale
    ) =>
        new()
        {
            labelMale = labelMale,
            labelFemale = labelFemale,
            race = new ThingDef { race = new RaceProperties() },
            lifeStages =
            [
                new PawnKindLifeStage
                {
                    label = "grown",
                    butcherBodyPart = new BodyPartToDrop
                    {
                        thing = new ThingDef { label = "horn" },
                        allowMale = allowMale,
                        allowFemale = allowFemale,
                    },
                },
            ],
        };

    [Test]
    public static void MaleOnlyPartShowsTheMaleLabel()
    {
        var tooltip = ManagerTab_Hunting.GetAnimalKindTooltip(
            KindWithButcherPart(allowMale: true, allowFemale: false, "bull", "cow"),
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );

        Expect.IsTrue(tooltip.Contains("horn (grown, bull)", StringComparison.Ordinal), tooltip);
    }

    [Test]
    public static void MaleOnlyPartShowsTheMaleLabelWhenNoFemaleLabelIsSet()
    {
        var tooltip = ManagerTab_Hunting.GetAnimalKindTooltip(
            KindWithButcherPart(allowMale: true, allowFemale: false, "bull", null),
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );

        Expect.IsTrue(tooltip.Contains("horn (grown, bull)", StringComparison.Ordinal), tooltip);
    }

    [Test]
    public static void FemaleOnlyPartShowsTheFemaleLabel()
    {
        var tooltip = ManagerTab_Hunting.GetAnimalKindTooltip(
            KindWithButcherPart(allowMale: false, allowFemale: true, "bull", "cow"),
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );

        Expect.IsTrue(tooltip.Contains("horn (grown, cow)", StringComparison.Ordinal), tooltip);
    }

    [Test]
    public static void TipSignalBuildsTheTooltipOnlyWhenAsked()
    {
        var kind = KindWithButcherPart(allowMale: true, allowFemale: false, "bull", "cow");

        var signal = ManagerTab_Hunting.GetAnimalKindTipSignal(
            kind,
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );

        Expect.IsTrue(signal.text.NullOrEmpty(), signal.text);
        Expect.IsNotNull(signal.textGetter);
        Expect.AreEqual(
            ManagerTab_Hunting.GetAnimalKindTooltip(
                kind,
                ManagerJob_Hunting.HuntingTargetResource.Meat
            ),
            signal.textGetter?.Invoke()
        );
    }

    [Test]
    public static void TipSignalIdDiffersPerTargetResource()
    {
        var kind = KindWithButcherPart(allowMale: true, allowFemale: false, "bull", "cow");

        var meat = ManagerTab_Hunting.GetAnimalKindTipSignal(
            kind,
            ManagerJob_Hunting.HuntingTargetResource.Meat
        );
        var leather = ManagerTab_Hunting.GetAnimalKindTipSignal(
            kind,
            ManagerJob_Hunting.HuntingTargetResource.Leather
        );

        Expect.AreNotEqual(meat.uniqueId, leather.uniqueId);
    }
}
