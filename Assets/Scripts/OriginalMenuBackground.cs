using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalMenuBackground : MonoBehaviour
    {
        public RawImage[] gradients;
        public Camera sourceCamera;
        public RenderTexture source, output;
        public Material heatTemplate;
        public Texture2D noise;
        public GameObject sourceView;
        public string effect = "_filter_heathaze";
        public Vector2 scale1 = new Vector2(65, 65), scale2 = new Vector2(65, 65);
        public float chromaSpread, camOffsetScale = 1;
        public float speed1 = .026f, speed2 = .024f, amount1 = 53, amount2 = 51;
        Material heat;
        double started;
        public float LastRenderedTime { get; private set; }
        void OnEnable()
        {
            started = Time.realtimeSinceStartupAsDouble;
            if (sourceView != null) sourceView.SetActive(true);
            EnsureRuntimeResources();
        }
        void OnDisable() { if (sourceView != null) sourceView.SetActive(false); }
        void LateUpdate() => Render((float)(Time.realtimeSinceStartupAsDouble - started));
        void EnsureRuntimeResources()
        {
            if (heatTemplate == null)
            {
                var shader = Shader.Find("Vivid/Original/" + effect + "_shader");
                if (shader != null) heatTemplate = new Material(shader);
            }
            if (heatTemplate == null || noise == null || sourceCamera == null || source == null || output == null)
            {
                Debug.LogError("OriginalMenuBackground is missing its source, output, noise, camera, or heat shader.");
                return;
            }
            if (!source.IsCreated()) source.Create();
            if (!output.IsCreated()) output.Create();
        }
        public void Render(float elapsed)
        {
            LastRenderedTime = elapsed;
            EnsureRuntimeResources();
            if (heatTemplate == null || noise == null || sourceCamera == null || source == null || output == null)
                return;
            foreach (var gradient in gradients)
            {
                if (gradient == null || gradient.texture == null) continue;
                var texture = gradient.texture;
                gradient.uvRect = new Rect(0, -elapsed * 60 / texture.height, 320f / texture.width, 180f / texture.height);
            }
            if (heat == null) heat = new Material(heatTemplate);
            OriginalFilterMetadata.ConfigureSampler(effect, "g_DistortTexture", noise);
            heat.SetFloat("_GmlSrc", 1);
            heat.SetFloat("_GmlDst", 0);
            heat.SetFloat("_BlitSource", 1);
            heat.SetTexture("_MainTex", source);
            heat.SetVector("gm_pSurfaceDimensions", new Vector4(320, 180, 0, 0));
            heat.SetVector("gm_pSurfaceTexelSize", new Vector4(1f / 320, 1f / 180, 0, 0));
            heat.SetVector("gm_pCamOffset", Vector4.zero);
            heat.SetFloat("gm_pTime", elapsed);
            heat.SetTexture("g_DistortTexture", noise);
            heat.SetVector("g_DistortTextureTexelSize", new Vector4(1f / noise.width, 1f / noise.height, 0, 0));
            heat.SetVector("g_Distort1Scale", new Vector4(scale1.x, scale1.y, 0, 0));
            heat.SetVector("g_Distort2Scale", new Vector4(scale2.x, scale2.y, 0, 0));
            heat.SetFloat("g_Distort1Speed", OriginalFilterMetadata.Value(
                effect, "g_Distort1Speed", speed1, elapsed));
            heat.SetFloat("g_Distort2Speed", OriginalFilterMetadata.Value(
                effect, "g_Distort2Speed", speed2, elapsed));
            heat.SetFloat("g_Distort1Amount", amount1);
            heat.SetFloat("g_Distort2Amount", amount2);
            heat.SetFloat("g_ChromaSpreadAmount", chromaSpread);
            heat.SetFloat("g_CamOffsetScale", camOffsetScale);
            if (heat.HasProperty("g_GlintCol")) heat.SetColor("g_GlintCol", Color.black);
            if (heat.HasProperty("g_TintCol")) heat.SetColor("g_TintCol", Color.white);
            if (heat.HasProperty("g_AddCol")) heat.SetColor("g_AddCol", Color.black);
            Canvas.ForceUpdateCanvases();
            sourceCamera.Render();
            Graphics.Blit(source, output, heat);
        }
        void OnDestroy() { if (heat != null) Destroy(heat); }
    }
}
