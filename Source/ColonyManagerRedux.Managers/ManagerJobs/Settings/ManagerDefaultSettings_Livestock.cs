// ManagerDefaultSettings_Livestock.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using static ColonyManagerRedux.Constants;
using static ColonyManagerRedux.Managers.ManagerJob_Livestock;
using static ColonyManagerRedux.Managers.ManagerTab_Livestock;
using TabRecord = Verse.TabRecord;

namespace ColonyManagerRedux.Managers;

[HotSwappable]
internal sealed class PawnKindSettings : IExposable
{
    private PawnKindDef? _def;
    internal ManagerDefaultSettings_Livestock settings;

    public int[] DefaultCountTargets = [.. Utilities_Livestock.AgeSexArray.Select(_ => 5)];

    public bool DefaultTryTameMore;
    public bool DefaultTamePastTargets;

    public LivestockCullingStrategy DefaultCullingStrategy = LivestockCullingStrategy.Butcher;
    public bool DefaultCullTrained;
    public bool DefaultCullPregnant;
    public bool DefaultCullBonded;
    public bool DefaultAvoidCullingMilkable;
    public float DefaultAvoidCullingMilkableThreshold = 0.7f;
    public bool DefaultAvoidCullingShearable;
    public float DefaultAvoidCullingShearableThreshold = 0.7f;
    public bool DefaultAvoidCullingNamed;

    public LivestockMeatMode DefaultMeatMode;

    /// <summary>
    /// Whether a new job's meat target is <see cref="DefaultMeatTargetCount"/> instead of the
    /// global default threshold target.
    /// </summary>
    public bool DefaultOverrideMeatTarget;
    public int DefaultMeatTargetCount = 500;
    public int[] DefaultMinimumCounts = [.. ManagerJob_Livestock.DefaultMinimumCounts];

    public bool DefaultUnassignTraining;
    public bool DefaultTrainYoung;

    public MasterMode DefaultMasterMode = MasterMode.Manual;
    public bool DefaultRespectBonds = true;
    public bool DefaultSetFollow = true;
    public bool DefaultFollowDrafted = true;
    public bool DefaultFollowFieldwork = true;
    public bool DefaultFollowTraining;
    public MasterMode DefaultTrainerMode = MasterMode.Manual;

    public HashSet<TrainableDef> EnabledTrainingTargets = [];
    internal readonly MissingDefEntries MissingTrainingTargets = new();

    private string[] _newCounts = [.. Utilities_Livestock.AgeSexArray.Select(_ => "5")];
    private string[] _newMinimumCounts = CountBuffers(ManagerJob_Livestock.DefaultMinimumCounts);

    private static string[] CountBuffers(int[] counts) =>
        [.. counts.Select(v => v.ToString(CultureInfo.InvariantCulture))];

#pragma warning disable CS8618 // Set by ManagerDefaultSettings_Livestock/scribe
    public PawnKindSettings() { }
#pragma warning restore CS8618

    public PawnKindSettings(PawnKindDef pawnKindDef, PawnKindSettings copyFrom)
        : this()
    {
        _def = pawnKindDef;
        Array.Copy(copyFrom.DefaultCountTargets, DefaultCountTargets, DefaultCountTargets.Length);
        DefaultTryTameMore = copyFrom.DefaultTryTameMore;
        DefaultTamePastTargets = copyFrom.DefaultTamePastTargets;
        DefaultCullingStrategy = copyFrom.DefaultCullingStrategy;
        DefaultCullTrained = copyFrom.DefaultCullTrained;
        DefaultCullPregnant = copyFrom.DefaultCullPregnant;
        DefaultCullBonded = copyFrom.DefaultCullBonded;
        DefaultAvoidCullingMilkable = copyFrom.DefaultAvoidCullingMilkable;
        DefaultAvoidCullingMilkableThreshold = copyFrom.DefaultAvoidCullingMilkableThreshold;
        DefaultAvoidCullingShearable = copyFrom.DefaultAvoidCullingShearable;
        DefaultAvoidCullingShearableThreshold = copyFrom.DefaultAvoidCullingShearableThreshold;
        DefaultAvoidCullingNamed = copyFrom.DefaultAvoidCullingNamed;
        DefaultMeatMode = copyFrom.DefaultMeatMode;
        DefaultOverrideMeatTarget = copyFrom.DefaultOverrideMeatTarget;
        DefaultMeatTargetCount = copyFrom.DefaultMeatTargetCount;
        Array.Copy(
            copyFrom.DefaultMinimumCounts,
            DefaultMinimumCounts,
            DefaultMinimumCounts.Length
        );
        DefaultUnassignTraining = copyFrom.DefaultUnassignTraining;
        DefaultTrainYoung = copyFrom.DefaultTrainYoung;
        DefaultMasterMode = copyFrom.DefaultMasterMode;
        DefaultRespectBonds = copyFrom.DefaultRespectBonds;
        DefaultSetFollow = copyFrom.DefaultSetFollow;
        DefaultFollowDrafted = copyFrom.DefaultFollowDrafted;
        DefaultFollowFieldwork = copyFrom.DefaultFollowFieldwork;
        DefaultFollowTraining = copyFrom.DefaultFollowTraining;
        DefaultTrainerMode = copyFrom.DefaultTrainerMode;

        EnabledTrainingTargets = [.. copyFrom.EnabledTrainingTargets];
        MissingTrainingTargets.CopyFrom(copyFrom.MissingTrainingTargets);

        _newCounts = CountBuffers(DefaultCountTargets);
        _newMinimumCounts = CountBuffers(DefaultMinimumCounts);
    }

    /// <summary>
    /// Copies values out of the pre-Job-Defaults-tab <see cref="LegacyPawnKindSettings_Livestock"/>
    /// equivalent of this class, mirroring the field list of the
    /// <see cref="PawnKindSettings(PawnKindDef, PawnKindSettings)"/> copy constructor above.
    /// </summary>
    internal void MigrateFrom(LegacyPawnKindSettings_Livestock old, PawnKindDef? pawnKindDef = null)
    {
        _def = pawnKindDef;
        Array.Copy(old.DefaultCountTargets, DefaultCountTargets, DefaultCountTargets.Length);
        DefaultTryTameMore = old.DefaultTryTameMore;
        DefaultTamePastTargets = old.DefaultTamePastTargets;
        DefaultCullingStrategy = old.DefaultCullingStrategy;
        DefaultCullTrained = old.DefaultCullTrained;
        DefaultCullPregnant = old.DefaultCullPregnant;
        DefaultCullBonded = old.DefaultCullBonded;
        DefaultAvoidCullingMilkable = old.DefaultAvoidCullingMilkable;
        DefaultAvoidCullingMilkableThreshold = old.DefaultAvoidCullingMilkableThreshold;
        DefaultAvoidCullingShearable = old.DefaultAvoidCullingShearable;
        DefaultAvoidCullingShearableThreshold = old.DefaultAvoidCullingShearableThreshold;
        DefaultAvoidCullingNamed = old.DefaultAvoidCullingNamed;
        DefaultUnassignTraining = old.DefaultUnassignTraining;
        DefaultTrainYoung = old.DefaultTrainYoung;
        DefaultMasterMode = old.DefaultMasterMode;
        DefaultRespectBonds = old.DefaultRespectBonds;
        DefaultSetFollow = old.DefaultSetFollow;
        DefaultFollowDrafted = old.DefaultFollowDrafted;
        DefaultFollowFieldwork = old.DefaultFollowFieldwork;
        DefaultFollowTraining = old.DefaultFollowTraining;
        DefaultTrainerMode = old.DefaultTrainerMode;

        EnabledTrainingTargets = [.. old.EnabledTrainingTargets];
        MissingTrainingTargets.CopyFrom(old.MissingTrainingTargets);

        _newCounts = CountBuffers(DefaultCountTargets);
    }

    public void DoSettingPanelContents(Rect panelRect)
    {
        Widgets_Section.BeginSectionColumn(
            panelRect,
            "Livestock.Settings",
            out var position,
            out var width
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTargetCounts,
            LanguageData.Livestock.ManagerSettings.DefaultTargetCountsHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTamingSection,
            LanguageData.Livestock.ManagerSettings.DefaultTamingHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawCullingSection,
            LanguageData.Livestock.ManagerSettings.DefaultCullingHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawMeatSection,
            LanguageData.Livestock.ManagerSettings.DefaultMeatHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawCullingExceptionsSection,
            LanguageData.Livestock.ManagerSettings.DefaultCullingExceptionsHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawTrainingSection,
            LanguageData.Livestock.ManagerSettings.DefaultTrainingHeader
        );
        Widgets_Section.Section(
            ref position,
            width,
            DrawFollowSection,
            LanguageData.Livestock.ManagerSettings.DefaultFollowHeader
        );
        if (_def != null)
        {
            Widgets_Section.Section(ref position, width, DrawDeleteSection);
        }
        else
        {
            // Comp defaults apply to the whole job, not to one animal kind.
            settings.DoCompDefaultSettings(ref position, width);
        }
        Widgets_Section.EndSectionColumn("Livestock.Settings", position);
    }

    private float DrawDeleteSection(Vector2 pos, float width)
    {
        var buttonRect = new Rect(pos.x, pos.y, width, ListEntryHeight);
        if (
            Widgets.ButtonText(
                buttonRect,
                LanguageData.Livestock.ManagerSettings.DeleteOverrideFor(_def!.GetLabelPlural())
            )
        )
        {
            settings.RemoveOverride(_def);
        }

        return ListEntryHeight;
    }

    private float DrawTargetCounts(Vector2 pos, float width) =>
        DrawAgeSexCountGrid(
            pos,
            width,
            (rect, ageSex) =>
                DoCountField(
                    DefaultCountTargets,
                    _newCounts,
                    rect,
                    ageSex,
                    $"DefaultCount_{_def?.defName}"
                )
        );

    private float DrawMeatSection(Vector2 pos, float width)
    {
        var start = pos;

        if (DefaultCullingStrategy != LivestockCullingStrategy.Butcher)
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
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.MeatMode.Self(meatMode),
                LanguageData.Livestock.MeatMode.Tip(meatMode),
                DefaultMeatMode == meatMode,
                () => DefaultMeatMode = meatMode,
                () => { }
            );
        }

        if (DefaultMeatMode != LivestockMeatMode.Off)
        {
            Utilities.DrawToggle(
                ref pos,
                width,
                LanguageData.Livestock.ManagerSettings.OverrideMeatTarget.Self,
                LanguageData.Livestock.ManagerSettings.OverrideMeatTarget.Tip,
                ref DefaultOverrideMeatTarget
            );

            if (DefaultOverrideMeatTarget)
            {
                Settings.DrawIntSliderConfig(
                    DefaultMeatTargetCount,
                    v => DefaultMeatTargetCount = v,
                    DefaultMaxUpperThreshold,
                    ref pos,
                    width,
                    SliderHeight,
                    LanguageData.Livestock.ManagerSettings.DefaultMeatTarget(DefaultMeatTargetCount)
                );
            }
        }

        if (DefaultMeatMode == LivestockMeatMode.AlsoSlaughterForMeat)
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
                        DefaultMinimumCounts,
                        _newMinimumCounts,
                        rect,
                        ageSex,
                        $"DefaultMinimumCount_{_def?.defName}"
                    )
            );
        }

        return pos.y - start.y;
    }

    private float DrawTamingSection(Vector2 pos, float width)
    {
        var start = pos;
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.TameMore.Self,
            LanguageData.Livestock.TameMore.Tip,
            ref DefaultTryTameMore
        );
        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.TamePastTargets.Self,
            LanguageData.Livestock.TamePastTargets.Tip,
            ref DefaultTamePastTargets
        );

        return pos.y - start.y;
    }

    private float DrawCullingSection(Vector2 pos, float width)
    {
        var start = pos;

        var cullingStrategies = Enum.GetValues<LivestockCullingStrategy>();

        var cellWidth = width / cullingStrategies.Length;
        var cellRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        foreach (var cullingStrategy in cullingStrategies)
        {
            Utilities.DrawToggle(
                cellRect,
                LanguageData.Livestock.CullingStrategy.Self(cullingStrategy),
                LanguageData.Livestock.CullingStrategy.Tip(cullingStrategy),
                DefaultCullingStrategy == cullingStrategy,
                () =>
                {
                    DefaultCullingStrategy = cullingStrategy;
                },
                () => { }
            );
            cellRect.x += cellWidth;
        }
        pos.y += ListEntryHeight;

        return pos.y - start.y;
    }

    private float DrawCullingExceptionsSection(Vector2 pos, float width)
    {
        var start = pos;

        var cellWidth = (width - (Margin * 2)) / 3f;
        var cullingOptionRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        Utilities.DrawToggle(
            cullingOptionRect,
            LanguageData.Livestock.CullTrained.Self,
            LanguageData.Livestock.CullTrained.Tip,
            ref DefaultCullTrained,
            font: GameFont.Tiny,
            wrap: false
        );
        cullingOptionRect.x += cellWidth + Margin;

        Utilities.DrawToggle(
            cullingOptionRect,
            LanguageData.Livestock.CullPregnant.Self,
            LanguageData.Livestock.CullPregnant.Tip,
            ref DefaultCullPregnant,
            font: GameFont.Tiny,
            wrap: false
        );
        cullingOptionRect.x += cellWidth + Margin;

        Utilities.DrawToggle(
            cullingOptionRect,
            LanguageData.Livestock.CullBonded.Self,
            LanguageData.Livestock.CullBonded.Tip,
            ref DefaultCullBonded,
            font: GameFont.Tiny,
            wrap: false
        );

        pos.y += ListEntryHeight;
        cullingOptionRect = new Rect(pos.x, pos.y, cellWidth, ListEntryHeight);

        Utilities.DrawToggle(
            cullingOptionRect,
            LanguageData.Livestock.AvoidCullingNamed.Self,
            LanguageData.Livestock.AvoidCullingNamed.Tip,
            ref DefaultAvoidCullingNamed,
            font: GameFont.Tiny,
            wrap: false
        );

        pos.y += ListEntryHeight;

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.AvoidCullingMilkable.Self,
            LanguageData.Livestock.AvoidCullingMilkable.Tip,
            ref DefaultAvoidCullingMilkable
        );

        if (DefaultAvoidCullingMilkable)
        {
            IlyvionWidgets.Label(
                new Rect(pos.x + Margin, pos.y, width, ListEntryHeight),
                LanguageData.Livestock.AvoidCullingMilkableThreshold(
                    DefaultAvoidCullingMilkableThreshold.ToString(
                        "0%",
                        CultureInfo.InvariantCulture
                    )
                )
            );
            pos.y += ListEntryHeight;

            var sliderRect = new Rect(pos.x, pos.y, width, SliderHeight);
            DefaultAvoidCullingMilkableThreshold = Widgets.HorizontalSlider(
                sliderRect,
                DefaultAvoidCullingMilkableThreshold,
                0,
                1
            );
            pos.y += SliderHeight;
        }

        Utilities.DrawToggle(
            ref pos,
            width,
            LanguageData.Livestock.AvoidCullingShearable.Self,
            LanguageData.Livestock.AvoidCullingShearable.Tip,
            ref DefaultAvoidCullingShearable
        );

        if (DefaultAvoidCullingShearable)
        {
            IlyvionWidgets.Label(
                new Rect(pos.x + Margin, pos.y, width, ListEntryHeight),
                LanguageData.Livestock.AvoidCullingShearableThreshold(
                    DefaultAvoidCullingShearableThreshold.ToString(
                        "0%",
                        CultureInfo.InvariantCulture
                    )
                )
            );
            pos.y += ListEntryHeight;

            var sliderRect = new Rect(pos.x, pos.y, width, SliderHeight);
            DefaultAvoidCullingShearableThreshold = Widgets.HorizontalSlider(
                sliderRect,
                DefaultAvoidCullingShearableThreshold,
                0,
                1
            );
            pos.y += SliderHeight;
        }

        return pos.y - start.y;
    }

    private float DrawTrainingSection(Vector2 pos, float width)
    {
        var allTrainingTargets = DefDatabase<TrainableDef>.AllDefsListForReading;
        var rowCount = (int)Math.Ceiling((double)allTrainingTargets.Count / EntriesPerRow);
        var trainingRect = new Rect(pos.x, pos.y, width, ListEntryHeight * rowCount);
        var visibleJobsRowCount = (int)
            Math.Ceiling((double)DrawTrainingSelector(trainingRect, rowCount) / EntriesPerRow);
        var height = ListEntryHeight * visibleJobsRowCount;

        var unassignTrainingRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
        Utilities.DrawToggle(
            unassignTrainingRect,
            LanguageData.Livestock.UnassignTraining.Self,
            LanguageData.Livestock.UnassignTraining.Tip,
            ref DefaultUnassignTraining
        );
        height += ListEntryHeight;

        var trainYoungRect = new Rect(pos.x, pos.y + height, width, ListEntryHeight);
        Utilities.DrawToggle(
            trainYoungRect,
            LanguageData.Livestock.TrainYoung.Self,
            LanguageData.Livestock.TrainYoung.Tip,
            ref DefaultTrainYoung
        );
        height += ListEntryHeight;

        return height;
    }

    public int DrawTrainingSelector(Rect rect, int rowCount)
    {
        var allTrainingTargets = DefDatabase<TrainableDef>.AllDefsListForReading;

        var cellCount = Math.Min(EntriesPerRow, allTrainingTargets.Count);
        var cellWidth = (rect.width - (Margin * (cellCount - 1))) / cellCount;

        GUI.BeginGroup(rect);
        var shownJobs = 0;
        for (var i = 0; i < allTrainingTargets.Count; i++)
        {
            var cell = new Rect(
                shownJobs % cellCount * (cellWidth + Margin),
                shownJobs / cellCount * ListEntryHeight,
                cellWidth,
                rect.height / rowCount
            );
            var visible = true;
            var report =
                _def != null
                    ? CanBeTrained(_def, allTrainingTargets[i], out visible)
                    : AcceptanceReport.WasAccepted;

            if (visible && report.Accepted)
            {
                Utilities.DrawToggle(
                    cell,
                    allTrainingTargets[i].LabelCap,
                    allTrainingTargets[i].description,
                    EnabledTrainingTargets.Contains(allTrainingTargets[i]),
                    () => EnabledTrainingTargets.Add(allTrainingTargets[i]),
                    () => EnabledTrainingTargets.Remove(allTrainingTargets[i])
                );
                shownJobs++;
            }
            else
            {
                _ = EnabledTrainingTargets.Remove(allTrainingTargets[i]);
                if (visible)
                {
                    IlyvionWidgets.Label(
                        cell,
                        allTrainingTargets[i].LabelCap,
                        report.Reason,
                        TextAnchor.MiddleLeft,
                        color: Color.grey,
                        leftMargin: Margin
                    );
                    shownJobs++;
                }
            }
        }
        GUI.EndGroup();

        return shownJobs;
    }

    private float DrawFollowSection(Vector2 pos, float width)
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
            _def != null
                ? CanBeTrained(_def, TrainableDefOf.Obedience, out var _)
                : AcceptanceReport.WasAccepted;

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

        var label = report.Accepted
            ? LanguageData.Livestock.MasterMode(DefaultMasterMode)
            : LanguageData.Livestock.MasterUnavailable;
        if (IlyvionWidgets.DisableableButtonText(buttonRect, label, enabled: report.Accepted))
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
                        () => DefaultMasterMode = mode
                    )
                );
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        // respect bonds?
        rowRect.y += ListEntryHeight;
        if (!report.Accepted)
        {
            DefaultRespectBonds = false;
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.RespectBonds.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }
        else
        {
            Utilities.DrawToggle(
                rowRect,
                LanguageData.Livestock.RespectBonds.Self,
                LanguageData.Livestock.RespectBonds.Tip,
                ref DefaultRespectBonds
            );
        }

        // default follow
        rowRect.y += ListEntryHeight;
        if (report.Accepted)
        {
            Utilities.DrawToggle(
                rowRect,
                LanguageData.Livestock.Follow.Self,
                LanguageData.Livestock.Follow.Tip,
                ref DefaultSetFollow
            );
        }
        else
        {
            DefaultSetFollow = false;
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.Follow.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        if (report.Accepted)
        {
            rowRect.y += ListEntryHeight;
            var followRect = rowRect;
            followRect.width /= 2f;
            Utilities.DrawToggle(
                followRect,
                LanguageData.Livestock.FollowDrafted.Self,
                LanguageData.Livestock.FollowDrafted.Tip,
                ref DefaultFollowDrafted,
                font: GameFont.Tiny
            );
            followRect.x += followRect.width;
            Utilities.DrawToggle(
                followRect,
                LanguageData.Livestock.FollowFieldwork.Self,
                LanguageData.Livestock.FollowFieldwork.Tip,
                ref DefaultFollowFieldwork,
                font: GameFont.Tiny
            );
        }
        else
        {
            DefaultFollowDrafted = false;
            DefaultFollowFieldwork = false;
        }

        // follow when training
        rowRect.y += ListEntryHeight;
        if (report.Accepted)
        {
            TooltipHandler.TipRegion(rowRect, LanguageData.Livestock.FollowTraining.Tip);
            Utilities.DrawToggle(
                rowRect,
                LanguageData.Livestock.FollowTraining.Self,
                LanguageData.Livestock.FollowTraining.Tip,
                ref DefaultFollowTraining
            );
        }
        else
        {
            DefaultFollowTraining = false;
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.FollowTraining.Self,
                report.Reason,
                color: Color.grey,
                leftMargin: Margin
            );
        }

        // trainer selection
        rowRect.y += ListEntryHeight;
        if (report.Accepted)
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.MasterTraining.Self,
                LanguageData.Livestock.MasterTraining.Tip,
                TextAnchor.MiddleLeft,
                leftMargin: Margin
            );
        }
        else
        {
            IlyvionWidgets.Label(
                rowRect,
                LanguageData.Livestock.MasterTraining.Self,
                report.Reason,
                TextAnchor.MiddleLeft,
                color: Color.gray,
                leftMargin: Margin
            );
        }

        label = report.Accepted
            ? LanguageData.Livestock.MasterMode(DefaultTrainerMode)
            : LanguageData.Livestock.MasterUnavailable;
        buttonRect = buttonRect.CenteredOnYIn(rowRect);
        if (IlyvionWidgets.DisableableButtonText(buttonRect, label, enabled: report.Accepted))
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
                        () => DefaultTrainerMode = mode
                    )
                );
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        return rowRect.yMax - start.y;
    }

    public void ExposeData()
    {
        Scribe_Defs.Look(ref _def, "def");

        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            Scribe_Values.Look(
                ref DefaultCountTargets[(int)ageAndSex],
                $"{ageAndSex.ToString().UncapitalizeFirst()}DefaultTargetCount",
                5
            );
        }

        Scribe_Values.Look(ref DefaultTryTameMore, "defaultTryTameMore", false);
        Scribe_Values.Look(ref DefaultTamePastTargets, "defaultTamePastTargets", false);

        Scribe_Values.Look(
            ref DefaultCullingStrategy,
            "cullingStrategy",
            LivestockCullingStrategy.Butcher
        );
        ForwardCompatibleButcherExcess();
        Scribe_Values.Look(ref DefaultCullTrained, "defaultButcherTrained", false);
        Scribe_Values.Look(ref DefaultCullPregnant, "defaultButcherPregnant", false);
        Scribe_Values.Look(ref DefaultCullBonded, "defaultButcherBonded", false);
        Scribe_Values.Look(ref DefaultAvoidCullingMilkable, "defaultAvoidCullingMilkable", false);
        Scribe_Values.Look(
            ref DefaultAvoidCullingMilkableThreshold,
            "defaultAvoidCullingMilkableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref DefaultAvoidCullingShearable, "defaultAvoidCullingShearable", false);
        Scribe_Values.Look(
            ref DefaultAvoidCullingShearableThreshold,
            "defaultAvoidCullingShearableThreshold",
            0.7f
        );
        Scribe_Values.Look(ref DefaultAvoidCullingNamed, "defaultAvoidCullingNamed", false);

        Scribe_Values.Look(ref DefaultMeatMode, "defaultMeatMode", LivestockMeatMode.Off);
        Scribe_Values.Look(ref DefaultOverrideMeatTarget, "defaultOverrideMeatTarget", false);
        Scribe_Values.Look(ref DefaultMeatTargetCount, "defaultMeatTargetCount", 500);
        foreach (var ageAndSex in Utilities_Livestock.AgeSexArray)
        {
            Scribe_Values.Look(
                ref DefaultMinimumCounts[(int)ageAndSex],
                $"{ageAndSex.ToString().UncapitalizeFirst()}DefaultMinimumCount",
                ManagerJob_Livestock.DefaultMinimumCounts[(int)ageAndSex]
            );
        }

        MissingTrainingTargets.LookSettings(ref EnabledTrainingTargets, "enabledTrainingTargets");
        Scribe_Values.Look(ref DefaultUnassignTraining, "defaultUnassignTraining", false);
        Scribe_Values.Look(ref DefaultTrainYoung, "defaultTrainYoung", false);

        Scribe_Values.Look(ref DefaultMasterMode, "defaultMasterMode", MasterMode.Manual);
        Scribe_Values.Look(ref DefaultRespectBonds, "defaultRespectBonds", true);
        Scribe_Values.Look(ref DefaultSetFollow, "defaultSetFollow", true);
        Scribe_Values.Look(ref DefaultFollowDrafted, "defaultFollowDrafted", true);
        Scribe_Values.Look(ref DefaultFollowFieldwork, "defaultFollowFieldwork", true);
        Scribe_Values.Look(ref DefaultFollowTraining, "defaultFollowTraining", false);
        Scribe_Values.Look(ref DefaultTrainerMode, "defaultTrainerMode", MasterMode.Manual);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            _newCounts = CountBuffers(DefaultCountTargets);
            _newMinimumCounts = CountBuffers(DefaultMinimumCounts);

            EnabledTrainingTargets ??= [];
        }
    }

    private bool? _oldDefaultCullExcessValue;

    private string MigrationTarget =>
        _def is null ? "animals without an override" : $"pawn kind '{_def.defName}'";

    private void ForwardCompatibleButcherExcess()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (Scribe.EnterNode("defaultButcherExcess"))
            {
                Scribe.ExitNode();
                var oldDefaultCullExcess = false;
                Scribe_Values.Look(ref oldDefaultCullExcess, "defaultButcherExcess");
                _oldDefaultCullExcessValue = oldDefaultCullExcess;

                ColonyManagerReduxMod.Instance.LogMessage(
                    "Detected old 'defaultButcherExcess' value while loading livestock default "
                        + $"settings for {MigrationTarget}. "
                        + "This setting has been replaced with a more flexible 'culling strategy' setting. "
                        + $"The old value was '{oldDefaultCullExcess}'. "
                        + "If it was 'false', culling strategy has been set to 'None'. "
                        + "If it was 'true', culling strategy didn't change."
                );
            }
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && _oldDefaultCullExcessValue.HasValue)
        {
            if (!_oldDefaultCullExcessValue.Value)
            {
                DefaultCullingStrategy = LivestockCullingStrategy.None;
            }
            _oldDefaultCullExcessValue = null;
        }
    }
}

[HotSwappable]
internal sealed class ManagerDefaultSettings_Livestock : ManagerDefaultSettings
{
    private PawnKindSettings defaults;
    private Dictionary<PawnKindDef, PawnKindSettings> overrides = [];
    private readonly MissingDefEntries _missingOverrides = new();

    public ManagerDefaultSettings_Livestock()
    {
        defaults = new() { settings = this };
    }

    private List<PawnKindDef> PawnKindDefs =>
        field ??= [
            .. DefDatabase<PawnKindDef>
                .AllDefs.Where(p => p.RaceProps.Animal)
                .OrderBy(p => p.GetLabelPlural()),
        ];

    private int _currentLivestockSettingsTab = -1;
    private PawnKindSettings? currentOverrideTab;
    private readonly List<TabRecord> _tmpTabRecords = [];
    private bool _hasLoggedInvalidValue;

    public override void DoTabContents(Rect rect)
    {
        _tmpTabRecords.Add(
            new TabRecord(
                LanguageData.Livestock.ManagerSettings.Default,
                () =>
                {
                    _currentLivestockSettingsTab = -1;
                    currentOverrideTab = null;
                },
                _currentLivestockSettingsTab == -1
            )
        );
        _tmpTabRecords.AddRange(
            overrides.Select(
                (s) =>
                    new TabRecord(
                        s.Key.GetLabelPlural().CapitalizeFirst(),
                        () =>
                        {
                            _currentLivestockSettingsTab = 0;
                            currentOverrideTab = s.Value;
                        },
                        _currentLivestockSettingsTab == 0 && currentOverrideTab == s.Value
                    )
            )
        );
        _tmpTabRecords.Add(
            new TabRecordWithTip(
                "+",
                LanguageData.Livestock.ManagerSettings.AddOverride,
                () =>
                {
                    var options = new List<FloatMenuOption>();
                    foreach (var pawnKindDef in PawnKindDefs)
                    {
                        if (overrides.ContainsKey(pawnKindDef))
                        {
                            continue;
                        }

                        options.Add(
                            new FloatMenuOption(
                                pawnKindDef.GetLabelPlural().CapitalizeFirst(),
                                () =>
                                {
                                    PawnKindSettings @override = new(pawnKindDef, defaults)
                                    {
                                        settings = this,
                                    };
                                    overrides.Add(pawnKindDef, @override);
                                    _currentLivestockSettingsTab = 0;
                                    currentOverrideTab = @override;
                                }
                            )
                        );
                    }

                    Find.WindowStack.Add(new FloatMenu(options));
                },
                false
            )
        );
        using var _clear = new DoOnDispose(_tmpTabRecords.Clear);

        var rowCount = (int)Math.Ceiling((double)_tmpTabRecords.Count / 5);
        rect.yMin += (rowCount * SectionHeaderHeight) + (rowCount * Margin);
        rect = rect.ContractedBy(Margin);
        Widgets.DrawMenuSection(rect);
        _ = TabDrawer.DrawTabs(rect, _tmpTabRecords, rowCount, null);

        var panelRect = new Rect(rect.xMin, rect.yMin, rect.width, rect.height - Margin);

        switch (_currentLivestockSettingsTab)
        {
            case -1:
                defaults.DoSettingPanelContents(panelRect);
                break;

            case 0:
                currentOverrideTab!.DoSettingPanelContents(panelRect);
                break;

            default:
                ColonyManagerReduxMod.Instance.LogErrorOnce(
                    $"Invalid livestock settings tab value encountered: {_currentLivestockSettingsTab}",
                    ref _hasLoggedInvalidValue
                );
                break;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Deep.Look(ref defaults, "default");
        _missingOverrides.LookSettings(ref overrides, "overrides", LookMode.Deep);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            defaults ??= new();
            overrides ??= [];
            defaults.settings = this;
            foreach (var item in overrides.Values)
            {
                item.settings = this;
            }
        }
    }

    public PawnKindSettings GetSettingsFor(PawnKindDef pawnKind) =>
        overrides.TryGetValue(pawnKind, out var settings) ? settings : defaults;

    internal void RemoveOverride(PawnKindDef pawnKind)
    {
        _currentLivestockSettingsTab = -1;
        currentOverrideTab = null;
        _ = overrides.Remove(pawnKind);
    }

    public override bool MigrateFrom(ManagerSettings legacy)
    {
        if (legacy is not ManagerSettings_Livestock old)
        {
            return false;
        }

        defaults.MigrateFrom(old.defaults);
        defaults.settings = this;

        overrides.Clear();
        foreach (var (pawnKind, legacyOverride) in old.overrides)
        {
            var migratedOverride = new PawnKindSettings { settings = this };
            migratedOverride.MigrateFrom(legacyOverride, pawnKind);
            overrides[pawnKind] = migratedOverride;
        }
        // PawnKindSettings reads every value a LegacyPawnKindSettings_Livestock saves.
        _missingOverrides.CopyFrom(old.MissingOverrides);

        return true;
    }
}
