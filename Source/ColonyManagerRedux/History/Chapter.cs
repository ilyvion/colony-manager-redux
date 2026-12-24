// Chapter.cs
// Copyright Karel Kroeze, 2020-2020
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Collections;
using ilyvion.Laboratory.UI;

namespace ColonyManagerRedux;

public partial class History
{
    [HotSwappable]
    internal sealed class Chapter : IExposable
    {
        public ManagerJobHistoryChapterDef? def;
        public string? ChapterSuffix => def?.suffix;

        public Texture2D? _texture;
        public HistoryLabel label = new DirectHistoryLabel(string.Empty);
        internal CircularBuffer<int>[] counts;

        // Since targets don't change very often, they're stored in a sparse format of (pos, value). Once there are
        // [EntriesPerInterval] history values stored in [counts], the earliest ones start falling off. For the targets
        // to keep matching their position, they must be decremented by 1 for each new value added to [counts] at that
        // point. Once the *second* value's position in the buffer reaches 0, the *first* value should fall off, i.e.
        // be removed.
        //
        // This logic is currently all handled in Chapter.Add for the removal of "old" values and in the static
        // Chapter.TargetAt for calculating the "non-sparse" value at any given position from the sparse data.
        internal CircularBuffer<(int position, int target)>[] targets;
        public int entriesPerInterval = EntriesPerInterval;
        public ThingDefCountClass ThingDefCount = new();
        private int _observedMax = -1;
        private int _specificMax = -1;

        private Color _lineColor = DefaultLineColor;
        public Color LineColor
        {
            get => _lineColor;
            set => _lineColor = value;
        }

        public Chapter()
        {
            counts = BuildBuffers();
            targets = BuildTargetBuffers();
        }

        public Chapter(HistoryLabel label, int entriesPerInterval, Color color)
        {
            this.label = label;
            this.entriesPerInterval = entriesPerInterval;
            LineColor = color;
            counts = BuildBuffers();
            targets = BuildTargetBuffers();
        }

        public Chapter(ThingDefCountClass thingDefCount, int entriesPerInterval, Color color)
        {
            label = new DefHistoryLabel<ThingDef>(thingDefCount.thingDef);
            ThingDefCount = thingDefCount;
            this.entriesPerInterval = entriesPerInterval;
            LineColor = color;
            counts = BuildBuffers();
            targets = BuildTargetBuffers();
        }

        private CircularBuffer<int>[] BuildBuffers() =>
            [.. Periods.Select(_ => new CircularBuffer<int>(entriesPerInterval, [0]))];

        private CircularBuffer<(int position, int target)>[] BuildTargetBuffers() =>
            [.. Periods.Select(_ => new CircularBuffer<(int, int)>(entriesPerInterval, [(0, 0)]))];

        public Texture2D Texture
        {
            get
            {
                if (_texture == null)
                {
                    _texture = SolidColorMaterials.NewSolidColorTexture(LineColor);
                }

                return _texture;
            }
        }

        public int TrueMax
        {
            get => Mathf.Max(_observedMax, _specificMax, 1);
            set
            {
                _observedMax = value != 0 ? value : Max(Period.Day);
                _specificMax = value;
            }
        }

        internal GraphSeries? GraphSeries { get; set; }

        /// <summary>The saved name of the chapter's thing def, if that def isn't loaded.</summary>
        internal string? MissingThingDefName { get; private set; }

        public bool HasTargets(Period period) =>
            !targets[(int)period].IsEmpty && targets[(int)period].Any(t => t.target != 0);

        public void ExposeData()
        {
            Scribe_Defs.Look(ref def, "def");
            Scribe_Deep.Look(ref label, "label");
            Scribe_Values.Look(ref entriesPerInterval, "entriesPerInterval", 100);
            Scribe_Values.Look(ref _lineColor, "lineColor", Color.white);
            Scribe_Values.Look(ref ThingDefCount.count, "count");
            // The owner of the history removes chapters whose def isn't loaded.
            var missingThingDef = ScribeMissingUtility.LookDefOrMissingName(
                ref ThingDefCount.thingDef,
                "thingDef"
            );
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                MissingThingDefName = missingThingDef;
            }

            Scribe_Values.Look(ref _observedMax, "observedMax");
            Scribe_Values.Look(ref _specificMax, "specificMax");

            foreach (var period in Periods)
            {
                var count = counts[(int)period];
                var target = targets[(int)period];
                Utilities.Scribe_IntArray(ref count, period.ToString().UncapitalizeFirst());
                Utilities.Scribe_IntTupleArray(
                    ref target,
                    period.ToString().UncapitalizeFirst() + "Targets"
                );

                counts[(int)period] = count;
                targets[(int)period] = target;
            }

            ColonyManagerReduxMod.Instance.LogVerboseMessage(() =>
                $"{Scribe.mode} for history chapter {label}, day count: {counts[(int)Period.Day].Size}"
            );
        }

        // Resets this chapter's stored data back to its just-created state, without touching
        // its def/label/color, which are structural and tied to the job's configuration rather
        // than the historical data itself.
        public void Clear()
        {
            counts = BuildBuffers();
            targets = BuildTargetBuffers();
            _observedMax = -1;
            _specificMax = -1;
        }

        public void Add(int newCount, int newTarget, int tick)
        {
            foreach (var period in Periods)
            {
                if (tick % PeriodTickInterval(period) == 0)
                {
                    var page = counts[(int)period];
                    var pageTarget = targets[(int)period];

                    var shiftTargets = page.Size == page.Capacity;
                    page.PushBack(newCount);

                    // The new target's position already accounts for the evicted value, so only the targets stored
                    // before it are shifted.
                    if (shiftTargets)
                    {
                        for (var i = 0; i < pageTarget.Size; i++)
                        {
                            pageTarget[i] = (pageTarget[i].position - 1, pageTarget[i].target);
                        }
                        while (pageTarget.Size > 1 && pageTarget[1].position == 0)
                        {
                            pageTarget.PopFront();
                        }
                        if (pageTarget.Front().position < 0)
                        {
                            var (_, target) = pageTarget.Front();
                            pageTarget.PopFront();
                            pageTarget.PushFront((0, target));
                        }
                    }
                    if (pageTarget.Back().target != newTarget)
                    {
                        pageTarget.PushBack((page.Size - 1, newTarget));
                    }
                    if (Utilities.SafeAbs(newCount) > _observedMax)
                    {
                        _observedMax = Utilities.SafeAbs(newCount);
                    }
                }
            }
        }

        public (int count, int target) Last(Period period) =>
            (counts[(int)period].Back(), targets[(int)period].Back().target);

        public int Max(Period period, bool positive = true, bool showTargets = true)
        {
            var page = counts[(int)period];
            var pageTarget = targets[(int)period];
            return positive
                ? page.Append(showTargets ? pageTarget.Max(p => p.target) : 0).Max()
                : Utilities.SafeAbs(page.Min());
        }

        public int[] ValuesFor(Period period, int sign = 1)
        {
            var page = counts[(int)period];
            return [.. page.Select(v => Utilities.ApplySign(v, sign))];
        }

        public int[]? TargetsFor(Period period, int sign = 1)
        {
            if (!HasTargets(period))
            {
                return null;
            }

            var page = counts[(int)period];
            var pageTarget = targets[(int)period];
            var output = new int[page.Size];

            var currentPage = 0;
            var (_, target) = pageTarget[currentPage];
            for (var i = 0; i < output.Length; i++)
            {
                if (currentPage < pageTarget.Size - 1 && pageTarget[currentPage + 1].position <= i)
                {
                    currentPage++;
                    (_, target) = pageTarget[currentPage];
                }
                output[i] = Utilities.ApplySign(target, sign);
            }
            return output;
        }
    }
}
