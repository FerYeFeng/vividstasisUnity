using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalBackgroundSquares : MonoBehaviour
    {
        public RawImage[] squares;
        readonly System.Random random = new System.Random();
        double[] births;
        float[] sizes;
        Vector2[] positions;
        Texture2D raster, original;
        Color32[] pixels, texels;
        int rasterFrame = -1;
        double started;
        int frame;
        void OnEnable()
        {
            if (squares == null) return;
            started = Time.realtimeSinceStartupAsDouble;
            frame = 0;
            births = new double[squares.Length];
            sizes = new float[squares.Length];
            positions = new Vector2[squares.Length];
            rasterFrame = -1;
            if (raster == null)
            {
                original = new Texture2D(2, 2);
                original.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root,
                    "OriginalSprites/sp_v4bg_rect_0.png")));
                texels = original.GetPixels32();
                raster = new Texture2D(320, 180, TextureFormat.RGBA32, false) {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                pixels = new Color32[320 * 180];
            }
            for (int i = 0; i < births.Length; i++) { births[i] = -10; squares[i].gameObject.SetActive(false); }
            var image = squares[0];
            image.texture = raster;
            image.color = Color.white;
            image.rectTransform.pivot = new Vector2(0, 1);
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.rectTransform.sizeDelta = new Vector2(320, 180);
        }
        void Update() => Sample((float)(Time.realtimeSinceStartupAsDouble - started));
        public void Sample(float elapsed)
        {
            if (squares == null) return;
            if (births == null) OnEnable();
            int target = (int)(elapsed * 60);
            // obj_songselectbgeffect spawns once per original simulation frame.
            while (frame <= target)
            {
                int index = frame % squares.Length;
                births[index] = frame / 60d;
                sizes[index] = random.Next(51);
                positions[index] = new Vector2(random.Next(321), random.Next(181));
                frame++;
            }
            if (rasterFrame == target) return;
            rasterFrame = target;
            Array.Clear(pixels, 0, pixels.Length);
            for (int i = 0; i < squares.Length; i++)
            {
                float age = target / 60f - (float)births[i];
                bool active = age >= 0 && age < 2;
                if (!active) continue;
                float t = age < 1 ? age : 2 - age;
                float ease = t < .5f ? 2 * t * t : 1 - Mathf.Pow(-2 * t + 2, 2) / 2;
                float size = sizes[i] * ease;
                if (size <= 0) continue;
                float left = positions[i].x - size / 2, top = positions[i].y - size / 2;
                // Sample the original stretched sprite at native pixel centers before display scaling.
                int x0 = Mathf.Max(0, Mathf.CeilToInt(left - .5f));
                int y0 = Mathf.Max(0, Mathf.CeilToInt(top - .5f));
                int x1 = Mathf.Min(320, Mathf.CeilToInt(left + size - .5f));
                int y1 = Mathf.Min(180, Mathf.CeilToInt(top + size - .5f));
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int tx = Mathf.Clamp((int)((x + .5f - left) / size * original.width), 0, original.width - 1);
                        int ty = Mathf.Clamp((int)((y + .5f - top) / size * original.height), 0, original.height - 1);
                        var source = texels[(original.height - 1 - ty) * original.width + tx];
                        int pixel = (179 - y) * 320 + x;
                        pixels[pixel] = new Color32(0, 0, 0,
                            (byte)(source.a + (pixels[pixel].a * (255 - source.a) + 127) / 255));
                    }
            }
            raster.SetPixels32(pixels); raster.Apply(false, false);
            squares[0].gameObject.SetActive(true);
        }
        void OnDestroy()
        {
            if (raster != null) Destroy(raster);
            if (original != null) Destroy(original);
        }
    }
}
