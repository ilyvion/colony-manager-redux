// HistoryWorkerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HistoryWorkerTests
{
    private static readonly ManagerJobHistoryChapterDef chapter = new() { defName = "TestChapter" };

    private sealed class DefaultWorker : HistoryWorker;

    private sealed class DefaultGenericWorker : HistoryWorker<TestManagerJobA>;

#pragma warning disable CS0672,CS0618 // Member overrides obsolete member
    private sealed class LegacyWorker : HistoryWorker
    {
        public override int GetCountForHistoryChapter(
            ManagerJob managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef
        ) => 7;

        public override int GetTargetForHistoryChapter(
            ManagerJob managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef
        ) => 8;

        public override int GetMaxForHistoryChapter(
            ManagerJob managerJob,
            int tick,
            ManagerJobHistoryChapterDef chapterDef
        ) => 9;
    }
#pragma warning restore CS0672,CS0618

    private static void Drain(Coroutine coroutine)
    {
        foreach (var _ in coroutine) { }
    }

    private static int Count(HistoryWorker worker)
    {
        var box = new Boxed<int> { Value = -1 };
        Drain(worker.GetCountForHistoryChapterCoroutine(null!, 0, chapter, box));
        return box.Value;
    }

    private static int Target(HistoryWorker worker)
    {
        var box = new Boxed<int> { Value = -1 };
        Drain(worker.GetTargetForHistoryChapterCoroutine(null!, 0, chapter, box));
        return box.Value;
    }

    private static int Max(HistoryWorker worker)
    {
        var box = new Boxed<int> { Value = -1 };
        Drain(worker.GetMaxForHistoryChapterCoroutine(null!, 0, chapter, box));
        return box.Value;
    }

    [Test]
    [WarningsAllowed("returning a count of 0 for TestChapter in .*DefaultWorker")]
    public static void UnimplementedCountIsZeroAndWarnsWithChapterAndWorkerType() =>
        Expect.AreEqual(0, Count(new DefaultWorker()));

    [Test]
    [WarningsAllowed("returning a target count of 0 for TestChapter in .*DefaultWorker")]
    public static void UnimplementedTargetIsZeroAndWarnsWithChapterAndWorkerType() =>
        Expect.AreEqual(0, Target(new DefaultWorker()));

    [Test]
    [WarningsAllowed("returning a max count of 0 for TestChapter in .*DefaultWorker")]
    public static void UnimplementedMaxIsZeroAndWarnsWithChapterAndWorkerType() =>
        Expect.AreEqual(0, Max(new DefaultWorker()));

    [Test]
    [WarningsAllowed("returning a count of 0 for TestChapter in .*DefaultGenericWorker")]
    public static void UnimplementedGenericCountIsZeroAndWarns() =>
        Expect.AreEqual(0, Count(new DefaultGenericWorker()));

    [Test]
    [WarningsAllowed("returning a target count of 0 for TestChapter in .*DefaultGenericWorker")]
    public static void UnimplementedGenericTargetIsZeroAndWarns() =>
        Expect.AreEqual(0, Target(new DefaultGenericWorker()));

    // The generic max variant used to swallow the missing implementation silently.
    [Test]
    [WarningsAllowed("returning a max count of 0 for TestChapter in .*DefaultGenericWorker")]
    public static void UnimplementedGenericMaxIsZeroAndWarns() =>
        Expect.AreEqual(0, Max(new DefaultGenericWorker()));

    // Each repeat test uses its own worker type, since a warning already logged for a worker type,
    // method and chapter is not logged again for the rest of the session.
    private sealed class RepeatCountWorker : HistoryWorker;

    private sealed class RepeatTargetWorker : HistoryWorker;

    private sealed class RepeatMaxWorker : HistoryWorker;

    private sealed class RepeatGenericCountWorker : HistoryWorker<TestManagerJobA>;

    private sealed class RepeatGenericTargetWorker : HistoryWorker<TestManagerJobA>;

    private sealed class RepeatGenericMaxWorker : HistoryWorker<TestManagerJobA>;

    private sealed class PerChapterWorker : HistoryWorker;

    private static List<string> Warnings(Action action) =>
        [.. LogCapture.Run(action).Where(m => m.Type == LogType.Warning).Select(m => m.Message)];

    private static void ExpectWarnsOnce(Func<int> call)
    {
        var warnings = Warnings(() =>
        {
            Expect.AreEqual(0, call());
            Expect.AreEqual(0, call());
            Expect.AreEqual(0, call());
        });
        Expect.AreEqual(1, warnings.Count, string.Join("\n", warnings));
    }

    [Test]
    [WarningsAllowed("returning a count of 0 for TestChapter in .*RepeatCountWorker")]
    public static void UnimplementedCountWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Count(new RepeatCountWorker()));

    [Test]
    [WarningsAllowed("returning a target count of 0 for TestChapter in .*RepeatTargetWorker")]
    public static void UnimplementedTargetWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Target(new RepeatTargetWorker()));

    [Test]
    [WarningsAllowed("returning a max count of 0 for TestChapter in .*RepeatMaxWorker")]
    public static void UnimplementedMaxWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Max(new RepeatMaxWorker()));

    [Test]
    [WarningsAllowed("returning a count of 0 for TestChapter in .*RepeatGenericCountWorker")]
    public static void UnimplementedGenericCountWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Count(new RepeatGenericCountWorker()));

    [Test]
    [WarningsAllowed(
        "returning a target count of 0 for TestChapter in .*RepeatGenericTargetWorker"
    )]
    public static void UnimplementedGenericTargetWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Target(new RepeatGenericTargetWorker()));

    [Test]
    [WarningsAllowed("returning a max count of 0 for TestChapter in .*RepeatGenericMaxWorker")]
    public static void UnimplementedGenericMaxWarnsOnlyOnce() =>
        ExpectWarnsOnce(() => Max(new RepeatGenericMaxWorker()));

    [Test]
    [WarningsAllowed(
        "returning a (target |max )?count of 0 for (TestChapter|OtherChapter) in .*PerChapterWorker"
    )]
    public static void UnimplementedWarningIsLoggedOncePerMethodAndChapter()
    {
        var otherChapter = new ManagerJobHistoryChapterDef { defName = "OtherChapter" };
        var worker = new PerChapterWorker();
        var otherBox = new Boxed<int>();

        var warnings = Warnings(() =>
        {
            _ = Count(worker);
            _ = Target(worker);
            _ = Max(worker);
            Drain(worker.GetCountForHistoryChapterCoroutine(null!, 0, otherChapter, otherBox));
            _ = Count(worker);
            Drain(worker.GetCountForHistoryChapterCoroutine(null!, 0, otherChapter, otherBox));
        });

        Expect.AreEqual(4, warnings.Count, string.Join("\n", warnings));
        Expect.IsTrue(
            warnings.Any(w => w.Contains("count of 0 for OtherChapter", StringComparison.Ordinal))
        );
    }

    [Test]
    public static void LegacySynchronousOverridesAreUsed()
    {
        var worker = new LegacyWorker();

        Expect.AreEqual(7, Count(worker));
        Expect.AreEqual(8, Target(worker));
        Expect.AreEqual(9, Max(worker));
    }

    [Test]
    public static void NullArgumentsThrow()
    {
        var worker = new DefaultWorker();
        var box = new Boxed<int>();

        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetCountForHistoryChapterCoroutine(null!, 0, chapter, null!))
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetCountForHistoryChapterCoroutine(null!, 0, null!, box))
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetTargetForHistoryChapterCoroutine(null!, 0, chapter, null!))
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetTargetForHistoryChapterCoroutine(null!, 0, null!, box))
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetMaxForHistoryChapterCoroutine(null!, 0, chapter, null!))
        );
        _ = Expect.Throws<ArgumentNullException>(() =>
            Drain(worker.GetMaxForHistoryChapterCoroutine(null!, 0, null!, box))
        );
    }

    [Test]
    public static void WorkersHaveNoHistoryUpdateCoroutineAndDoNotUpdateMaxByDefault()
    {
        var worker = new DefaultWorker();

        Expect.IsNull(worker.HistoryUpdateCoroutine(null!, 0));
        Expect.IsFalse(worker.UpdatesMax);
    }
}
