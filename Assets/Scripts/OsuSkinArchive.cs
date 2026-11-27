using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace VividUnity
{
    public sealed class OsuSkinProfile
    {
        public string Folder, Name, ComboPrefix = "combo";
        public double FrameRate = 60;
        public float ComboOverlap;
        public readonly Dictionary<string, string> Mania = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string[]> animations = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> images = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public OsuSkinProfile(string folder)
        {
            Folder = Path.GetFullPath(folder);
            foreach (string file in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories))
                files[file.Substring(Folder.Length + 1).Replace('\\', '/')] = file;
            if (!files.TryGetValue("skin.ini", out var ini)) throw new InvalidDataException("Missing skin.ini");
            Name = Path.GetFileName(Folder);
            Parse(File.ReadAllText(ini));
        }
        void Parse(string text)
        {
            string section = "";
            var mania = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool foundFour = false;
            Action commit = () => {
                if (!foundFour && mania.TryGetValue("Keys", out var keys) && keys.Trim() == "4") {
                    foreach (var entry in mania) Mania[entry.Key] = entry.Value;
                    foundFour = true;
                }
                mania.Clear();
            };
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line.StartsWith("//") || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) {
                    commit(); section = line.Substring(1, line.Length - 2).ToLowerInvariant(); continue;
                }
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string key = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1).Trim();
                if (section == "mania") mania[key] = value;
                else if (section == "general") {
                    if (key.Equals("Name", StringComparison.OrdinalIgnoreCase) && value.Length > 0) Name = value;
                    if (key.Equals("AnimationFramerate", StringComparison.OrdinalIgnoreCase) &&
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var rate))
                        FrameRate = rate > 0 ? Math.Min(240, rate) : 60;
                }
                else if (section == "fonts" && key.Equals("ComboPrefix", StringComparison.OrdinalIgnoreCase))
                    ComboPrefix = value;
                else if (section == "fonts" && key.Equals("ComboOverlap", StringComparison.OrdinalIgnoreCase) &&
                    float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float overlap))
                    ComboOverlap = overlap;
            }
            commit();
        }
        public string Setting(string key, string fallback) => Mania.TryGetValue(key, out var value) ? value : fallback;
        public string Image(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            name = name.Replace('\\', '/');
            if (images.TryGetValue(name, out var cached)) return cached;
            foreach (string extension in new[] { "@2x.png", ".png", "@2x.jpg", ".jpg" })
                if (files.TryGetValue(name + extension, out var file)) return images[name] = file;
            return images[name] = files.TryGetValue(name, out var exact) ? exact : null;
        }
        public string[] Animation(string name)
        {
            if (animations.TryGetValue(name, out var cached)) return cached;
            var frames = new List<string>();
            for (int i = 0; i < 240; i++) {
                string file = Image(name + "-" + i);
                if (file == null) break;
                frames.Add(file);
            }
            if (frames.Count == 0 && Image(name) != null) frames.Add(Image(name));
            return animations[name] = frames.ToArray();
        }
        public string[] Lighting(bool hold) => Animation(Setting(hold ? "LightingL" : "LightingN",
            hold ? "lightingL" : "lightingN"));
        public float ColumnValue(string key,int lane,float fallback)
        {
            var values=Setting(key,"").Split(',');
            return lane>=0 && lane<values.Length && float.TryParse(values[lane],NumberStyles.Float,
                CultureInfo.InvariantCulture,out float value) && !float.IsNaN(value) && !float.IsInfinity(value) ?
                value : fallback;
        }
        public float ColumnWidth(int lane) => Math.Max(1,ColumnValue("ColumnWidth",lane,30));
        public float LightingWidth(bool hold,int lane)
        {
            float value=ColumnValue(hold?"LightingLWidth":"LightingNWidth",lane,0);
            return value>0?value:ColumnWidth(lane);
        }
        public string[] StageLight() => Animation(Setting("StageLight","mania-stage-light"));
        public double StageLightRate => double.TryParse(Setting("LightFramePerSecond","60"),NumberStyles.Float,
            CultureInfo.InvariantCulture,out double rate) && rate>0 ? Math.Min(240,rate) : 24;
        public double LightingRate(bool hold)
        {
            if (hold) return double.TryParse(Setting("LightFramePerSecond","24"),NumberStyles.Float,
                CultureInfo.InvariantCulture,out double rate) && rate > 0 ? Math.Min(240,rate) : 24;
            return Math.Min(FrameRate,Math.Max(1,Lighting(false).Length)/.17);
        }
        public string HitSound(int bank = 0)
        {
            var names = new[] { "normal-hitnormal", "soft-hitnormal", "drum-hitnormal" };
            foreach (string name in new[] {names[Math.Max(0,Math.Min(2,bank))]}.Concat(names).Distinct())
                foreach (string extension in new[] { ".wav", ".ogg", ".mp3" })
                    if (files.TryGetValue(name + extension, out var file)) return file;
            return null;
        }
        public string[] NoteAnimation(int lane, string part)
        {
            lane = Math.Max(0, Math.Min(3, lane));
            string fallback = "mania-note" + (lane == 0 || lane == 3 ? "1" : "2");
            string suffix = part == "Head" ? "H" : part == "Body" ? "L" : part == "Tail" ? "T" : "";
            string key = part == "Head" ? "NoteImage" + lane + "H" : part == "Body" ? "NoteImage" + lane + "L" :
                part == "Tail" ? "NoteImage" + lane + "T" : "NoteImage" + lane;
            var frames = Animation(Setting(key, fallback + suffix));
            if (frames.Length == 0) frames = Animation(fallback + suffix);
            if (frames.Length == 0 && part != "Body")
                frames = Animation(Setting("NoteImage" + lane, fallback));
            return frames;
        }
        public string Note(int lane, string part) => NoteAnimation(lane, part).FirstOrDefault();
        public int NoteFrame(int lane, string part, double time) =>
            (int)(Math.Max(0, time) * FrameRate % Math.Max(1, NoteAnimation(lane, part).Length));
    }

    public static class OsuSkinArchive
    {
        public static string Import(string archive, string destination)
        {
            string id;
            using (var hash = SHA256.Create())
            using (var stream = File.OpenRead(archive))
                id = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").Substring(0, 20).ToLowerInvariant();
            Directory.CreateDirectory(destination);
            string final = Path.Combine(destination, id);
            if (Directory.Exists(final)) { new OsuSkinProfile(final); return final; }
            string temporary = Path.Combine(destination, id + ".importing");
            Directory.CreateDirectory(temporary);
            try {
                using (var zip = ZipFile.OpenRead(archive))
                {
                    var ini = zip.Entries.FirstOrDefault(entry =>
                        Path.GetFileName(entry.FullName.Replace('\\', '/')).Equals("skin.ini", StringComparison.OrdinalIgnoreCase));
                    if (ini == null) throw new InvalidDataException("Missing skin.ini");
                    string root = ini.FullName.Replace('\\', '/');
                    root = root.Substring(0, root.Length - "skin.ini".Length);
                    long total = 0;
                    foreach (var entry in zip.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/');
                        if (!name.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                        name = name.Substring(root.Length);
                        if (name.EndsWith("/")) continue;
                        string target = Path.GetFullPath(Path.Combine(temporary, name));
                        if (!target.StartsWith(Path.GetFullPath(temporary) + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid skin path");
                        string extension = Path.GetExtension(name).ToLowerInvariant();
                        if (extension != ".ini" && extension != ".png" && extension != ".jpg" &&
                            extension != ".wav" && extension != ".ogg" && extension != ".mp3") continue;
                        total += entry.Length;
                        if (entry.Length > 64L * 1024 * 1024 || total > 512L * 1024 * 1024)
                            throw new InvalidDataException("Skin archive is too large");
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, true);
                    }
                }
                new OsuSkinProfile(temporary);
                Directory.Move(temporary, final);
                return final;
            }
            catch {
                // Only remove our explicitly scoped extraction directory.
                if (Directory.Exists(temporary)) Directory.Delete(temporary, true);
                throw;
            }
        }
    }
}
