using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VividUnity
{
    public sealed class OriginalSelectionBridge
    {
        static readonly string[] statKeys = {
            "normalNotes", "holdNotes", "bumpers", "holdPieces", "noteCount",
            "multiNoteCount", "averageDensity", "peakDensity", "jackStat", "chainStat"
        };
        readonly SelectionData selection;
        readonly Dictionary<string, Song> songs;
        readonly Dictionary<string, OriginalChartStats> stats;
        readonly Dictionary<string, Dictionary<string, object>> chartData = new Dictionary<string, Dictionary<string, object>>();
        readonly Dictionary<string, string> audioPaths = new Dictionary<string, string>();
        readonly Dictionary<string, double> audioLengths = new Dictionary<string, double>();
        readonly Func<ChartInfo, Chart> loadChart;

        public OriginalSelectionBridge(Catalog catalog, SelectionData selection, Func<ChartInfo, Chart> loadChart)
        {
            this.selection = selection; this.loadChart = loadChart;
            songs = catalog.songs.ToDictionary(song => song.id);
            stats = selection.stats.ToDictionary(stat => stat.file);
            foreach (var metadata in selection.songs) {
                if (!songs.TryGetValue(metadata.id, out var song)) continue;
                foreach (var difficulty in song.charts) {
                    int index = RhythmApp.DiffIndex(difficulty.difficulty);
                    var variant = song.ForChart(difficulty);
                    AddAudio("unity_audio_" + metadata.originalId + "_" + index, variant.audio, variant.duration);
                    AddAudio("unity_preview_" + metadata.originalId + "_" + index, variant.preview, 0);
                }
            }
        }
        void AddAudio(string name, string path, double duration)
        {
            audioPaths[name] = path;
            audioLengths[name] = duration;
        }
        public string AudioPath(string name) => audioPaths.TryGetValue(name, out var path) ? path : null;
        public double? AudioLength(string name) => audioLengths.TryGetValue(name, out double length) && length > 0 ?
            length : (double?)null;

        public void Bind(GmlRuntime runtime, Func<string, string, object, object> read)
        {
            var list = (List<object>)runtime.global["song_list"];
            void UpdateAssets()
            {
                foreach (var metadata in selection.songs) {
                    if (!songs.TryGetValue(metadata.id, out var song) ||
                        !(list[metadata.originalId] is Dictionary<string, object> entry)) continue;
                    entry["unlock"] = new Dictionary<string, object> {
                        {"hidden", false}, {"per_difficulty", false}, {"hint", ""}, {"enc_hint", ""}
                    };
                    entry["sort_artists"] = metadata.artists.Select(value => (object)value).ToList();
                    entry["jacket"] = "unity_jacket_" + metadata.originalId;
                    int normal = RhythmApp.DiffIndex(song.charts[0].difficulty);
                    entry["audio_id"] = "unity_audio_" + metadata.originalId + "_" + normal;
                    entry["preview_id"] = "unity_preview_" + metadata.originalId + "_" + normal;
                    if (GmlRuntime.Member(entry, "enc_data") is Dictionary<string, object> encore) {
                        encore["audio_id"] = "unity_audio_" + metadata.originalId + "_3";
                        encore["preview_id"] = "unity_preview_" + metadata.originalId + "_3";
                        encore["jacket"] = "unity_jacket_" + metadata.originalId + "_3";
                        encore["sort_artists"] = metadata.encoreArtists.Select(value => (object)value).ToList();
                    }
                    if (GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "op_access_unlockallsongs")))
                        entry["show_encore"] = song.charts.Any(chart => chart.difficulty == "ENCORE");
                }
            }
            // Original song-select Create calls this again; retain its metadata before mapping assets.
            object backstages = runtime.global["create_song_backstages"];
            runtime.BindHostFunction("create_song_backstages", args => {
                var result = runtime.Invoke(backstages, runtime.global, args);
                UpdateAssets();
                return result;
            });
            UpdateAssets();
            foreach (string key in new[] {"pack", "song", "song_diff", "difficulty", "difficulty2", "min_level", "max_level"}) {
                string name = "last_freeplay_" + key;
                if (!runtime.global.ContainsKey(name))
                    runtime.global[name] = read("profile", name, key == "max_level" ? 26d : 0d);
            }
            runtime.global["force_song_select"] = -1d;
            int sort = (int)GmlRuntime.Number(read("profile", "sort_type", 0d));
            runtime.global["sort_type"] = (double)(sort / 2);
            runtime.global["sort_reverse"] = sort % 2 != 0;
            string favourites = GmlRuntime.String(read("profile", "favourite_songs", ""));
            runtime.global["favourite_songs"] = favourites.Split(',').Where(value =>
                int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                .Select(value => (object)double.Parse(value, CultureInfo.InvariantCulture)).ToList();
            runtime.global["daily_boost_songs"] = new List<object>();
            runtime.global["highscores"] = new Dictionary<string, object> {
                {"normal", list.Select((entry, id) => (object)Enumerable.Range(0, 5).Select(d => (object)new Dictionary<string, object> {
                    {"score", read(id.ToString(CultureInfo.InvariantCulture), Difficulty(d), 0d)},
                    {"max_combo", read(id.ToString(CultureInfo.InvariantCulture), Difficulty(d) + "_MAXCOMBO", 0d)},
                    {"lamp", read(id.ToString(CultureInfo.InvariantCulture), Difficulty(d) + "_COMBO", 0d)}
                }).ToList()).ToList()}
            };
            runtime.BindHostFunction("parseSongData", args => {
                var chart = FindChart(GmlRuntime.String(args[0]), GmlRuntime.String(args[1]));
                if (chart == null || !stats.TryGetValue(chart.file, out var stat)) return null;
                if (!chartData.TryGetValue(chart.file, out var data)) {
                    data = new Dictionary<string, object>();
                    for (int i = 0; i < statKeys.Length; i++) data[statKeys[i]] = stat.values[i];
                    data["hasMods"] = loadChart(chart).hasGimmicks;
                    chartData.Add(chart.file, data);
                }
                return new Dictionary<string, object>(data);
            });
            runtime.BindHostFunction("LoadSongModValue", args => {
                var chart = FindChart(GmlRuntime.String(args[0]), GmlRuntime.String(args[1]));
                return chart != null && stats.TryGetValue(chart.file, out var stat) ? stat.weight : 0d;
            });
            runtime.Invoke("create_song_packs", runtime.global);
        }
        ChartInfo FindChart(string id, string difficulty) => songs.TryGetValue(id, out var song) ?
            song.charts.FirstOrDefault(chart => chart.difficulty == difficulty ||
                difficulty == "BACKSTAGE" && chart.difficulty == "ENCORE") : null;
        static string Difficulty(int index) => new[] {"OPENING", "MIDDLE", "FINALE", "ENCORE", "PRELUDE"}[index];
    }
}
