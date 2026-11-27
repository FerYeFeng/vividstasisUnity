using System;
using System.IO;
using System.Linq;

EnsureDataLoaded();
string destination = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\OriginalAudio";
foreach (var sound in Data.Sounds.Where(s => s != null && s.Name.Content.StartsWith("sfx_songsel_")))
{
    var bytes = sound.AudioFile?.Data;
    Console.WriteLine(sound.Name.Content + " group=" + sound.GroupID + " audio=" + sound.AudioID +
        " embeddedBytes=" + bytes?.Length);
    if (bytes != null) File.WriteAllBytes(Path.Combine(destination, sound.Name.Content + ".ogg"), bytes);
}
