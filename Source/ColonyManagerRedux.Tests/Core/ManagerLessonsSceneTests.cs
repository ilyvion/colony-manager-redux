// ManagerLessonsSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// When the learning helper is offered the mod's lessons, what counts as having learned them, and
/// whether the parts of the manager window they highlight exist.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerLessonsSceneTests
{
    private const string TagPrefix = "ColonyManagerRedux-";

    private static IEnumerable<ConceptDef> Lessons =>
        DefDatabase<ConceptDef>.AllDefs.Where(d =>
            d.defName.StartsWith("CMR_", StringComparison.Ordinal)
        );

    private static List<ConceptDef> ActiveLessons => Find.Tutor.learningReadout.activeConcepts;

    private static TTab Tab<TTab>(ManagerScene scene)
        where TTab : ManagerTab => scene.Manager.Tabs.OfType<TTab>().Single();

    private static float Knowledge(ConceptDef concept) =>
        PlayerKnowledgeDatabase.GetKnowledge(concept);

    /// <summary>
    /// A scene whose player has the learning helper on, with no lessons showing and nothing learned.
    /// </summary>
    private static ManagerScene NewPlayerScene()
    {
        var scene = new ManagerScene();
        scene.Set(
            () => Prefs.data.adaptiveTrainingEnabled,
            v => Prefs.data.adaptiveTrainingEnabled = v,
            true
        );
        return scene;
    }

    [Test]
    public static void EveryBuiltInTabHasALesson()
    {
        foreach (
            var def in DefDatabase<ManagerDef>.AllDefs.Where(d =>
                d.modContentPack == ColonyManagerReduxMod.Instance.Content
            )
        )
        {
            Expect.IsNotNull(def.managerTabConceptDef, $"{def.defName} has a lesson");
        }
    }

    [Test]
    public static void ShowingATabOffersTheWindowsAndTheTabsLessons()
    {
        using var scene = NewPlayerScene();
        var tab = Tab<ManagerTab_Hunting>(scene);

        new MainTabWindow_Manager().NotifyTabShown(tab);

        Expect.That(() =>
            ActiveLessons.SequenceEqual([
                ManagerConceptDefOf.CMR_ManagerTabs,
                tab.Def.managerTabConceptDef,
            ])
        );
        Expect.AreEqual(0f, Knowledge(ManagerConceptDefOf.CMR_ManagerTabs));
    }

    [Test]
    public static void OnlySwitchingTabsCountsAsKnowingTheTabs()
    {
        using var scene = NewPlayerScene();
        var window = new MainTabWindow_Manager();

        window.NotifyTabShown(Tab<ManagerTab_Hunting>(scene));
        window.NotifyTabShown(Tab<ManagerTab_Hunting>(scene));
        Expect.AreEqual(0f, Knowledge(ManagerConceptDefOf.CMR_ManagerTabs));

        window.NotifyTabShown(Tab<ManagerTab_Forestry>(scene));
        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_ManagerTabs), 0f);
    }

    [Test]
    public static void ATabWithoutALessonIsNoProblem()
    {
        using var scene = NewPlayerScene();
        var tab = Tab<ManagerTab_Hunting>(scene);
        scene.Set(() => tab.Def.managerTabConceptDef, v => tab.Def.managerTabConceptDef = v, null);

        new MainTabWindow_Manager().NotifyTabShown(tab);

        Expect.AreEqual(1, ActiveLessons.Count);
    }

    [Test]
    public static void NoLessonsAreOfferedWithTheLearningHelperOff()
    {
        using var scene = NewPlayerScene();
        Prefs.data.adaptiveTrainingEnabled = false;
        var tab = Tab<ManagerTab_Hunting>(scene);

        new MainTabWindow_Manager().NotifyTabShown(tab);
        tab.ManageJob((ManagerJob_Hunting)tab.MakeNewJob()!);

        Expect.IsEmpty(ActiveLessons);
    }

    [Test]
    public static void ManagingAJobLeadsToTheLessonsAboutWhatComesNext()
    {
        using var scene = NewPlayerScene();
        var tab = Tab<ManagerTab_Hunting>(scene);
        var original = tab.Selected;
        scene.OnDispose(() => tab.Selected = original);

        tab.ManageJob((ManagerJob_Hunting)tab.MakeNewJob()!);

        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_JobSetup), 0f);
        Expect.GreaterThan(Knowledge(tab.Def.managerTabConceptDef!), 0f);
        Expect.IsTrue(ActiveLessons.Contains(ManagerConceptDefOf.CMR_ManagingWork));
        Expect.IsTrue(ActiveLessons.Contains(ManagerConceptDefOf.CMR_Thresholds));
        Expect.IsFalse(
            ActiveLessons.Contains(ManagerConceptDefOf.CMR_JobPriorities),
            "a single job has no priority to speak of"
        );

        tab.ManageJob((ManagerJob_Hunting)tab.MakeNewJob()!);

        Expect.IsTrue(ActiveLessons.Contains(ManagerConceptDefOf.CMR_JobPriorities));
    }

    [Test]
    public static void TheManagerLessonIsOfferedEvenWhenTheLearningHelperIsFull()
    {
        using var scene = NewPlayerScene();
        ActiveLessons.AddRange(
            DefDatabase<ConceptDef>.AllDefs.Except(Lessons).Where(d => !d.TriggeredDirect).Take(4)
        );
        var tab = Tab<ManagerTab_Hunting>(scene);

        tab.ManageJob((ManagerJob_Hunting)tab.MakeNewJob()!);

        Expect.IsTrue(ActiveLessons.Contains(ManagerConceptDefOf.CMR_ManagingWork));
        Expect.IsFalse(ActiveLessons.Contains(ManagerConceptDefOf.CMR_Thresholds));
    }

    [Test]
    public static void LearnedLessonsGoAwayAndStayAway()
    {
        using var scene = NewPlayerScene();
        var tab = Tab<ManagerTab_Hunting>(scene);
        for (var i = 0; i < 3; i++)
        {
            tab.ManageJob((ManagerJob_Hunting)tab.MakeNewJob()!);
        }
        Expect.IsTrue(PlayerKnowledgeDatabase.IsComplete(ManagerConceptDefOf.CMR_JobSetup));
        Expect.IsTrue(PlayerKnowledgeDatabase.IsComplete(tab.Def.managerTabConceptDef));

        new MainTabWindow_Manager().NotifyTabShown(tab);

        Expect.IsFalse(ActiveLessons.Contains(tab.Def.managerTabConceptDef!));
    }

    [Test]
    public static void OpeningTheThresholdDetailsCountsAsKnowingThresholds()
    {
        using var scene = NewPlayerScene();
        var job = scene.AddHuntingJob(PawnKindDefOf.Muffalo);

        job.TriggerThreshold.DetailsWindow.PreOpen();

        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_Thresholds), 0f);
    }

    [Test]
    public static void AFinishedRoundOfManagingCountsAsKnowingHowToGetJobsManaged()
    {
        const int MaxTicks = 1000;
        using var scene = NewPlayerScene();
        var job = scene.AddJob<TestManagerJobA>();
        job.Behavior = TestManagerJob.Mode.Work;
        job.Untouch();
        var spot = scene.SpawnBuilding(
            DefDatabase<ThingDef>.GetNamed("CMR_ManagingSpot"),
            scene.Cells(1, 1, -12, 4).First()
        );
        var pawn = scene.SpawnManagingColonist(spot.InteractionCell);
        WorkGiverManageSceneTests.StartManaging(pawn, spot);
        var driver = (JobDriver_ManagingAtManagingStation)pawn.jobs.curDriver;
        var coroutines = Current.Game.GetComponent<MultiTickCoroutineManager>();

        for (
            var tick = 0;
            tick < MaxTicks && Knowledge(ManagerConceptDefOf.CMR_ManagingWork) == 0f;
            tick++
        )
        {
            Expect.AreEqual(0f, Knowledge(ManagerConceptDefOf.CMR_ManagingWork));
            driver.DriverTick();
            driver.workDone = driver.workNeeded;
            coroutines.GameComponentTick();
        }

        Expect.AreEqual(1, job.ExecuteCount);
        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_ManagingWork), 0f);
    }

    private static bool _reorderButtonsClicked;

    private static bool AnswerReorderButton(ref bool __result)
    {
        __result = _reorderButtonsClicked;
        return false;
    }

    [Test]
    public static IEnumerator OnlyReorderingJobsCountsAsKnowingPriorities()
    {
        using var scene = NewPlayerScene();
        var job = scene.AddHuntingJob(PawnKindDefOf.Muffalo);
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(Utilities), nameof(Utilities.DrawReorderButton)),
            prefix: new HarmonyMethod(typeof(ManagerLessonsSceneTests), nameof(AnswerReorderButton))
        );
        void Draw(Rect rect)
        {
            _ = job.Tab.DrawOrderButtons(rect, job, scene.Manager.JobTracker);
        }

        _reorderButtonsClicked = false;
        yield return UiSmoke.Draw(Draw, "the order buttons");
        Expect.AreEqual(0f, Knowledge(ManagerConceptDefOf.CMR_JobPriorities));

        _reorderButtonsClicked = true;
        yield return UiSmoke.Draw(Draw, "the clicked order buttons");
        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_JobPriorities), 0f);
    }

    [Test]
    public static IEnumerator TheManageButtonOffersTheJobSetupLesson()
    {
        using var scene = NewPlayerScene();
        var tab = Tab<ManagerTab_Hunting>(scene);

        yield return UiSmoke.DrawManagerTab(
            scene,
            tab,
            scene.AddHuntingJob(PawnKindDefOf.Muffalo),
            "the Hunting tab with a managed job"
        );
        Expect.IsFalse(ActiveLessons.Contains(ManagerConceptDefOf.CMR_JobSetup));
        Expect.GreaterThan(Knowledge(ManagerConceptDefOf.CMR_ManagerWindow), 0f);

        yield return UiSmoke.DrawManagerTab(
            scene,
            tab,
            tab.MakeNewJob(),
            "the Hunting tab with a new job"
        );
        Expect.IsTrue(ActiveLessons.Contains(ManagerConceptDefOf.CMR_JobSetup));
    }

    private static readonly HashSet<string> _drawnTags = [];

    private static void RecordTag(string tag) => _drawnTags.Add(tag);

    /// <summary>
    /// Every tab whose lesson highlights parts of the tab, with a job that makes it draw them.
    /// </summary>
    private static List<(ManagerTab Tab, ManagerJob? Selected)> HighlightedViews(ManagerScene scene)
    {
        var hunting = Tab<ManagerTab_Hunting>(scene);
        var forestry = Tab<ManagerTab_Forestry>(scene);
        var foraging = Tab<ManagerTab_Foraging>(scene);
        var livestock = Tab<ManagerTab_Livestock>(scene);
        var logging = (ManagerJob_Forestry)forestry.MakeNewJob()!;
        logging.Type = ManagerJob_Forestry.ForestryJobType.Logging;
        var production = scene.AddJob<ManagerJob_Production>("CM_ProductionManager");
        production.Recipe = DefDatabase<RecipeDef>.GetNamed("CookMealSimple");
        return
        [
            (Tab<ManagerTab_Overview>(scene), scene.AddHuntingJob(PawnKindDefOf.Muffalo)),
            (hunting, hunting.MakeNewJob()),
            (forestry, logging),
            (livestock, livestock.MakeNewJob(PawnKindDefOf.Muffalo)),
            (foraging, foraging.MakeNewJob()),
            (Tab<ManagerTab_Mining>(scene), scene.AddMiningJob()),
            (Tab<ManagerTab_Production>(scene), production),
            (Tab<ManagerTab_Trading>(scene), scene.AddJob<ManagerJob_Trading>("CM_TradingManager")),
            (Tab<ManagerTab_ImportExport>(scene), null),
        ];
    }

    [Test]
    public static IEnumerator EveryPartOfTheWindowALessonHighlightsIsDrawn()
    {
        using var scene = NewPlayerScene();
        _drawnTags.Clear();
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(UIHighlighter), nameof(UIHighlighter.HighlightOpportunity)),
            prefix: new HarmonyMethod(typeof(ManagerLessonsSceneTests), nameof(RecordTag))
        );

        foreach (var (tab, selected) in HighlightedViews(scene))
        {
            yield return UiSmoke.DrawManagerTab(scene, tab, selected, tab.Label);
        }

        var missing = Lessons
            .SelectMany(lesson => lesson.highlightTags)
            .Where(tag => tag.StartsWith(TagPrefix, StringComparison.Ordinal))
            .Distinct()
            .Where(tag => !_drawnTags.Contains(tag));
        Expect.AreEqual("", string.Join(", ", missing));
    }

    [Test]
    public static IEnumerator OnlyJobsWithOrderArrowsHaveThemHighlighted()
    {
        using var scene = NewPlayerScene();
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(UIHighlighter), nameof(UIHighlighter.HighlightOpportunity)),
            prefix: new HarmonyMethod(typeof(ManagerLessonsSceneTests), nameof(RecordTag))
        );
        var loneJob = scene.AddMiningJob();
        var first = scene.AddHuntingJob(PawnKindDefOf.Muffalo);
        var middle = scene.AddHuntingJob(PawnKindDefOf.Muffalo);
        var last = scene.AddHuntingJob(PawnKindDefOf.Muffalo);

        foreach (
            var (job, name, highlighted) in new (ManagerJob, string, bool)[]
            {
                (loneJob, "the only job of its kind", false),
                (first, "the first job", true),
                (middle, "the middle job", true),
                (last, "the last job", true),
            }
        )
        {
            _drawnTags.Clear();
            yield return UiSmoke.Draw(
                rect => _ = job.Tab.DrawOrderButtons(rect, job, scene.Manager.JobTracker),
                $"the order buttons of {name}"
            );
            Expect.AreEqual(
                highlighted,
                _drawnTags.Contains(ManagerHighlightTags.JobOrder),
                $"the order buttons of {name} are highlighted"
            );
        }
    }
}
