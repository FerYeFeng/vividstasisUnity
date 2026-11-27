using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    [Serializable] public sealed class SoundscanReward
    {
        public int requirement, type;
        public double amount;
        public string key;
    }
    [Serializable] public sealed class SoundscanGate
    {
        public int requirement, song, grade, difficulty, decrypt, cost;
        public bool bypassable;
    }
    [Serializable] public sealed class SoundscanMap
    {
        public int id, maximum;
        public string name;
        public SoundscanReward[] rewards;
        public SoundscanGate[] gates;
    }
    [Serializable] public sealed class SoundscanChallenge
    {
        public int id, tier;
        public string description, shortDescription;
    }
    [Serializable] public sealed class SoundscanSubstitution
    {
        public int map, legacyIndex, rewardIndex, type;
        public double amount;
    }
    [Serializable] public sealed class SoundscanLibrary
    {
        public int[] order;
        public SoundscanMap[] maps;
        public SoundscanChallenge[] challenges;
        public double[] boostMultipliers, pathMultipliers, difficultyMultipliers, challengeMultipliers;
        public SoundscanSubstitution[] legacySubstitutions;
    }
    public sealed class SoundscanProgress
    {
        public readonly SoundscanMap Map;
        public int Progress { get; private set; }
        public int GateIndex { get; private set; }
        public int Reserve { get; private set; }
        public bool AtGate => GateIndex < Map.gates.Length && Progress == Map.gates[GateIndex].requirement;
        public bool Complete => Progress >= Map.maximum;
        public SoundscanProgress(SoundscanMap map, int progress, int gate, int reserve)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Progress = Math.Max(0, Math.Min(map.maximum, progress));
            GateIndex = Math.Max(0, Math.Min(map.gates.Length, gate));
            Reserve = Math.Max(0, reserve);
        }
        public SoundscanReward[] AddEp(int signedEp)
        {
            int previous = Progress;
            int cap = GateIndex < Map.gates.Length ? Map.gates[GateIndex].requirement : Map.maximum;
            int next = (int)Math.Min(cap, (long)Progress + Math.Abs((long)signedEp));
            int overflow = (int)Math.Min(int.MaxValue, Math.Max(0, (long)Progress + Math.Abs((long)signedEp) - cap));
            bool wasAtGate = AtGate;
            Progress = next;
            if (AtGate && !wasAtGate) Reserve = overflow;
            return Map.rewards.Where(reward => reward.requirement > previous && reward.requirement <= next).ToArray();
        }
        public SoundscanReward[] ClearGate(int earnedEp, bool failed, int achievedGrade)
        {
            if (!AtGate) throw new InvalidOperationException("No active Soundscan gate.");
            var gate = Map.gates[GateIndex];
            if (failed || (gate.grade >= 0 && achievedGrade > gate.grade)) return Array.Empty<SoundscanReward>();
            GateIndex++;
            int reserve = Reserve; Reserve = 0;
            return AddEp(checked(Math.Max(0, earnedEp) + reserve));
        }
        public bool Bypass(ref double points, out SoundscanReward[] rewards)
        {
            rewards = Array.Empty<SoundscanReward>();
            if (!AtGate || !Map.gates[GateIndex].bypassable || points < Map.gates[GateIndex].cost) return false;
            points -= Map.gates[GateIndex].cost;
            GateIndex++;
            int reserve = Reserve; Reserve = 0;
            rewards = AddEp(reserve);
            return true;
        }
    }
    public static class SoundscanRules
    {
        public static double Multiplier(SoundscanLibrary library, int path, int difficulty, int challenge)
        {
            double multiplier = library.pathMultipliers[path] + library.difficultyMultipliers[difficulty] - 1;
            if (path == 2) multiplier += library.challengeMultipliers[library.challenges[challenge].tier];
            return multiplier;
        }
        static int Round(double value) => checked((int)Math.Round(value, MidpointRounding.AwayFromZero));
        public static int EarnedEp(SoundscanLibrary library, int score, int misses, int goodsAndGreats,
            int criticals, double multiplier, int boost, int progressionPoints, bool arcade, bool failed, bool atGate)
        {
            double ep = (score + Math.Max(0d, score - 800000d)) / 100000;
            if (score > 700000) ep *= Math.Max(1, Math.Pow((score - 700000d) / 75000, 1.2)) / 2;
            ep = Math.Max(0, ep);
            if (!arcade && misses == 0) {
                ep += 3;
                if (goodsAndGreats == 0) {
                    ep += 3;
                    if (criticals == 0) ep += 3;
                }
            }
            int baseEp = Round(ep * 10);
            int pathEp = Round(baseEp * multiplier) - baseEp;
            int boostEp = boost == 0 ? 0 : Round((baseEp + pathEp) * (library.boostMultipliers[boost] - 1));
            int finalEp = arcade ? baseEp : Round((baseEp + pathEp + boostEp) * (1 + progressionPoints * .05));
            if (!failed) return finalEp;
            return atGate ? 0 : arcade ? -1 : -finalEp;
        }
    }
    [Serializable] public sealed class SoundscanChart
    {
        public int song, difficulty, constant;
    }
    [Serializable] public sealed class SoundscanPaths
    {
        public SoundscanChart[] charts;
        public int[] challenges;
        public int progress;
        public SoundscanChart At(int difficulty, int path) => charts[difficulty * 3 + path];
        public static SoundscanPaths Generate(IEnumerable<SoundscanChart> available, double progress, int challengeCount,
            Func<double> random)
        {
            var pool = available.Where(chart => chart.constant < 165 && chart.constant >= 0)
                .OrderBy(chart => chart.constant).ToArray();
            if (pool.Length == 0) throw new InvalidOperationException("The Soundscan chart pool is empty.");
            int[,] ranges = {{20,50,40,70},{50,80,70,110},{80,125,110,140},{125,150,140,165}};
            var result = new SoundscanPaths { charts = new SoundscanChart[12], challenges = new int[4] };
            double fraction = Math.Max(0, Math.Min(1, progress));
            for (int difficulty = 0; difficulty < 4; difficulty++) {
                for (int path = 0; path < 3; path++) {
                    int column = path == 0 ? 0 : 2;
                    double lower = ranges[difficulty,column] + (ranges[difficulty,column+1]-ranges[difficulty,column])*fraction/2;
                    double upper = ranges[difficulty,column] + (ranges[difficulty,column+1]-ranges[difficulty,column])*(fraction/2+.5);
                    int wanted = Math.Max(10, Math.Min(164, (int)Math.Round(lower+(upper-lower)*random(),MidpointRounding.AwayFromZero)));
                    bool encore = path == 0 ? difficulty == 3 : difficulty >= 2;
                    var allowed = pool.Where(chart => encore || chart.difficulty != 3).ToArray();
                    if (allowed.Length == 0) throw new InvalidOperationException("The Soundscan regular chart pool is empty.");
                    var constants = allowed.Select(chart => chart.constant).Distinct().ToArray();
                    var matching = constants.Where(value => path == 0 ? value <= wanted : value >= wanted).ToArray();
                    int chosen = matching.Length == 0 ? (path == 0 ? constants[0] : constants[constants.Length-1]) :
                        path == 0 ? matching[matching.Length-1] : matching[0];
                    var candidates = allowed.Where(chart => chart.constant == chosen).ToArray();
                    result.charts[difficulty*3+path] = candidates[Math.Min(candidates.Length-1,(int)(random()*candidates.Length))];
                }
                // The original uses floor(random(count - 1)); the final challenge is selected elsewhere.
                result.challenges[difficulty] = Math.Min(challengeCount-2,(int)(random()*(challengeCount-1)));
            }
            return result;
        }
    }
}
