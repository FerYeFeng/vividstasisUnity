using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public sealed class RatingRecord
    {
        public string songId, title, baseTitle, difficulty;
        public bool backstage;
        public int originalId, difficultyIndex, score, exScore, lamp;
        public double constant, exPercent;
    }
    public sealed class RatingEntry
    {
        public RatingRecord record;
        public double value;
    }
    public sealed class RatingSummary
    {
        public RatingEntry[] best30, ex10;
        // The original stores rating in thousandths; display uses Total / 1000.
        public double normal, extra, completion;
        public double Total => normal+extra+completion;
    }
    public static class RatingState
    {
        public static int IndividualFont(double value)
        {
            double[] thresholds = { 0,2,5,8,10,12,13,14,15,16,17,18 };
            int selected = 0;
            for (int i = 0; i < thresholds.Length; i++) if (value >= thresholds[i]) selected = i;
            return selected;
        }
        static double Round(double value) => Math.Round(value,MidpointRounding.AwayFromZero);
        public static double Normal(int score,double constant,int lamp)
        {
            constant = Round(constant*10)/10;
            double value = score >= 1008000 ? constant+2.8 :
                score >= 1000000 ? (score-1000000)/10000d+constant+2 :
                score >= 980000 ? (score-980000)/20000d+constant+1 :
                score >= 950000 ? (score-950000)/60000d+constant+.5 :
                (score-950000)/50000d+constant+.5;
            value = Math.Max(0,value);
            if (score < 600000) value = 0;
            return value+lamp*.1;
        }
        public static double Ex(double percentage,double constant)
        {
            constant = Round(constant*10)/10;
            double value = percentage >= 1 ? 1 :
                percentage >= .99 ? (percentage-.99)*2+.98 :
                percentage >= .98 ? (percentage-.98)*3+.95 :
                percentage >= .96 ? (percentage-.96)*5+.85 :
                percentage >= .93 ? (percentage-.93)*5+.7 :
                percentage >= .9 ? (percentage-.9)*6.666666666666667+.5 :
                percentage >= .8 ? (percentage-.8)*2.5+.25 : 0;
            double scaledConstant = Round(constant/9*100)/10;
            return scaledConstant/10*value;
        }
        public static RatingSummary Calculate(IEnumerable<RatingRecord> records)
        {
            var usable = records.Where(record => record.songId != "plaudite" && record.songId != "n7").ToArray();
            var normal = usable.Select(record => new RatingEntry { record=record,value=Normal(record.score,record.constant,record.lamp)*1000 })
                .Where(entry => entry.value > 0).OrderByDescending(entry => entry.value)
                .ThenByDescending(entry => entry.record.score).ThenByDescending(entry => entry.record.lamp)
                .ThenByDescending(entry => entry.record.difficultyIndex).ThenBy(entry => entry.record.originalId).Take(30).ToArray();
            var ex = usable.Select(record => new RatingEntry { record=record,value=Ex(record.exPercent,record.constant)*1000 })
                .Where(entry => entry.value > 0).OrderByDescending(entry => entry.value)
                .ThenByDescending(entry => entry.record.exPercent).ThenByDescending(entry => entry.record.exScore)
                .ThenByDescending(entry => entry.record.difficultyIndex).ThenBy(entry => entry.record.originalId).Take(10).ToArray();
            var groups = usable.Where(record => {
                string title = record.baseTitle ?? record.title;
                return title != "N/A" && title != "Song Name" && title != "Tutorial" &&
                    title != "acta est fabula, plaudite" && title != "SUPERNOVA ~Life Cycle of a Star~";
            }).GroupBy(record => record.songId).ToArray();
            double completion = 0;
            foreach (var group in groups) {
                int divider = group.Any(record => record.difficultyIndex == 3) ? 4 : 3;
                double inherited = 0;
                // Higher-difficulty completion propagates down through lower difficulties.
                for (int difficulty = divider-1; difficulty >= 0; difficulty--) {
                    int score = group.Where(record => record.difficultyIndex == difficulty).Select(record => record.score).DefaultIfEmpty(0).Max();
                    double current = score >= 710000 ? Math.Pow((score-710000)/20000d,1.7005483074552052)/100/divider : 0;
                    inherited = Math.Max(inherited,current);
                    completion += inherited;
                }
            }
            return new RatingSummary {
                best30=normal,ex10=ex,
                normal=normal.Sum(entry => Round(entry.value))*1d/30,
                extra=ex.Sum(entry => Round(entry.value))*1d/10,
                completion=groups.Length == 0 ? 0 : completion*1000/groups.Length
            };
        }
    }
}
