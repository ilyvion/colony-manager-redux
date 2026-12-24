// ManagerTabLivestockTranslationSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ColonyManagerRedux.Managers;
using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The Livestock tab's texts are in the player's language.
/// </summary>
[TestFixture(TestType.Playing)]
internal sealed class ManagerTabLivestockTranslationSceneTests
{
    private static readonly List<string> _labels = [];
    private static bool _drawing;

    private static void RecordLabel(string label)
    {
        if (_drawing)
        {
            _labels.Add(label);
        }
    }

    // draws with vanilla's names for the sexes of animals replaced, and checks the drawn labels
    private static IEnumerator ExpectTranslatedSexHeaders(Action<Rect> draw, string what)
    {
        using var female = new ReplacedTranslation("FemaleAnimal", "replaced female");
        using var male = new ReplacedTranslation("MaleAnimal", "replaced male");
        using var hook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.Label),
                [typeof(Rect), typeof(string)]
            ),
            prefix: new HarmonyMethod(
                typeof(ManagerTabLivestockTranslationSceneTests),
                nameof(RecordLabel)
            )
        );
        _labels.Clear();

        yield return UiSmoke.Draw(
            rect =>
            {
                _drawing = true;
                try
                {
                    draw(rect);
                }
                finally
                {
                    _drawing = false;
                }
            },
            what
        );

        var drawn = string.Join(" | ", _labels.Distinct());
        Expect.IsTrue(_labels.Contains("Replaced female"), $"{what} drew: {drawn}");
        Expect.IsTrue(_labels.Contains("Replaced male"), $"{what} drew: {drawn}");
    }

    [Test]
    public static IEnumerator CountTableHeadersAreTranslated()
    {
        using var scene = new ManagerScene();

        yield return ExpectTranslatedSexHeaders(
            rect =>
                ManagerTab_Livestock.DrawAgeSexCountGrid(rect.position, rect.width, (_, _) => { }),
            "the count table"
        );
    }

    [Test]
    public static IEnumerator AreaTableHeadersAreTranslated()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        // Roaming animals can't be restricted to an area, so they have no area table.
        job.TriggerPawnKind.pawnKind = DefDatabase<PawnKindDef>.GetNamed("Husky");
        job.RestrictToArea = true;
        var tab = (ManagerTab_Livestock)job.Tab;

        yield return ExpectTranslatedSexHeaders(
            rect => tab.DrawAreaRestrictionsSection(job, rect.position, rect.width),
            "the area table"
        );
    }

    [Test]
    public static void SpecificTrainerThatIsMissingIsLabelledNone()
    {
        using var scene = new ManagerScene();
        var job = scene.AddJob<ManagerJob_Livestock>("CM_LivestockManager");
        job.Trainers = MasterMode.Specific;
        job.Trainer = null;
        using var none = new ReplacedTranslation(LanguageData.Keys.Common.None, "Replaced none");

        Expect.AreEqual("Replaced none", ManagerTab_Livestock.GetTrainerLabel(job));
    }
}
