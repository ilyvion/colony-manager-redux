// ManagerJob_Livestock.LivestockWorkData.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ColonyManagerRedux.Managers;

internal partial class ManagerJob_Livestock
{
    // What GatherJobDataCoroutine decides needs to happen; ExecuteJobDataCoroutine applies it, and
    // takes each decision out of here as it does, so what is saved is what remains to be done.
    // Unlike some other migrated jobs, Livestock doesn't branch on a single "Kind" - culling,
    // training, area restriction, follow settings, and taming are independent concerns that are
    // all considered on every run, so each gets its own decision list here.
    internal sealed class LivestockWorkData : IExposable
    {
        // Kind == culling
        public List<(
            Pawn Animal,
            AgeAndSex AgeSex,
            int AnimalCountAfter,
            int Target
        )> AnimalsToCull = [];
        public List<(
            Pawn Animal,
            AgeAndSex AgeSex,
            int AnimalCountAfter,
            int Target
        )> CullingsToStop = [];

        // marks left by a culling strategy the job no longer uses
        public List<Designation> OutdatedCullingMarks = [];
        public List<Bill_Medical> OutdatedSterilizeBills = [];

        // taming marks left from when the job still tamed animals
        public List<Designation> OutdatedTamingMarks = [];

        // training
        public List<(Pawn Animal, TrainableDef Def, bool Wanted)> TrainingsToSet = [];

        // area restriction
        public List<(Pawn Animal, Area? Area, AreaAssignReason Reason)> AreasToSet = [];

        // follow settings
        public List<(Pawn Animal, Pawn? Master)> MastersToSet = [];
        public List<(Pawn Animal, bool Drafted, bool Fieldwork)> FollowSettingsToSet = [];

        // taming
        public List<(
            Pawn Animal,
            AgeAndSex AgeSex,
            int AnimalCountAfter,
            int Target
        )> AnimalsToTame = [];
        public List<(
            Pawn Animal,
            AgeAndSex AgeSex,
            int AnimalCountAfter,
            int Target
        )> TamingsToStop = [];

        private List<SavedCount>? _savedAnimalsToCull;
        private List<SavedCount>? _savedCullingsToStop;
        private List<SavedDesignation>? _savedOutdatedCullingMarks;
        private List<SavedDesignation>? _savedOutdatedTamingMarks;
        private List<SavedTraining>? _savedTrainings;
        private List<SavedArea>? _savedAreas;
        private List<SavedMaster>? _savedMasters;
        private List<SavedFollowSettings>? _savedFollowSettings;
        private List<SavedCount>? _savedAnimalsToTame;
        private List<SavedCount>? _savedTamingsToStop;

        public void ExposeData()
        {
            LookCounts(ref AnimalsToCull, ref _savedAnimalsToCull, "animalsToCull");
            LookCounts(ref CullingsToStop, ref _savedCullingsToStop, "cullingsToStop");
            Scribe_WorkData.LookPlan(
                ref OutdatedCullingMarks,
                ref _savedOutdatedCullingMarks,
                "outdatedCullingMarks",
                SavedDesignation.Of,
                s => s.Find()
            );
            Scribe_WorkData.LookReferences(
                ref OutdatedSterilizeBills,
                "outdatedSterilizeBills",
                IsStillQueued
            );
            Scribe_WorkData.LookPlan(
                ref OutdatedTamingMarks,
                ref _savedOutdatedTamingMarks,
                "outdatedTamingMarks",
                SavedDesignation.Of,
                s => s.Find()
            );
            Scribe_WorkData.LookPlan(
                ref TrainingsToSet,
                ref _savedTrainings,
                "trainingsToSet",
                p =>
                    p.Animal.Spawned
                        ? new()
                        {
                            Animal = p.Animal,
                            Def = p.Def,
                            Wanted = p.Wanted,
                        }
                        : null,
                s => s is { Animal: { } animal, Def: { } def } ? (animal, def, s.Wanted) : null
            );
            Scribe_WorkData.LookPlan(
                ref AreasToSet,
                ref _savedAreas,
                "areasToSet",
                p =>
                    p.Animal.Spawned && IsStillInGame(p.Area)
                        ? new()
                        {
                            Animal = p.Animal,
                            Area = p.Area,
                            HasArea = p.Area != null,
                            Reason = p.Reason,
                        }
                        : null,
                s =>
                    s.Animal is { } animal && s.HasArea == (s.Area != null)
                        ? (animal, s.Area, s.Reason)
                        : null
            );
            Scribe_WorkData.LookPlan(
                ref MastersToSet,
                ref _savedMasters,
                "mastersToSet",
                p =>
                    p.Animal.Spawned && IsNullOrAlive(p.Master)
                        ? new()
                        {
                            Animal = p.Animal,
                            Master = p.Master,
                            HasMaster = p.Master != null,
                        }
                        : null,
                s =>
                    s.Animal is { } animal && s.HasMaster == (s.Master != null)
                        ? (animal, s.Master)
                        : null
            );
            Scribe_WorkData.LookPlan(
                ref FollowSettingsToSet,
                ref _savedFollowSettings,
                "followSettingsToSet",
                p =>
                    p.Animal.Spawned
                        ? new()
                        {
                            Animal = p.Animal,
                            Drafted = p.Drafted,
                            Fieldwork = p.Fieldwork,
                        }
                        : null,
                s => s.Animal is { } animal ? (animal, s.Drafted, s.Fieldwork) : null
            );
            LookCounts(ref AnimalsToTame, ref _savedAnimalsToTame, "animalsToTame");
            LookCounts(ref TamingsToStop, ref _savedTamingsToStop, "tamingsToStop");
        }

        private static void LookCounts(
            ref List<(Pawn Animal, AgeAndSex AgeSex, int AnimalCountAfter, int Target)> plan,
            ref List<SavedCount>? saved,
            string label
        ) =>
            Scribe_WorkData.LookPlan(
                ref plan,
                ref saved,
                label,
                p =>
                    p.Animal.Spawned
                        ? new()
                        {
                            Animal = p.Animal,
                            AgeSex = p.AgeSex,
                            CountAfter = p.AnimalCountAfter,
                            Target = p.Target,
                        }
                        : null,
                s => s.Animal is { } animal ? (animal, s.AgeSex, s.CountAfter, s.Target) : null
            );
    }

    /// <summary>An animal to mark or unmark, in the form it is saved in.</summary>
    private sealed class SavedCount : IExposable
    {
        public Pawn? Animal;
        public AgeAndSex AgeSex;
        public int CountAfter;
        public int Target;

        public void ExposeData()
        {
            Scribe_References.Look(ref Animal, "animal");
            Scribe_Values.Look(ref AgeSex, "ageSex");
            Scribe_Values.Look(ref CountAfter, "countAfter");
            Scribe_Values.Look(ref Target, "target");
        }
    }

    /// <summary>A training to turn on or off, in the form it is saved in.</summary>
    private sealed class SavedTraining : IExposable
    {
        public Pawn? Animal;
        public TrainableDef? Def;
        public bool Wanted;

        public void ExposeData()
        {
            Scribe_References.Look(ref Animal, "animal");
            _ = ScribeMissingUtility.LookDefOrMissingName(ref Def, "def");
            Scribe_Values.Look(ref Wanted, "wanted");
        }
    }

    /// <summary>
    /// An area to assign, in the form it is saved in. <see cref="HasArea"/> tells an animal that
    /// becomes unrestricted from one whose area is missing after loading.
    /// </summary>
    private sealed class SavedArea : IExposable
    {
        public Pawn? Animal;
        public Area? Area;
        public bool HasArea;
        public AreaAssignReason Reason;

        public void ExposeData()
        {
            Scribe_References.Look(ref Animal, "animal");
            Scribe_References.Look(ref Area, "area");
            Scribe_Values.Look(ref HasArea, "hasArea");
            Scribe_Values.Look(ref Reason, "reason");
        }
    }

    /// <summary>
    /// A master to assign, in the form it is saved in. <see cref="HasMaster"/> tells an animal that
    /// is left without a master from one whose master is missing after loading.
    /// </summary>
    private sealed class SavedMaster : IExposable
    {
        public Pawn? Animal;
        public Pawn? Master;
        public bool HasMaster;

        public void ExposeData()
        {
            Scribe_References.Look(ref Animal, "animal");
            Scribe_References.Look(ref Master, "master");
            Scribe_Values.Look(ref HasMaster, "hasMaster");
        }
    }

    /// <summary>Follow settings to change, in the form they are saved in.</summary>
    private sealed class SavedFollowSettings : IExposable
    {
        public Pawn? Animal;
        public bool Drafted;
        public bool Fieldwork;

        public void ExposeData()
        {
            Scribe_References.Look(ref Animal, "animal");
            Scribe_Values.Look(ref Drafted, "drafted");
            Scribe_Values.Look(ref Fieldwork, "fieldwork");
        }
    }
}
