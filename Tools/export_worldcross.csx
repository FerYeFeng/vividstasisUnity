using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets", "StreamingAssets", "Worldcross");
Directory.CreateDirectory(folder);
var names = new[] { "sp_wc_newlobby_menu", "sp_multiplayer_newlobby", "sp_wc_line",
    "sp_wc_player", "sp_wc_sticker_window", "sp_wc_stickercursor", "sp_wc_stickers",
    "sp_multiplayer_entercode", "sp_invertBanner", "sp_v4bg_arcade", "sp_v4bg_pattern",
    "sp_v3bg_mainmenu", "bg_eventline", "_filter_heathaze_noise_sprite",
    "sp_songselect_newconfirm_difficulties", "sp_songconfirm_arrows" };
var sprites = Data.Sprites.Where(s => s != null && names.Contains(s.Name.Content)).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
File.WriteAllText(Path.Combine(folder, "sprites.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count })
}, Formatting.Indented));
var sounds = Data.Sounds.Where(s => s != null && (
    s.Name.Content.StartsWith("worldcrosshalfpipe") || s.Name.Content.StartsWith("sfx_wc_") ||
    s.Name.Content.StartsWith("sfx_songsel_") ||
    new[] { "sfx_count1", "sfx_count2", "sfx_count3" }.Contains(s.Name.Content))).ToArray();
string audio = Path.Combine(project, "Assets", "StreamingAssets", "OriginalAudio");
foreach (var sound in sounds)
{
    var bytes = sound.AudioFile?.Data;
    if (bytes != null) File.WriteAllBytes(Path.Combine(audio, sound.Name.Content + ".ogg"), bytes);
    Console.WriteLine(sound.Name.Content + ": " + (bytes?.Length.ToString() ?? "external audio group"));
}
Console.WriteLine("Exported " + sprites.Length + " Worldcross sprite sets.");
