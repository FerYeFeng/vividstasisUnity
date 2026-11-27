using System;
using System.IO;
using System.Linq;

EnsureDataLoaded();
var sound = Data.Sounds.Single(item => item != null && item.Name.Content == "arcade_results_loop");
var bytes = sound.AudioFile?.Data;
if (bytes == null || bytes.Length == 0) throw new InvalidDataException("Original Arcade results audio is not embedded.");
File.WriteAllBytes(@"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\OriginalAudio\arcade_results_loop.ogg", bytes);
Console.WriteLine("Exported original Arcade results loop: " + bytes.Length + " bytes.");
