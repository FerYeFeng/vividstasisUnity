using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets/StreamingAssets/Story/Art");
Directory.CreateDirectory(folder);
var report = JObject.Parse(File.ReadAllText(Path.Combine(project, "Verification/story-source.json")));
var names = new HashSet<string>(report["referencedNames"].Values<string>());
names.Add("_filter_zoom_blur_noise");
names.Add("_filter_large_blur_noise");
string tileManifest = Path.Combine(project, "Assets/StreamingAssets/Betweenspace/tilesets.json");
if (File.Exists(tileManifest))
    names.UnionWith(JObject.Parse(File.ReadAllText(tileManifest))["sprites"].Values<string>());
var sprites = Data.Sprites.Where(s => s != null && names.Contains(s.Name.Content)).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++) {
            string path = Path.Combine(folder, sprite.Name.Content + "_" + i + ".png");
            if (!File.Exists(path))
                worker.ExportAsPNG(sprite.Textures[i].Texture, path, null, true);
        }
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count,
        speed = s.GMS2PlaybackSpeed, speedType = (int)s.GMS2PlaybackSpeedType })
}, Formatting.Indented));
var sounds = Data.Sounds.Where(s => s != null && names.Contains(s.Name.Content)).ToArray();
var audioFolder = Path.Combine(project, "Assets/StreamingAssets/OriginalAudio");
Directory.CreateDirectory(audioFolder);
foreach (var sound in sounds) {
    var bytes = sound.AudioFile?.Data;
    if (bytes != null) {
        string path = Path.Combine(audioFolder, sound.Name.Content + ".ogg");
        if (!File.Exists(path)) File.WriteAllBytes(path, bytes);
    }
}
File.WriteAllText(Path.Combine(folder, "audio.json"), JsonConvert.SerializeObject(new {
    sounds = sounds.Select(s => new { name = s.Name.Content, embedded = s.AudioFile?.Data != null,
        bytes = s.AudioFile?.Data?.Length ?? 0 })
}, Formatting.Indented));
Console.WriteLine("Exported " + sprites.Length + " original narrative sprite sets; " +
    sounds.Length + " referenced sounds.");
