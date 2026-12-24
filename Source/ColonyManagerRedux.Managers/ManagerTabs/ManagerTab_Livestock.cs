// ManagerTab_Livestock.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Utilities;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed partial class ManagerTab_Livestock(Manager manager)
    : ManagerTab<ManagerJob_Livestock>(manager)
{
    internal const int EntriesPerRow = 3;
    private readonly List<PawnKindDef> _availablePawnKinds = [];

    private readonly VenerationCoverageCache _venerationCoverage =
        VenerationCoverageCache.ForFreeColonistsOf(manager.map);

    private string[] _newCounts = ["", "", "", ""];
    private string[] _newMinimumCounts = ["", "", "", ""];
    private string _trainingLimitBuffer = "";

    private readonly ScrollViewStatus _availableScrollViewStatus = new();
    private PawnKindDef? _selectedAvailable;

    protected override bool CreateNewSelectedJobOnMake => false;

    public override void PostOpen()
    {
        animalsTameTable?.SetDirty();
        animalsWildTable?.SetDirty();
    }

    protected override void PostSelect()
    {
        if (Selected != null)
        {
            Tabs.ShowJobList();
        }
        _selectedAvailable = null;
        if (Selected != null)
        {
            _newCounts =
            [
                .. SelectedJob!.TriggerPawnKind.CountTargets.Select(v =>
                    v.ToString(CultureInfo.InvariantCulture)
                ),
            ];
            _newMinimumCounts =
            [
                .. SelectedJob!.MinimumCounts.Select(v => v.ToString(CultureInfo.InvariantCulture)),
            ];
        }
        animalsTameTable?.SetDirty();
        animalsWildTable?.SetDirty();
    }

    protected override void Notify_PawnsChanged()
    {
        if (Selected != null)
        {
            animalsTameTable?.SetDirty();
            animalsWildTable?.SetDirty();
        }
    }

    protected override bool ShouldHaveNewJobButton => false;

    // A map has only one livestock job per animal kind.
    protected override bool AllowJobCopy => false;

    public override (string label, Vector2 labelSize) GetFullLabel(
        ManagerJob job,
        float labelWidth,
        string? subLabel = null,
        bool drawSubLabel = true
    ) => base.GetFullLabel(job, labelWidth, subLabel, false);

    public override string GetMainLabel(ManagerJob job) => ((ManagerJob_Livestock)job).FullLabel;

    public override string GetSubLabel(ManagerJob job) =>
        ((ManagerJob_Livestock)job).TriggerPawnKind.StatusTooltip;

    public static int DrawTrainingSelector(ManagerJob_Livestock job, Rect rect, int rowCount)
    {
        var cellCount = Math.Min(EntriesPerRow, job.Training.Count);
        var cellWidth = (rect.width - (Margin * (cellCount - 1))) / cellCount;
        var keys = TrainingTracker.TrainableDefs;

        var shownJobs = 0;
        if (job.TriggerPawnKind.pawnKind != null)
        {
            GUI.BeginGroup(rect);
            for (var i = 0; i < job.Training.Count; i++)
            {
                var cell = new Rect(
                    shownJobs % cellCount * (cellWidth + Margin),
                    shownJobs / cellCount * ListEntryHeight,
                    cellWidth,
                    rect.height / rowCount
                );
                var report = CanBeTrained(job.TriggerPawnKind.pawnKind, keys[i], out var visible);
                if (visible && report.Accepted)
                {
                    var checkOn = job.Training[keys[i]];
                    DrawToggle(
                        cell,
                        keys[i].LabelCap,
                        keys[i].description,
                        ref checkOn,
                        size: SmallIconSize,
                        wrap: false
                    );
                    job.Training[keys[i]] = checkOn;
                    shownJobs++;
                }
                else if (visible)
                {
                    IlyvionWidgets.Label(
                        cell,
                        keys[i].LabelCap,
                        report.Reason,
                        TextAnchor.MiddleLeft,
                        color: Color.grey,
                        leftMargin: Margin
                    );
                    shownJobs++;
                }
            }

            GUI.EndGroup();
        }

        return shownJobs;
    }

    public static string GetMasterLabel(ManagerJob_Livestock job)
    {
        if (job.TriggerPawnKind.pawnKind == null)
        {
            return job.TriggerPawnKind.ExpectedPawnKindName.CapitalizeFirst();
        }

        var report = CanBeTrained(
            job.TriggerPawnKind.pawnKind,
            TrainableDefOf.Obedience,
            out var _
        );
#pragma warning disable IDE0072
        return !report.Accepted
            ? (string)LanguageData.Livestock.MasterUnavailable
            : job.Masters switch
            {
                MasterMode.Specific => job.Master?.LabelShort ?? LanguageData.Common.None,
                _ => (string)LanguageData.Livestock.MasterMode(job.Masters),
            };
#pragma warning restore IDE0072
    }

    public static string GetTrainerLabel(ManagerJob_Livestock job) =>
#pragma warning disable IDE0072
        job.Trainers switch
        {
            MasterMode.Specific => job.Trainer?.LabelShort ?? LanguageData.Common.None,
            _ => (string)LanguageData.Livestock.MasterMode(job.Trainers),
        };
#pragma warning restore IDE0072

    public override void PreOpen() => Refresh();

    internal const string LivestockOptions = "Livestock.Options";

    protected override bool DoMainContentWhenNothingSelected => true;

    protected override void DoMainContent(Rect rect)
    {
        // background
        Widgets.DrawMenuSection(rect);

        // cop out if nothing is selected.
        if (SelectedJob == null)
        {
            IlyvionWidgets.Label(
                rect,
                LanguageData.Livestock.NoPawnKindSelected,
                TextAnchor.MiddleCenter,
                color: Color.gray
            );
            return;
        }

        // rects
        var optionsColumnRect = new Rect(
            rect.xMin,
            rect.yMin,
            rect.width * 4 / 7f,
            rect.height - Margin - ButtonSize.y
        );
        var animalsColumnRect = new Rect(
            optionsColumnRect.xMax,
            rect.yMin,
            (rect.width * 3 / 7f) - 1,
            rect.height - Margin - ButtonSize.y
        );
        var buttonRect = new Rect(
            rect.xMax - ButtonSize.x,
            rect.yMax - ButtonSize.y,
            ButtonSize.x - Margin,
            ButtonSize.y - Margin
        );

        Widgets_Section.BeginSectionColumn(
            optionsColumnRect,
            LivestockOptions,
            out var position,
            out var width
        );

        DrawSection(
            LivestockOptions,
            "TargetCounts",
            ref position,
            width,
            DrawTargetCountsSection,
            LanguageData.Livestock.TargetCountsHeader
        );
        DrawSection(
            LivestockOptions,
            "Taming",
            ref position,
            width,
            DrawTamingSection,
            LanguageData.Livestock.TamingHeader
        );
        DrawSection(
            LivestockOptions,
            "Culling",
            ref position,
            width,
            DrawCullingSection,
            LanguageData.Livestock.CullingHeader
        );
        DrawSection(
            LivestockOptions,
            "MeatTarget",
            ref position,
            width,
            DrawMeatTargetSection,
            LanguageData.Livestock.MeatTargetHeader
        );
        DrawSection(
            LivestockOptions,
            "CullingExceptions",
            ref position,
            width,
            DrawCullingExceptionsSection,
            LanguageData.Livestock.CullingExceptionsHeader
        );
        DrawSection(
            LivestockOptions,
            "Training",
            ref position,
            width,
            DrawTrainingSection,
            LanguageData.Livestock.TrainingHeader
        );
        DrawSection(
            LivestockOptions,
            "AreaRestrictions",
            ref position,
            width,
            DrawAreaRestrictionsSection,
            LanguageData.Livestock.AreaRestrictionsHeader
        );
        DrawSection(
            LivestockOptions,
            "Follow",
            ref position,
            width,
            DrawFollowSection,
            LanguageData.Livestock.FollowHeader
        );

        position.y -= Margin;

        Widgets_Section.EndSectionColumn(LivestockOptions, position);

        DrawAnimalTables(animalsColumnRect);

        DrawManageDeleteButton(buttonRect);
    }

    protected override void PostManageJob(ManagerJob_Livestock job) => Tabs.ShowJobList();

    protected override void PostDeleteSelectedJob()
    {
        Selected = null;
        Tabs.ShowAvailable();
    }

    private void DoCountField(ManagerJob_Livestock job, Rect rect, AgeAndSex ageSex) =>
        DoCountField(
            job.TriggerPawnKind.CountTargets,
            _newCounts,
            rect,
            ageSex,
            $"{job.GetUniqueLoadID()}_Count"
        );

    internal static void DoCountField(
        int[] counts,
        string[] buffers,
        Rect rect,
        AgeAndSex ageSex,
        string controlNamePrefix
    )
    {
        var ageSexIndex = (int)ageSex;

        if (int.TryParse(buffers[ageSexIndex], out var value))
        {
            counts[ageSexIndex] = value;
        }
        else
        {
            GUI.color = Color.red;
        }

        buffers[ageSexIndex] = Widgets_TextField.TextField(
            rect.ContractedBy(1f),
            buffers[ageSexIndex],
            $"{controlNamePrefix}_{ageSexIndex}"
        );
        GUI.color = Color.white;
    }

    private AvailableAndJobListTabs Tabs => field ??= new(DrawAvailableJobList, base.DoJobList);

    /// <summary>Shows the job list, in place of the available animals.</summary>
    internal void ShowJobList() => Tabs.ShowJobList();

    protected override void DoJobList(Rect rect) => Tabs.Draw(rect);

    internal float DrawAreaRestrictionsSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;

        // skip for animals that can't be restricted
        if (job.AnimalsCannotBeRestricted && job.TriggerPawnKind.pawnKind is { } pawnKind)
        {
            var unavailableLabelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            unavailableLabelRect.xMin += Margin;
            IlyvionWidgets.Label(
                unavailableLabelRect,
                LanguageData.Livestock.DisabledBecauseRoamingAnimal(
                    pawnKind.GetLabelPlural().CapitalizeFirst()
                ),
                LanguageData.Livestock.DisabledBecauseRoamingAnimalTip(
                    pawnKind.GetLabelPlural().CapitalizeFirst()
                ),
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
            return ListEntryHeight;
        }

        // restrict to area
        var restrictAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);

        DrawToggle(
            restrictAreaRect,
            LanguageData.Livestock.RestrictToArea.Self,
            LanguageData.Livestock.RestrictToArea.Tip,
            ref job.RestrictToArea
        );
        pos.y += ListEntryHeight;

        if (job.RestrictToArea)
        {
            // area selectors table
            var fifth = width / 5;
            float[] widths = [fifth, fifth * 2, fifth * 2];
            float[] heights = [ListEntryHeight * 2 / 3, ListEntryHeight, ListEntryHeight];

            var areaRects = BuildGridRects(pos, widths, heights, Margin);

            // headers
            IlyvionWidgets.Label(
                areaRects[0, 1],
                Gender.Female.GetLabel(animal: true).CapitalizeFirst(),
                TextAnchor.LowerCenter,
                GameFont.Tiny
            );
            IlyvionWidgets.Label(
                areaRects[0, 2],
                Gender.Male.GetLabel(animal: true).CapitalizeFirst(),
                TextAnchor.LowerCenter,
                GameFont.Tiny
            );
            IlyvionWidgets.Label(
                areaRects[1, 0],
                LanguageData.Livestock.Adult,
                TextAnchor.MiddleRight,
                GameFont.Tiny
            );

            // do the selectors
            job.RestrictArea[0] = AreaAllowedGUI.DoAllowedAreaSelectors(
                ref areaRects[1, 1],
                job.RestrictArea[0],
                AreaPurpose.Animals,
                2,
                Manager,
                0
            );
            job.RestrictArea[1] = AreaAllowedGUI.DoAllowedAreaSelectors(
                ref areaRects[1, 2],
                job.RestrictArea[1],
                AreaPurpose.Animals,
                2,
                Manager,
                0
            );

            // update the juvenile rects
            areaRects[2, 0].y = areaRects[1, 1].yMax + Margin;
            areaRects[2, 1].y = areaRects[1, 1].yMax + Margin;
            areaRects[2, 2].y = areaRects[1, 1].yMax + Margin;

            IlyvionWidgets.Label(
                areaRects[2, 0],
                LanguageData.Livestock.Juvenile,
                TextAnchor.MiddleRight,
                GameFont.Tiny
            );

            job.RestrictArea[2] = AreaAllowedGUI.DoAllowedAreaSelectors(
                ref areaRects[2, 1],
                job.RestrictArea[2],
                AreaPurpose.Animals,
                2,
                Manager,
                0
            );
            job.RestrictArea[3] = AreaAllowedGUI.DoAllowedAreaSelectors(
                ref areaRects[2, 2],
                job.RestrictArea[3],
                AreaPurpose.Animals,
                2,
                Manager,
                0
            );

            IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
            {
                Widgets.DrawRectFast(areaRects[0, 0], ColorLibrary.Red.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[1, 0], ColorLibrary.Green.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[2, 0], ColorLibrary.Blue.ToTransparent(.5f));

                Widgets.DrawRectFast(areaRects[0, 1], ColorLibrary.Cyan.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[1, 1], ColorLibrary.Yellow.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[2, 1], ColorLibrary.Magenta.ToTransparent(.5f));

                Widgets.DrawRectFast(areaRects[0, 2], ColorLibrary.Orange.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[1, 2], ColorLibrary.Purple.ToTransparent(.5f));
                Widgets.DrawRectFast(areaRects[2, 2], ColorLibrary.Pink.ToTransparent(.5f));
            });

            Text.Anchor = TextAnchor.UpperLeft; // DoAllowedAreaMode leaves the anchor in an incorrect state.
            pos.y = areaRects[2, 2].yMax;
        }

        var sendToSlaughterAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        if (job.CullExcess)
        {
            DrawToggle(
                sendToSlaughterAreaRect,
                LanguageData.Livestock.SendToCullingArea.Self,
                LanguageData.Livestock.SendToCullingArea.Tip,
                ref job.SendToCullingArea
            );

            if (job.SendToCullingArea)
            {
                var slaughterAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref slaughterAreaRect,
                    ref job.CullingArea,
                    AreaPurpose.Animals,
                    5,
                    Manager
                );
                pos.y += slaughterAreaRect.height;
            }
        }
        else
        {
            sendToSlaughterAreaRect.xMin += Margin;
            IlyvionWidgets.Label(
                sendToSlaughterAreaRect,
                LanguageData.Livestock.SendToCullingArea.Self,
                LanguageData.Livestock.DisabledBecauseCullExcessDisabled,
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
        }

        if (job.TriggerPawnKind.pawnKind?.Milkable() ?? false)
        {
            var sendToMilkingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            pos.y += ListEntryHeight;
            DrawToggle(
                sendToMilkingAreaRect,
                LanguageData.Livestock.SendToMilkingArea.Self,
                LanguageData.Livestock.SendToMilkingArea.Tip,
                ref job.SendToMilkingArea
            );

            if (job.SendToMilkingArea)
            {
                var milkingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref milkingAreaRect,
                    ref job.MilkArea,
                    AreaPurpose.Animals,
                    5,
                    Manager
                );
                pos.y += milkingAreaRect.height;
            }
        }

        if (job.TriggerPawnKind.pawnKind?.Shearable() ?? false)
        {
            var sendToShearingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            pos.y += ListEntryHeight;
            DrawToggle(
                sendToShearingAreaRect,
                LanguageData.Livestock.SendToShearingArea.Self,
                LanguageData.Livestock.SendToShearingArea.Tip,
                ref job.SendToShearingArea
            );

            if (job.SendToShearingArea)
            {
                var shearingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref shearingAreaRect,
                    ref job.ShearArea,
                    AreaPurpose.Animals,
                    5,
                    Manager
                );
                pos.y += shearingAreaRect.height;
            }
        }

        var sendToTrainingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        pos.y += ListEntryHeight;
        if (job.Training.AnyEnabled)
        {
            DrawToggle(
                sendToTrainingAreaRect,
                LanguageData.Livestock.SendToTrainingArea.Self,
                LanguageData.Livestock.SendToTrainingArea.Tip,
                ref job.SendToTrainingArea
            );

            if (job.SendToTrainingArea)
            {
                var trainingAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref trainingAreaRect,
                    ref job.TrainingArea,
                    AreaPurpose.Animals,
                    5,
                    Manager
                );
                pos.y += trainingAreaRect.height;
            }

            var sendToTrainedAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            pos.y += ListEntryHeight;
            DrawToggle(
                sendToTrainedAreaRect,
                LanguageData.Livestock.SendToTrainedArea.Self,
                LanguageData.Livestock.SendToTrainedArea.Tip,
                ref job.SendToTrainedArea
            );
            if (job.SendToTrainedArea)
            {
                var trainedAreaRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
                AreaAllowedGUI.DoAllowedAreaSelectors(
                    ref trainedAreaRect,
                    ref job.TrainedArea,
                    AreaPurpose.Animals,
                    5,
                    Manager
                );
                pos.y += trainedAreaRect.height;
            }
        }
        else
        {
            sendToTrainingAreaRect.xMin += Margin;
            IlyvionWidgets.Label(
                sendToTrainingAreaRect,
                LanguageData.Livestock.SendToTrainingArea.Self,
                LanguageData.Livestock.DisabledBecauseNoTrainingSet,
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
            pos.y += ListEntryHeight;
            sendToTrainingAreaRect.y += ListEntryHeight;
            IlyvionWidgets.Label(
                sendToTrainingAreaRect,
                LanguageData.Livestock.SendToTrainedArea.Self,
                LanguageData.Livestock.DisabledBecauseNoTrainingSet,
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
        }

        return pos.y - start.y;
    }

    private void DrawAvailableJobList(Rect rect)
    {
        Widgets.DrawMenuSection(rect);

        using var scrollView = GUIScope.ScrollView(rect, _availableScrollViewStatus);
        scrollView.Height = _availablePawnKinds.Count * LargeListEntryHeight;
        var viewRect = scrollView.ViewRect;

        for (var i = 0; i < _availablePawnKinds.Count; i++)
        {
            var animalDef = _availablePawnKinds[i];

            // set up rect
            var row = new Rect(0f, LargeListEntryHeight * i, viewRect.width, LargeListEntryHeight);

            if (scrollView.CanCull(row.height, row.y))
            {
                continue;
            }

            // highlights
            Widgets.DrawHighlightIfMouseover(row);
            if (i % 2 == 0)
            {
                Widgets.DrawAltRect(row);
            }

            if (animalDef == _selectedAvailable)
            {
                Widgets.DrawHighlightSelected(row);
            }

            var upperIconRect = new Rect(row)
            {
                x = viewRect.width - Margin - SmallIconSize,
                width = SmallIconSize,
                height = SmallIconSize,
            };
            upperIconRect.y += Margin;

            // draw meat yield icon
            if (animalDef.RaceProps.hasMeat && CheckAndReportIfInvalidMeatDef(animalDef))
            {
                var estimatedMeatCount = animalDef.EstimatedMeatCount();
                Widgets.DefIcon(upperIconRect, animalDef.RaceProps.meatDef);
                TooltipHandler.TipRegion(
                    upperIconRect,
                    LanguageData.Livestock.Yields(
                        animalDef.RaceProps.meatDef.LabelCap,
                        estimatedMeatCount
                    )
                );

                upperIconRect.x -= Margin + SmallIconSize;
            }

            // draw leather yield icon
            if (animalDef.RaceProps.leatherDef != null)
            {
                var estimatedLeatherCount = animalDef.EstimatedLeatherCount();
                Widgets.DefIcon(upperIconRect, animalDef.RaceProps.leatherDef);
                TooltipHandler.TipRegion(
                    upperIconRect,
                    LanguageData.Livestock.Yields(
                        animalDef.RaceProps.leatherDef.LabelCap,
                        estimatedLeatherCount
                    )
                );

                upperIconRect.x -= Margin + SmallIconSize;
            }

            // draw milk yield icon
            var milkableProperties = animalDef.race.GetCompProperties<CompProperties_Milkable>();
            if (milkableProperties != null)
            {
                Widgets.DefIcon(upperIconRect, milkableProperties.milkDef);
                TooltipHandler.TipRegion(
                    upperIconRect,
                    LanguageData.Livestock.YieldsInterval(
                        milkableProperties.milkDef.LabelCap,
                        milkableProperties.milkAmount,
                        milkableProperties.milkIntervalDays
                    )
                );

                upperIconRect.x -= Margin + SmallIconSize;
            }

            // draw milk yield icon
            var shearableProperties = animalDef.race.GetCompProperties<CompProperties_Shearable>();
            if (shearableProperties != null)
            {
                Widgets.DefIcon(upperIconRect, shearableProperties.woolDef);
                TooltipHandler.TipRegion(
                    upperIconRect,
                    LanguageData.Livestock.YieldsInterval(
                        shearableProperties.woolDef.LabelCap,
                        shearableProperties.woolAmount,
                        shearableProperties.shearIntervalDays
                    )
                );

                upperIconRect.x -= Margin + SmallIconSize;
            }

            var lowerIconRect = new Rect(row)
            {
                x = viewRect.width - Margin - SmallIconSize,
                width = SmallIconSize,
                height = SmallIconSize,
            };
            lowerIconRect.y += row.height - SmallIconSize - Margin;

            // draw trainability icon
            if (animalDef.RaceProps.trainability == TrainabilityDefOf.Advanced)
            {
                GUI.DrawTexture(lowerIconRect, Resources.TrainableAdvancedIcon);
            }
            else if (animalDef.RaceProps.trainability == TrainabilityDefOf.Intermediate)
            {
                GUI.DrawTexture(lowerIconRect, Resources.TrainableIntermediateIcon);
            }
            else if (animalDef.RaceProps.trainability == TrainabilityDefOf.None)
            {
                GUI.DrawTexture(lowerIconRect, Resources.TrainableNoneIcon);
            }
            else
            {
                GUI.DrawTexture(lowerIconRect, Resources.UnkownIcon);
            }
            TooltipHandler.TipRegion(
                lowerIconRect,
                "Trainability".Translate() + ": " + animalDef.RaceProps.trainability.LabelCap
            );

            // if it nuzzles, draw nuzzle icon
            if (animalDef.RaceProps.nuzzleMtbHours > 0f)
            {
                lowerIconRect.x -= Margin + SmallIconSize;

                var nuzzleInterval = Mathf
                    .RoundToInt(animalDef.RaceProps.nuzzleMtbHours * 2500f)
                    .ToStringTicksToPeriod();

                GUI.DrawTexture(lowerIconRect, Resources.Nuzzle);
                TooltipHandler.TipRegion(
                    lowerIconRect,
                    "NuzzleInterval".Translate() + ": " + nuzzleInterval
                );
            }

            // if it's aggressive, draw warning icon
            if (animalDef.RaceProps.manhunterOnTameFailChance >= 0.1)
            {
                lowerIconRect.x -= Margin + SmallIconSize;

                var color = GUI.color;
                GUI.color =
                    animalDef.RaceProps.manhunterOnTameFailChance > 0.25
                        ? Color.red
                        : Resources.Orange;

                GUI.DrawTexture(lowerIconRect, Resources.ClawIcon);
                GUI.color = color;
                TooltipHandler.TipRegion(
                    lowerIconRect,
                    I18n.Aggressiveness(animalDef.RaceProps.manhunterOnTameFailChance)
                );
            }

            if (ModsConfig.IdeologyActive)
            {
                _venerationCoverage.GetCoverage(
                    animalDef.race,
                    out var atLeastOneVenerated,
                    out var allVenerated
                );

                if (atLeastOneVenerated)
                {
                    lowerIconRect.x -= Margin + SmallIconSize;

                    var color = GUI.color;
                    GUI.color = allVenerated ? Color.red : Resources.Orange;

                    GUI.DrawTexture(lowerIconRect, Resources.Venerated);
                    GUI.color = color;

                    TooltipHandler.TipRegion(
                        lowerIconRect,
                        LanguageData.Livestock.VeneratedAnimal.Tip(
                            allVenerated ? LanguageData.Misc.All : LanguageData.Misc.Some
                        )
                    );
                }
            }

            var labelRect = row;

            if (ColonyManagerReduxMod.Settings.ShowInfoCardButtonsWherePossible)
            {
                // Info card button
                var infoRect = new Rect(
                    row.xMin + Margin,
                    row.yMin + ((row.height - SmallIconSize) / 2) - 2,
                    SmallIconSize,
                    SmallIconSize
                );
                _ = Widgets.InfoCardButton(infoRect, animalDef.race);

                labelRect.xMin += SmallIconSize;
            }

            Widgets.DefIcon(
                new Rect(
                    labelRect.xMin + Margin,
                    row.yMin,
                    LargeListEntryHeight,
                    LargeListEntryHeight
                ),
                animalDef
            );
            labelRect.xMin += Margin + LargeListEntryHeight;

            // draw label, keeping it clear of the icons on the right
            var textRect = labelRect;
            textRect.xMax = Math.Min(upperIconRect.x, lowerIconRect.x) + SmallIconSize;
            var textWidth = textRect.width - (Margin * 2);

            var nameLine = animalDef.LabelCap.Resolve();
            string countLine =
                LanguageData.Livestock.TameCount(animalDef.GetTame(Manager, false).Count())
                + ", "
                + LanguageData.Livestock.WildCount(animalDef.GetWild(Manager).Count())
                + ".";

            var fullLabel = nameLine + "\n" + countLine;
            var truncated = false;
            using (GUIScope.Font(GameFont.Small))
            {
                if (!nameLine.Fits(textWidth, out _))
                {
                    nameLine = TruncateCached(nameLine, textWidth);
                    truncated = true;
                }
                if (!countLine.Fits(textWidth, out _))
                {
                    countLine = TruncateCached(countLine, textWidth);
                    truncated = true;
                }
            }

            IlyvionWidgets.Label(
                textRect,
                nameLine + "\n" + countLine.Italic(),
                truncated ? fullLabel : null,
                TextAnchor.MiddleLeft,
                leftMargin: Margin * 2
            );

            // button
            if (Widgets.ButtonInvisible(labelRect))
            {
                _selectedAvailable = animalDef;
                Selected = MakeNewJob(animalDef);
            }
        }

        static bool CheckAndReportIfInvalidMeatDef(PawnKindDef def)
        {
            if (def.RaceProps.meatDef != null)
            {
                return true;
            }

            ColonyManagerReduxMod.Instance.LogWarning(
                $"The race of {def} (from {def.modContentPack.Name}) claims to have "
                    + "meat, but its meatDef is null. This race is probably missing "
                    + "having the property `hasMeat` set to `false`."
            );
            return false;
        }
    }

    /// <summary>
    /// The rows needed for <paramref name="strategyCount"/> strategies, the first of which has a
    /// row of its own.
    /// </summary>
    internal static int CullingStrategyRows(int strategyCount) =>
        1 + Mathf.CeilToInt((strategyCount - 1) / (float)EntriesPerRow);

    private float DrawCullingSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;

        var cullingStrategies = Enum.GetValues<LivestockCullingStrategy>();

        var cellWidth = width / EntriesPerRow;

        for (var i = 0; i < cullingStrategies.Length; i++)
        {
            var skipCells = i == 0 ? 0 : 2;
            var cellRect = new Rect(
                pos.x + ((i + skipCells) % EntriesPerRow * (cellWidth + Margin)),
                pos.y + ((i + skipCells) / EntriesPerRow * ListEntryHeight),
                cellWidth,
                ListEntryHeight
            );
            var cullingStrategy = cullingStrategies[i];
            DrawToggle(
                cellRect,
                LanguageData.Livestock.CullingStrategy.Self(cullingStrategy),
                LanguageData.Livestock.CullingStrategy.Tip(cullingStrategy),
                job.CullingStrategy == cullingStrategy,
                () =>
                {
                    job.CullingStrategy = cullingStrategy;
                    animalsTameTable?.SetDirty();
                },
                () => { }
            );
        }
        pos.y += ListEntryHeight * CullingStrategyRows(cullingStrategies.Length);

        if (job.CurrentTradeCullingBlocker is { } blocker)
        {
            var noteRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            noteRect.xMin += Margin;
            IlyvionWidgets.Label(
                noteRect,
                LanguageData.Livestock.TradeCullingBlocker.Self(blocker),
                LanguageData.Livestock.TradeCullingBlocker.Tip(blocker),
                TextAnchor.MiddleLeft,
                color: Resources.Orange
            );
            pos.y += ListEntryHeight;
        }

        return pos.y - start.y;
    }

    private float DrawCullingExceptionsSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;

        if (job.CullExcess)
        {
            var cellWidth = (width - (Margin * 2)) / 3f;
            var cullingOptionRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

            DrawToggle(
                cullingOptionRect,
                LanguageData.Livestock.CullTrained.Self,
                LanguageData.Livestock.CullTrained.Tip,
                ref job.CullTrained,
                font: GameFont.Tiny,
                wrap: false
            );
            cullingOptionRect.x += cellWidth + Margin;

            DrawToggle(
                cullingOptionRect,
                LanguageData.Livestock.CullPregnant.Self,
                LanguageData.Livestock.CullPregnant.Tip,
                ref job.CullPregnant,
                font: GameFont.Tiny,
                wrap: false
            );
            cullingOptionRect.x += cellWidth + Margin;

            DrawToggle(
                cullingOptionRect,
                LanguageData.Livestock.CullBonded.Self,
                LanguageData.Livestock.CullBonded.Tip,
                ref job.CullBonded,
                font: GameFont.Tiny,
                wrap: false
            );

            pos.y += ListEntryHeight;
            cullingOptionRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

            DrawToggle(
                cullingOptionRect,
                LanguageData.Livestock.AvoidCullingNamed.Self,
                LanguageData.Livestock.AvoidCullingNamed.Tip,
                ref job.AvoidCullingNamed,
                font: GameFont.Tiny,
                wrap: false
            );

            pos.y += ListEntryHeight;

            DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.AvoidCullingMilkable.Self,
                LanguageData.Livestock.AvoidCullingMilkable.Tip,
                ref job.AvoidCullingMilkable
            );

            if (job.AvoidCullingMilkable)
            {
                IlyvionWidgets.Label(
                    new Rect(pos.x + Margin, pos.y, width, ListEntryHeight),
                    LanguageData.Livestock.AvoidCullingMilkableThreshold(
                        job.AvoidCullingMilkableThreshold.ToString(
                            "0%",
                            CultureInfo.InvariantCulture
                        )
                    )
                );
                pos.y += ListEntryHeight;

                var sliderRect = new Rect(pos.x, pos.y, width, SliderHeight);
                job.AvoidCullingMilkableThreshold = Widgets.HorizontalSlider(
                    sliderRect,
                    job.AvoidCullingMilkableThreshold,
                    0,
                    1
                );
                pos.y += SliderHeight;
            }

            DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.AvoidCullingShearable.Self,
                LanguageData.Livestock.AvoidCullingShearable.Tip,
                ref job.AvoidCullingShearable
            );

            if (job.AvoidCullingShearable)
            {
                IlyvionWidgets.Label(
                    new Rect(pos.x + Margin, pos.y, width, ListEntryHeight),
                    LanguageData.Livestock.AvoidCullingShearableThreshold(
                        job.AvoidCullingShearableThreshold.ToString(
                            "0%",
                            CultureInfo.InvariantCulture
                        )
                    )
                );
                pos.y += ListEntryHeight;

                var sliderRect = new Rect(pos.x, pos.y, width, SliderHeight);
                job.AvoidCullingShearableThreshold = Widgets.HorizontalSlider(
                    sliderRect,
                    job.AvoidCullingShearableThreshold,
                    0,
                    1
                );
                pos.y += SliderHeight;
            }
        }
        else
        {
            var disabledLabelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            disabledLabelRect.xMin += Margin;
            IlyvionWidgets.Label(
                disabledLabelRect,
                LanguageData.Livestock.DisabledBecauseCullExcessDisabled,
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
            pos.y += ListEntryHeight;
        }

        return pos.y - start.y;
    }

    public override void DrawLocalListEntry(
        ManagerJob job,
        ref Vector2 position,
        float width,
        DrawLocalListEntryParameters? parameters
    )
    {
        parameters = new()
        {
            ShowOrdering = false,
            StatusHeight = (4 * Trigger_PawnKind.PawnKindProgressBarHeight) + (3 * Margin / 2),
        };

        base.DrawLocalListEntry(job, ref position, width, parameters);
    }

    private float DrawFollowSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;
        var rowRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        var buttonRect = new Rect(
            rowRect.xMax * 3 / 4,
            0f,
            width * 1 / 4,
            ListEntryHeight * 2 / 3
        ).CenteredOnYIn(rowRect);

        // master selection
        var report =
            job.TriggerPawnKind.pawnKind != null
                ? CanBeTrained(job.TriggerPawnKind.pawnKind, TrainableDefOf.Obedience, out var _)
                : (AcceptanceReport)false;
        if (report.Accepted)
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.MasterDefault.Self,
                LanguageData.Livestock.MasterDefault.Tip,
                TextAnchor.MiddleLeft,
                leftMargin: Margin
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.MasterDefault.Self,
                report.Reason,
                TextAnchor.MiddleLeft,
                leftMargin: Margin,
                color: Color.gray
            );
        }
        if (
            IlyvionWidgets.DisableableButtonText(
                buttonRect,
                GetMasterLabel(job),
                enabled: report.Accepted
            )
        )
        {
            var options = new List<FloatMenuOption>();

            // modes
            foreach (
                var mode in Utilities_Livestock.MasterModeArray.Where(mm =>
                    (mm & MasterMode.All) == mm
                )
            )
            {
                options.Add(
                    new FloatMenuOption(
                        LanguageData.Livestock.MasterMode(mode),
                        () => job.Masters = mode
                    )
                );
            }

            // specific pawns
            if (job.TriggerPawnKind.pawnKind != null)
            {
                foreach (
                    var pawn in job.TriggerPawnKind.pawnKind.GetMasterOptions(
                        Manager,
                        MasterMode.All
                    )
                )
                {
                    options.Add(
                        new FloatMenuOption(
                            LanguageData.Livestock.Master(
                                pawn.LabelShort,
                                pawn.skills.AverageOfRelevantSkillsFor(WorkTypeDefOf.Handling)
                            ),
                            () =>
                            {
                                job.Master = pawn;
                                job.Masters = MasterMode.Specific;
                            }
                        )
                    );
                }
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        // respect bonds?
        rowRect.y += ListEntryHeight;
        if (!report.Accepted)
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.RespectBonds.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }
        else if (job.Masters is not MasterMode.Manual and not MasterMode.Specific)
        {
            DrawToggle(
                rowRect,
                LanguageData.Livestock.RespectBonds.Self,
                LanguageData.Livestock.RespectBonds.Tip,
                ref job.RespectBonds
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.RespectBonds.Self,
                LanguageData.Livestock.RespectBonds.DisabledBecauseMastersNotSet,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        // default follow
        rowRect.y += ListEntryHeight;
        if (report.Accepted)
        {
            DrawToggle(
                rowRect,
                LanguageData.Livestock.Follow.Self,
                LanguageData.Livestock.Follow.Tip,
                ref job.SetFollow
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.Follow.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        if (job.SetFollow && report.Accepted)
        {
            rowRect.y += ListEntryHeight;
            var followRect = rowRect;
            followRect.width /= 2f;
            DrawToggle(
                followRect,
                LanguageData.Livestock.FollowDrafted.Self,
                LanguageData.Livestock.FollowDrafted.Tip,
                ref job.FollowDrafted,
                font: GameFont.Tiny
            );
            followRect.x += followRect.width;
            DrawToggle(
                followRect,
                LanguageData.Livestock.FollowFieldwork.Self,
                LanguageData.Livestock.FollowFieldwork.Tip,
                ref job.FollowFieldwork,
                font: GameFont.Tiny
            );
        }

        // follow when training
        rowRect.y += ListEntryHeight;
        if (report.Accepted)
        {
            TooltipHandler.TipRegion(rowRect, LanguageData.Livestock.FollowTraining.Tip);
            DrawToggle(
                rowRect,
                LanguageData.Livestock.FollowTraining.Self,
                LanguageData.Livestock.FollowTraining.Tip,
                ref job.FollowTraining
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.FollowTraining.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }
        // trainer selection
        if (job.FollowTraining && report.Accepted)
        {
            rowRect.y += ListEntryHeight;
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.MasterTraining.Self,
                LanguageData.Livestock.MasterTraining.Tip,
                TextAnchor.MiddleLeft,
                leftMargin: Margin
            );

            buttonRect = buttonRect.CenteredOnYIn(rowRect);
            if (Widgets.ButtonText(buttonRect, GetTrainerLabel(job)))
            {
                var options = new List<FloatMenuOption>();

                // modes
                foreach (
                    var mode in Utilities_Livestock.MasterModeArray.Where(mm =>
                        (mm & MasterMode.Trainers) == mm
                    )
                )
                {
                    options.Add(
                        new FloatMenuOption(
                            LanguageData.Livestock.MasterMode(mode),
                            () => job.Trainers = mode
                        )
                    );
                }

                // specific pawns
                if (job.TriggerPawnKind.pawnKind != null)
                {
                    foreach (
                        var pawn in job.TriggerPawnKind.pawnKind.GetTrainers(
                            Manager,
                            MasterMode.Trainers
                        )
                    )
                    {
                        options.Add(
                            new FloatMenuOption(
                                LanguageData.Livestock.Master(
                                    pawn.LabelShort,
                                    pawn.skills.AverageOfRelevantSkillsFor(WorkTypeDefOf.Handling)
                                ),
                                () =>
                                {
                                    job.Trainer = pawn;
                                    job.Trainers = MasterMode.Specific;
                                }
                            )
                        );
                    }
                }

                Find.WindowStack.Add(new FloatMenu(options));
            }
        }

        return rowRect.yMax - start.y;
    }

    private float DrawTamingSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;
        DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.TameMore.Self,
            LanguageData.Livestock.TameMore.Tip,
            ref job.TryTameMore
        );

        if (job.TryTameMore)
        {
            AreaAllowedGUI.DoAllowedAreaSelectors(
                ref pos,
                width,
                ref job.TameArea,
                AreaPurpose.Any,
                5,
                Manager
            );
            DrawToggle(
                ref pos,
                width,
                LanguageData.InvertArea.Self,
                LanguageData.InvertArea.Tip,
                ref job.InvertTameArea
            );

            DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.TamePastTargets.Self,
                LanguageData.Livestock.TamePastTargets.Tip,
                ref job.TamePastTargets
            );
            DrawReachabilityToggle(ref pos, width, ref job.ShouldCheckReachable);
            DrawToggle(
                ref pos,
                width,
                LanguageData.Threshold.PathBasedDistance.Self,
                LanguageData.Threshold.PathBasedDistance.Tip,
                ref job.UsePathBasedDistance,
                true
            );
        }

        return pos.y - start.y;
    }

    private float DrawTargetCountsSection(ManagerJob_Livestock job, Vector2 pos, float width) =>
        DrawAgeSexCountGrid(pos, width, (rect, ageSex) => DoCountField(job, rect, ageSex));

    private float DrawMeatTargetSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var start = pos;

        if (job.CullingStrategy != LivestockCullingStrategy.Butcher)
        {
            var disabledLabelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            disabledLabelRect.xMin += Margin;
            IlyvionWidgets.Label(
                disabledLabelRect,
                LanguageData.Livestock.DisabledBecauseNotButchering,
                TextAnchor.MiddleLeft,
                color: Color.grey
            );
            pos.y += ListEntryHeight;
            return pos.y - start.y;
        }

        foreach (var meatMode in Enum.GetValues<LivestockMeatMode>())
        {
            DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.MeatMode.Self(meatMode),
                LanguageData.Livestock.MeatMode.Tip(meatMode),
                job.MeatMode == meatMode,
                () => job.MeatMode = meatMode,
                () => { }
            );
        }

        if (job.MeatMode != LivestockMeatMode.Off)
        {
            var storedMeat = job.MeatThreshold.CurrentCountLabel;
            _ = job.MeatInCorpsesCache.DoUpdateIfNeeded();
            var meatInCorpses = job.MeatInCorpsesCache.CountLabel();
            _ = job.MeatInSlaughterDesignationsCache.DoUpdateIfNeeded();
            var meatInDesignations = job.MeatInSlaughterDesignationsCache.CountLabel();
            var targetLabel = job.MeatThreshold.TargetLabel;
            var shortTargetLabel = job.MeatThreshold.ShortTargetLabel;

            job.MeatThreshold.DrawTriggerConfig(
                ref pos,
                width,
                ListEntryHeight,
                LanguageData.Livestock.MeatTarget(
                    storedMeat,
                    meatInCorpses,
                    meatInDesignations,
                    targetLabel
                ),
                LanguageData.Livestock.MeatTargetTooltip(
                    storedMeat,
                    meatInCorpses,
                    meatInDesignations,
                    shortTargetLabel
                ),
                []
            );
        }

        if (job.MeatMode == LivestockMeatMode.AlsoSlaughterForMeat)
        {
            var labelRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
            labelRect.xMin += Margin;
            IlyvionWidgets.Label(
                labelRect,
                LanguageData.Livestock.MinimumCounts.Self,
                LanguageData.Livestock.MinimumCounts.Tip,
                TextAnchor.MiddleLeft
            );
            pos.y += ListEntryHeight;

            pos.y += DrawAgeSexCountGrid(
                pos,
                width,
                (rect, ageSex) =>
                    DoCountField(
                        job.MinimumCounts,
                        _newMinimumCounts,
                        rect,
                        ageSex,
                        $"{job.GetUniqueLoadID()}_MinimumCount"
                    )
            );
        }

        return pos.y - start.y;
    }

    internal static float DrawAgeSexCountGrid(
        Vector2 pos,
        float width,
        Action<Rect, AgeAndSex> drawField
    )
    {
        // counts table
        var fifth = width / 5;
        float[] widths = [fifth, fifth * 2, fifth * 2];
        float[] heights = [ListEntryHeight * 2 / 3, ListEntryHeight, ListEntryHeight];

        var countRects = BuildGridRects(pos, widths, heights);

        // headers
        IlyvionWidgets.Label(
            countRects[0, 1],
            Gender.Female.GetLabel(animal: true).CapitalizeFirst(),
            TextAnchor.LowerCenter,
            GameFont.Tiny
        );
        IlyvionWidgets.Label(
            countRects[0, 2],
            Gender.Male.GetLabel(animal: true).CapitalizeFirst(),
            TextAnchor.LowerCenter,
            GameFont.Tiny
        );
        IlyvionWidgets.Label(
            countRects[1, 0],
            LanguageData.Livestock.Adult + " ",
            TextAnchor.MiddleRight,
            GameFont.Tiny
        );
        IlyvionWidgets.Label(
            countRects[2, 0],
            LanguageData.Livestock.Juvenile + " ",
            TextAnchor.MiddleRight,
            GameFont.Tiny
        );

        // fields
        drawField(countRects[1, 1], AgeAndSex.AdultFemale);
        drawField(countRects[1, 2], AgeAndSex.AdultMale);
        drawField(countRects[2, 1], AgeAndSex.JuvenileFemale);
        drawField(countRects[2, 2], AgeAndSex.JuvenileMale);

        return 3 * ListEntryHeight;
    }

    private float DrawTrainingSection(ManagerJob_Livestock job, Vector2 pos, float width)
    {
        var allRowsCount = (int)Math.Ceiling((double)job.Training.Count / EntriesPerRow);
        var trainingRect = new Rect(pos.x, pos.y, width, ListEntryHeight * allRowsCount);
        var visibleJobsRowCount = (int)
            Math.Ceiling(
                (double)DrawTrainingSelector(job, trainingRect, allRowsCount) / EntriesPerRow
            );
        var height = ListEntryHeight * visibleJobsRowCount;

        var unassignTrainingRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
        DrawToggle(
            unassignTrainingRect,
            LanguageData.Livestock.UnassignTraining.Self,
            LanguageData.Livestock.UnassignTraining.Tip,
            ref job.Training.UnassignTraining
        );
        height += ListEntryHeight;

        var trainYoungRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
        DrawToggle(
            trainYoungRect,
            LanguageData.Livestock.TrainYoung.Self,
            LanguageData.Livestock.TrainYoung.Tip,
            ref job.Training.TrainYoung
        );
        height += ListEntryHeight;

        var limitRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
        var limitFieldWidth = 60f;
        var limitToggleRect = new Rect(
            limitRect.x,
            limitRect.y,
            job.Training.LimitAnimals ? width - limitFieldWidth - Margin : width,
            ListEntryHeight
        );
        DrawToggle(
            limitToggleRect,
            LanguageData.Livestock.LimitTrainedAnimals.Self,
            LanguageData.Livestock.LimitTrainedAnimals.Tip,
            ref job.Training.LimitAnimals
        );
        if (job.Training.LimitAnimals)
        {
            var fieldRect = new Rect(
                limitRect.xMax - limitFieldWidth,
                limitRect.y,
                limitFieldWidth,
                ListEntryHeight
            ).ContractedBy(1f);
            var limit = job.Training.AnimalLimit;
            Widgets.TextFieldNumeric(fieldRect, ref limit, ref _trainingLimitBuffer, 0f, 9999f);
            job.Training.AnimalLimit = limit;
        }
        height += ListEntryHeight;

        if (job.Training.LimitAnimals)
        {
            var priorityRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
            var labelRect = new Rect(priorityRect) { width = priorityRect.width / 2f };
            var buttonRect = new Rect(priorityRect)
            {
                x = priorityRect.x + labelRect.width,
                width = priorityRect.width - labelRect.width,
            };
            IlyvionWidgets.Label(
                labelRect,
                LanguageData.Livestock.TrainingPriority.Self,
                LanguageData.Livestock.TrainingPriority.Tip,
                TextAnchor.MiddleLeft
            );
            if (
                Widgets.ButtonText(
                    buttonRect,
                    LanguageData.Livestock.TrainingPriority.Of(job.Training.Priority)
                )
            )
            {
                Find.WindowStack.Add(
                    new FloatMenu([
                        .. Enum.GetValues<TrainingPriority>()
                            .Select(priority => new FloatMenuOption(
                                LanguageData.Livestock.TrainingPriority.Of(priority),
                                () => job.Training.Priority = priority
                            )),
                    ])
                );
            }
            height += ListEntryHeight;

            var halfWidth = (width - Margin) / 2f;
            DrawToggle(
                new Rect(pos.x, pos.y + height, halfWidth, ListEntryHeight),
                LanguageData.Livestock.PrioritizeNamed.Self,
                LanguageData.Livestock.PrioritizeNamed.Tip,
                ref job.Training.PrioritizeNamed
            );
            DrawToggle(
                new Rect(pos.x + halfWidth + Margin, pos.y + height, halfWidth, ListEntryHeight),
                LanguageData.Livestock.PrioritizeBonded.Self,
                LanguageData.Livestock.PrioritizeBonded.Tip,
                ref job.Training.PrioritizeBonded
            );
            height += ListEntryHeight;

            DrawToggle(
                new Rect(pos.x, pos.y + height, width, ListEntryHeight),
                LanguageData.Livestock.IgnoreNearingEndOfLife.Self,
                LanguageData.Livestock.IgnoreNearingEndOfLife.Tip,
                ref job.Training.IgnoreNearingEndOfLife
            );
            height += ListEntryHeight;

            if (job.Training.IgnoreNearingEndOfLife)
            {
                IlyvionWidgets.Label(
                    new Rect(pos.x + Margin, pos.y + height, width, ListEntryHeight),
                    LanguageData.Livestock.EndOfLifeThreshold(
                        job.Training.EndOfLifeThreshold.ToString("0%", CultureInfo.InvariantCulture)
                    )
                );
                height += ListEntryHeight;

                job.Training.EndOfLifeThreshold = Widgets.HorizontalSlider(
                    new Rect(pos.x, pos.y + height, width, SliderHeight),
                    job.Training.EndOfLifeThreshold,
                    0.1f,
                    1f
                );
                height += SliderHeight;
            }
        }

        return height;
    }

    private void DrawAnimalTables(Rect animalsColumnRect)
    {
        animalsColumnRect.height /= 2;
        var animalsColumnRect2 = new Rect(animalsColumnRect) { y = animalsColumnRect.height };
        animalsColumnRect2.yMax -= Margin;
        animalsColumnRect.yMin += Margin;
        var headerRect = new Rect(
            animalsColumnRect.x,
            animalsColumnRect.y,
            animalsColumnRect.width,
            SectionHeaderHeight
        ).RoundToInt();
        IlyvionWidgets.Label(
            headerRect,
            LanguageData
                .Livestock.AnimalsHeader(
                    LanguageData.Livestock.Tame,
                    SelectedJob!.TriggerPawnKind.pawnKind?.GetLabelPlural()
                        ?? SelectedJob!.TriggerPawnKind.ExpectedPawnKindName
                )
                .CapitalizeFirst(),
            TextAnchor.LowerLeft,
            GameFont.Tiny,
            leftMargin: 3 * Margin
        );
        animalsColumnRect.yMin += SectionHeaderHeight;
        animalsColumnRect.yMax -= Margin;
        GUI.DrawTexture(animalsColumnRect, Resources.SlightlyDarkBackground);
        GUI.BeginGroup(animalsColumnRect);
        DrawTamedAnimalTable(animalsColumnRect.AtZero());
        GUI.EndGroup();

        headerRect = new Rect(
            animalsColumnRect2.x,
            animalsColumnRect2.y,
            animalsColumnRect2.width,
            SectionHeaderHeight
        ).RoundToInt();
        IlyvionWidgets.Label(
            headerRect,
            LanguageData
                .Livestock.AnimalsHeader(
                    LanguageData.Livestock.Wild,
                    SelectedJob.TriggerPawnKind.pawnKind?.GetLabelPlural()
                        ?? SelectedJob!.TriggerPawnKind.ExpectedPawnKindName
                )
                .CapitalizeFirst(),
            TextAnchor.LowerLeft,
            GameFont.Tiny,
            leftMargin: 3 * Margin
        );
        animalsColumnRect2.yMin += SectionHeaderHeight;
        GUI.DrawTexture(animalsColumnRect2, Resources.SlightlyDarkBackground);
        GUI.BeginGroup(animalsColumnRect2);
        DrawWildAnimalTable(animalsColumnRect2.AtZero());
        GUI.EndGroup();
    }

    private void DrawTamedAnimalTable(Rect rect) =>
        DrawAnimalTable(
            rect,
            ref animalsTameTable,
            LanguageData.Livestock.Tame,
            p => p.GetTame(Manager)
        );

    private void DrawWildAnimalTable(Rect rect) =>
        DrawAnimalTable(
            rect,
            ref animalsWildTable,
            LanguageData.Livestock.Wild,
            p => p.GetWild(Manager)
        );

    private void DrawAnimalTable(
        Rect rect,
        ref PawnTable? pawnTable,
        string type,
        Func<PawnKindDef, IEnumerable<Pawn>?> animalGetter
    )
    {
        if (pawnTable == null)
        {
            pawnTable = CreateAnimalsTable(
                () =>
                {
                    var pawnKind = SelectedJob!.TriggerPawnKind.pawnKind;
                    return pawnKind != null ? animalGetter(pawnKind) ?? [] : [];
                },
                () => SelectedJob
            );
            pawnTable.SetFixedSize(new(rect.width, rect.height));
        }

        pawnTable.PawnTableOnGUI(Vector2.zero);
        if (pawnTable.PawnsListForReading.Count == 0)
        {
            var pawnKind = SelectedJob!.TriggerPawnKind.pawnKind;
            IlyvionWidgets.Label(
                rect,
                LanguageData.Livestock.NoAnimals(
                    type,
                    pawnKind?.GetLabelPlural() ?? SelectedJob!.TriggerPawnKind.ExpectedPawnKindName
                ),
                TextAnchor.MiddleCenter,
                color: Color.grey
            );
        }
    }

    protected override void Refresh()
    {
        // currently managed
        var currentJobs = Manager.JobTracker.JobsOfType<ManagerJob_Livestock>().ToList();

        // concatenate lists of animals on biome and animals in colony.
        _availablePawnKinds.Clear();
        _availablePawnKinds.AddRange(
            AvailableKinds(
                Manager.map.Biome.AllWildAnimals,
                Manager.map.mapPawns.AllPawns.Where(p => p.RaceProps.Animal).Select(p => p.kindDef),
                currentJobs.Select(job => job.TriggerPawnKind.pawnKind),
                def => def.LabelCap.RawText
            )
        );
    }

    /// <summary>
    /// The kinds to offer for a new livestock job: the wild and colony kinds, each once, minus
    /// the already <paramref name="managed"/> ones, ordered by label ignoring case.
    /// </summary>
    internal static List<T> AvailableKinds<T>(
        IEnumerable<T> wild,
        IEnumerable<T> colony,
        IEnumerable<T?> managed,
        Func<T, string> label
    )
        where T : class
    {
        var managedSet = managed.ToHashSet();
        return
        [
            .. wild.Concat(colony)
                .Distinct()
                .Where(kind => !managedSet.Contains(kind))
                .OrderBy(label, StringComparer.OrdinalIgnoreCase),
        ];
    }
}
