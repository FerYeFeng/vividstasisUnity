using System;
using System.IO;
using System.Linq;
using UndertaleModLib.Util;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
string folder = Path.Combine(project, "Assets", "StreamingAssets", "Characters");
Directory.CreateDirectory(folder);
var sprite = Data.Sprites.First(s => s != null && s.Name.Content == "sp_set");
using (var worker = new TextureWorker())
    worker.ExportAsPNG(sprite.Textures[0].Texture, Path.Combine(folder, "sp_set_0.png"), null, true);
var sound = Data.Sounds.First(s => s != null && s.Name.Content == "select");
var bytes = sound.AudioFile?.Data;
if (bytes == null) throw new InvalidDataException("Original select sound is external.");
File.WriteAllBytes(Path.Combine(project, "Assets", "StreamingAssets", "OriginalAudio", "select.ogg"), bytes);
Console.WriteLine("Exported original equipped marker and select sound, bytes=" + bytes.Length);
