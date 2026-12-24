// TriggerPawnKindSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// <see cref="Trigger_PawnKind"/> state and how it saves and loads its pawn kind.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class TriggerPawnKindSceneTests
{
    private const string MissingPawnKindName = "CMRTest_MissingPawnKind";

    private static Trigger_PawnKind LivestockTrigger(ManagerScene scene, int targets)
    {
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        var trigger = job.TriggerPawnKind;
        trigger.pawnKind = PawnKindDefOf.Muffalo;
        Array.Fill(trigger.CountTargets, targets);
        return trigger;
    }

    [Test]
    public static void StateIsFalseWithoutAPawnKind()
    {
        using var scene = new ManagerScene();
        var trigger = LivestockTrigger(scene, 3);
        trigger.pawnKind = null;

        Expect.IsFalse(trigger.State);
    }

    [Test]
    public static void StateIsTrueWhenATargetIsNotMet()
    {
        using var scene = new ManagerScene();
        var trigger = LivestockTrigger(scene, 3);

        Expect.IsTrue(trigger.State);
    }

    [Test]
    public static void StateIsTrueWhenEveryTargetIsMet()
    {
        using var scene = new ManagerScene();
        var trigger = LivestockTrigger(scene, 0);
        Expect.IsTrue(trigger.Counts.All(count => count == 0));

        Expect.IsTrue(trigger.State);
    }

    [Test]
    public static void StatusTooltipListsEachAgeAndSexCountInOrder()
    {
        using var scene = new ManagerScene();
        var trigger = LivestockTrigger(scene, 0);
        for (var i = 0; i < trigger.CountTargets.Length; i++)
        {
            trigger.CountTargets[i] = 11 + i;
        }
        var counts = trigger.Counts;

        var lines = trigger.StatusTooltip.Split('\n');

        Expect.AreEqual(lines.Length, 6);
        Expect.AreEqual(lines[0], $"{PawnKindDefOf.Muffalo.GetLabelPlural().CapitalizeFirst()}:");
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            var i = (int)ageAndSex;
            var expected = $"{counts[i]}/{11 + i} {ageAndSex.GetLabel(true)}";
            Expect.IsTrue(
                lines[i + 1].StartsWith(expected, StringComparison.Ordinal),
                $"line {i + 1} '{lines[i + 1]}' should start with '{expected}'"
            );
        }
        Expect.AreEqual(
            lines[5],
            LanguageData
                .Livestock.WildCount(PawnKindDefOf.Muffalo.GetWild(trigger.Job.Manager).Count())
                .Resolve()
        );
    }

    private static string SavePawnKindTrigger(
        ManagerScene scene,
        PawnKindDef? pawnKind,
        Action<Trigger_PawnKind>? configure = null
    )
    {
        var job = scene.AddJob<TestManagerJobA>();
        var trigger = new Trigger_PawnKind(job) { pawnKind = pawnKind };
        configure?.Invoke(trigger);
        job.SetTrigger(trigger);
        return ScribeRoundTrip.Save(
            new ScribeRoundTrip.ManagerHarness(
                scene.Manager,
                new ScribeRoundTrip.JobListHarness(scene.Manager, [job])
            )
        );
    }

    private static Trigger_PawnKind LoadPawnKindTrigger(ManagerScene scene, string xml)
    {
        var loaded = new ScribeRoundTrip.JobListHarness(scene.Manager);
        ScribeRoundTrip.Load(xml, new ScribeRoundTrip.ManagerHarness(scene.Manager, loaded));
        return (Trigger_PawnKind)loaded.Jobs.Single().Trigger!;
    }

    [Test]
    public static void PawnKindAndTargetsRoundTrip()
    {
        using var scene = new ManagerScene();
        var xml = SavePawnKindTrigger(scene, PawnKindDefOf.Muffalo, t => t.CountTargets[1] = 9);

        var loaded = LoadPawnKindTrigger(scene, xml);

        Expect.AreEqual(PawnKindDefOf.Muffalo, loaded.pawnKind);
        Expect.AreEqual(9, loaded.CountTargets[1]);
        Expect.IsTrue(
            loaded.ExpectedPawnKindName.Contains(
                PawnKindDefOf.Muffalo.defName,
                StringComparison.Ordinal
            )
        );
    }

    [Test]
    public static void MissingPawnKindLoadsAsNullAndRemembersItsName()
    {
        using var scene = new ManagerScene();
        var xml = SavePawnKindTrigger(scene, PawnKindDefOf.Muffalo);
        Expect.IsTrue(
            xml.Contains(
                $"<pawnKind>{PawnKindDefOf.Muffalo.defName}</pawnKind>",
                StringComparison.Ordinal
            )
        );
        xml = xml.Replace(
            $"<pawnKind>{PawnKindDefOf.Muffalo.defName}</pawnKind>",
            $"<pawnKind>{MissingPawnKindName}</pawnKind>",
            StringComparison.Ordinal
        );

        var loaded = LoadPawnKindTrigger(scene, xml);

        Expect.IsNull(loaded.pawnKind);
        Expect.AreEqual(MissingPawnKindName, loaded.ExpectedPawnKindNameRaw);
        using var name = new ReplacedTranslation(
            LanguageData.Keys.Livestock.MissingAnimal.Named.Self,
            "Replaced name {0}"
        );
        using var tip = new ReplacedTranslation(
            LanguageData.Keys.Livestock.MissingAnimal.Named.Tip,
            "Replaced tip {0}"
        );
        Expect.AreEqual($"Replaced name {MissingPawnKindName}", loaded.ExpectedPawnKindName);
        Expect.AreEqual($"Replaced tip {MissingPawnKindName}", loaded.StatusTooltip);
    }

    [Test]
    public static void NoPawnKindLoadsWithoutAnExpectedName()
    {
        using var scene = new ManagerScene();
        var xml = SavePawnKindTrigger(scene, null);

        var loaded = LoadPawnKindTrigger(scene, xml);

        Expect.IsNull(loaded.pawnKind);
        Expect.IsNull(loaded.ExpectedPawnKindNameRaw);
        using var name = new ReplacedTranslation(
            LanguageData.Keys.Livestock.MissingAnimal.Self,
            "Replaced name"
        );
        using var tip = new ReplacedTranslation(
            LanguageData.Keys.Livestock.MissingAnimal.Tip,
            "Replaced tip"
        );
        Expect.AreEqual("Replaced name", loaded.ExpectedPawnKindName);
        Expect.AreEqual("Replaced tip", loaded.StatusTooltip);
    }
}
