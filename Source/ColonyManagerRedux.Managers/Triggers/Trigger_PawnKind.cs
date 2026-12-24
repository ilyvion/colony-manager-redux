// Trigger_PawnKind.cs
// Copyright Karel Kroeze, 2018-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class Trigger_PawnKind : Trigger
{
    private readonly CachedValue<string> _cachedTooltip;

    public int[] CountTargets;
    public PawnKindDef? pawnKind;

    /// <summary>
    /// The text that stands in for the animal's name when <see cref="pawnKind"/> isn't loaded.
    /// </summary>
    public string ExpectedPawnKindName =>
        ExpectedPawnKindNameRaw is { } savedName
            ? LanguageData.Livestock.MissingAnimal.Named.Self(savedName)
            : LanguageData.Livestock.MissingAnimal.Self;

    /// <summary>
    /// The def name <see cref="pawnKind"/> was saved with, or null if there was none.
    /// </summary>
    public string? ExpectedPawnKindNameRaw { get; private set; }

#pragma warning disable CS8618 // Set by using class
    public Trigger_PawnKind(ManagerJob job)
        : base(job)
#pragma warning restore CS8618
    {
        CountTargets = [.. Utilities_Livestock.AgeSexArray.Select(_ => 5)];

        _cachedTooltip = new CachedValue<string>(GetTooltip);
    }

    public int[] Counts =>
        ComputeRemainingCounts(
            [
                .. Utilities_Livestock.AgeSexArray.Select(ageSex =>
                    pawnKind?.GetTame(Job.Manager, ageSex, includeGuests: false).Count() ?? 0
                ),
            ],
            [
                .. Utilities_Livestock.AgeSexArray.Select(
                    Job.CullingStrategyAction.GetAlreadyCulledForAgeSex
                ),
            ]
        );

    internal static int[] ComputeRemainingCounts(
        IReadOnlyList<int> tameCounts,
        IReadOnlyList<int> alreadyCulled
    ) => [.. tameCounts.Zip(alreadyCulled, (tame, culled) => tame - culled)];

    public int GetCountFor(AgeAndSex ageAndSex, bool cached = true) =>
        (pawnKind?.GetTame(Job.Manager, ageAndSex, cached, false).Count() ?? 0)
        - Job.CullingStrategyAction.GetAlreadyCulledForAgeSex(ageAndSex);

    public int GetTargetFor(AgeAndSex ageAndSex) => CountTargets[(int)ageAndSex];

    private static Texture2D GetProgressBarTextureFor(AgeAndSex ageAndSex) =>
        ageAndSex switch
        {
            AgeAndSex.AdultFemale => Resources.AdultFemaleTexture,
            AgeAndSex.AdultMale => Resources.AdultMaleTexture,
            AgeAndSex.JuvenileFemale => Resources.JuvenileFemaleTexture,
            AgeAndSex.JuvenileMale => Resources.JuvenileMaleTexture,
            _ => throw new ArgumentOutOfRangeException(
                nameof(ageAndSex),
                ageAndSex,
                $"Unknown AgeAndSex value '{ageAndSex}'"
            ),
        };

    public new ManagerJob_Livestock Job
    {
        get => (ManagerJob_Livestock)base.Job;
        set => base.Job = value;
    }

    // A livestock job has upkeep to do on every run (area restrictions, follow settings, masters,
    // taming past targets) even when every count target is met, so it never runs out of work.
    public override bool State => pawnKind != null;

    public override string StatusTooltip => _cachedTooltip.Value;

    public override void DrawVerticalProgressBars(Rect progressRect, bool active)
    {
        progressRect.xMin += progressRect.width - 10;
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            var c = GetCountFor(ageAndSex);
            var t = GetTargetFor(ageAndSex);
            DrawVerticalProgressBar(
                progressRect,
                c,
                t,
                Job.CullingStrategyAction.CullingRemovesAnimals
                    ? LanguageData.Livestock.ListEntryAgeAndSexCount.Self(
                        c,
                        t,
                        ageAndSex.GetLabel(true)
                    )
                    : LanguageData.Livestock.ListEntryAgeAndSexCount.WithCulling(
                        c,
                        t,
                        ageAndSex.GetLabel(true),
                        Job.CullingStrategyAction.GetAlreadyCulledForAgeSex(ageAndSex)
                    ),
                active,
                GetProgressBarTextureFor(ageAndSex)
            );

            progressRect.x -= Constants.Margin + 10;
        }
    }

    public const float PawnKindProgressBarHeight = 10f;

    public override void DrawHorizontalProgressBars(Rect progressRect, bool active)
    {
        //var eachHeight = progressRect.height / Utilities_Livestock.AgeSexArray.Length;
        var eachRect = new Rect(progressRect) { height = PawnKindProgressBarHeight };
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            var c = GetCountFor(ageAndSex);
            var t = GetTargetFor(ageAndSex);
            DrawHorizontalProgressBar(
                eachRect,
                c,
                t,
                Job.CullingStrategyAction.CullingRemovesAnimals
                    ? LanguageData.Livestock.ListEntryAgeAndSexCount.Self(
                        c,
                        t,
                        ageAndSex.GetLabel(true)
                    )
                    : LanguageData.Livestock.ListEntryAgeAndSexCount.WithCulling(
                        c,
                        t,
                        ageAndSex.GetLabel(true),
                        Job.CullingStrategyAction.GetAlreadyCulledForAgeSex(ageAndSex)
                    ),
                active,
                GetProgressBarTextureFor(ageAndSex)
            );

            eachRect.y += PawnKindProgressBarHeight + (Constants.Margin / 2);
        }
    }

    public override void DrawTriggerConfig(
        ref Vector2 cur,
        float width,
        float entryHeight,
        string? label = null,
        string? tooltip = null,
        List<Designation>? targets = null,
        Action? onOpenFilterDetails = null,
        Func<Designation, string>? designationLabelGetter = null
    ) { }

    public override void ExposeData()
    {
        base.ExposeData();
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            Scribe_Values.Look(
                ref CountTargets[(int)ageAndSex],
                $"{ageAndSex.ToString().UncapitalizeFirst()}TargetCount"
            );
        }
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            var subNode = Scribe.loader.curXmlParent["pawnKind"];
            if (subNode != null && subNode.InnerText != null && subNode.InnerText != "null")
            {
                ExpectedPawnKindNameRaw = BackCompatibility.BackCompatibleDefName(
                    typeof(PawnKindDef),
                    subNode.InnerText,
                    forDefInjections: false,
                    subNode
                );
            }
        }

        if (
            Scribe.mode == LoadSaveMode.Saving
            && pawnKind == null
            && ExpectedPawnKindNameRaw is { } missingName
        )
        {
            // Saved the way the def would be, so the job gets its pawn kind back once that is
            // loaded again.
            Scribe_Values.Look(ref missingName, "pawnKind");
            return;
        }
        _ = ScribeMissingUtility.LookDefOrMissingName(ref pawnKind, "pawnKind");
    }

    private string GetTooltip()
    {
        if (pawnKind == null)
        {
            return ExpectedPawnKindNameRaw is { } savedName
                ? LanguageData.Livestock.MissingAnimal.Named.Tip(savedName)
                : LanguageData.Livestock.MissingAnimal.Tip;
        }
        var counts = Counts;
        TaggedString Entry(AgeAndSex ageAndSex)
        {
            var i = (int)ageAndSex;
            return Job.CullingStrategyAction.CullingRemovesAnimals
                ? LanguageData.Livestock.ListEntryAgeAndSexCount.Self(
                    counts[i],
                    CountTargets[i],
                    ageAndSex.GetLabel(true)
                )
                : LanguageData.Livestock.ListEntryAgeAndSexCount.WithCulling(
                    counts[i],
                    CountTargets[i],
                    ageAndSex.GetLabel(true),
                    Job.CullingStrategyAction.GetAlreadyCulledForAgeSex(ageAndSex)
                );
        }

        var adultFemale = Entry(AgeAndSex.AdultFemale);
        var adultMale = Entry(AgeAndSex.AdultMale);
        var juvenileFemale = Entry(AgeAndSex.JuvenileFemale);
        var juvenileMale = Entry(AgeAndSex.JuvenileMale);
        var wild = LanguageData.Livestock.WildCount(pawnKind.GetWild(Job.Manager).Count());
        return LanguageData
            .Livestock.ListEntryTooltip(
                pawnKind,
                adultFemale,
                adultMale,
                juvenileFemale,
                juvenileMale,
                wild
            )
            .Resolve()
            .CapitalizeFirst();
    }
}
