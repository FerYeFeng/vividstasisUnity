using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using VividUnity;

public static class VerifyRendering
{
    public static void Run()
    {
        var runtime = new GmlRuntime(GmlRuntime.LoadLibrary());
        int[] sources = { 5, 5, 5, 0 };
        int[] destinations = { 10, 1, 6, 6 };
        for (int mode = 0; mode < 4; mode++)
        {
            runtime.Invoke("gpu_set_blendmode", runtime.cc, (double)mode);
            runtime.Invoke("draw_rectangle", runtime.cc, 0d, 0d, 1d, 1d, false);
            runtime.Draw();
            var command = runtime.draws[0];
            if (command.blendSource != sources[mode] || command.blendDestination != destinations[mode] ||
                command.blendOperation != 0)
                throw new Exception("GameMaker blend mode mismatch: " + mode);
        }
        var failures = new System.Collections.Generic.List<string>();
        foreach (string path in Directory.GetFiles("Assets/Shaders/Original", "*.shader"))
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path.Replace('\\', '/'));
            var material = new Material(shader);
            for (int pass = 0; pass < material.passCount; pass++) material.SetPass(pass);
            if (ShaderUtil.ShaderHasError(shader)) failures.Add(path);
            UnityEngine.Object.DestroyImmediate(material);
        }
        if (failures.Count > 0) throw new Exception("Shaders failed to compile: " + string.Join(", ", failures));
        var source = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
        var glow = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
        source.SetPixel(0, 0, new Color(.2f, .3f, .4f, 1)); source.Apply();
        glow.SetPixel(0, 0, new Color(.6f, .5f, .4f, 1)); glow.Apply();
        var blend = new Material(Shader.Find("Vivid/Original/RoomGlow"));
        blend.SetTexture("_GlowTex", glow); blend.SetFloat("g_GlowIntensity", .5f);
        var output = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var previous = RenderTexture.active;
        Graphics.Blit(source, output, blend, 1);
        RenderTexture.active = output;
        var result = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
        result.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); result.Apply();
        Color actual = result.GetPixel(0, 0);
        RenderTexture.active = previous;
        if (Math.Abs(actual.r - .44f) > .012f || Math.Abs(actual.g - .475f) > .012f ||
            Math.Abs(actual.b - .52f) > .012f)
            throw new Exception("Glow must use the original screen blend: " + actual);
        output.Release();
        foreach (var asset in new UnityEngine.Object[] { source, glow, result, output, blend })
            UnityEngine.Object.DestroyImmediate(asset);
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/rendering.txt", "PASS: four original blend modes, shader compilation and GPU screen-blend pixels.");
        Debug.Log("VIVID_RENDERING_PASS");
    }
}
