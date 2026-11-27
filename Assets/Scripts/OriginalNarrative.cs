using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] sealed class NarrativeSongs { public NarrativeSong[] songs; }
    [Serializable] sealed class NarrativeSong
    {
        public int song_id;
        public string name, formatted_name, artist, chart_id, bpm_display, version, jacket_artist;
        public bool has_encore;
        public NarrativeDifficulty[] diffs;
    }
    [Serializable] sealed class NarrativeDifficulty { public string level, designer; public double constant; }
    public sealed class OriginalNarrative : MonoBehaviour
    {
        public AudioSource[] sounds;
        public EffectDirector director;
        public Action<string> RoomRequested;
        public Action<int, int, object> SongRequested;
        public Func<int, Texture2D> Jacket;
        public Func<int, int, Texture2D> ChartJacket;
        public Func<ulong> SteamUserId;
        public Action<string> Failure;
        public OriginalRoomSession Session { get; private set; }
        public bool Active { get; private set; }
        public string CurrentRoom => Session?.Runtime?.room ?? "";
        readonly HashSet<int> pressed = new HashSet<int>();
        readonly HashSet<int> held = new HashSet<int>();
        readonly HashSet<int> released = new HashSet<int>();
        readonly Dictionary<int, int> handles = new Dictionary<int, int>();
        NarrativeSongs songData;
        NarrativeLocalization localization;
        NarrativeTextureLoader textures;
        OriginalSelectionBridge selection;
        Dictionary<int, string> scoreSongIds;
        GmlAnimationLibrary curves;
        int nextHandle, nextEffect, nextMusic, preciseSlot;
        sealed class GainFade { public float from, to; public double start, duration; }
        readonly Dictionary<int, GainFade> gainFades = new Dictionary<int, GainFade>();
        double accumulator;
        Vector2 mouse;
        public void Initialize()
        {
            if (Session != null) return;
            OriginalUiBindings.Restore(this, "Narrative", null);
            string folder = Path.Combine(ContentFiles.Root, "Story");
            Session = new OriginalRoomSession(GmlRuntime.LoadLibrary("Story/scripts.json"),
                JsonUtility.FromJson<OriginalRoomEntries>(File.ReadAllText(Path.Combine(folder, "room-entries.json"))));
            Session.Exploration = JsonUtility.FromJson<ExplorationCatalog>(
                File.ReadAllText(Path.Combine(folder, "exploration.json")));
            songData = JsonUtility.FromJson<NarrativeSongs>(File.ReadAllText(Path.Combine(folder, "songs.json")));
            curves = JsonUtility.FromJson<GmlAnimationLibrary>(File.ReadAllText(Path.Combine(folder, "animation-curves.json")));
            localization = NarrativeLocalization.Load();
            textures = new NarrativeTextureLoader(JsonUtility.FromJson<NarrativeTextureCatalog>(
                File.ReadAllText(Path.Combine(folder, "texture-groups.json"))),
                director.art.IsSpriteLoaded, name => director.art.Sprite(name));
            string library = Path.Combine(ContentFiles.Root, "Library");
            var selectionData = SelectionData.Load();
            scoreSongIds = selectionData.songs.ToDictionary(song => song.originalId, song => song.id);
            selection = new OriginalSelectionBridge(JsonUtility.FromJson<Catalog>(
                File.ReadAllText(Path.Combine(library, "catalog.json"))), selectionData,
                chart => Chart.Load(Path.Combine(library, chart.file)));
            Session.Input = (id, down) => down ? pressed.Contains(id) : held.Contains(id);
            Session.Released = id => released.Contains(id);
            Session.Read = Read;
            Session.Write = Write;
            Session.Delete = (section, key) => { PlayerPrefs.DeleteKey(section+"."+key); PlayerPrefs.Save(); };
            Session.DeleteFile = name => {
                if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name ||
                    name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return false;
                string path = Path.Combine(Application.persistentDataPath, name);
                try { File.Delete(path); return true; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
            };
            Session.Audio = Audio;
            Session.Configure = Configure;
            Session.LoadLayers = runtime => runtime.LoadRoom("Story/rooms.json", false);
            Session.RoomRequested = room => RoomRequested?.Invoke(room);
            Session.SongRequested = (id, difficulty, options) => SongRequested?.Invoke(id, difficulty, options);
        }
        public bool Supports(string room) => Session != null && Session.Supports(room);
        public void Show(string room, string episode = "", string episodeName = "", bool explorationEntry = false)
        {
            Initialize();
            Stop();
            Session.Open(room, episode, episodeName);
            if (explorationEntry && !GmlRuntime.Truth(Read("betweenspace","seen_intro",false)))
                Session.Runtime.Create("o_bsintro",0,0,-1000);
            director.BeginRoom(Session.Runtime);
            director.RoomTexture = (name, frame) => {
                if (name == null || !name.StartsWith("unity_jacket_", StringComparison.Ordinal)) return null;
                var parts = name.Substring(13).Split('_');
                if (!int.TryParse(parts[0], out int id)) return null;
                return parts.Length > 1 && int.TryParse(parts[1], out int difficulty) ?
                    ChartJacket?.Invoke(id, difficulty) ?? Jacket?.Invoke(id) : Jacket?.Invoke(id);
            };
            accumulator = 0; pressed.Clear(); held.Clear(); released.Clear(); Active = true;
        }
        public void Stop()
        {
            Active = false;
            foreach (var source in sounds ?? Array.Empty<AudioSource>()) FmodAudio.StopAll(source);
            handles.Clear();
            gainFades.Clear(); nextMusic = nextEffect = preciseSlot = 0;
            if (director != null) director.EndRoom();
        }
        object Read(string section, string key, object fallback)
        {
            if (section == "profile" && key == "story_progress") return 34d;
            if (section == "profile" && key == "alpha_story_progress") return 17d;
            if (section == "neutronhexima") return 1d;
            if (int.TryParse(section, out int songId)) {
                if (!scoreSongIds.TryGetValue(songId, out string song)) return fallback;
                string[] parts = key.Split('_');
                string scoreKey = "score." + song + "." + parts[0];
                if (parts.Length > 1) scoreKey += parts[1] == "MAXCOMBO" ? ".combo" :
                    parts[1] == "COMBO" ? ".lamp" : "." + parts[1];
                return (double)PlayerPrefs.GetInt(scoreKey, (int)GmlRuntime.Number(fallback));
            }
            string pref = section + "." + key;
            if (!PlayerPrefs.HasKey(pref)) return fallback;
            if (pref == "profile.money" || pref == "profile.battery") return (double)PlayerPrefs.GetFloat(pref);
            if (!(fallback is string) && bool.TryParse(PlayerPrefs.GetString(pref,""),out bool flag))
                return flag ? 1d : 0d;
            return fallback is string ? (object)PlayerPrefs.GetString(pref, GmlRuntime.String(fallback)) :
                OriginalProfile.Read(pref);
        }
        static void Write(string section, string key, object value)
        {
            string pref = section + "." + key;
            if (pref == "profile.money" || pref == "profile.battery") PlayerPrefs.SetFloat(pref, (float)GmlRuntime.Number(value));
            else PlayerPrefs.SetString(pref, value is bool flag ? (flag ? "1" : "0") : GmlRuntime.String(value));
            PlayerPrefs.Save();
        }
        void Configure(GmlRuntime runtime)
        {
            director.BindVideo(runtime);
            runtime.LocalizeString = localization.Translate;
            textures.Bind(runtime);
            runtime.BindNative("steam_get_user_steam_id", args => SteamUserId?.Invoke() ?? 0UL);
            OriginalOptions.ApplyGlobals(runtime);
            runtime.LoadAnimationCurves(curves.curves);
            runtime.SpriteSize = name => name != null && name.StartsWith("unity_jacket_", StringComparison.Ordinal) ?
                new Vector2(320,320) : director.art.Size(name);
            runtime.SpriteOrigin = name => name != null && name.StartsWith("unity_jacket_", StringComparison.Ordinal) ?
                Vector2.zero : director.art.Origin(name);
            runtime.SpritePlayback = director.art.Playback;
            runtime.MeasureText = director.art.MeasureNarrative;
            runtime.MeasureTextHeight = director.art.MeasureNarrativeHeight;
            runtime.global["default_font_vec"] = runtime.global["default_font"];
            runtime.global["op_bgm_volume"] = (double)OriginalOptions.Get(6) / 100;
            runtime.global["op_se_volume"] = (double)OriginalOptions.Get(7) / 100;
            runtime.global["op_textsfx"] = OriginalOptions.Get(7) != 0;
            runtime.global["name"] = PlayerPrefs.GetString("profile.name", "Player");
            runtime.global["money"] = Read("profile", "money", 0d);
            runtime.global["battery"] = Read("profile", "battery", 0d);
            runtime.global["version_number"] = File.ReadAllText(
                Path.Combine(ContentFiles.Root, "Story", "ver")).Trim();
            runtime.global["menu_confirm"] = (double)RhythmApp.BindingKey(5);
            runtime.global["menu_cancel"] = (double)RhythmApp.BindingKey(6);
            runtime.global["songselect_difficulty"] = 0d;
            runtime.global["op_note_speed"] = (double)OriginalOptions.Get(4);
            runtime.global["op_access_unlockallsongs"] = true;
            runtime.global["finished_tutorial"] = true;
            runtime.global["transition_occuring"] = false;
            if (!runtime.global.ContainsKey("last_soundscan_map")) runtime.global["last_soundscan_map"] = -1d;
            if (!runtime.global.ContainsKey("last_soundscan_arcade_difficulty"))
                runtime.global["last_soundscan_arcade_difficulty"] = -1d;
            runtime.BindHostValue("c_fuchsia", 16711935d);
            runtime.BindHostValue("fa_top", 0d);
            runtime.BindHostValue("vk_shift", 16d);
            runtime.BindHostValue("vk_control", 17d);
            runtime.BindHostValue("vk_space", 32d);
            runtime.BindNative("keyboard_check_pressed", args => MobileInput.GetKeyDown(KeyFor((int)GmlRuntime.Number(args[0]))));
            runtime.BindNative("keyboard_check", args => MobileInput.GetKey(KeyFor((int)GmlRuntime.Number(args[0]))));
            runtime.BindNative("keyboard_check_released", args => MobileInput.GetKeyUp(KeyFor((int)GmlRuntime.Number(args[0]))));
            runtime.BindNative("mouse_check_button", args => Input.GetMouseButton(GmlRuntime.Number(args[0]) == 2 ? 1 : 0));
            runtime.BindNative("mouse_check_button_pressed", args => Input.GetMouseButtonDown(GmlRuntime.Number(args[0]) == 2 ? 1 : 0));
            runtime.BindHostFunction("alphanumeric_keybinds", args => false);
            foreach (var name in new[] {"reset_resolution", "reset_gui_resolution", "maximize_resolution", "maximize_gui_resolution",
                "set_resolution_multiplier", "np_setpresence", "np_setpresence_more"})
                runtime.BindHostFunction(name, args => null);
            runtime.BindNative("steam_set_achievement", args => {
                PlayerPrefs.SetInt("achievements." + GmlRuntime.String(args[0]), 1); return null;
            });
            runtime.BindNative("url_open", args => {
                Application.OpenURL(GmlRuntime.String(args[0])); return null;
            });
            runtime.BindNative("file_exists", args => {
                string name=GmlRuntime.String(args[0]).Replace('\\','/');
                string prefix=ContentFiles.Root.Replace('\\','/').TrimEnd('/')+"/";
                if(name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) name=name.Substring(prefix.Length);
                if(name.StartsWith("Charts/",StringComparison.OrdinalIgnoreCase))
                    return File.Exists(Path.Combine(ContentFiles.Root,"Library",name));
                return name=="44key.vsd" || File.Exists(Path.Combine(ContentFiles.Root,"Story",name));
            });
            runtime.BindNative("file_text_open_read", args => {
                string name = GmlRuntime.String(args[0]);
                string path = Path.Combine(ContentFiles.Root, "Story", name);
                // The original downloads this optional list on startup.
                if (name == "blacklist.vsd" && !File.Exists(path)) return new Queue<string>();
                return new Queue<string>(File.ReadAllLines(path));
            });
            runtime.BindNative("file_text_eof", args => ((Queue<string>)args[0]).Count == 0);
            runtime.BindNative("file_text_read_real", args => double.Parse(((Queue<string>)args[0]).Peek(), CultureInfo.InvariantCulture));
            runtime.BindNative("file_text_readln", args => ((Queue<string>)args[0]).Dequeue());
            runtime.BindNative("file_text_read_string", args => ((Queue<string>)args[0]).Peek());
            var list = Enumerable.Repeat<object>(null, songData.songs.Max(song => song.song_id) + 1).ToList();
            var unlocked = list.Select(_ => (object)new List<object> {false,false,false,false}).ToList();
            foreach (var song in songData.songs) {
                var entry = new Dictionary<string, object> {
                    {"song_id",(double)song.song_id}, {"name",song.name}, {"formatted_name",song.formatted_name},
                    {"artist",song.artist}, {"chart_id",song.chart_id}, {"bpm_display",song.bpm_display},
                    {"version",song.version}, {"jacket_artist",song.jacket_artist}, {"has_encore",song.has_encore},
                    {"jacket","unity_jacket_"+song.song_id}
                };
                for (int i = 0; i < song.diffs.Length; i++) {
                    entry["difficulty_constant_"+(i+1)] = song.diffs[i].constant;
                    entry["difficulty_display_"+(i+1)] = song.diffs[i].level;
                    entry["note_designer_"+(i+1)] = song.diffs[i].designer;
                }
                list[song.song_id] = entry;
                unlocked[song.song_id] = new List<object> {true,true,true,true};
            }
            runtime.global["song_list"] = list; runtime.global["unlocked_songs"] = unlocked;
            runtime.BindHostFunction("process_song_unlocks", args => null);
            if (runtime.room == "scene_soundscan" || runtime.room == "scene_tamasatchi") {
                selection.Bind(runtime, Read);
                runtime.Invoke("create_soundscan_maps", runtime.global);
                if (runtime.room == "scene_tamasatchi") runtime.Invoke("process_soundscan_unlocks", runtime.global);
            }
            runtime.BindNative("steam_upload_score", args => {
                string key = "leaderboard.local." + GmlRuntime.String(args[0]);
                PlayerPrefs.SetString(key, Math.Max(OriginalProfile.Read(key),
                    GmlRuntime.Number(args[1])).ToString("R", CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
                return false;
            });
        }
        static KeyCode KeyFor(int code) => code switch {
            16 => KeyCode.LeftShift, 17 => KeyCode.LeftControl, 18 => KeyCode.LeftAlt,
            33 => KeyCode.PageUp, 34 => KeyCode.PageDown, 35 => KeyCode.End, 36 => KeyCode.Home,
            37 => KeyCode.LeftArrow, 38 => KeyCode.UpArrow, 39 => KeyCode.RightArrow, 40 => KeyCode.DownArrow,
            46 => KeyCode.Delete,
            _ => code >= 65 && code <= 90 ? (KeyCode)(code + 32) : (KeyCode)code
        };
        object Audio(string operation, object[] args)
        {
            double Number(int index, double fallback = 0) => index < args.Length ? GmlRuntime.Number(args[index]) : fallback;
            if (operation == "audio_group_is_loaded") return true;
            if (operation == "audio_group_load") return null;
            if (operation == "audio_get_name")
                return args[0] is string assetName ? assetName :
                    handles.TryGetValue((int)Number(0),out int slotIndex) ?
                    Path.GetFileNameWithoutExtension(FmodAudio.For(sounds[slotIndex]).clip?.path ?? "") : "";
            if (operation == "audio_sound_length" && args.Length > 0 &&
                args[0] is string lengthAsset && selection.AudioLength(lengthAsset) is double length) return length;
            if (operation == "audio_play_sound" || operation == "precise_audio_load_sound") {
                bool loop = args.Length > 2 && GmlRuntime.Truth(args[2]);
                bool music = operation == "precise_audio_load_sound" || loop || Number(1) == 1;
                int musicSlots = Math.Min(3, sounds.Length - 1);
                int slot = music ? nextMusic++ % musicSlots : musicSlots + nextEffect++ % (sounds.Length - musicSlots);
                var player = FmodAudio.For(sounds[slot]);
                if (operation == "precise_audio_load_sound") preciseSlot = slot;
                foreach (int oldHandle in handles.Where(pair => pair.Value == slot).Select(pair => pair.Key).ToArray())
                    handles.Remove(oldHandle);
                gainFades.Remove(slot);
                string playbackAsset = GmlRuntime.String(args[0]);
                string audioPath = selection.AudioPath(playbackAsset);
                player.clip = audioPath == null ? FmodAudio.Original(playbackAsset) :
                    FmodAudio.Core.Load(Path.Combine(ContentFiles.Root, "Library", audioPath), true);
                player.loop = operation == "precise_audio_load_sound" || loop;
                player.volume = (float)Number(3, music ? OriginalOptions.Get(6)/100d : OriginalOptions.Get(7)/100d);
                player.pitch = 1; player.Play();
                int handle = ++nextHandle; handles[handle] = slot; return (double)handle;
            }
            if (operation.EndsWith("_all", StringComparison.Ordinal)) {
                foreach (var binding in sounds) {
                    var player = FmodAudio.For(binding);
                    if (operation == "audio_stop_all") player.StopAll();
                    else if (operation == "audio_pause_all") player.Pause(); else player.UnPause();
                }
                if (operation == "audio_stop_all") gainFades.Clear();
                return null;
            }
            int selected = operation.StartsWith("precise_", StringComparison.Ordinal) ? preciseSlot : 0;
            if (operation.StartsWith("audio_", StringComparison.Ordinal) && args.Length > 0 && !(args[0] is string) &&
                !handles.TryGetValue((int)Number(0), out selected))
                return operation == "audio_is_playing" ? (object)false : 0d;
            if (args.Length > 0 && args[0] is string asset) {
                string path = selection.AudioPath(asset);
                selected = Array.FindIndex(sounds, source =>
                    path == null ? Path.GetFileNameWithoutExtension(FmodAudio.For(source).clip?.path ?? "") == asset :
                        FmodAudio.For(source).clip?.path == Path.Combine(ContentFiles.Root, "Library", path));
                if (selected < 0) return operation == "audio_is_playing" ? (object)false : 0d;
            }
            var sound = FmodAudio.For(sounds[selected]);
            switch (operation) {
                case "audio_is_playing": return sound.isPlaying;
                case "audio_stop_sound": sound.Stop(); gainFades.Remove(selected); break;
                case "audio_pause_sound": sound.Pause(); break;
                case "audio_resume_sound": sound.UnPause(); break;
                case "audio_sound_gain":
                    if (Number(2) <= 0) { gainFades.Remove(selected); sound.volume = (float)Number(1); }
                    else gainFades[selected] = new GainFade {
                        from=sound.volume, to=(float)Number(1), start=Time.realtimeSinceStartupAsDouble, duration=Number(2)/1000
                    };
                    break;
                case "audio_sound_pitch": sound.pitch = (float)Number(1); break;
                case "audio_sound_length": case "precise_audio_get_length": return (double)(sound.clip?.length ?? 0);
                case "audio_sound_get_track_position": case "precise_audio_get_time": return (double)sound.time;
                case "audio_sound_set_track_position": sound.time = (float)Number(1); break;
                case "precise_audio_set_time": sound.time = (float)Number(0); break;
                case "precise_audio_set_speed": sound.pitch = (float)Number(0); break;
                case "precise_audio_set_volume": sound.volume = (float)Number(0); break;
            }
            return 0d;
        }
        void Update()
        {
            if (!Active || FmodAudio.IsShuttingDown) return;
            Session.Runtime.AppendKeyboardInput(Input.inputString);
            if (Input.mouseScrollDelta.y != 0) Session.Runtime.MouseWheel = Math.Sign(Input.mouseScrollDelta.y);
            foreach (var pair in gainFades.ToArray()) {
                double fraction = (Time.realtimeSinceStartupAsDouble - pair.Value.start) / pair.Value.duration;
                FmodAudio.For(sounds[pair.Key]).volume = Mathf.Lerp(pair.Value.from, pair.Value.to, (float)fraction);
                if (fraction >= 1) gainFades.Remove(pair.Key);
            }
            held.Clear();
            void Sample(int id, KeyCode key) {
                if (MobileInput.GetKey(key)) held.Add(id);
                if (MobileInput.GetKeyDown(key)) pressed.Add(id);
                if (MobileInput.GetKeyUp(key)) released.Add(id);
            }
            Sample(4, RhythmApp.BindingKey(5)); Sample(5, RhythmApp.BindingKey(6));
            Sample(11, KeyCode.LeftArrow); Sample(12, KeyCode.RightArrow);
            Sample(13, KeyCode.UpArrow); Sample(14, KeyCode.DownArrow);
            Sample(9, KeyCode.LeftControl); Sample(10, KeyCode.LeftShift);
            Sample(8, KeyCode.Tab);
            Sample(15, KeyCode.W); Sample(16, KeyCode.E);
            Sample(17, KeyCode.S); Sample(18, KeyCode.D); Sample(19, KeyCode.F3);
            if (Input.anyKeyDown) pressed.Add(20);
            if (Input.anyKey) held.Add(20);
            if (MobileInput.GetKeyDown(KeyCode.Space)) pressed.Add(4);
            if (Input.GetMouseButtonDown(1)) pressed.Add(5);
            var canvas = director.display.canvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(director.display.rectTransform, Input.mousePosition,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var point);
            var rect = director.display.rectTransform.rect;
            var current = new Vector2((point.x-rect.xMin)*320/rect.width, (rect.yMax-point.y)*180/rect.height);
            bool clicked = Input.GetMouseButtonDown(0);
            bool soundscanInput = OriginalTamasatchiInput.TryHandle(Session.Runtime, current.x, current.y,
                clicked, Input.GetMouseButton(0), Math.Sign(Input.mouseScrollDelta.y),
                id => pressed.Add(id), id => held.Add(id)) || (clicked || Input.mouseScrollDelta.y != 0) &&
                OriginalSoundscanInput.TryHandle(Session.Runtime, current.x, current.y,
                    clicked, Math.Sign(Input.mouseScrollDelta.y), id => pressed.Add(id));
            if (!soundscanInput && Input.mouseScrollDelta.y != 0)
                pressed.Add(Input.mouseScrollDelta.y > 0 ? 13 : 14);
            var pause = Session.Runtime.instances.FirstOrDefault(obj => !obj.destroyed && obj.type == "o_story_pause");
            if (pause != null && (clicked || (current-mouse).sqrMagnitude > .01f) && current.x>=110 && current.x<=210 &&
                current.y>=60 && current.y<=100) pause["cursor_p"] = current.y < 80 ? 0d : 1d;
            if (clicked && !soundscanInput) {
                var gate = Session.Runtime.instances.FirstOrDefault(obj => !obj.destroyed && obj.type == "o_nh_gatemenu");
                if (gate != null && GmlRuntime.Truth(gate["is_active"]) && current.y>=65 && current.y<=113) {
                    var gates = (List<object>)gate["gates"];
                    int nearest = Enumerable.Range(0, gates.Count).OrderBy(i =>
                        Math.Abs(GmlRuntime.Number(GmlRuntime.Member(gates[i], "arrow_x"))-current.x)).First();
                    if (nearest == (int)GmlRuntime.Number(gate["current_gate"])) pressed.Add(4);
                    else gate["current_gate"] = (double)nearest;
                }
                else pressed.Add(4);
            }
            mouse = current;
            Session.Runtime.BindHostValue("mouse_x", (double)mouse.x);
            Session.Runtime.BindHostValue("mouse_y", (double)mouse.y);
            accumulator += Time.unscaledDeltaTime;
            int steps = 0;
            try {
                while (Active && accumulator >= 1d/60 && steps++ < 16) {
                    accumulator -= 1d/60;
                    Session.Step(1d/60);
                    Session.Runtime.MouseWheel = 0;
                    pressed.Clear(); released.Clear();
                }
            }
            catch (Exception error) { Stop(); Failure?.Invoke(error.ToString()); Debug.LogException(error); }
        }
        void OnDestroy() => Stop();
    }
}
