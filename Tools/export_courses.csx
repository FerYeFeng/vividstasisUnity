using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets", "StreamingAssets", "Courses");
Directory.CreateDirectory(folder);
var names = new[] { "sp_courseselect_course", "sp_courseselect_course_locked", "sp_raingrad",
    "sp_challengegauge_outer", "sp_challengegauge_inner", "sp_challengegauge_types",
    "sp_lifedepleted", "sp_lifedepleted_tint" };
foreach (var obj in Data.GameObjects.Where(o => o != null && new[] {
    "o_courseselect_top", "o_courseobject", "o_challengegauge", "o_lifedepleted",
    "o_lifedepleted_tint", "o_2023res_coursesummarywindow" }.Contains(o.Name.Content)))
    Console.WriteLine(obj.Name.Content + " sprite=" + obj.Sprite?.Name.Content);
var sprites = Data.Sprites.Where(s => s != null && (names.Contains(s.Name.Content) ||
    s.Name.Content.Contains("courseselect") || s.Name.Content.Contains("coursesummary") ||
    s.Name.Content.Contains("lifedepleted"))).ToArray();
using (var worker = new TextureWorker())
{
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
    var font = Data.Fonts.First(f => f != null && f.Name.Content == "fnt_superstar");
    string fontPath = Path.Combine(project, "Assets", "Original", "fnt_superstar");
    worker.ExportAsPNG(font.Texture, fontPath + ".png");
    using (var writer = new StreamWriter(fontPath + ".csv"))
    {
        writer.WriteLine($"{font.EmSize};{font.ScaleX};{font.ScaleY}");
        foreach (var glyph in font.Glyphs)
            writer.WriteLine($"{glyph.Character};{glyph.SourceX};{glyph.SourceY};{glyph.SourceWidth};{glyph.SourceHeight};{glyph.Shift};{glyph.Offset}");
    }
}
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count })
}, Formatting.Indented));
foreach (var sound in Data.Sounds.Where(s => s != null && new[] {
    "sfx_failsong", "_2024resultsleadin", "_2024results" }.Contains(s.Name.Content)))
{
    var bytes = sound.AudioFile?.Data;
    if (bytes != null) File.WriteAllBytes(Path.Combine(project, "Assets", "StreamingAssets",
        "OriginalAudio", sound.Name.Content + ".ogg"), bytes);
    Console.WriteLine(sound.Name.Content + " bytes=" + bytes?.Length);
}
Console.WriteLine("Exported " + sprites.Length + " course sprite sets.");
