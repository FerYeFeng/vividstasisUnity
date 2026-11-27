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
var names = new HashSet<string>(JObject.Parse(File.ReadAllText(Path.Combine(folder, "sprites.json")))["sprites"]
    .Select(s => (string)s["name"]));
foreach (string file in new[] {"Story/scripts.json", "Effects/scripts.json", "Story/rooms.json", "Effects/rooms.json"})
    foreach (var value in JObject.Parse(File.ReadAllText(Path.Combine(project, "Assets/StreamingAssets", file)))
        .Descendants().OfType<JValue>().Where(v => v.Type == JTokenType.String))
        names.Add((string)value);
// These original escape-room scripts construct numbered sprite names at runtime.
foreach(string prefix in new[] {"sp_cn_boss_terminal_","sp_sn_orb","sp_sn_pedestal","sp_sn_terminal"})
    names.UnionWith(Data.Sprites.Where(s=>s!=null && s.Name.Content.StartsWith(prefix)).Select(s=>s.Name.Content));
var sprites = Data.Sprites.Where(s => s != null && names.Contains(s.Name.Content)).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++) {
            string path = Path.Combine(folder, sprite.Name.Content + "_" + i + ".png");
            if (!File.Exists(path)) worker.ExportAsPNG(sprite.Textures[i].Texture, path, null, true);
        }
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name=s.Name.Content, width=s.Width, height=s.Height,
        x=s.OriginX, y=s.OriginY, count=s.Textures.Count, speed=s.GMS2PlaybackSpeed,
        speedType=(int)s.GMS2PlaybackSpeedType })
}, Formatting.Indented));
var groups = Data.TextureGroupInfo.Where(g => g != null).Select(g => new {
    name=g.Name.Content, pages=g.TexturePages.Select(p => Data.EmbeddedTextures.IndexOf(p.Resource)).ToArray()
}).ToList();
// This source group name is absent from the shipped group table. Prefetch the
// real pages referenced by the episode instead of failing before its first line.
if (!groups.Any(g => g.name == "tg_scene_e26")) {
    string episode=string.Join("\n", Directory.GetFiles(
        @"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries","gml_GlobalScript_ss_c1_e26*.gml")
        .Select(File.ReadAllText));
    var episodeNames=new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(episode,@"\b\w+\b")
        .Select(m=>m.Value));
    groups.Add(new {name="tg_scene_e26", pages=sprites.Where(s=>episodeNames.Contains(s.Name.Content))
        .SelectMany(s=>s.Textures).Select(f=>Data.EmbeddedTextures.IndexOf(f.Texture.TexturePage))
        .Distinct().ToArray()});
}
var pages = Data.EmbeddedTextures.Select((page,index) => new {
    id=index, sprites=sprites.Where(s => s.Textures.Any(f => f?.Texture?.TexturePage == page))
        .Select(s => s.Name.Content).ToArray()
}).ToArray();
File.WriteAllText(Path.Combine(project, "Assets/StreamingAssets/Story/texture-groups.json"),
    JsonConvert.SerializeObject(new {groups,pages}, Formatting.Indented));
var sounds = Data.Sounds.Where(s => s != null && names.Contains(s.Name.Content)).ToArray();
foreach (var sound in sounds)
    if (sound.AudioFile?.Data != null) {
        string path=Path.Combine(project,"Assets/StreamingAssets/OriginalAudio",sound.Name.Content+".ogg");
        if (!File.Exists(path)) File.WriteAllBytes(path,sound.AudioFile.Data);
    }
Console.WriteLine("Dependencies: "+sprites.Length+" sprites, "+sounds.Length+" sounds, "+groups.Count+" groups.");
