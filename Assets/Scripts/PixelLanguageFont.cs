using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    public static class PixelLanguageFont
    {
        [Serializable] sealed class Glyphs { public BitmapGlyph[] glyphs; }
        static readonly Dictionary<string, BitmapFont> fonts = new Dictionary<string, BitmapFont>();
        public static BitmapFont Get()
        {
            string name = LanguageService.Current == 2 ? "ja" : "zh_hans";
            if (fonts.TryGetValue(name, out var font)) return font;
            string path = Path.Combine(ContentFiles.Root, "PixelFonts", name);
            font = ScriptableObject.CreateInstance<BitmapFont>();
            font.name = "PixelLanguageFont_" + name;
            font.atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!font.atlas.LoadImage(File.ReadAllBytes(path + ".png"), true))
                throw new InvalidDataException("Cannot load pixel language atlas: " + path);
            font.atlas.filterMode = FilterMode.Point;
            font.atlas.wrapMode = TextureWrapMode.Clamp;
            font.glyphs = JsonUtility.FromJson<Glyphs>(File.ReadAllText(path + ".json")).glyphs;
            font.lineHeight = 10; font.verticalOffset = 0;
            fonts.Add(name, font);
            return font;
        }
    }
}
