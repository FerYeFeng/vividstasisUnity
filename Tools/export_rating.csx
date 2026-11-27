using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UndertaleModLib.Util;

EnsureDataLoaded();
string folder = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Rating";
Directory.CreateDirectory(folder);
var wanted = new HashSet<string> { "sp_ratingWindow0","sp_dxstars","sp_leaderboard_arrow",
    "sp_check","sp_arrows","sp_saveimage" };
using (var worker = new TextureWorker())
    foreach (var sprite in Data.Sprites.Where(s => s != null && (wanted.Contains(s.Name.Content) ||
        s.Name.Content.StartsWith("ratingimage_") || s.Name.Content.StartsWith("title_") ||
        s.Name.Content == "sp_profiletitle")))
    {
        for (int i = 0; i < sprite.Textures.Count; i++)
            worker.ExportAsPNG(sprite.Textures[i].Texture,
                Path.Combine(folder,sprite.Name.Content+"_"+i+".png"),null,true);
        Console.WriteLine(sprite.Name.Content+": "+sprite.Width+"x"+sprite.Height+", "+sprite.Textures.Count+" frames");
    }
using (var worker = new TextureWorker())
    foreach (var font in Data.Fonts.Where(f => f != null &&
        (f.Name.Content == "fnt_rateimg" || f.Name.Content == "fnt_monacovs")))
    {
        worker.ExportAsPNG(font.Texture,Path.Combine(folder,font.Name.Content+".png"));
        using (var writer = new StreamWriter(Path.Combine(folder,font.Name.Content+".csv")))
        {
            writer.WriteLine($"{font.EmSize};{font.ScaleX};{font.ScaleY}");
            foreach (var glyph in font.Glyphs)
                writer.WriteLine($"{glyph.Character};{glyph.SourceX};{glyph.SourceY};{glyph.SourceWidth};{glyph.SourceHeight};{glyph.Shift};{glyph.Offset}");
        }
    }
