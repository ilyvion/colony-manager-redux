// GravEngineManagerDatabasePatchTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The <c>GravEngineManagerDatabase.xml</c> patch making the manager database a facility of
/// Odyssey's grav engine.
/// </summary>
[TestFixture(TestType.MainMenu)]
[LoadIfModsActive("Ludeon.RimWorld.Odyssey")]
internal sealed class GravEngineManagerDatabasePatchTests
{
    [Test]
    public static void GravEngineLinksTheManagerDatabaseAsAFacility()
    {
        var engine = DefDatabase<ThingDef>.GetNamedSilentFail("GravEngine");
        Expect.IsNotNull(engine, "Odyssey's grav engine def must be present.");

        var facilities = engine
            ?.GetCompProperties<CompProperties_AffectedByFacilities>()
            ?.linkableFacilities;
        Expect.IsTrue(
            facilities?.Any(f => f.defName == "CM_ManagerDatabase") == true,
            "The grav engine's linkable facilities must include CM_ManagerDatabase."
        );
    }
}
