using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string destination = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Soundscan";
string source = @"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries";
Directory.CreateDirectory(destination);
var names = new HashSet<string> { "sp_tori", "sp_points", "sp_pyro_difficultysel",
    "sp_soundscanbg", "_filter_heathaze_noise_sprite", "_filter_underwater_noise_sprite",
    "sp_songselect_newconfirm_difficulties", "sp_songconfirm_arrows" };
foreach (var path in Directory.GetFiles(source, "*soundscan*.gml"))
    foreach (Match match in Regex.Matches(File.ReadAllText(path), @"\b(?:sp_|bg_)\w+\b"))
        names.Add(match.Value);
var sprites = new List<object>();
using (var worker = new TextureWorker()) {
    foreach (var sprite in Data.Sprites.Where(s => s != null && names.Contains(s.Name.Content))) {
        for (int i = 0; i < sprite.Textures.Count; i++)
            if (sprite.Textures[i]?.Texture != null)
                worker.ExportAsPNG(sprite.Textures[i].Texture, Path.Combine(destination, sprite.Name.Content + "_" + i + ".png"), null, true);
        sprites.Add(new { name = sprite.Name.Content, width = sprite.Width, height = sprite.Height,
            x = sprite.OriginX, y = sprite.OriginY, count = sprite.Textures.Count });
    }
}
File.WriteAllText(Path.Combine(destination, "sprites.json"), JsonConvert.SerializeObject(new { sprites }, Formatting.Indented));
string audio = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\OriginalAudio";
foreach (var sound in Data.Sounds.Where(s => s != null && (
    s.Name.Content == "sysmusic_cyberpunks_login" || s.Name.Content.StartsWith("arcade_menu_")))) {
    if (sound.AudioFile?.Data != null)
        File.WriteAllBytes(Path.Combine(audio, sound.Name.Content + ".ogg"), sound.AudioFile.Data);
}
Console.WriteLine("Soundscan sprites exported: " + sprites.Count);
