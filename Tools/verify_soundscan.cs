using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class VerifySoundscan
{
    static int assertions;
    static void Check(bool ok, string message)
    {
        assertions++;
        if (!ok) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        try {
            var json = new JavaScriptSerializer();
            var library = json.Deserialize<SoundscanLibrary>(File.ReadAllText(
                Path.Combine(args[0], "Assets/StreamingAssets/Soundscan/soundscan.json")));
            var profile = json.Deserialize<ProfileDefinition>(File.ReadAllText(
                Path.Combine(args[0], "Assets/StreamingAssets/Profile/profile.json")));
            Check(library.maps.Length == 21 && library.order.Length == 18, "original map roster and order");
            Check(library.challenges.Length == 31 && library.challenges[30].tier == 6, "all challenge definitions");
            Check(library.maps.Sum(map => map.gates.Length) == 70, "all original gates");
            Check(library.maps.Sum(map => map.rewards.Length) == 178, "all original rewards");
            Check(library.legacySubstitutions.Length == 59, "legacy migration substitutions");
            Check(library.order.SequenceEqual(profile.soundscanOrder), "menu order matches original profile extraction");
            foreach (var map in library.maps) {
                var original = profile.soundscanMaps.Single(item => item.id == map.id);
                Check(map.name == original.name && map.maximum == original.maximum, "map title and actual maximum " + map.id);
                Check(map.rewards.Length == original.rewards.Length, "reward count " + map.id);
                for (int index = 0; index < map.rewards.Length; index++) {
                    var reward = map.rewards[index]; var expected = original.rewards[index];
                    Check(reward.type == expected.type && reward.requirement == expected.requirement &&
                        reward.amount == expected.amount, "original reward threshold/type/amount " + map.id + "/" + index);
                }
                foreach (var gate in map.gates)
                    Check(gate.requirement > 0 && gate.requirement <= map.maximum &&
                        gate.song >= 0 && gate.grade >= -1 && gate.difficulty >= -1 &&
                        gate.difficulty <= 3 && gate.decrypt >= -1, "gate definition " + map.id);
            }
            Check(library.maps[0].rewards[3].key == "soundscanner", "string title reward retained");
            var intro = library.maps[0];
            Check(intro.gates[0].song == 133 && intro.gates[0].grade == 8 &&
                intro.gates[0].cost == 2000, "original intro gate requirements");
            var progress = new SoundscanProgress(intro, 0, 0, 0);
            Check(progress.AddEp(10000).Length == 5 && progress.Progress == 9000 &&
                progress.AtGate && progress.Reserve == 1000, "EP caps at gate and reserves overflow");
            Check(progress.ClearGate(200, false, 9).Length == 0 && progress.GateIndex == 0 &&
                progress.Reserve == 1000, "grade failure preserves gate and reserve");
            Check(progress.ClearGate(200, true, 0).Length == 0 && progress.AtGate, "gameplay failure cannot clear gate");
            Check(progress.ClearGate(200, false, 8).Length == 1 && progress.Progress == 10200 &&
                progress.GateIndex == 1 && progress.Reserve == 0, "gate success restores reserve and awards crossed reward");
            Check(progress.AddEp(100000).Length == 1 && progress.Complete && progress.Progress == 12000,
                "map completion caps EP and emits remaining reward once");
            Check(progress.AddEp(10).Length == 0, "completed reward is not repeated");
            progress = new SoundscanProgress(intro, 0, 0, 0);
            Check(progress.AddEp(-4000).Length == 3 && progress.Progress == 4000,
                "non-gate failure retains earned EP as original update_ep does");
            progress = new SoundscanProgress(intro, 9000, 0, 1000);
            double points = 1999;
            Check(!progress.Bypass(ref points, out var rewards) && points == 1999 && progress.AtGate,
                "insufficient points cannot bypass");
            points = 2000;
            Check(progress.Bypass(ref points, out rewards) && points == 0 && progress.Progress == 10000 &&
                rewards.Length == 1, "bypass spends original cost and releases reserve");
            var unbeatable = new SoundscanProgress(library.maps[4], 16500, 2, 100);
            points = 1000000;
            Check(!unbeatable.Bypass(ref points, out rewards) && points == 1000000,
                "infinite-cost gate cannot be bypassed");
            Check(Math.Abs(SoundscanRules.Multiplier(library, 2, 3, 30) - 3.65) < 1e-9,
                "challenge multiplier adds path, difficulty and tier contributions");
            Check(SoundscanRules.Multiplier(library, 0, 0, 30) == 1, "light path ignores challenge");
            Check(SoundscanRules.EarnedEp(library, 0, 0, 0, 0, 1, 0, 0, false, false, false) == 90,
                "perfect-judgement bonuses at zero score");
            Check(SoundscanRules.EarnedEp(library, 700000, 1, 1, 1, 1, 0, 0, false, false, false) == 70,
                "700000 score uses original lower EP branch");
            Check(SoundscanRules.EarnedEp(library, 700000, 1, 1, 1, 1.3, 1, 2, false, false, false) == 120,
                "path, ticket and medal boosts round at original stages");
            Check(SoundscanRules.EarnedEp(library, 700000, 1, 1, 1, 1, 0, 0, false, true, false) == -70,
                "negative EP identifies failed regular route");
            Check(SoundscanRules.EarnedEp(library, 700000, 1, 1, 1, 1, 0, 0, false, true, true) == 0,
                "gate failure awards zero EP");
            Check(SoundscanRules.EarnedEp(library, 700000, 0, 0, 0, 2, 3, 10, true, false, false) == 70,
                "arcade excludes judgement, path, ticket and medal bonuses");
            Check(SoundscanRules.EarnedEp(library, 700000, 0, 0, 0, 2, 3, 10, true, true, false) == -1,
                "arcade failure sentinel");
            Console.WriteLine("PASS: " + assertions + " Soundscan data, rewards, gates and EP assertions.");
        }
        catch (Exception e) { Console.WriteLine("FAIL: " + e); Environment.ExitCode = 1; }
    }
}
