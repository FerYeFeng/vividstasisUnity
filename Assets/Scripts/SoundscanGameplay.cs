using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    public sealed class OriginalSongAttempt
    {
        readonly GmlRuntime original;
        public string Outcome { get; private set; }
        public GmlObject SoundscanResult { get; private set; }
        public bool IsSoundscan { get; }
        public bool Settled => Outcome != null;
        public OriginalSongAttempt(GmlRuntime original, IDictionary<string, object> options)
        {
            this.original = original ?? throw new ArgumentNullException(nameof(original));
            OriginalSongLaunch.Apply(original.global, options);
            IsSoundscan = GmlRuntime.Truth(original.global["in_soundscan"]);
            if (IsSoundscan) original.global["soundscan_earned_ep"] = 0d;
        }
        public void Finish(string outcome, PlaySession session, int songId, string difficulty, double health)
        {
            if (Settled) return;
            if (outcome != "clear" && outcome != "fail" && outcome != "quit")
                throw new ArgumentOutOfRangeException(nameof(outcome));
            original.global["song_id_last"] = (double)songId;
            original.global["df_load"] = difficulty;
            original.global["currentscore"] = (double)session.Score;
            original.global["gamescore"] = (double)session.ExScore;
            original.global["gauge_hp"] = health;
            original.global["failed"] = outcome == "fail";
            // Settlement uses the retained room runtime: gates, boosts and save bindings are structured state.
            if (outcome != "quit") {
                SoundscanResult = SoundscanGameplay.Complete(original, session, outcome == "fail");
                BetweenspaceGameplay.Complete(original,session,difficulty);
            }
            Outcome = outcome;
        }
    }

    public static class SoundscanGameplay
    {
        public static void Initialize(GmlRuntime runtime, PlaySession session, double countIn = 1.5)
        {
            if (!GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "in_soundscan"))) return;
            runtime.BindHostNative("CreateChartTween");
            runtime.BindNative("precise_audio_get_length", _ => GmlRuntime.Number(
                GmlRuntime.Member(runtime.cc, "unity_audio_length")));
            runtime.cc["countin"] = countIn;
            runtime.cc["firstnotems"] = session.chart.notes.Length > 0 ? session.chart.notes.Min(note => note.time) * 1000 : 1500d;
            runtime.cc["notecount"] = (double)session.chart.total;
            runtime.cc["timings"] = new List<object> {35d, 70d, 110d, 150d, 200d};
            runtime.Invoke("unity_soundscan_init", runtime.cc);
            var windows = runtime.cc["timings"] as List<object>;
            if (windows == null) throw new InvalidOperationException("Original Soundscan timing table is missing.");
            session.SetTimingWindows(windows.Select(GmlRuntime.Number).ToArray());
        }

        public static int InputLane(GmlRuntime runtime, int lane, bool mirror)
        {
            bool reverse = GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "in_soundscan")) &&
                GmlRuntime.Number(GmlRuntime.Member(runtime.global, "soundscan_challenge")) == 24;
            return mirror != reverse ? 3 - lane : lane;
        }

        public static GmlObject Complete(GmlRuntime runtime, PlaySession session, bool failed)
        {
            if (!GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "in_soundscan"))) return null;
            var result = new GmlObject {
                { "acc_score", (double)session.Score }, { "count_miss", (double)session.counts[4] },
                { "count_early_good", (double)session.detailedCounts[0] },
                { "count_early_great", (double)session.detailedCounts[1] },
                { "count_early_crit", (double)session.detailedCounts[2] },
                { "count_late_crit", (double)session.detailedCounts[4] },
                { "count_late_great", (double)session.detailedCounts[5] },
                { "count_late_good", (double)session.detailedCounts[6] }
            };
            runtime.global["failed"] = failed;
            runtime.Invoke("unity_soundscan_results", result);
            return result;
        }

        public static double Step(GmlRuntime runtime, PlaySession session, double position, double length)
        {
            if (!GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "in_soundscan")))
                return GmlRuntime.Number(GmlRuntime.Member(runtime.cc, "song_speed"));
            if (length <= 0 || session.chart.total <= 0)
                return GmlRuntime.Number(GmlRuntime.Member(runtime.cc, "song_speed"));
            runtime.global["currentcombo"] = (double)session.combo;
            runtime.cc["cpos"] = position;
            runtime.cc["currentms"] = position * 1000;
            runtime.cc["unity_audio_length"] = length;
            runtime.Invoke("unity_soundscan_step", runtime.cc);
            return GmlRuntime.Number(GmlRuntime.Member(runtime.cc, "song_speed"));
        }
    }
}
