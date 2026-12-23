// WindowTriggerThresholdDetailsUiSmokeSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// Opens a threshold trigger's details window and lets it draw a few frames: any exception in its
/// drawing code fails the test.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class WindowTriggerThresholdDetailsUiSmokeSceneTests
{
    [Test]
    public static IEnumerator DetailsWindowDrawsForEachOperator()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        var job = scene.AddMiningJob();

        foreach (var op in job.TriggerThreshold.SupportedOps)
        {
            job.TriggerThreshold.Op = op;
            var window = job.TriggerThreshold.DetailsWindow;
            yield return UiSmoke.DrawWindow(
                window,
                () => Find.WindowStack.Add(window),
                $"the threshold details window ({op})"
            );
        }
    }

    [Test]
    public static IEnumerator DetailsWindowDrawsAPerColonistTargetAndKeepsIt()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        var job = scene.AddMiningJob();
        var trigger = job.TriggerThreshold;
        trigger.TargetMode = Trigger_Threshold.TargetModes.Scaled;
        trigger.TargetPerUnit = 1.75f;
        trigger.TargetBase = 9;
        var colonists = (TargetScaler_Colonists)trigger.Scaler;
        colonists.Counted = TargetScaler_Colonists.CountedPeople.ColonistsAndGuests;

        var window = trigger.DetailsWindow;
        yield return UiSmoke.DrawWindow(
            window,
            () => Find.WindowStack.Add(window),
            "the threshold details window with a per-colonist target"
        );

        Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, trigger.TargetMode);
        Expect.AreEqual(1.75f, trigger.TargetPerUnit);
        Expect.AreEqual(9, trigger.TargetBase);
        Expect.AreEqual(TargetScaler_Colonists.CountedPeople.ColonistsAndGuests, colonists.Counted);
    }

    [Test]
    public static IEnumerator DetailsWindowDrawsEachScalerAndKeepsIt()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        _ = scene.SpawnAnimal(
            PawnKindDefOf.Muffalo,
            scene.Cells(1, 1, offsetX: -10).First(),
            Faction.OfPlayer
        );
        var job = scene.AddMiningJob();
        var trigger = job.TriggerThreshold;

        foreach (var def in TargetScalerDef.AllInOrder)
        {
            trigger.ScaleWith(def);
            var window = trigger.DetailsWindow;
            yield return UiSmoke.DrawWindow(
                window,
                () => Find.WindowStack.Add(window),
                $"the threshold details window with a target per {def.label}"
            );

            Expect.AreEqual(Trigger_Threshold.TargetModes.Scaled, trigger.TargetMode);
            Expect.AreEqual(def, trigger.Scaler.def);
            Expect.IsTrue(
                window.windowRect.width - (2 * Window.StandardMargin) - 12f
                    >= trigger.TargetModeConfigMinWidth,
                $"the window ({window.windowRect.width}) fits every choice's button "
                    + $"({trigger.TargetModeConfigMinWidth}) for a target per {def.label}"
            );
        }
    }

    [Test]
    public static IEnumerator DetailsWindowGrowsByThePerColonistRowsWhenTheModeChanges()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        var job = scene.AddMiningJob();
        var trigger = job.TriggerThreshold;
        trigger.TargetMode = Trigger_Threshold.TargetModes.Fixed;

        var window = trigger.DetailsWindow;
        yield return UiSmoke.DrawWindow(
            window,
            () => Find.WindowStack.Add(window),
            "the threshold details window with a fixed target"
        );
        var fixedHeight = window.windowRect.height;

        yield return UiSmoke.DrawWindow(
            window,
            () =>
            {
                Find.WindowStack.Add(window);
                trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Colonists);
            },
            "the threshold details window switched to a per-colonist target"
        );
        var perColonistRows = 2 * (Window.StandardMargin + Constants.ListEntryHeight);
        Expect.AreEqual(fixedHeight + perColonistRows, window.windowRect.height);
        // the window's content, less its padding, fits the widest target mode and count choice
        Expect.IsTrue(
            window.windowRect.width - (2 * Window.StandardMargin) - 12f
                >= trigger.TargetModeConfigMinWidth,
            $"the window ({window.windowRect.width}) fits every choice's button "
                + $"({trigger.TargetModeConfigMinWidth})"
        );

        yield return UiSmoke.DrawWindow(
            window,
            () =>
            {
                Find.WindowStack.Add(window);
                trigger.ScaleWith(TargetScalerDefOf.CM_TargetScaler_Beds);
            },
            "the threshold details window switched to a per-bed target"
        );
        var bedRows =
            (1 + trigger.Scaler.ConfigRows) * (Window.StandardMargin + Constants.ListEntryHeight);
        Expect.AreEqual(fixedHeight + bedRows, window.windowRect.height);

        yield return UiSmoke.DrawWindow(
            window,
            () =>
            {
                Find.WindowStack.Add(window);
                trigger.TargetMode = Trigger_Threshold.TargetModes.Fixed;
            },
            "the threshold details window switched back to a fixed target"
        );
        Expect.AreEqual(fixedHeight, window.windowRect.height);
    }
}
