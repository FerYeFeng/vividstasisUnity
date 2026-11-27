using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UndertaleModLib.Util;

EnsureDataLoaded();
string folder = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Profile";
Directory.CreateDirectory(folder);
var objects = Data.GameObjects.Where(o => o != null && new[] { "o_statprofile","o_title","o_achievement" }.Contains(o.Name.Content)).ToArray();
File.WriteAllText(Path.Combine(folder,"objects.json"),JsonConvert.SerializeObject(objects.Select(o => new {
    name=o.Name.Content,sprite=o.Sprite?.Name.Content
}),Formatting.Indented));
var wanted = new[] { "sp_achievements","sp_achievement_hidden","sp_achievements_overlay",
    "sp_profile_newstoryindic","sp_mirikey","sp_points","sp_battery","sp_classes","sp_rate1225_star" };
var sprites = Data.Sprites.Where(s => s != null && (wanted.Contains(s.Name.Content) ||
    objects.Any(o => o.Sprite == s))).ToArray();
using (var worker = new TextureWorker())
    foreach (var sprite in sprites)
    {
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,Path.Combine(folder,sprite.Name.Content+"_"+i+".png"),null,true);
        Console.WriteLine(sprite.Name.Content+": "+sprite.Width+"x"+sprite.Height+", "+sprite.Textures.Count);
    }
File.WriteAllText(Path.Combine(folder,"sprites.json"),JsonConvert.SerializeObject(new {
    sprites=sprites.Select(s => new { name=s.Name.Content,width=s.Width,height=s.Height,
        x=s.OriginX,y=s.OriginY,count=s.Textures.Count })
},Formatting.Indented));
