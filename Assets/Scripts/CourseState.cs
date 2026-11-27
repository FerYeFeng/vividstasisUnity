using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    [Serializable] public sealed class CourseTrack { public int id, difficulty; }
    [Serializable] public sealed class CourseDefinition
    {
        public string id, name;
        public int rank;
        public bool horizon, hidden;
        public double life, regen;
        public double[] losses;
        public CourseTrack[] songs;

        public CourseDefinition ForProfile(double rating, int deaths)
        {
            var result = (CourseDefinition)MemberwiseClone();
            if (id == "scarlettrial1")
            {
                int tier = rating < 17000 ? 0 : rating < 18000 ? 1 : rating < 19000 ? 2 :
                    rating < 20000 ? 3 : rating < 20500 ? 4 : rating < 21000 ? 5 : rating < 21500 ? 6 : 7;
                result.life = new[] { 100d, 75, 60, 50, 40, 30, 20, 10 }[tier];
                result.regen = new[] { 20d, 15, 10, 10, 5, 2, 0, 0 }[tier];
            }
            if (id == "scarlettrial2")
            {
                double coefficient = Math.Round((21500 - Math.Max(17500, Math.Min(21500, rating))) / 100);
                double multiplier = deaths < 4 ? 1 : rating >= 21000 ?
                    (deaths == 4 ? 1.05 : deaths == 5 ? 1.1 : deaths == 6 ? 1.15 : deaths == 7 ? 1.2 : 1.4) :
                    (deaths == 4 ? 1.05 : deaths == 5 ? 1.1 : deaths == 6 ? 1.2 : deaths == 7 ? 1.4 : 1.6);
                result.life = (600 + coefficient * 15) * multiplier;
                result.losses = new[] { 0d, 1, 5, 25 };
            }
            return result;
        }
    }
    [Serializable] public sealed class CourseLibrary
    {
        public string[] regular, horizon;
        public CourseDefinition[] courses;
    }
    public enum CourseStatus { Running, Failed, Cleared, Abandoned }
    public sealed class CourseResult
    {
        public string title, difficulty;
        public int score, exScore, noteCount, maxCombo, early, late, timingCount;
        public int[] counts;
        public int[] detailedCounts;
        public double accuracy, xAccuracy, delay, deviation, health;
        public double? resultRating, resultExRating;
        public static CourseResult Capture(PlaySession play, string title, string difficulty, double health) =>
            new CourseResult {
                title = title, difficulty = difficulty, health = health,
                score = play.Score, exScore = play.ExScore, noteCount = play.chart.total,
                maxCombo = play.maxCombo, early = play.early, late = play.late,
                counts = (int[])play.counts.Clone(), detailedCounts = (int[])play.detailedCounts.Clone(),
                accuracy = play.Accuracy, xAccuracy = play.XAccuracy,
                timingCount = play.TimingSamples, delay = play.AverageDelay, deviation = play.TimingDeviation
            };
    }
    public sealed class CourseRun
    {
        public readonly CourseDefinition course;
        public readonly List<CourseResult> results = new List<CourseResult>();
        public int Index { get; private set; }
        public double Health { get; private set; }
        public double Maximum => course.horizon ? course.life : 100;
        public CourseStatus Status { get; private set; }
        public CourseTrack Track => course.songs[Index];
        public int TotalScore => results.Sum(result => result.score);
        public bool CanPause => Index == 0 && Status == CourseStatus.Running;
        public bool HasResult => results.Count > Index;
        double songStartHealth;
        int missChain;
        public CourseRun(CourseDefinition course)
        {
            if (course?.songs == null || course.songs.Length == 0) throw new ArgumentException("Empty course");
            this.course = course;
            Health = course.horizon ? course.life : 100;
            StartSong();
        }
        void StartSong()
        {
            // cc.Create adds Horizon regen on every entry, including the first song.
            if (course.horizon) Health += course.regen;
            songStartHealth = Health;
            missChain = 0;
        }
        public void RestartSong()
        {
            if (!CanPause || HasResult) return;
            Health = songStartHealth; missChain = 0;
        }
        public void Judge(Judge judge, bool hold)
        {
            if (Status != CourseStatus.Running || HasResult) return;
            double change;
            if (course.horizon)
                change = judge == VividUnity.Judge.ACritical ? 0 : -course.losses[(int)judge - 1];
            else
            {
                if (judge == VividUnity.Judge.Failed)
                {
                    change = -20 * new[] { 1d, .9, .8, .7, .65, .6, .55, .5 }[Math.Min(missChain, 7)];
                    missChain++;
                }
                else { change = .4 * new[] { 1d, 1, .7, .4 }[(int)judge]; missChain = 0; }
                if (hold) change *= .5;
            }
            Health += change;
            if (Health <= 0) { Health = 0; Status = CourseStatus.Failed; }
        }
        public void Finish(CourseResult result)
        {
            if (HasResult) return;
            result.health = Health;
            results.Add(result);
            if (Status == CourseStatus.Running && Index + 1 == course.songs.Length) Status = CourseStatus.Cleared;
        }
        public void Abandon() { if (Status == CourseStatus.Running) Status = CourseStatus.Abandoned; }
        public bool Advance()
        {
            if (!HasResult || Status != CourseStatus.Running) return false;
            Index++; StartSong(); return true;
        }
        public CourseResult Overall()
        {
            int timing = results.Sum(row => row.timingCount);
            double mean = timing == 0 ? 0 : results.Sum(row => row.delay * row.timingCount) / timing;
            double variance = timing == 0 ? 0 : results.Sum(row =>
                row.timingCount * (row.deviation * row.deviation + Math.Pow(row.delay - mean, 2))) / timing;
            return new CourseResult {
                title = "Overall", difficulty = course.name, score = TotalScore,
                exScore = results.Sum(row => row.exScore), noteCount = results.Sum(row => row.noteCount),
                maxCombo = results.Count == 0 ? 0 : results.Max(row => row.maxCombo),
                early = results.Sum(row => row.early), late = results.Sum(row => row.late),
                counts = Enumerable.Range(0, 5).Select(index => results.Sum(row => row.counts[index])).ToArray(),
                detailedCounts = Enumerable.Range(0, 7).Select(index => results.Sum(row =>
                    row.detailedCounts == null ? 0 : row.detailedCounts[index])).ToArray(),
                accuracy = results.Sum(row => row.accuracy), xAccuracy = results.Sum(row => row.xAccuracy),
                timingCount = timing, delay = mean, deviation = Math.Sqrt(Math.Max(0, variance)), health = Health,
                resultRating = results.Sum(row => row.resultRating ?? 0),
                resultExRating = results.Sum(row => row.resultExRating ?? 0)
            };
        }
    }
}
