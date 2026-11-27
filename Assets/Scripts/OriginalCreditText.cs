using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OriginalCreditText : MaskableGraphic
    {
        public BitmapFont font;
        public OriginalCreditLine line;
        public float entered, departed = -1, elapsed;
        public double colorTime;
        public int lineIndex = -1;
        public override Texture mainTexture => font != null ? font.atlas : Texture2D.whiteTexture;
        public void Sample(float now) { elapsed = now; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (line == null || font == null) return;
            string text = BitmapText.DisplayValue(line.text);
            float width = 0;
            foreach (char ch in text) if (font.TryGet(ch, out var glyph)) width += glyph.advance;
            float x = -width / 2;
            for (int i = 0; i < text.Length; i++)
            {
                if (!font.TryGet(text[i], out var glyph)) continue;
                float entry = OriginalSongTransition.OutExpo(Mathf.Clamp01((elapsed - entered - i / 30f) * 2));
                float y = -10 * (1 - entry), alpha = entry;
                if (departed >= 0)
                {
                    float exit = Mathf.Clamp01((elapsed - departed - i / 30f) * 2);
                    y = 10 * (float)GmlRuntime.EaseByName("EaseInBack", exit, 0, 1, 1);
                    alpha = 1 - exit;
                }
                if (alpha > 0)
                {
                    Color black = new Color(0, 0, 0, alpha);
                    Outline(vh, glyph, x + 1, y, black);
                    Quad(vh, glyph, x + 1, y, black);
                    Outline(vh, glyph, x, y - 1, black);
                    var first = line.first; first.a *= alpha;
                    Quad(vh, glyph, x, y - 1, first);
                    var second = line.second;
                    second.a *= (float)((System.Math.Sin(colorTime * 5 + i * 5) + 1) / 2) * alpha;
                    Quad(vh, glyph, x, y - 1, second);
                }
                x += glyph.advance;
            }
        }
        void Outline(VertexHelper vh, BitmapGlyph glyph, float x, float y, Color color)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0) Quad(vh, glyph, x + dx, y + dy, color);
        }
        void Quad(VertexHelper vh, BitmapGlyph glyph, float x, float y, Color color)
        {
            float left = x + glyph.offset, right = left + glyph.width;
            float top = -y + font.verticalOffset, bottom = top - glyph.height;
            float u1 = (float)glyph.x / font.atlas.width, u2 = (float)(glyph.x + glyph.width) / font.atlas.width;
            float v1 = 1 - (float)(glyph.y + glyph.height) / font.atlas.height, v2 = 1 - (float)glyph.y / font.atlas.height;
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(left, bottom), color, new Vector2(u1, v1));
            vh.AddVert(new Vector3(left, top), color, new Vector2(u1, v2));
            vh.AddVert(new Vector3(right, top), color, new Vector2(u2, v2));
            vh.AddVert(new Vector3(right, bottom), color, new Vector2(u2, v1));
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }
    }
}
