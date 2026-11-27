using System.Collections.Generic;

namespace VividUnity
{
    public static class OriginalSongLaunch
    {
        public static void ApplyMetadata(IDictionary<string,object> globals, Song song, ChartInfo chart,
            int songId, int difficulty)
        {
            var effective=song.ForChart(chart);
            globals["songname"]=effective.title;
            globals["songartist"]=effective.artist;
            globals["song_id_last"]=(double)songId;
            globals["songselect_difficulty"]=(double)difficulty;
            globals["songdifficulty"]=chart.level;
            globals["songdifficultyconstant"]=(double)chart.constant;
            globals["note_designer"]=chart.designer;
            globals["ch_load"]=song.id;
            globals["df_load"]=chart.difficulty;
            globals["loadjacket"]="selected_jacket";
            globals["resultsdiff"]=globals["noteoffset"]=0d;
        }
        public static Dictionary<string, object> ShatterOptions(object song, object supplied)
        {
            var options = supplied is Dictionary<string, object> map ?
                new Dictionary<string, object>(map) : new Dictionary<string, object>();
            options["boundary_shatter"] = true;
            options["__original_song"] = song;
            if (GmlRuntime.Member(options, "clear_room") == null)
                options["clear_room"] = "scene_songselect_old_shatter";
            if (GmlRuntime.Member(options, "force_chart") == null) {
                string difficulty = GmlRuntime.String(GmlRuntime.Member(song, "difficulty_name"));
                options["force_chart"] = difficulty == " " ? "SHATTER" : difficulty;
            }
            return options;
        }
        public static void Apply(IDictionary<string, object> globals, IDictionary<string, object> options)
        {
            object Option(string name, object fallback) =>
                options != null && options.TryGetValue(name, out var value) && value != null ? value : fallback;

            // Match start_song defaults even when the previous original room retained another mode.
            globals["in_betweenspace"] = Option("betweenspace", false);
            globals["in_soundscan"] = Option("soundscan", false);
            globals["course_mode"] = Option("course", false);
            foreach (string name in new[] { "obscure_info", "skip_results", "skip_results_transition",
                "skip_fc_indicator", "actually_skip_results" })
                globals[name] = Option(name, false);
            globals["results_room"] = Option("results_room", "scene_results_2023");
            globals["gameplay_room"] = Option("gameplay_room", "");
            globals["boundary_shatter"] = Option("boundary_shatter", false);
            globals["song_shatter"] = globals["boundary_shatter"];
            globals["started_song"] = true;
            if (options != null && options.TryGetValue("decrypt_style", out var style) && style != null)
                globals["decrypt_mode"] = style;

            object clear = Option("clear_room", "scene_songselect_old");
            object fail = Option("fail_room", clear);
            globals["room_after_song"] = new Dictionary<string, object> {
                { "clear", clear }, { "fail", fail }, { "quit", Option("quit_room", fail) }
            };
        }

        public static string ReturnRoom(IDictionary<string, object> options, string outcome)
        {
            var globals = new Dictionary<string, object>();
            Apply(globals, options);
            return GmlRuntime.String(GmlRuntime.Member(globals["room_after_song"], outcome));
        }
    }
}
