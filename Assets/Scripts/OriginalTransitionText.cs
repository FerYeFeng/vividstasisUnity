using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    // o_transitionletter_Draw_64: thirteen outline copies and one white glyph.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OriginalTransitionText : MaskableGraphic
    {
        public BitmapFont font;
        public BitmapFont compactFont;
        public string text = "";
        public float delay;
        public bool rightAligned, compactWhenWide;
        public Color outline = Color.black;
        float elapsed, exitElapsed = -1;
        static readonly Vector2[] copies = {
            new Vector2(-1, -2), new Vector2(0, -2), new Vector2(1, -2),
            new Vector2(-1, -1), new Vector2(1, -1),
            new Vector2(-1, 0), new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(2, -1), new Vector2(2, 0),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(2, 1)
        };
        BitmapFont UsedFont => compactWhenWide && Width(font) > 200 ? compactFont : font;
        public override Texture mainTexture => UsedFont != null ? UsedFont.atlas : Texture2D.whiteTexture;
        float Width(BitmapFont face)
        {
            float width = 0;
            if (face != null) foreach (char ch in BitmapText.DisplayValue(text))
                if (face.TryGet(ch, out var glyph)) width += glyph.advance;
            return width;
        }
        public void Sample(float time, float departure)
        {
            elapsed = time; exitElapsed = departure;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var text = BitmapText.DisplayValue(this.text);
            var face = UsedFont;
            if (face == null || face.atlas == null) return;
            float x = rightAligned ? -Width(face) : 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (!face.TryGet(text[i], out var glyph) && !face.TryGet('?', out glyph)) continue;
                float entry = Mathf.Clamp01((elapsed - delay - i * .02f) / (1f / 6));
                float alpha = OriginalSongTransition.OutExpo(entry);
                float y = -20 * (1 - alpha);
                if (exitElapsed >= 0)
                {
                    float exit = Mathf.Pow(Mathf.Clamp01((exitElapsed - i * .02f) / .25f), 5);
                    y += 50 * exit;
                    alpha *= 1 - exit;
                }
                if (alpha > 0)
                {
                    Color edge = outline; edge.a *= alpha;
                    foreach (var offset in copies) Quad(vh, face, glyph, x + offset.x, y + offset.y, edge);
                    Quad(vh, face, glyph, x, y - 1, new Color(1, 1, 1, alpha));
                }
                x += glyph.advance;
            }
        }
        static void Quad(VertexHelper vh, BitmapFont face, BitmapGlyph glyph, float x, float y, Color tint)
        {
            float left = x + glyph.offset, right = left + glyph.width;
            float top = -y + face.verticalOffset, bottom = top - glyph.height;
            float u1 = (float)glyph.x / face.atlas.width, u2 = (float)(glyph.x + glyph.width) / face.atlas.width;
            float v1 = 1 - (float)(glyph.y + glyph.height) / face.atlas.height;
            float v2 = 1 - (float)glyph.y / face.atlas.height;
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(left, bottom), tint, new Vector2(u1, v1));
            vh.AddVert(new Vector3(left, top), tint, new Vector2(u1, v2));
            vh.AddVert(new Vector3(right, top), tint, new Vector2(u2, v2));
            vh.AddVert(new Vector3(right, bottom), tint, new Vector2(u2, v1));
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }
    }
}
