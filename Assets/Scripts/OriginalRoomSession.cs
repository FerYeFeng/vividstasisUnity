using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    [Serializable] public sealed class OriginalRoomEntries { public OriginalRoomEntry[] rooms; }
    [Serializable] public sealed class OriginalRoomEntry
    {
        public string name, creationCode;
        public int width, height;
        public OriginalRoomInstance[] instances;
    }
    [Serializable] public sealed class OriginalRoomInstance
    {
        public string obj, creationCode, preCreateCode;
        public double x, y, scaleX, scaleY, rotation, color, depth;
    }
    public sealed class OriginalRoomSession
    {
        readonly GmlLibrary library;
        readonly OriginalRoomEntries rooms;
        readonly Dictionary<string, object> carry = new Dictionary<string, object>();
        public GmlRuntime Runtime { get; private set; }
        public Action<GmlRuntime> Configure;
        public Action<string> RoomRequested;
        public Action<int, int, object> SongRequested;
        public Func<int, bool, bool> Input;
        public Func<int, bool> Released;
        public Func<string, object[], object> Audio;
        public Func<string, string, object, object> Read;
        public Action<string, string, object> Write;
        public Action<string, string> Delete;
        public Func<string, bool> DeleteFile;
        public Action<GmlRuntime> LoadLayers;
        public ExplorationCatalog Exploration;
        string pendingRoom;
        object[] pendingSong;
        double clock;
        public OriginalRoomSession(GmlLibrary library, OriginalRoomEntries rooms)
        {
            this.library = library;
            this.rooms = rooms;
        }
        public bool Supports(string room) => rooms.rooms.Any(entry => entry.name == room);
        public void ResetExplorationEntry()
        {
            foreach (string key in new[] {"c0_position","warp_tag","seperate_betweenspace","scape_crystals_earned"}) {
                carry.Remove(key);
                Runtime?.global.Remove(key);
            }
            carry["seperate_betweenspace"] = false;
            carry["scape_crystals_earned"] = 0d;
        }
        static bool CopyState(object value, Dictionary<object, object> visited, out object copy)
        {
            copy = value;
            if (value == null || value is string || value is double || value is bool) return true;
            if (value is GmlObject instance && instance.type != null) return false;
            if (visited.TryGetValue(value, out copy)) return true;
            if (value is Dictionary<string, object> map) {
                var result = new Dictionary<string, object>();
                visited[value] = result;
                foreach (var pair in map) {
                    if (!CopyState(pair.Value, visited, out var item)) return false;
                    result[pair.Key] = item;
                }
                copy = result; return true;
            }
            if (value is List<object> list) {
                var result = new List<object>();
                visited[value] = result;
                foreach (var item in list) {
                    if (!CopyState(item, visited, out var entry)) return false;
                    result.Add(entry);
                }
                copy = result; return true;
            }
            return false;
        }
        public void Open(string room, string episode = "", string episodeName = "")
        {
            var record = rooms.rooms.Single(entry => entry.name == room);
            if (Runtime != null) {
                foreach (var pair in Runtime.global)
                    if (!pair.Key.StartsWith("__coroutine", StringComparison.Ordinal)) {
                        if (pair.Value is string || pair.Value is double || pair.Value is bool)
                            carry[pair.Key] = pair.Value;
                        // Preserve room data without copying interpreter caches or native handles.
                        else if ((pair.Key == "c0_position" || pair.Key == "room_after_song" ||
                            pair.Key == "shatter_list" || pair.Key == "warp_tag") &&
                            CopyState(pair.Value, new Dictionary<object, object>(), out var state))
                            carry[pair.Key] = state;
                    }
                object scene = GmlRuntime.Member(Runtime.global, "load_scene");
                string script = Runtime.ScriptName(scene);
                if (script.Length > 0) carry["load_scene"] = script;
            }
            Runtime = new GmlRuntime(library, true) {
                OriginalEventTiming = true, GameplayContext = false, InstructionLimit = 2000000, room = room
            };
            Runtime.RoomWidth=record.width>0?record.width:320;
            Runtime.RoomHeight=record.height>0?record.height:180;
            Runtime.instances.Remove(Runtime.cc);
            foreach (var pair in carry) Runtime.global[pair.Key] = pair.Value;
            Runtime.global["gamefps"] = 60d;
            Runtime.global["profile_file"] = "unity-profile";
            Runtime.global["story_paused"] = false;
            Runtime.global["still_in_prologue"] = room == "scene_opening_story";
            if(!string.IsNullOrEmpty(episodeName) || !Runtime.global.ContainsKey("last_episode_name"))
                Runtime.global["last_episode_name"] = episodeName;
            if(string.IsNullOrEmpty(episode) && !Runtime.global.ContainsKey("load_scene"))
                episode=room=="scene_encore_story"?"ss_encore_intro":
                    room=="scene_story_ch4_intro"?"ss_c4_intro":"";
            if (!string.IsNullOrEmpty(episode)) Runtime.global["load_scene"] = episode;
            pendingRoom = null; pendingSong = null; clock = 0;
            Runtime.BindHostFunction("input_check_pressed", args => Input?.Invoke((int)GmlRuntime.Number(args[0]), true) ?? false);
            Runtime.BindHostFunction("input_check", args => Input?.Invoke((int)GmlRuntime.Number(args[0]), false) ?? false);
            Runtime.BindHostFunction("input_check_released", args => Released?.Invoke((int)GmlRuntime.Number(args[0])) ?? false);
            Runtime.BindNative("ini_read_real", args => Read?.Invoke(GmlRuntime.String(args[0]),
                GmlRuntime.String(args[1]), args[2]) ?? args[2]);
            Runtime.BindNative("ini_read_string", args => Read?.Invoke(GmlRuntime.String(args[0]),
                GmlRuntime.String(args[1]), args[2]) ?? args[2]);
            var missingIniKey = new object();
            Runtime.BindNative("ini_key_exists", args => Read != null && !ReferenceEquals(
                Read(GmlRuntime.String(args[0]), GmlRuntime.String(args[1]), missingIniKey), missingIniKey));
            Runtime.BindNative("ini_key_delete", args => {
                Delete?.Invoke(GmlRuntime.String(args[0]), GmlRuntime.String(args[1])); return null;
            });
            Runtime.BindNative("file_delete", args => DeleteFile?.Invoke(GmlRuntime.String(args[0])) ?? false);
            Runtime.BindNative("ini_write_real", args => { Write?.Invoke(GmlRuntime.String(args[0]),
                GmlRuntime.String(args[1]), args[2]); return null; });
            Runtime.BindNative("ini_write_string", args => { Write?.Invoke(GmlRuntime.String(args[0]),
                GmlRuntime.String(args[1]), args[2]); return null; });
            Runtime.BindNative("room_goto", args => { pendingRoom = GmlRuntime.String(args[0]); return null; });
            Runtime.BindNative("room_restart", args => { pendingRoom = room; return null; });
            Runtime.BindHostFunction("start_song", args => { pendingSong = args; return null; });
            Runtime.BindHostFunction("start_song_shatter", args => {
                var songs = GmlRuntime.Member(Runtime.global, "shatter_list") as List<object>;
                int index = (int)GmlRuntime.Number(args[0]);
                if (songs == null || index < 0 || index >= songs.Count)
                    throw new ArgumentOutOfRangeException("shatter", "Missing original SHATTER entry: " + index);
                object song = songs[index];
                var options = OriginalSongLaunch.ShatterOptions(song, args.Length > 1 ? args[1] : null);
                if (GmlRuntime.Number(Runtime.Invoke("get_alpha_story_progress", Runtime.global)) >= 3 &&
                    GmlRuntime.String(GmlRuntime.Member(song, "name")) == " ") {
                    Runtime.global["load_scene"] = "ss_c1_ea4_1";
                    Runtime.global["last_episode_name"] = "Episode A4";
                    options["skip_results"] = options["skip_fc_indicator"] = true;
                    options["clear_room"] = "scene_story";
                    options["fail_room"] = options["quit_room"] = "scene_songselect_old_shatter";
                }
                pendingSong = new object[] {GmlRuntime.Member(song, "song_id"), 4d, options};
                return null;
            });
            foreach (string name in new[] {"audio_play_sound", "audio_is_playing", "audio_stop_sound", "audio_stop_all",
                "audio_pause_sound", "audio_resume_sound", "audio_pause_all", "audio_resume_all", "audio_sound_gain",
                "audio_sound_pitch", "audio_sound_length", "audio_sound_get_track_position", "audio_sound_set_track_position",
                "audio_group_is_loaded", "audio_group_load", "audio_get_name", "precise_audio_get_length", "precise_audio_get_time",
                "precise_audio_load_sound", "precise_audio_set_speed", "precise_audio_set_time", "precise_audio_set_volume"}) {
                string operation = name;
                Runtime.BindNative(name, args => Audio?.Invoke(operation, args) ?? 0d);
            }
            Configure?.Invoke(Runtime);
            if (Exploration != null) Runtime.ConfigureExploration(Exploration);
            LoadLayers?.Invoke(Runtime);
            if (room.StartsWith("rpg_", StringComparison.Ordinal)) {
                object position = MemberOrNull(Runtime.global, "c0_position");
                Runtime.Invoke("create_rpg_collectibles", Runtime.global);
                Runtime.Invoke("load_rpg_progress", Runtime.global);
                if (position != null) Runtime.global["c0_position"] = position;
                if (!Runtime.global.ContainsKey("seperate_betweenspace"))
                    Runtime.global["seperate_betweenspace"] = false;
                if (!Runtime.global.ContainsKey("scape_crystals_earned"))
                    Runtime.global["scape_crystals_earned"] = 0d;
            }
            foreach (var entry in record.instances) {
                var instance = Runtime.Create(entry.obj, entry.x, entry.y, entry.depth,
                    new Dictionary<string, object> {
                        {"image_xscale", entry.scaleX}, {"image_yscale", entry.scaleY},
                        {"image_angle", entry.rotation}, {"image_blend", entry.color % 16777216},
                        {"image_alpha", Math.Floor(entry.color / 16777216) / 255}
                    }, entry.preCreateCode);
                if (!string.IsNullOrEmpty(entry.creationCode))
                    Runtime.Invoke("unity_" + entry.creationCode, instance);
            }
            if (!string.IsNullOrEmpty(record.creationCode))
                Runtime.Invoke("unity_" + record.creationCode, Runtime.global);
        }
        static object MemberOrNull(Dictionary<string, object> values, string key) =>
            values.TryGetValue(key, out var value) ? value : null;
        public void Step(double elapsed)
        {
            clock += elapsed;
            Runtime.Step(clock, elapsed);
            if (pendingSong != null) {
                var arguments = pendingSong; pendingSong = null;
                SongRequested?.Invoke((int)GmlRuntime.Number(arguments[0]),
                    (int)GmlRuntime.Number(arguments[1]), arguments.Length > 2 ? arguments[2] : null);
            }
            if (pendingRoom != null) {
                string room = pendingRoom; pendingRoom = null;
                RoomRequested?.Invoke(room);
            }
        }
    }
}
