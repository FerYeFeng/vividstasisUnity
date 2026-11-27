using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

[InitializeOnLoad]
public static class GameplayPerformanceAudit
{
    static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo Render = typeof(EffectDirector).GetMethod("LateUpdate", Hidden);
    static readonly List<string> Rows = new List<string>();
    static string Folder => Environment.GetEnvironmentVariable("VIVID_PERF_OUTPUT") ?? "Verification/Performance";
    static RhythmApp app;
    static int stage, frame, scenario;
    static double deadline;
    static readonly List<double> DrawTimes = new List<double>(), TickTimes = new List<double>();
    static readonly List<double> ScriptTimes = new List<double>();
    static GameplayPerformanceAudit() { EditorApplication.update += Update; }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Use an isolated project.");
        Directory.CreateDirectory(Folder);
        SessionState.SetBool("GameplayPerformanceAudit", true);
        SessionState.SetFloat("GameplayPerformanceAudit.Lane", PlayerPrefs.GetFloat("original.option.lane_mode"));
        PlayerPrefs.SetFloat("original.option.lane_mode", 0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying = true;
        deadline = EditorApplication.timeSinceStartup + 300;
    }
    static void Update()
    {
        if (!SessionState.GetBool("GameplayPerformanceAudit", false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling) return;
        try {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 300;
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Performance audit timed out");
            if (stage == 0) {
                app = UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
                if (app == null || app.ui == null || app.ui.director == null) return;
                app.TestStart("terabyte", "ENCORE");
                stage = 1;
                return;
            }
            if (stage == 1) {
                if (!app.IsPlaying) return;
                app.ui.songTransition.Cancel();
                app.enabled = false;
                app.ui.director.enabled = false;
                if (scenario == 0) VerifyGlow(app.ui.director);
                frame = 0;
                DrawTimes.Clear(); TickTimes.Clear(); ScriptTimes.Clear();
                stage = 2;
            }
            if (stage == 2) {
                var director = app.ui.director;
                double time = 3 + frame / 240d;
                var clock = Stopwatch.StartNew();
                app.Session.Update(time, 0, 0, true);
                director.Tick(time);
                double tick = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                double script = 0;
                var callback = director.AutoplayFrameReady;
                director.AutoplayFrameReady = () => { script = clock.Elapsed.TotalMilliseconds; };
                Render.Invoke(director, null);
                director.AutoplayFrameReady = callback;
                double draw = clock.Elapsed.TotalMilliseconds;
                if (frame++ >= 30) {
                    TickTimes.Add(tick); DrawTimes.Add(draw); ScriptTimes.Add(script);
                }
                if (frame < 150) return;
                string name = scenario == 0 ? "ordinary" : scenario == 1 ? "tilted" : "supernova";
                Rows.Add($"{name},tickMs={TickTimes.Average():F3},renderMs={DrawTimes.Average():F3}," +
                    $"renderP95Ms={DrawTimes.OrderBy(x=>x).ElementAt(114):F3}," +
                    $"scriptMs={ScriptTimes.Average():F3}," +
                    $"target={Application.targetFrameRate},texture={director.postTexture.width}x{director.postTexture.height}");
                var previous = RenderTexture.active;
                RenderTexture.active = director.postTexture;
                var image = new Texture2D(director.postTexture.width, director.postTexture.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
                UnityEngine.Object.Destroy(image);
                RenderTexture.active = previous;
                VerifyFinalComposition(director, name);
                if (++scenario == 3) {
                    File.WriteAllLines(Path.Combine(Folder, "result.txt"), Rows);
                    Finish(0); return;
                }
                PlayerPrefs.SetFloat("original.option.lane_mode", scenario == 1 ? 1 : 0);
                app.enabled = true;
                app.TestStart(scenario == 2 ? "n7" : "terabyte", "ENCORE");
                stage = 1;
            }
        }
        catch (Exception error) {
            File.WriteAllText(Path.Combine(Folder, "error.txt"), error.ToString());
            Finish(1);
        }
    }
    static void VerifyFinalComposition(EffectDirector director, string name)
    {
        var optimized = Read(director.postTexture);
        director.compositionCamera.Render();
        var separateTexture = RenderTexture.GetTemporary(director.postTexture.descriptor);
        var previous = RenderTexture.active;
        Color32[] separate;
        try {
            Graphics.Blit(director.compositionTexture, separateTexture);
            separate = Read(separateTexture);
        }
        finally {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(separateTexture);
        }
        int different = optimized.Zip(separate, (a,b) => !a.Equals(b)).Count(value => value);
        Rows.Add($"PIXELS,{name},different={different}");
        if (different != 0) throw new Exception("Direct final composition changes pixels for " + name + ": " + different);
        Rows.Add("PASS,identical direct/copied final pixels " + name);
    }
    static void VerifyGlow(EffectDirector director)
    {
        var glow = typeof(EffectDirector).GetMethod("ApplyRoomGlow", Hidden);
        var shader = Shader.Find("Vivid/Original/RoomGlow");
        var material = new Material(shader);
        var input = new Texture2D(320, 180, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var colors = new Color32[320 * 180];
        for (int y = 0; y < 180; y++)
            for (int x = 0; x < 320; x++)
                colors[y * 320 + x] = new Color32((byte)x, (byte)y, (byte)(x ^ y), (byte)((x + y) % 256));
        input.SetPixels32(colors); input.Apply();
        var source = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
        var expected = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
        var actual = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
        source.Create(); expected.Create(); actual.Create();
        var previousTarget = RenderTexture.active;
        try {
            Graphics.Blit(input, source);
            foreach (float radius in new[] { 141f, 256f })
            foreach (float intensity in new[] { 0f, .5f, 1f }) {
                Graphics.Blit(source, expected);
                RenderTexture previous = source, prior = null;
                if (intensity > 0) {
                    for (int pass = 1; pass <= 5; pass++) {
                        var blur = RenderTexture.GetTemporary(320, 180, 0, RenderTextureFormat.ARGB32);
                        blur.filterMode = FilterMode.Bilinear;
                        material.SetFloat("g_GlowRadius", Mathf.Pow(radius, pass / 5f) * (pass % 2 == 0 ? -1 : 1));
                        Graphics.Blit(previous, blur, material, 0);
                        var merged = RenderTexture.GetTemporary(320, 180, 0, RenderTextureFormat.ARGB32);
                        material.SetTexture("_GlowTex", blur);
                        material.SetFloat("g_GlowIntensity", intensity);
                        Graphics.Blit(expected, merged, material, 1);
                        Graphics.Blit(merged, expected);
                        RenderTexture.ReleaseTemporary(merged);
                        if (prior != null) RenderTexture.ReleaseTemporary(prior);
                        prior = blur; previous = blur;
                    }
                    RenderTexture.ReleaseTemporary(prior);
                }
                glow.Invoke(director, new object[] { source, actual, radius, intensity });
                var old = Read(expected);
                var current = Read(actual);
                if (!old.SequenceEqual(current)) throw new Exception($"Glow pixels differ: {radius}/{intensity}");
                Rows.Add($"PASS,identical glow pixels radius={radius} intensity={intensity}");
            }
            foreach (var pair in new[] { (120,144d,144), (120,120d,120), (60,120d,60),
                (144,144d,144), (240,144d,144), (90,144d,72), (30,120d,30), (120,119.88d,120),
                (60,59.94d,60), (60,0d,60) })
                if (FrameRatePolicy.MobileTarget(pair.Item1, pair.Item2) != pair.Item3)
                    throw new Exception("Mobile cadence mismatch: " + pair);
            Rows.Add("PASS,mobile refresh cadence cases");
        }
        finally {
            RenderTexture.active = previousTarget;
            foreach (var rt in new[] { source, expected, actual }) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            UnityEngine.Object.Destroy(input); UnityEngine.Object.Destroy(material);
        }
    }
    static Color32[] Read(RenderTexture source)
    {
        var previous = RenderTexture.active;
        var pixels = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        try {
            RenderTexture.active = source;
            pixels.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
            pixels.Apply();
            return pixels.GetPixels32();
        }
        finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(pixels); }
    }
    static void Finish(int code)
    {
        PlayerPrefs.SetFloat("original.option.lane_mode", SessionState.GetFloat("GameplayPerformanceAudit.Lane", 0));
        SessionState.SetBool("GameplayPerformanceAudit", false);
        EditorApplication.Exit(code);
    }
}
