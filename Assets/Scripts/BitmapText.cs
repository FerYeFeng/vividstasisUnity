using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    [Serializable] public struct BitmapGlyph
    {
        public int character, x, y, width, height, advance, offset, yOffset;
    }
    [RequireComponent(typeof(CanvasRenderer))]
    public class BitmapText : MaskableGraphic
    {
        public BitmapFont font;
        [TextArea] [SerializeField] string value = "";
        public TextAnchor alignment = TextAnchor.UpperLeft;
        public float scale = 1;
        public float lineAdvance;
        public bool fit = true;
        public bool alignVisibleBounds;
        public bool fitHeight;
        public bool pixelSnap;
        public bool clipToParentRect;
        public bool gradient;
        public Color gradientTop = Color.white, gradientBottom = Color.white;
        BitmapFont FontFor(string sample) => font != null && !string.IsNullOrEmpty(sample) &&
            Array.Exists(sample.ToCharArray(), c => c > 127 && !font.TryGet(c, out _)) ? PixelLanguageFont.Get() : font;
        public static string DisplayValue(string text) =>
            string.Equals(text?.Trim(), "null", StringComparison.OrdinalIgnoreCase) ? "" : text ?? "";
        public string text
        {
            get => DisplayValue(value);
            set { value = DisplayValue(value); if (this.value == value) return; this.value = value; SetAllDirty(); }
        }
        protected override void OnEnable()
        {
            value = DisplayValue(value);
            base.OnEnable();
        }
        public override Texture mainTexture => FontFor(text) != null ? FontFor(text).atlas : Texture2D.whiteTexture;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var value = text;
            var font = FontFor(value);
            if (font == null || font.atlas == null || string.IsNullOrEmpty(value)) return;
            var r = rectTransform.rect;
            var lines = value.Split('\n');
            float lineHeight = lineAdvance > 0 ? lineAdvance : font.lineHeight;
            float s = scale, widest = 0;
            foreach (string line in lines) widest = Mathf.Max(widest, Measure(line, font));
            if (fit && widest * s > r.width) s = r.width / widest;
            float glyphTopOffset = 0;
            if (fitHeight)
            {
                float upper = float.PositiveInfinity, lower = float.NegativeInfinity;
                foreach (char c in value)
                    if (font.TryGet(c, out var glyph) && glyph.height > 0)
                    {
                        upper = Mathf.Min(upper, glyph.yOffset);
                        lower = Mathf.Max(lower, glyph.yOffset + glyph.height);
                    }
                if (!float.IsPositiveInfinity(upper))
                {
                    s = Mathf.Min(s, r.height / Mathf.Max(1, lower - upper));
                    glyphTopOffset = (font.verticalOffset - upper) * s;
                }
            }
            float top = r.yMax - glyphTopOffset;
            Rect? hardClip = null;
            if (clipToParentRect && transform.parent is RectTransform parent)
            {
                var parentRect = parent.rect;
                var lower = rectTransform.InverseTransformPoint(parent.TransformPoint(parentRect.min));
                var upper = rectTransform.InverseTransformPoint(parent.TransformPoint(parentRect.max));
                hardClip = Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
            }
            if (alignment == TextAnchor.MiddleCenter || alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.MiddleRight)
                top -= (r.height - lines.Length * lineHeight * s) / 2;
            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                float width = Measure(line, font), leftOffset = 0;
                if (alignVisibleBounds)
                {
                    VisibleBounds(line, font, out float left, out float right);
                    width = right - left;
                    leftOffset = left;
                }
                float x = r.xMin;
                if (alignment == TextAnchor.UpperCenter || alignment == TextAnchor.MiddleCenter)
                    x += (r.width - width * s) / 2 - leftOffset * s;
                else if (alignment == TextAnchor.UpperRight || alignment == TextAnchor.MiddleRight)
                    x = r.xMax - (width + leftOffset) * s;
                float y = top - l * lineHeight * s + font.verticalOffset * s;
                foreach (char c in line)
                {
                    if (!font.TryGet(c, out var g) && !font.TryGet('?', out g)) continue;
                    float glyphTop = y - g.yOffset * s;
                    float left = x + g.offset * s, right = left + g.width * s, bottom = glyphTop - g.height * s;
                    if (pixelSnap)
                    {
                        float dx = Mathf.Floor(left + .5f) - left;
                        float dy = Mathf.Floor(glyphTop + .5f) - glyphTop;
                        left += dx; right += dx;
                        glyphTop += dy; bottom += dy;
                    }
                    int n = vh.currentVertCount;
                    float u1 = g.x * font.atlasScale / font.atlas.width,
                        u2 = (g.x + g.width) * font.atlasScale / font.atlas.width;
                    float v1 = 1 - (g.y + g.height) * font.atlasScale / font.atlas.height,
                        v2 = 1 - g.y * font.atlasScale / font.atlas.height;
                    if (hardClip.HasValue)
                    {
                        var quad = Rect.MinMaxRect(left, bottom, right, glyphTop);
                        var uv = Rect.MinMaxRect(u1, v1, u2, v2);
                        if (!ClipGlyph(ref quad, ref uv, hardClip.Value)) { x += g.advance * s; continue; }
                        left=quad.xMin; right=quad.xMax; bottom=quad.yMin; glyphTop=quad.yMax;
                        u1=uv.xMin; u2=uv.xMax; v1=uv.yMin; v2=uv.yMax;
                    }
                    Color topColor = gradient ? Color.Lerp(gradientTop, gradientBottom,
                        Mathf.Clamp01((r.yMax - glyphTop) / Mathf.Max(1, r.height))) : color;
                    Color bottomColor = gradient ? Color.Lerp(gradientTop, gradientBottom,
                        Mathf.Clamp01((r.yMax - bottom) / Mathf.Max(1, r.height))) : color;
                    vh.AddVert(new Vector3(left, bottom), bottomColor, new Vector2(u1, v1));
                    vh.AddVert(new Vector3(left, glyphTop), topColor, new Vector2(u1, v2));
                    vh.AddVert(new Vector3(right, glyphTop), topColor, new Vector2(u2, v2));
                    vh.AddVert(new Vector3(right, bottom), bottomColor, new Vector2(u2, v1));
                    vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
                    x += g.advance * s;
                }
            }
        }
        public float Width(string line) => Measure(DisplayValue(line), FontFor(DisplayValue(line)));
        public static bool ClipGlyph(ref Rect quad, ref Rect uv, Rect clip)
        {
            var visible=Rect.MinMaxRect(Mathf.Max(quad.xMin,clip.xMin),Mathf.Max(quad.yMin,clip.yMin),
                Mathf.Min(quad.xMax,clip.xMax),Mathf.Min(quad.yMax,clip.yMax));
            if (visible.width<=0 || visible.height<=0 || quad.width<=0 || quad.height<=0) return false;
            uv=Rect.MinMaxRect(
                uv.xMin+(visible.xMin-quad.xMin)/quad.width*uv.width,
                uv.yMin+(visible.yMin-quad.yMin)/quad.height*uv.height,
                uv.xMin+(visible.xMax-quad.xMin)/quad.width*uv.width,
                uv.yMin+(visible.yMax-quad.yMin)/quad.height*uv.height);
            quad=visible;
            return true;
        }
        public float WidthInText(string line, string fullText) => Measure(DisplayValue(line), FontFor(DisplayValue(fullText)));
        static void VisibleBounds(string line, BitmapFont font, out float left, out float right)
        {
            float pen = 0;
            left = float.PositiveInfinity;
            right = float.NegativeInfinity;
            foreach (char c in line)
            {
                if (!font.TryGet(c, out var glyph) && !font.TryGet('?', out glyph)) continue;
                if (glyph.width > 0 && glyph.height > 0)
                {
                    left = Mathf.Min(left, pen + glyph.offset);
                    right = Mathf.Max(right, pen + glyph.offset + glyph.width);
                }
                pen += glyph.advance;
            }
            if (float.IsPositiveInfinity(left)) left = right = 0;
        }
        static float Measure(string line, BitmapFont font)
        {
            if (font == null) return 0;
            float w = 0;
            foreach (char c in line) if (font.TryGet(c, out var g)) w += g.advance;
            return w;
        }
    }
}
