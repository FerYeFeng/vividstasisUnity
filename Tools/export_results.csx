using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string folder = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Results";
Directory.CreateDirectory(folder);
var objects = Data.GameObjects.Where(o => o != null &&
    (o.Name.Content.StartsWith("o_2023res_") || o.Name.Content == "obj_resultsJudges")).ToArray();
var sprites = Data.Sprites.Where(s => s != null && (objects.Any(o => o.Sprite == s) ||
    new[] { "bg_eventline", "sp_v3bg_mainmenu", "sp_2023res_boost", "sp_2023res_earningbar",
        "sp_classes", "sp_rate1225_star", "sp_pixel", "sp_diamonddust", "_filter_heathaze_noise_sprite" }.Contains(s.Name.Content))).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture, Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name=s.Name.Content, width=s.Width, height=s.Height,
        x=s.OriginX, y=s.OriginY, count=s.Textures.Count }),
    objects = objects.Select(o => new { name=o.Name.Content, sprite=o.Sprite?.Name.Content })
}, Formatting.Indented));
Console.WriteLine("Exported original results sprites: " + sprites.Length);
using (var worker = new TextureWorker())
    foreach (var font in Data.Fonts.Where(f => f != null &&
        new[] { "fnt_resultsscore", "fnt_2026results" }.Contains(f.Name.Content))) {
        worker.ExportAsPNG(font.Texture, Path.Combine(folder, font.Name.Content + ".png"));
        using (var writer = new StreamWriter(Path.Combine(folder, font.Name.Content + ".csv"))) {
            writer.WriteLine($"{font.EmSize};{font.ScaleX};{font.ScaleY}");
            foreach (var g in font.Glyphs)
                writer.WriteLine($"{g.Character};{g.SourceX};{g.SourceY};{g.SourceWidth};{g.SourceHeight};{g.Shift};{g.Offset}");
        }
        Console.WriteLine("Exported font: " + font.Name.Content);
    }
