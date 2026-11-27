using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class WorldcrossBackground : MonoBehaviour
    {
        public RawImage[] layers;
        public Shader tileShader, heatShader;
        readonly string[] names = { "bg_eventline", "sp_v3bg_mainmenu", "sp_v4bg_pattern", "sp_v4bg_arcade", "sp_invertBanner" };
        RenderTexture[] source, output;
        Material tile;
        Material[] heat;
        double started;
        void OnEnable()
        {
            started = Time.realtimeSinceStartupAsDouble;
            if (source != null) return;
            tile = new Material(tileShader);
            source = new RenderTexture[5]; output = new RenderTexture[5]; heat = new Material[5];
            for (int i = 0; i < 5; i++)
            {
                source[i] = Surface(); output[i] = Surface();
                layers[i].texture = output[i]; layers[i].raycastTarget = false;
                if (i == 0 || i == 2 || i == 3) heat[i] = new Material(heatShader);
            }
        }
        static RenderTexture Surface()
        {
            var result = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            result.Create(); return result;
        }
        void LateUpdate()
        {
            float time = (float)(Time.realtimeSinceStartupAsDouble - started);
            var noise = WorldcrossAssets.Texture("_filter_heathaze_noise_sprite");
            OriginalFilterMetadata.ConfigureSampler("_filter_heathaze", "g_DistortTexture", noise);
            for (int i = 0; i < 5; i++)
            {
                var image = WorldcrossAssets.Texture(names[i]);
                float x = i == 3 || i == 4 ? -60 * time : 0;
                float y = i == 1 ? -60 * time : i == 4 ? 156 : 0;
                tile.SetVector("_Window", new Vector4(320f / image.width, 180f / image.height, -x / image.width, y / image.height));
                tile.SetFloat("_TileX", i == 0 ? 0 : 1);
                tile.SetFloat("_TileY", i == 0 || i == 4 ? 0 : 1);
                Graphics.Blit(image, source[i], tile);
                if (heat[i] != null)
                {
                    var material = heat[i];
                    material.SetFloat("_BlitSource", 1); material.SetFloat("_GmlSrc", 1); material.SetFloat("_GmlDst", 0);
                    material.SetTexture("g_DistortTexture", noise);
                    material.SetVector("gm_pSurfaceDimensions", new Vector4(320, 180, 0, 0));
                    material.SetVector("gm_pSurfaceTexelSize", new Vector4(1f / 320, 1f / 180, 0, 0));
                    material.SetVector("g_DistortTextureTexelSize", new Vector4(1f / noise.width, 1f / noise.height, 0, 0));
                    material.SetVector("gm_pCamOffset", Vector4.zero);
                    float scale1 = i == 0 ? 15 : i == 2 ? 55 : 25;
                    float scale2 = i == 0 ? 15 : i == 2 ? 35 : 25;
                    float speed1 = i == 0 ? .1f : i == 2 ? .042f : .05f;
                    float speed2 = i == 0 ? .1f : i == 2 ? .025f : .05f;
                    material.SetVector("g_Distort1Scale", new Vector4(scale1, scale1, 0, 0));
                    material.SetVector("g_Distort2Scale", new Vector4(scale2, scale2, 0, 0));
                    material.SetFloat("g_Distort1Speed", OriginalFilterMetadata.Value("_filter_heathaze", "g_Distort1Speed", speed1, time));
                    material.SetFloat("g_Distort2Speed", OriginalFilterMetadata.Value("_filter_heathaze", "g_Distort2Speed", speed2, time));
                    material.SetFloat("g_Distort1Amount", i == 2 ? 32 : 15);
                    material.SetFloat("g_Distort2Amount", i == 3 ? 32 : 0);
                    material.SetFloat("g_ChromaSpreadAmount", i == 0 ? 1.5f : 0);
                    material.SetFloat("g_CamOffsetScale", i == 0 ? 0 : 1);
                    material.SetFloat("gm_pTime", time);
                    Graphics.Blit(source[i], output[i], material);
                }
                else Graphics.Blit(source[i], output[i]);
                layers[i].color = new Color(1, 1, 1, i == 3 ? 122f / 255 : 1);
            }
        }
        void OnDestroy()
        {
            if (source == null) return;
            for (int i = 0; i < 5; i++) { source[i].Release(); output[i].Release(); Destroy(source[i]); Destroy(output[i]); if (heat[i] != null) Destroy(heat[i]); }
            Destroy(tile);
        }
    }
}
