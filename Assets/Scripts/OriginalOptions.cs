using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class OriginalOption
    {
        public int id;
        public string name, description, key, scene;
        public string[] values;
        public float type, minimum, maximum, defaultValue, decimals;
        public float[] increments;
        public bool enforceRange;
    }
    [Serializable] public sealed class OriginalOptionCategory { public string title; public int[] options; }
    [Serializable] public sealed class OriginalOptionLibrary
    {
        public OriginalOption[] options;
        public OriginalOptionCategory[] categories;
    }
    public static class OriginalOptions
    {
        [Serializable] sealed class Translations { public Translation[] entries; }
        [Serializable] sealed class Translation { public int id; public string zh, ja, descriptionZh, descriptionJa; }
        static OriginalOptionLibrary library;
        static Translation[] translations;
        public const int LaneMode = 58, NormalSpeed = 59, TiltedSpeed = 60;
        public const int LaneSettings = 61;
        public const int SkinChoice = 62, SkinImport = 63, SkinTrack = 64, SkinNotes = 65,
            SkinJudgements = 66, SkinCombo = 67, SkinSounds = 68, SkinEffects = 69, SkinSoundBank = 70,
            SkinDelete = 71;
        public static bool Tilted => Get(LaneMode) != 0;
        public static OriginalOptionLibrary Library
        {
            get {
                if (library != null) return library;
                library = JsonUtility.FromJson<OriginalOptionLibrary>(File.ReadAllText(
                    Path.Combine(ContentFiles.Root, "OriginalScenes/options.json")));
                var options = new OriginalOption[72];
                Array.Copy(library.options, options, library.options.Length);
                options[LaneMode] = new OriginalOption { id=LaneMode, name="Lane Mode", key="lane_mode",
                    type=0, values=new[] {"Orthogonal", "Tilted (Arcaea style)"}, increments=new[] {1f,1f} };
                foreach (int id in new[] {NormalSpeed, TiltedSpeed})
                    options[id] = new OriginalOption { id=id, name=id==NormalSpeed ? "Orthogonal Speed" : "Tilted Speed",
                        key=id==NormalSpeed ? "note_speed" : "tilted_note_speed", type=1,
                        minimum=options[4].minimum, maximum=options[4].maximum, defaultValue=options[4].defaultValue,
                        increments=options[4].increments, decimals=options[4].decimals, enforceRange=true };
                options[LaneSettings] = new OriginalOption { id=LaneSettings, name="Tilted Lane Settings",
                    key="lane_settings", type=2 };
                options[SkinChoice] = new OriginalOption { id=SkinChoice, name="Skin", key="osu_skin",
                    type=0, values=OsuSkins.Names, increments=new[] {1f,1f} };
                options[SkinImport] = new OriginalOption { id=SkinImport, name="Import .osk", key="osu_import", type=2 };
                options[SkinDelete] = new OriginalOption { id=SkinDelete, name="Delete selected skin", key="osu_delete", type=2 };
                var skinKeys = new[] { "track", "notes", "judgements", "combo", "sounds", "effects" };
                var skinNames = new[] { "Skin Track", "Skin Notes", "Skin Judgements", "Skin Combo", "Skin Hit Sounds", "Skin Hit Effects" };
                for (int i = 0; i < skinKeys.Length; i++)
                    options[SkinTrack+i] = new OriginalOption { id=SkinTrack+i, name=skinNames[i],
                        key="osu_"+skinKeys[i], type=0, values=new[] {"Disabled","Enabled"}, defaultValue=1,
                        increments=new[] {1f,1f} };
                options[SkinSoundBank] = new OriginalOption { id=SkinSoundBank, name="Skin Sound Bank",
                    key="osu_sound_bank", type=0, values=new[] {"Normal", "Soft", "Drum"}, increments=new[] {1f,1f} };
                library.options = options;
                // Both independent speeds remain available inside the lane settings.
                library.categories[2].options[0] = LaneSettings;
                var categories = new OriginalOptionCategory[library.categories.Length+2];
                Array.Copy(library.categories, categories, library.categories.Length);
                categories[categories.Length-2] = new OriginalOptionCategory { title="Lane Layout",
                    options=new[] {LaneMode, NormalSpeed, TiltedSpeed} };
                categories[categories.Length-1] = new OriginalOptionCategory { title="osu Skin",
                    options=new[] {SkinChoice, SkinImport, SkinDelete, SkinTrack, SkinNotes, SkinJudgements, SkinCombo, SkinSounds, SkinEffects, SkinSoundBank} };
                library.categories = categories;
                return library;
            }
        }
        static Translation Text(int id)
        {
            if (translations == null) translations = JsonUtility.FromJson<Translations>(File.ReadAllText(
                Path.Combine(ContentFiles.Root, "OriginalScenes/options-localization.json"))).entries;
            return translations[id];
        }
        public static string Name(int id) => id >= LaneMode ? LanguageService.Translate(Library.options[id].name) :
            LanguageService.Current == 0 ? Library.options[id].name :
            LanguageService.Current == 1 ? Text(id).zh : Text(id).ja;
        public static string Description(int id) => id == SkinDelete ? LanguageService.Translate(
            "Deletes the selected skin and returns to Original.") : id >= SkinChoice ? LanguageService.Translate(
            "Replaces skin assets within the original gameplay layout. Missing assets use the original skin.") :
            id >= LaneMode ? LanguageService.Translate(id == LaneMode || id == LaneSettings ?
            "A wide near edge and a narrow distant edge. Combo and judgement follow the lanes. Opacity: 40%." :
            "Scroll speed is saved separately for each lane mode.") :
            LanguageService.Current == 0 ? Library.options[id].description :
            LanguageService.Current == 1 ? Text(id).descriptionZh : Text(id).descriptionJa;
        public static float Get(int id)
        {
            if (id == SkinChoice) return OsuSkins.Index;
            if (id == 4) return Get(Tilted ? TiltedSpeed : NormalSpeed);
            var option = Library.options[id];
            string alias = Alias(id);
            if (alias != null && PlayerPrefs.HasKey(alias))
            {
                if (id == NormalSpeed || id == TiltedSpeed || id == 11 || id == 5)
                    return PlayerPrefs.GetFloat(alias) * (id == 5 ? 100 : 1);
                return PlayerPrefs.GetInt(alias);
            }
            float fallback = id == 34 || id == 37 ? 1 : option.defaultValue;
            return PlayerPrefs.GetFloat("original.option." + option.key, fallback);
        }
        static string Alias(int id)
        {
            switch (id)
            {
                case NormalSpeed: return "scrollSpeed";
                case TiltedSpeed: return "tiltedScrollSpeed";
                case 5: return "volume";
                case 11: return "offset";
                case 18: return "noteSounds";
                case 21: return "topDisplay";
                case 31: return "autoplay";
                case 53: return "mirror";
                default: return null;
            }
        }
        public static void Set(int id, float value)
        {
            if (id == 4) { Set(Tilted ? TiltedSpeed : NormalSpeed, value); return; }
            var option = Library.options[id];
            if (option.type == 0)
                value = ((Mathf.RoundToInt(value) % option.values.Length) + option.values.Length) % option.values.Length;
            else if (option.enforceRange) value = Mathf.Clamp(value, option.minimum, option.maximum);
            PlayerPrefs.SetFloat("original.option." + option.key, value);
            if (id == SkinChoice) OsuSkins.Select(Mathf.RoundToInt(value));
            string alias = Alias(id);
            if (alias != null)
            {
                if (id == NormalSpeed || id == TiltedSpeed || id == 11 || id == 5) PlayerPrefs.SetFloat(alias, value / (id == 5 ? 100 : 1));
                else PlayerPrefs.SetInt(alias, Mathf.RoundToInt(value));
            }
            PlayerPrefs.Save();
        }
        public static void RefreshSkins()
        {
            Library.options[SkinChoice].values = OsuSkins.Names;
        }
        public static string Display(int id)
        {
            var option = Library.options[id];
            if (option.type == 0) return LanguageService.Translate(option.values[
                Mathf.Clamp(Mathf.RoundToInt(Get(id)), 0, option.values.Length - 1)]);
            if (option.type == 1) return Get(id).ToString("F" + Mathf.RoundToInt(option.decimals), CultureInfo.InvariantCulture);
            return LanguageService.Translate("Press Enter");
        }
        public static void ApplyGlobals(GmlRuntime runtime)
        {
            runtime.global["default_font"] = new[] { "fnt_monacovs", "fnt_phosphor", "fnt_phosphor_2a" }[
                Mathf.Clamp((int)Get(49), 0, 2)];
            foreach (var option in Library.options)
            {
                if (option.type > 1 || option.id >= LaneMode) continue;
                string key = option.key;
                if (option.id == 0) key = "windowscale";
                if (option.id == 11) key = "timing_offset";
                if (option.id == 18) key = "note_hitsounds";
                double value = Get(option.id);
                if (option.id == 5 || option.id == 6 || option.id == 7 || option.id == 16 || option.id == 19) value /= 100;
                runtime.global["op_" + key] = value;
            }
        }
    }
}
