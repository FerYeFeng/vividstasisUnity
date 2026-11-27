using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;
using VividUnity;

[InitializeOnLoad]
public static class OriginalVideoAudit
{
    [Serializable] sealed class Result
    {
        public string file, status, error;
        public int width, height;
        public double duration;
        public long decodedFrame;
    }
    [Serializable] sealed class Report { public List<Result> results = new List<Result>(); }
    static readonly Report report = new Report();
    static readonly string folder = Path.GetFullPath("Verification/ContentVideo");
    static OriginalVideoPlayer bridge;
    static VideoPlayer player;
    static GmlRuntime runtime;
    static string[] files;
    static int index, stage;
    static double deadline;
    static long initialFrame;
    static bool seeking;
    static string error;
    static Result current;
    static OriginalVideoAudit() { EditorApplication.update += Update; }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated background project.");
        Directory.CreateDirectory(folder);
        SessionState.SetBool("OriginalVideoAudit.Armed", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.isPlaying = true;
    }
    static object Call(string name, params object[] args) => runtime.Invoke(name, runtime.global, args);
    static void Update()
    {
        if (!Application.isBatchMode || !SessionState.GetBool("OriginalVideoAudit.Armed", false) ||
            !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try {
            if (bridge == null) {
                files = Directory.GetFiles(Path.Combine(Application.streamingAssetsPath, "MOVIE"), "*.mp4");
                Array.Sort(files, StringComparer.Ordinal);
                runtime = new GmlRuntime(new GmlLibrary {
                    objects = Array.Empty<GmlDefinition>(), globals = Array.Empty<GmlEvent>()
                });
                bridge = new GameObject("Original video background verification").AddComponent<OriginalVideoPlayer>();
                bridge.Bind(runtime);
                player = bridge.GetComponent<VideoPlayer>();
                player.errorReceived += (_, message) => error = message;
                player.seekCompleted += _ => seeking = false;
                Call("video_set_volume", 0d);
            }
            if (current == null) {
                if (index == files.Length) { Finish(); return; }
                current = new Result {file = Path.GetFileName(files[index]), status = "running"};
                error = null;
                Call("video_open", files[index]);
                deadline = EditorApplication.timeSinceStartup + 25;
                stage = 0;
            }
            if (error != null) throw new InvalidOperationException(error);
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Original video did not decode at stage " + stage);
            if (!player.isPrepared || player.texture == null || player.frame < 0) return;
            if (stage == 0) {
                current.width = player.texture.width; current.height = player.texture.height;
                current.duration = GmlRuntime.Number(Call("video_get_duration")) / 1000;
                if (current.width <= 0 || current.height <= 0 || current.duration <= 0)
                    throw new InvalidDataException("Invalid original video dimensions or duration.");
                Call("video_pause");
                if (GmlRuntime.Number(Call("video_get_status")) != 3 || player.isPlaying)
                    throw new InvalidOperationException("Original video pause did not take effect.");
                Call("video_enable_loop", true);
                if (!player.isLooping) throw new InvalidOperationException("Original video loop did not take effect.");
                Call("video_enable_loop", false);
                Call("video_resume");
                if (GmlRuntime.Number(Call("video_get_status")) != 2)
                    throw new InvalidOperationException("Original video resume did not take effect.");
                initialFrame = player.frame;
                seeking = player.canSetTime;
                if (seeking) Call("video_seek_to", current.duration * 500);
                stage = 1;
            }
            else if (player.frame != initialFrame && !seeking) {
                current.decodedFrame = player.frame;
                var texture = runtime.DynamicTexture("video:frame");
                if (texture == null) throw new InvalidOperationException("Original video drawing lost its decoded texture.");
                var target = RenderTexture.GetTemporary(160, 90, 0);
                var previous = RenderTexture.active;
                var image = new Texture2D(160, 90, TextureFormat.RGB24, false);
                try {
                    Graphics.Blit(texture, target);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 160, 90), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder, current.file + ".png"), image.EncodeToPNG());
                }
                finally {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(target);
                    UnityEngine.Object.Destroy(image);
                }
                Call("video_close");
                if (GmlRuntime.Number(Call("video_get_status")) != 0 || player.isPlaying)
                    throw new InvalidOperationException("Original video close did not release playback.");
                Complete("pass");
            }
        }
        catch (Exception exception) {
            if (current == null) {
                File.WriteAllText(Path.Combine(folder, "fatal.txt"), exception.ToString());
                Finish(); return;
            }
            current.error = exception.ToString();
            bridge?.Close();
            Complete("fail");
        }
    }
    static void Complete(string status)
    {
        current.status = status;
        report.results.Add(current);
        File.WriteAllText(Path.Combine(folder, "report.json"), JsonUtility.ToJson(report, true));
        current = null; index++;
    }
    static void Finish()
    {
        bridge?.Close();
        SessionState.SetBool("OriginalVideoAudit.Armed", false);
        bool failed = files == null || files.Length == 0 || report.results.Exists(item => item.status != "pass");
        EditorApplication.Exit(failed ? 1 : 0);
    }
}
