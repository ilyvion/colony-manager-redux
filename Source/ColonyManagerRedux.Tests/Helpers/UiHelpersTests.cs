// UiHelpersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The no-active-column culling rule of <see cref="Widgets_Section"/> and the tri-state group toggle
/// state of <see cref="Utilities.ToggleState{T}"/>.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class UiHelpersTests
{
    [Test]
    public static void NothingIsCulledWithoutAnActiveSectionColumn() =>
        Expect.IsFalse(Widgets_Section.CanCull(-1000f, 1f));

    [Test]
    public static void ToggleStateIsAllOnWhenEveryOptionIsSelected()
    {
        var (allOn, allOff) = Utilities.ToggleState([1, 2], new HashSet<int> { 1, 2, 3 });

        Expect.IsTrue(allOn);
        Expect.IsFalse(allOff);
    }

    [Test]
    public static void ToggleStateIsAllOffWhenNoOptionIsSelected()
    {
        var (allOn, allOff) = Utilities.ToggleState([1, 2], new HashSet<int> { 3 });

        Expect.IsFalse(allOn);
        Expect.IsTrue(allOff);
    }

    [Test]
    public static void ToggleStateIsPartialWhenSomeOptionsAreSelected()
    {
        var (allOn, allOff) = Utilities.ToggleState([1, 2], new HashSet<int> { 1 });

        Expect.IsFalse(allOn);
        Expect.IsFalse(allOff);
    }

    // An empty group has nothing to switch on, so it shows as unchecked rather than as both
    // fully on and fully off.
    [Test]
    public static void ToggleStateOfAnEmptyGroupIsOff()
    {
        var (allOn, allOff) = Utilities.ToggleState([], new HashSet<int> { 1 });

        Expect.IsFalse(allOn);
        Expect.IsTrue(allOff);
    }

    [Test]
    public static void ToggleStateRejectsNullArguments()
    {
        var threwForOptions = false;
        try
        {
            _ = Utilities.ToggleState(null!, new HashSet<int>());
        }
        catch (ArgumentNullException)
        {
            threwForOptions = true;
        }

        var threwForSelected = false;
        try
        {
            _ = Utilities.ToggleState([1], null!);
        }
        catch (ArgumentNullException)
        {
            threwForSelected = true;
        }

        Expect.IsTrue(threwForOptions, "options");
        Expect.IsTrue(threwForSelected, "selected");
    }
}
