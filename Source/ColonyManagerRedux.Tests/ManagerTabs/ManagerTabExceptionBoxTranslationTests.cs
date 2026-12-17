// ManagerTabExceptionBoxTranslationTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The texts of the exception box <see cref="ManagerTab"/> shows above a job suspended by an exception.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagerTabExceptionBoxTranslationTests
{
    [Test]
    public static void CopyButtonLabelIsTranslated() =>
        Expect.IsTrue(ManagerTab.CopyExceptionKey.CanTranslate());

    [Test]
    public static void CopiedMessageIsTranslated() =>
        Expect.IsTrue(ManagerTab.ExceptionCopiedKey.CanTranslate());
}
