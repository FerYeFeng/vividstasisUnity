using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets/StreamingAssets/Flowchart");
Directory.CreateDirectory(folder);
var objects = Data.GameObjects.Where(o => o != null &&
    new[] { "o_eventnode", "o_nodeinfo", "o_nodeflow_warning" }.Contains(o.Name.Content)).ToArray();
var sprites = Data.Sprites.Where(s => s != null && (
    objects.Any(o => o.Sprite == s) ||
    new[] { "sp_eventline_hud", "sp_n_nodecursor", "sp_s_nodecursor", "sp_nodeavailable",
        "bg_eventline", "sp_nodeflow_parallax_new", "_filter_heathaze_noise_sprite" }.Contains(s.Name.Content) ||
    s.Name.Content.StartsWith("flow") || s.Name.Content.StartsWith("sp_flow"))).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count }),
    objects = objects.Select(o => new { name = o.Name.Content, sprite = o.Sprite?.Name.Content })
}, Formatting.Indented));
foreach (var sound in Data.Sounds.Where(s => s != null && (
    s.Name.Content.StartsWith("flowloop_") || s.Name.Content == "sfx_solve_puzzle"))) {
    var bytes = sound.AudioFile?.Data;
    if (bytes != null) File.WriteAllBytes(Path.Combine(project,
        "Assets/StreamingAssets/OriginalAudio", sound.Name.Content + ".ogg"), bytes);
    Console.WriteLine(sound.Name.Content + ": " + (bytes?.Length.ToString() ?? "external audio group"));
}
Console.WriteLine("Exported " + sprites.Length + " Flowchart sprite sets.");
