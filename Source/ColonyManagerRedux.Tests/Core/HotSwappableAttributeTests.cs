// HotSwappableAttributeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HotSwappableAttributeTests
{
    // Looked up by name, the way the runtime resolves it for a mod compiled against it.
    private static Type? AttributeType =>
        typeof(ColonyManagerReduxMod).Assembly.GetType("ColonyManagerRedux.HotSwappableAttribute");

    [Test]
    public static void ModsCompiledAgainstItCanStillLoadIt()
    {
        var type = AttributeType;

        Expect.IsTrue(type != null, "The type is missing.");
        Expect.IsTrue(type!.IsPublic, "The type isn't public.");
        Expect.IsTrue(type.IsSubclassOf(typeof(Attribute)), "The type isn't an attribute.");
        Expect.IsTrue(
            type.GetConstructor(Type.EmptyTypes) != null,
            "The type has no public parameterless constructor."
        );
    }

    [Test]
    public static void ObsoleteMessageStatesTheVersionItIsRemovedIn()
    {
        var obsolete = AttributeType?.GetCustomAttribute<ObsoleteAttribute>(false);

        Expect.IsTrue(obsolete != null, "The type isn't marked obsolete.");
        Expect.IsTrue(
            obsolete!.Message?.EndsWith("Will be removed in 0.35.0.", StringComparison.Ordinal)
                == true,
            $"The message is: {obsolete.Message}"
        );
        Expect.IsFalse(obsolete.IsError);
    }
}
