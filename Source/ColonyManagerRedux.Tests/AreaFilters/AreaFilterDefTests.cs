// AreaFilterDefTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class AreaFilterDefTests
{
    private sealed class AllowAll : AreaFilter
    {
        public override bool Allows(Area area, AreaPurpose purpose) => true;
    }

    [Test]
    public static void NullFilterClassIsAConfigError() =>
        Expect.AreEqual(1, AreaFilterDef.ValidateFilterClass(null).Count());

    [Test]
    public static void NonFilterClassIsAConfigError() =>
        Expect.AreEqual(1, AreaFilterDef.ValidateFilterClass(typeof(string)).Count());

    [Test]
    public static void FilterSubclassIsValid() =>
        Expect.AreEqual(0, AreaFilterDef.ValidateFilterClass(typeof(AllowAll)).Count());

    [Test]
    public static void FilterIsCreatedFromFilterClassOnce()
    {
        var def = new AreaFilterDef { filterClass = typeof(AllowAll) };

        var filter = def.Filter;

        Expect.IsTrue(filter is AllowAll);
        Expect.IsTrue(ReferenceEquals(filter, def.Filter));
    }
}
