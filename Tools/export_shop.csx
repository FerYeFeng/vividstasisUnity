using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets", "StreamingAssets", "Shop");
Directory.CreateDirectory(folder);
var room = Data.Rooms.First(r => r != null && r.Name.Content == "scene_newstore");
File.WriteAllText(Path.Combine(folder, "room.json"), JsonConvert.SerializeObject(new {
    name = room.Name.Content,
    layers = room.Layers.Select(l => new {
        name = l.LayerName.Content, depth = l.LayerDepth, x = l.XOffset, y = l.YOffset,
        hspeed = l.HSpeed, vspeed = l.VSpeed,
        sprite = l.BackgroundData?.Sprite?.Name.Content,
        color = l.BackgroundData?.Color
    })
}, Formatting.Indented));
var particle = Data.GameObjects.First(o => o != null && o.Name.Content == "o_pt_dollar");
Console.WriteLine("Dollar particle sprite=" + particle.Sprite?.Name.Content);
var sprites = Data.Sprites.Where(s => s != null && (
    s.Name.Content.StartsWith("sp_newstore_") || s.Name.Content.StartsWith("sp_tc_") ||
    s.Name.Content.StartsWith("sp_cs_") ||
    s == particle.Sprite ||
    new[] { "sp_tori", "sp_tori_angy", "sp_alreadyown" }.Contains(s.Name.Content))).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count })
}, Formatting.Indented));
foreach (var sound in Data.Sounds.Where(s => s != null && new[] {
    "bgm_store_350", "weh1", "weh2", "weh3", "weh4", "sfx_view_log", "Powerup24", "buzzer"
}.Contains(s.Name.Content)))
{
    var bytes = sound.AudioFile?.Data;
    if (bytes != null) File.WriteAllBytes(Path.Combine(project, "Assets", "StreamingAssets",
        "OriginalAudio", sound.Name.Content + ".ogg"), bytes);
    Console.WriteLine(sound.Name.Content + " bytes=" + bytes?.Length);
}
Console.WriteLine("Exported " + sprites.Length + " shop sprite sets.");
