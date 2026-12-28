// ManagedBillControlTranspilerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using ColonyManagerRedux.Managers.Patches;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The transpilers that redirect vanilla <c>Bill.DoInterface</c>'s and
/// <c>Bill_Production.DoConfigInterface</c>'s buttons and tooltips so a bill a production job
/// manages hides them.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ManagedBillControlTranspilerTests
{
    private const string RedirectError = "managed-bill control";

    private static readonly MethodInfo DoInterface = AccessTools.Method(
        typeof(Bill),
        nameof(Bill.DoInterface)
    )!;

    private static readonly MethodInfo DoConfigInterface = AccessTools.Method(
        typeof(Bill_Production),
        "DoConfigInterface"
    )!;

    private static readonly MethodInfo[] DoInterfaceTargets =
    [
        AccessTools.Method(
            typeof(Widgets),
            nameof(Widgets.ButtonImage),
            [typeof(Rect), typeof(Texture2D), typeof(Color), typeof(bool), typeof(string)]
        )!,
        AccessTools.Method(
            typeof(Widgets),
            nameof(Widgets.ButtonImage),
            [
                typeof(Rect),
                typeof(Texture2D),
                typeof(Color),
                typeof(Color),
                typeof(bool),
                typeof(string),
            ]
        )!,
        AccessTools.Method(
            typeof(Widgets),
            nameof(Widgets.ButtonImageFitted),
            [typeof(Rect), typeof(Texture2D), typeof(Color)]
        )!,
        AccessTools.Method(
            typeof(TooltipHandler),
            nameof(TooltipHandler.TipRegionByKey),
            [typeof(Rect), typeof(string)]
        )!,
    ];

    private static readonly MethodInfo[] DoConfigInterfaceTargets =
    [
        AccessTools.Method(typeof(WidgetRow), nameof(WidgetRow.ButtonText))!,
        AccessTools.Method(typeof(WidgetRow), nameof(WidgetRow.ButtonIcon))!,
    ];

    private static List<CodeInstruction> Original(MethodInfo method) =>
        PatchProcessor.GetOriginalInstructions(method);

    private static List<CodeInstruction> TranspileDoInterface(List<CodeInstruction> instructions) =>
        [.. RimWorld_Bill_DoInterface.Transpiler(instructions)];

    private static List<CodeInstruction> TranspileDoConfigInterface(
        List<CodeInstruction> instructions
    ) => [.. RimWorld_BillProduction_DoConfigInterface.Transpiler(instructions)];

    private static int CallCount(List<CodeInstruction> instructions, MethodInfo method) =>
        instructions.Count(i => i.operand is MethodInfo m && m == method);

    private static List<CodeInstruction> CallsInto(
        List<CodeInstruction> instructions,
        Type declaringType
    ) =>
        [.. instructions.Where(i => i.operand is MethodInfo m && m.DeclaringType == declaringType)];

    private static void ExpectEveryTargetRedirected(
        MethodInfo method,
        MethodInfo[] targets,
        Func<List<CodeInstruction>, List<CodeInstruction>> transpile,
        Type patchClass
    )
    {
        var original = Original(method);
        var originalCounts = targets.Select(t => CallCount(original, t)).ToList();

        var result = transpile(original);

        for (var i = 0; i < targets.Length; i++)
        {
            Expect.IsTrue(originalCounts[i] > 0, $"Vanilla calls {targets[i]}");
            Expect.AreEqual(0, CallCount(result, targets[i]), $"{targets[i]} redirected");
        }
        Expect.AreEqual(
            originalCounts.Sum(),
            CallsInto(result, patchClass).Count,
            "Every redirected call goes to the patch class"
        );
    }

    [Test]
    public static void DoInterfaceTranspilerRedirectsEveryButtonAndTooltipCall() =>
        ExpectEveryTargetRedirected(
            DoInterface,
            DoInterfaceTargets,
            TranspileDoInterface,
            typeof(RimWorld_Bill_DoInterface)
        );

    [Test]
    public static void DoConfigInterfaceTranspilerRedirectsEveryButtonCall() =>
        ExpectEveryTargetRedirected(
            DoConfigInterface,
            DoConfigInterfaceTargets,
            TranspileDoConfigInterface,
            typeof(RimWorld_BillProduction_DoConfigInterface)
        );

    [Test]
    public static void DoInterfaceTranspilerCallsItsStaticRedirectsWithCall()
    {
        var redirected = CallsInto(
            TranspileDoInterface(Original(DoInterface)),
            typeof(RimWorld_Bill_DoInterface)
        );

        Expect.IsTrue(redirected.Count > 0, "Calls redirected");
        Expect.IsTrue(redirected.All(i => i.opcode == OpCodes.Call), "All redirects use call");
    }

    [Test]
    public static void DoConfigInterfaceTranspilerCallsItsStaticRedirectsWithCall()
    {
        var redirected = CallsInto(
            TranspileDoConfigInterface(Original(DoConfigInterface)),
            typeof(RimWorld_BillProduction_DoConfigInterface)
        );

        Expect.IsTrue(redirected.Count > 0, "Calls redirected");
        Expect.IsTrue(redirected.All(i => i.opcode == OpCodes.Call), "All redirects use call");
    }

    [Test]
    [ErrorsAllowed(RedirectError)]
    public static void DoInterfaceTranspilerLogsAnErrorWhenNothingIsRedirected()
    {
        var errors = LogCapture.Errors(() =>
            TranspileDoInterface([new(OpCodes.Nop), new(OpCodes.Ret)])
        );

        Expect.AreEqual(1, errors.Count, "One error logged");
        Expect.IsTrue(errors[0].Contains("Bill.DoInterface", StringComparison.Ordinal), errors[0]);
    }

    [Test]
    [ErrorsAllowed(RedirectError)]
    public static void DoConfigInterfaceTranspilerLogsAnErrorWhenNothingIsRedirected()
    {
        var errors = LogCapture.Errors(() =>
            TranspileDoConfigInterface([new(OpCodes.Nop), new(OpCodes.Ret)])
        );

        Expect.AreEqual(1, errors.Count, "One error logged");
        Expect.IsTrue(
            errors[0].Contains("Bill_Production.DoConfigInterface", StringComparison.Ordinal),
            errors[0]
        );
    }

    [Test]
    [ErrorsAllowed(RedirectError)]
    public static void DoInterfaceTranspilerLogsAnErrorNamingEachCallItDidNotFind()
    {
        var tipRegionByKey = DoInterfaceTargets[3];
        var errors = LogCapture.Errors(() =>
            TranspileDoInterface([
                new(OpCodes.Ldarg_0),
                new(OpCodes.Ldstr, "SuspendBillTip"),
                new(OpCodes.Call, tipRegionByKey),
                new(OpCodes.Ret),
            ])
        );

        Expect.AreEqual(1, errors.Count, "One error logged");
        Expect.IsTrue(errors[0].Contains("ButtonImageFitted", StringComparison.Ordinal), errors[0]);
        Expect.IsFalse(errors[0].Contains("TipRegionByKey", StringComparison.Ordinal), errors[0]);
    }

    [Test]
    public static void DoInterfaceTranspilerLogsNothingForTheVanillaMethod()
    {
        var errors = LogCapture.Errors(() => TranspileDoInterface(Original(DoInterface)));

        Expect.AreEqual(0, errors.Count, string.Join("\n", errors));
    }

    private static void WithSuppression(bool suppress, Action action)
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => RimWorld_Bill_DoInterface.SuppressManagedBillControls,
            v => RimWorld_Bill_DoInterface.SuppressManagedBillControls = v,
            suppress
        );
        action();
    }

    [Test]
    public static void ManagedBillKeepsOnlyItsReorderButtons() =>
        WithSuppression(
            true,
            () =>
            {
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.ReorderUp));
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.ReorderDown));
                Expect.IsFalse(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.Suspend));
                Expect.IsFalse(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.Delete));
            }
        );

    [Test]
    public static void ManagedBillKeepsOnlyItsReorderTooltips() =>
        WithSuppression(
            true,
            () =>
            {
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsTip("ReorderBillUpTip"));
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsTip("ReorderBillDownTip"));
                Expect.IsFalse(RimWorld_Bill_DoInterface.ShowsTip("SuspendBillTip"));
                Expect.IsFalse(RimWorld_Bill_DoInterface.ShowsTip("DeleteBillTip"));
                Expect.IsFalse(RimWorld_Bill_DoInterface.ShowsTip("CopyBillTip"));
            }
        );

    [Test]
    public static void UnmanagedBillKeepsEveryButtonAndTooltip() =>
        WithSuppression(
            false,
            () =>
            {
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.Suspend));
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsButtonImage(TexButton.Delete));
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsTip("SuspendBillTip"));
                Expect.IsTrue(RimWorld_Bill_DoInterface.ShowsTip("DeleteBillTip"));
            }
        );

    [Test]
    public static void DoConfigInterfaceTranspilerLogsNothingForTheVanillaMethod()
    {
        var errors = LogCapture.Errors(() =>
            TranspileDoConfigInterface(Original(DoConfigInterface))
        );

        Expect.AreEqual(0, errors.Count, string.Join("\n", errors));
    }
}
