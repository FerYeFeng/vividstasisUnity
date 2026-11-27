using System;

namespace VividUnity
{
    public struct ResultReward
    {
        public double pointsBase, batteryBase, pointsMultiplier, batteryMultiplier;
        public int points, battery;
    }
    public static class ResultsState
    {
        public static int Grade(int score)
        {
            int[] limits = { 1010000,1009000,1008000,1004000,1000000,990000,980000,950000,900000,850000,800000,600000 };
            for (int i = 0; i < limits.Length; i++) if (score >= limits[i]) return i;
            return 12;
        }
        public static string GradeName(int index) =>
            new[] { "VS","V+","V","SS+","SS","S+","S","AA","A","B","C","D","E" }[index];
        public static double ScoreAt(int score, double elapsed, double duration)
            => ScoreBetween(score / 2d, score, elapsed, duration);
        public static double ScoreBetween(double from, int score, double elapsed, double duration)
        {
            double t = duration <= 0 ? 1 : Math.Max(0, Math.Min(1, elapsed / duration));
            return score + (from - score) * Math.Pow(1 - t, 5);
        }
        public static string ScoreText(double value) =>
            ((int)Math.Round(value, MidpointRounding.AwayFromZero)).ToString("D6",
                System.Globalization.CultureInfo.InvariantCulture);
        public static string GroupedScore(double value) =>
            Math.Round(value, MidpointRounding.AwayFromZero).ToString("#,0",
                System.Globalization.CultureInfo.InvariantCulture);
        public static ResultReward Reward(int score, double constant, double length, int[] counts,
            int boost, bool autoplay, double medal, int accessibility,
            double pointsCap = double.PositiveInfinity, double batteryCap = double.PositiveInfinity)
        {
            double ninety = Math.Max(0, (score - 900000) / 5000d);
            double points = Math.Round((Math.Pow(Math.Max(0, (score - 500000) / 2000d), 1.2) / 20 +
                25 + Math.Max(0, constant + 1) * 2 + ninety) *
                Math.Max(0, Math.Min(4, (length - 90) / 44)) * 2.5, MidpointRounding.AwayFromZero);
            double battery = 5 + Math.Pow(Math.Max(0, (score - 500000) / 50000d) * 2, 1.175) + ninety / 2;
            if (counts[4] == 0) {
                battery += 5;
                if (counts[2] == 0 && counts[3] == 0) {
                    battery += 10;
                    if (counts[1] == 0) battery += 15;
                }
            }
            double pm = boost == 1 ? 2 + medal : boost == 2 ? 1 : 1.5 + medal / 2;
            double bm = boost == 2 ? 2 + medal : boost == 1 ? 1 : 1.5 + medal / 2;
            double factor = Math.Pow(2, accessibility) * (autoplay ? .5 : 1);
            double finalPoints = points * pm * factor, finalBattery = battery * bm * factor;
            if (accessibility > 0) {
                finalPoints = Math.Min(finalPoints, pointsCap);
                finalBattery = Math.Min(finalBattery, batteryCap);
            }
            return new ResultReward { pointsBase = points, batteryBase = battery, pointsMultiplier = pm,
                batteryMultiplier = bm, points = (int)Math.Round(finalPoints, MidpointRounding.AwayFromZero),
                battery = (int)Math.Round(finalBattery, MidpointRounding.AwayFromZero) };
        }
    }
}
