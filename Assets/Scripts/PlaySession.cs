using System;
using System.Collections.Generic;

namespace VividUnity
{
    public enum Judge { ACritical, Critical, Great, Good, Failed }
    [Flags] public enum HitVisual { None = 0, Indicator = 1, Squares = 2, Diamonds = 4 }

    public sealed class PlaySession
    {
        public readonly Chart chart;
        public readonly int[] counts = new int[5];
        public readonly int[] detailedCounts = new int[7];
        public readonly byte[] states;
        readonly int[] pieces;
        readonly bool[] tailJudged;
        readonly bool[] holdHeld;
        public bool HoldHeld(int index) => holdHeld[index];
        readonly double[] lastHeld = { double.NegativeInfinity, double.NegativeInfinity,
            double.NegativeInfinity, double.NegativeInfinity };
        public int combo, maxCombo, resolved, early, late;
        public double weight;
        public Action<Note, Judge, double, bool> onJudge;
        public Action<Note, Judge, double, bool, HitVisual> onEffect;
        public int Score => (int)Math.Round(chart.total == 0 ? 0 : weight * 1000000 / chart.total);
        public int ExScore => 3 * counts[0] + 2 * counts[1] + counts[2];
        public double Accuracy => resolved == 0 ? 100 : (weight - counts[0] * .01) / resolved * 100;
        public double XAccuracy => resolved == 0 ? 100 : weight / resolved / 1.01 * 100;
        public double AverageDelay => timingCount == 0 ? 0 : timingSum / timingCount * 1000;
        public double TimingDeviation => timingCount == 0 ? 0 :
            Math.Sqrt(Math.Max(0, timingSquares / timingCount - Math.Pow(timingSum / timingCount, 2))) * 1000;
        public bool Complete => resolved >= chart.total;
        readonly int[][] queues = new int[7][];
        readonly int[] next = new int[7];
        readonly bool[] blocked = new bool[7];
        readonly List<int> activeHolds = new List<int>();
        public IReadOnlyList<int> ActiveHolds => activeHolds;
        readonly double[] autoplayPressUntil = { double.NegativeInfinity, double.NegativeInfinity,
            double.NegativeInfinity, double.NegativeInfinity };
        public int AutoplayHeldMask { get; private set; }
        int timingCount;
        public int TimingSamples => timingCount;
        double timingSum, timingSquares;
        static readonly double[] weights = { 1.01, 1, .75, .5, 0 };
        static readonly double[] defaultTimings = { .035, .070, .110, .150, .200 };
        readonly double[] timings = (double[])defaultTimings.Clone();
        bool rebuilding;
        public int Revision { get; private set; }

        public void SetTimingWindows(IReadOnlyList<double> milliseconds)
        {
            if (milliseconds == null || milliseconds.Count != timings.Length)
                throw new ArgumentException("Five timing windows are required.", nameof(milliseconds));
            for (int i = 0; i < timings.Length; i++)
                if (double.IsNaN(milliseconds[i]) || double.IsInfinity(milliseconds[i]) || milliseconds[i] <= 0 ||
                    i > 0 && milliseconds[i] < milliseconds[i - 1])
                    throw new ArgumentException("Timing windows must be finite, positive and ordered.", nameof(milliseconds));
            for (int i = 0; i < timings.Length; i++) timings[i] = milliseconds[i] / 1000;
        }

        public PlaySession(Chart chart)
        {
            this.chart = chart;
            states = new byte[chart.notes.Length];
            pieces = new int[chart.notes.Length];
            tailJudged = new bool[chart.notes.Length];
            holdHeld = new bool[chart.notes.Length];
            var lists = new List<int>[7];
            for (int lane = 0; lane < 7; lane++) lists[lane] = new List<int>();
            for (int i = 0; i < chart.notes.Length; i++)
            {
                var note = chart.notes[i];
                lists[note.Wide ? 4 + note.lane : note.lane].Add(i);
            }
            for (int lane = 0; lane < 7; lane++) queues[lane] = lists[lane].ToArray();
        }

        public static Judge Timing(double error) => Timing(error, defaultTimings);

        static Judge Timing(double error, double[] windows)
        {
            double distance = Math.Abs(error);
            if (distance <= windows[0]) return Judge.ACritical;
            if (distance <= windows[1]) return Judge.Critical;
            if (distance <= windows[2]) return Judge.Great;
            if (distance <= windows[3] || (error > 0 && distance <= windows[4])) return Judge.Good;
            return Judge.Failed;
        }

        void Apply(Note note, Judge judge, double error, bool sound, HitVisual visual = HitVisual.None)
        {
            counts[(int)judge]++;
            if (judge == Judge.ACritical) detailedCounts[3]++;
            else if (judge < Judge.Failed)
                detailedCounts[(error < 0 ? 3 - (int)judge : 3 + (int)judge)]++;
            resolved++;
            weight += weights[(int)judge];
            if (judge == Judge.Failed) combo = 0;
            else if (judge != Judge.Good) combo++;
            maxCombo = Math.Max(maxCombo, combo);
            if (judge != Judge.ACritical && judge != Judge.Failed)
            {
                if (error < 0) early++; else late++;
            }
            if (!rebuilding)
            {
                onJudge?.Invoke(note, judge, error, sound);
                onEffect?.Invoke(note, judge, error, sound, visual);
            }
        }

        void RecordTiming(double error)
        {
            timingCount++;
            timingSum += error;
            timingSquares += error * error;
        }

        Note Head(int lane) => next[lane] < queues[lane].Length ?
            chart.notes[queues[lane][next[lane]]] : null;

        void BeginHold(Note note, bool hit)
        {
            states[note.index] = 1;
            activeHolds.Add(note.index);
            if (!hit)
            {
                tailJudged[note.index] = true;
                Apply(note, Judge.Failed, -timings[4], false);
            }
        }

        public void Update(double now, int heldMask, int downMask, bool autoplay)
        {
            for (int lane = 0; lane < 4; lane++)
                if ((heldMask & (1 << lane)) != 0) lastHeld[lane] = now;

            // The original expires every lane first, snapshots cross-lane blocking,
            // then accepts at most one new press per logical lane in this frame.
            Array.Clear(blocked, 0, blocked.Length);
            for (int lane = 0; lane < 7; lane++)
            {
                Note note;
                while ((note = Head(lane)) != null)
                {
                    Judge judge = autoplay ? Judge.ACritical : Judge.Failed;
                    double limit = autoplay ? 0 : note.kind == 2 ? timings[3] : timings[4];
                    if (note.Mine)
                    {
                        double heldTime = lastHeld[note.lane];
                        if (note.Wide) heldTime = Math.Max(heldTime, lastHeld[note.lane + 1]);
                        judge = heldTime < note.time - timings[0] ? Judge.ACritical : Judge.Failed;
                        limit = judge == Judge.ACritical ? timings[0] : double.NegativeInfinity;
                    }
                    if (now < note.time + limit) break;
                    if (autoplay && !note.Mine)
                        for (int column = 0; column < 4; column++)
                            if ((note.InputMask & (1 << column)) != 0)
                                autoplayPressUntil[column] = Math.Max(autoplayPressUntil[column],
                                    note.kind == 2 ? note.end : now + .1);
                    states[note.index] = 2;
                    HitVisual visual = note.Mine ? HitVisual.None :
                        autoplay ? HitVisual.Indicator | HitVisual.Squares | HitVisual.Diamonds : HitVisual.Indicator;
                    Apply(note, judge, autoplay || note.Mine ? 0 : limit, autoplay && !note.Mine, visual);
                    if (note.kind == 0 || note.kind == 8) RecordTiming(autoplay ? 0 : limit);
                    if (note.kind == 2) BeginHold(note, autoplay);
                    next[lane]++;
                }
                if (lane >= 4)
                {
                    var wide = Head(lane);
                    var left = Head(lane - 4);
                    var right = Head(lane - 3);
                    blocked[lane - 4] |= wide != null && (left == null || wide.time <= left.time);
                    blocked[lane - 3] |= wide != null && (right == null || wide.time <= right.time);
                    blocked[lane] = wide == null || (left != null && wide.time > left.time) ||
                        (right != null && wide.time > right.time);
                }
            }

            if (!autoplay)
                for (int lane = 0; lane < 7; lane++)
                {
                    var note = Head(lane);
                    if (note == null || note.Mine || blocked[lane] || (downMask & note.InputMask) == 0) continue;
                    double distance = note.time - now;
                    bool hit = note.kind == 2 ? distance <= timings[3] :
                        note.kind == 1 ? distance <= timings[4] : Math.Abs(distance) <= timings[4];
                    if (!hit) continue;
                    Judge judge = note.kind == 1 || note.kind == 2 ? Judge.ACritical : Timing(-distance, timings);
                    states[note.index] = 2;
                    Apply(note, judge, -distance, true,
                        HitVisual.Indicator | HitVisual.Squares | HitVisual.Diamonds);
                    if (note.kind == 0 || note.kind == 8) RecordTiming(-distance);
                    if (note.kind == 2) BeginHold(note, true);
                    next[lane]++;
                }

            for (int lane = 0; lane < 4; lane++)
                for (int holdIndex = 0; holdIndex < activeHolds.Count; holdIndex++)
                {
                    int i = activeHolds[holdIndex];
                    var note = chart.notes[i];
                    if (note.lane != lane || states[i] != 1) continue;
                    bool held = autoplay || (heldMask & note.InputMask) != 0;
                    holdHeld[i] = held;
                    while (pieces[i] < note.parts)
                    {
                        double due = note.time + (pieces[i] + 1) * note.tick;
                        if (held && now >= due)
                        {
                            pieces[i]++;
                            Apply(note, Judge.ACritical, 0, false, HitVisual.Diamonds);
                        }
                        else if (!held && now > due + timings[4])
                        {
                            pieces[i]++;
                            Apply(note, Judge.Failed, now - due, false, HitVisual.Indicator);
                        }
                        else break;
                    }
                    if (!tailJudged[i] && ((!held && now >= note.time) || now >= note.end))
                    {
                        tailJudged[i] = true;
                        var tail = held || now >= note.end - timings[3] ? Judge.ACritical : Judge.Good;
                        Apply(note, tail, now - note.end, false, tail == Judge.ACritical ?
                            HitVisual.Indicator | HitVisual.Squares | HitVisual.Diamonds : HitVisual.Indicator);
                    }
                    if (tailJudged[i] && pieces[i] == note.parts && now >= note.end) states[i] = 2;
                }
            activeHolds.RemoveAll(i => states[i] == 2);
            AutoplayHeldMask = 0;
            for (int lane = 0; lane < 4; lane++)
                if (autoplay && now < autoplayPressUntil[lane]) AutoplayHeldMask |= 1 << lane;
                else if (!autoplay) autoplayPressUntil[lane] = double.NegativeInfinity;
        }

        public void RebuildAutoplay(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) return;
            Revision++;
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(detailedCounts, 0, detailedCounts.Length);
            Array.Clear(states, 0, states.Length);
            Array.Clear(pieces, 0, pieces.Length);
            Array.Clear(tailJudged, 0, tailJudged.Length);
            Array.Clear(holdHeld, 0, holdHeld.Length);
            Array.Clear(next, 0, next.Length);
            Array.Clear(blocked, 0, blocked.Length);
            for (int lane = 0; lane < lastHeld.Length; lane++)
            {
                lastHeld[lane] = double.NegativeInfinity;
                autoplayPressUntil[lane] = double.NegativeInfinity;
            }
            activeHolds.Clear();
            combo = maxCombo = resolved = early = late = 0;
            weight = timingSum = timingSquares = 0;
            timingCount = 0;
            AutoplayHeldMask = 0;
            rebuilding = true;
            try { Update(Math.Max(0, now), 0, 0, true); }
            finally { rebuilding = false; }
        }
    }
}
