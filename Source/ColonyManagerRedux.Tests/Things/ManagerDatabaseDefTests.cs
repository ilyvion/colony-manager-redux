// ManagerDatabaseDefTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The size and graphic of the gravship manager database's def.
/// </summary>
[TestFixture(TestType.MainMenu)]
[LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
internal sealed class ManagerDatabaseDefTests
{
    private static ThingDef DatabaseDef => DefDatabase<ThingDef>.GetNamed("CM_ManagerDatabase");

    [Test]
    public static void DatabaseTakesUpASingleCell() =>
        Expect.AreEqual(IntVec2.One, DatabaseDef.size);

    [Test]
    public static void DatabaseIsDrawnWithinItsCell() =>
        Expect.AreEqual(Vector2.one, DatabaseDef.graphicData.drawSize);

    [Test]
    public static void DatabaseTextureIsFound()
    {
        var texture = DatabaseDef.graphic.MatSingle.mainTexture;

        Expect.IsNotNull(texture);
        Expect.ReferencesAreNotEqual(BaseContent.BadTex, texture);
    }
}
