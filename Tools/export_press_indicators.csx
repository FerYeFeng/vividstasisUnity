using System;
using System.IO;
using System.Linq;
using UndertaleModLib.Util;
using Newtonsoft.Json;

EnsureDataLoaded();
string folder = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\OriginalSprites";
Directory.CreateDirectory(folder);
var sprites = Data.Sprites.Where(s => s != null &&
    (s.Name.Content == "sp_pressindicator_iidxstyle" ||
     s.Name.Content == "sp_pressindicator_iidxstyle_allison")).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder, sprite.Name.Content + "_" + i + ".png"), null, true);
File.WriteAllText(Path.Combine(folder, "press-indicators.json"), JsonConvert.SerializeObject(new {
    sprites = sprites.Select(s => new { name = s.Name.Content, width = s.Width, height = s.Height,
        x = s.OriginX, y = s.OriginY, count = s.Textures.Count })
}));
Console.WriteLine("Exported " + sprites.Length + " original lane beam sprites.");
