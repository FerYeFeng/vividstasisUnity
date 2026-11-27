using System.Collections.Generic;
using UnityEngine;
namespace VividUnity
{
    public sealed class BitmapFont : ScriptableObject
    {
        public Texture2D atlas;
        public float atlasScale = 1;
        public BitmapGlyph[] glyphs;
        public float lineHeight = 10;
        public float verticalOffset;
        Dictionary<int, BitmapGlyph> lookup;
        public bool TryGet(int c, out BitmapGlyph glyph)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<int, BitmapGlyph>();
                foreach (var g in glyphs) lookup[g.character] = g;
            }
            return lookup.TryGetValue(c, out glyph);
        }
    }
}
