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
    public static IEnumerator DetailsWindowDraws()
    {
        using var scene = new ManagerScene();
        _ = scene.AddStockpile(scene.Cells(3, 3));
        var job = scene.AddMiningJob();
        var window = job.TriggerThreshold.DetailsWindow;

        yield return UiSmoke.DrawWindow(
            window,
            () => Find.WindowStack.Add(window),
            "the threshold details window"
        );
    }
}
