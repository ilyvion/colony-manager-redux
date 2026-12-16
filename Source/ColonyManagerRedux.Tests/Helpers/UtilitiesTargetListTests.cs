// UtilitiesTargetListTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UtilitiesTargetListTests
{
    [Test]
    public static void LockToMapTipKeyIsLockedTipWhenLockedToMap() =>
        Expect.AreEqual(
            Utilities_TargetList.TargetsLockedToMapTipKey,
            Utilities_TargetList.LockToMapTipKey(lockedToMap: true)
        );

    [Test]
    public static void LockToMapTipKeyIsUnlockedTipWhenNotLockedToMap() =>
        Expect.AreEqual(
            Utilities_TargetList.TargetsUnlockedTipKey,
            Utilities_TargetList.LockToMapTipKey(lockedToMap: false)
        );

    [Test]
    public static void HeaderButtonsSitSideBySideInsideTheColumn()
    {
        var position = new Vector2(10f, 20f);
        const float width = 200f;

        var refresh = Utilities_TargetList.RefreshButtonRect(position, width);
        var padlock = Utilities_TargetList.LockToMapButtonRect(position, width);

        Expect.IsFalse(refresh.Overlaps(padlock), "buttons don't overlap");
        Expect.LessThan(padlock.xMax, refresh.xMin);
        Expect.AreEqual(refresh.y, padlock.y);
        Expect.GreaterThan(padlock.xMin, position.x);
        Expect.LessThan(refresh.xMax, position.x + width);
    }

    [Test]
    public static void RefreshTargetsTipIsTranslated() =>
        Expect.IsTrue(Utilities_TargetList.RefreshTargetsTipKey.CanTranslate());

    [Test]
    public static void TargetsLockedToMapTipIsTranslated() =>
        Expect.IsTrue(Utilities_TargetList.TargetsLockedToMapTipKey.CanTranslate());

    [Test]
    public static void TargetsUnlockedTipIsTranslated() =>
        Expect.IsTrue(Utilities_TargetList.TargetsUnlockedTipKey.CanTranslate());
}
