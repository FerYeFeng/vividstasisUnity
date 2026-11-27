using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VividUnity;

public sealed class CodexFrameProbe : MonoBehaviour
{
    [Serializable] sealed class Result
    {
        public double fps, medianMs, p95Ms;
        public int frames, width, height;
        public int songClockChanges, dspClockChanges;
        public double clockHz, dspHz;
        public int playfieldClockChanges;
        public double playfieldClockHz, maxAudioErrorMs;
        public bool pauseStable, resumed;
        public bool resultTransition, returnedToSelection;
        public bool mainMenuFlow, mouseHoverIndependent;
        public bool creditsFlow;
        public string[] errors;
    }
    readonly List<string> errors = new List<string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Environment.GetCommandLineArgs().Contains("-codexPlayAudit"))
            new GameObject("CodexFrameProbe").AddComponent<CodexFrameProbe>();
    }
    IEnumerator Start()
    {
        Application.logMessageReceived += (message, stack, type) => {
            if (type == LogType.Error || type == LogType.Exception) errors.Add(message);
            if (type == LogType.Warning && message.Contains("too large for batch sorting"))
            {
                foreach (var graphic in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
                {
                    var corners = new Vector3[4];
                    graphic.rectTransform.GetWorldCorners(corners);
                    float extent = corners.Max(point => point.magnitude);
                    if (extent > 1000 || graphic.transform.lossyScale.x < .001f)
                        Debug.Log("CODEX_LARGE_UI " + graphic.name + " extent=" + extent +
                            " size=" + graphic.rectTransform.rect + " scale=" + graphic.transform.lossyScale);
                }
            }
        };
        AudioListener.volume = 0;
        yield return null;
        var app = FindFirstObjectByType<RhythmApp>();
        Debug.Log("CODEX_PHASE main menu");
        bool menuFlow = false, hoverIndependent = false, creditsFlow = false;
        if (app.IsMainMenu)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            CaptureSelection(app, "Verification/main-menu.png");
            var menu = app.ui.mainMenu;
            int initial = menu.Selected;
            menu.Hover((initial + 1) % menu.Count);
            hoverIndependent = menu.Selected == initial && menu.Hovered != initial;
            menu.Move(1, true); menu.Move(-1, true);
            int locked = Array.FindIndex(menu.buttons, row => row.entry?.title == "Course Mode");
            menu.Activate(locked);
            if (!app.IsMainMenu || app.ui.menuTransition.IsRunning)
                throw new Exception("Locked menu item bypassed its original story gate");
            int creditsIndex = Array.FindIndex(menu.buttons, row => row.entry?.title == "Credits");
            menu.Activate(creditsIndex);
            Debug.Log("CODEX_PHASE entering credits");
            double creditsTimeout = Time.realtimeSinceStartupAsDouble + 5;
            while ((!app.IsCredits || app.ui.menuTransition.IsRunning) && Time.realtimeSinceStartupAsDouble < creditsTimeout)
                yield return null;
            if (!app.IsCredits) throw new Exception("Unable to enter original credits");
            yield return new WaitForSecondsRealtime(6);
            CaptureSelection(app, "Verification/credits.png");
            app.ui.credits.Exit();
            Debug.Log("CODEX_PHASE leaving credits");
            double creditsBackTimeout = Time.realtimeSinceStartupAsDouble + 5;
            while ((!app.IsMainMenu || app.ui.roomTransition.IsRunning) && Time.realtimeSinceStartupAsDouble < creditsBackTimeout)
                yield return null;
            creditsFlow = app.IsMainMenu && !app.ui.roomTransition.IsRunning;
            if (!creditsFlow) throw new Exception("Credits return transition failed");
            yield return new WaitForSecondsRealtime(1);
            int rhythm = Array.FindIndex(menu.buttons, row => row.entry?.title == "Rhythm Play");
            menu.Activate(rhythm);
            Debug.Log("CODEX_PHASE entering selection");
            yield return new WaitForSecondsRealtime(.25f);
            if (!app.IsMainMenu) throw new Exception("Main menu switched before the source one-second alarm");
            CaptureSelection(app, "Verification/main-menu-transition.png");
            double menuTimeout = Time.realtimeSinceStartupAsDouble + 5;
            while ((!app.IsSelect || app.ui.menuTransition.IsRunning) && Time.realtimeSinceStartupAsDouble < menuTimeout)
                yield return null;
            menuFlow = app.IsSelect && !app.ui.menuTransition.IsRunning;
            if (!menuFlow || !hoverIndependent) throw new Exception("Original main-menu flow/hover failed");
        }
        if (Environment.GetCommandLineArgs().Contains("-codexUiAudit"))
        {
            var row = app.ui.rows.First(row => row.songId == "pygmalion");
            row.button.onClick.Invoke();
            app.ui.difficultyButtons[3].onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            CaptureSelection(app);
            row.favouriteButton.onClick.Invoke();
            if (row.favourite.color.a != 1) throw new Exception("Favourite toggle failed");
            row.favouriteButton.onClick.Invoke();
            row.button.onClick.Invoke();
        }
        else app.TestStart("pygmalion", "ENCORE");
        app.ui.autoplay.SetIsOnWithoutNotify(true);
        double timeout = Time.realtimeSinceStartupAsDouble + 40;
        while (!app.IsPlaying && Time.realtimeSinceStartupAsDouble < timeout) yield return null;
        if (!app.IsPlaying) throw new Exception("Unable to enter gameplay");
        yield return new WaitForSecondsRealtime(5);
        var durations = new List<double>();
        double start = Time.realtimeSinceStartupAsDouble;
        double end = start + 5;
        double previousSong = app.SongTime, previousDsp = FmodAudio.DspTime;
        int songChanges = 0, dspChanges = 0;
        int playfieldChanges = 0;
        double previousPlayfield = app.ui.director.runtime.time, audioError = 0;
        while (Time.realtimeSinceStartupAsDouble < end)
        {
            yield return null;
            durations.Add(Time.unscaledDeltaTime * 1000);
            if (app.SongTime != previousSong) songChanges++;
            if (FmodAudio.DspTime != previousDsp) dspChanges++;
            previousSong = app.SongTime; previousDsp = FmodAudio.DspTime;
            if (app.ui.director.runtime.time != previousPlayfield) playfieldChanges++;
            previousPlayfield = app.ui.director.runtime.time;
            audioError = Math.Max(audioError, Math.Abs(app.SongTime -
                (double)FmodAudio.For(app.ui.music).timeSamples / FmodAudio.For(app.ui.music).clip.frequency) * 1000);
        }
        double elapsed = Time.realtimeSinceStartupAsDouble - start;
        durations.Sort();
        var result = new Result {
            fps = durations.Count / elapsed, frames = durations.Count,
            medianMs = durations[durations.Count / 2],
            p95Ms = durations[(int)(durations.Count * .95)],
            width = Screen.width, height = Screen.height, errors = errors.ToArray()
            , mainMenuFlow = menuFlow, mouseHoverIndependent = hoverIndependent, creditsFlow = creditsFlow
            , songClockChanges = songChanges, dspClockChanges = dspChanges,
            clockHz = songChanges / elapsed, dspHz = dspChanges / elapsed
            , playfieldClockChanges = playfieldChanges,
            playfieldClockHz = playfieldChanges / elapsed, maxAudioErrorMs = audioError
        };
        app.Pause();
        double paused = app.SongTime;
        yield return new WaitForSecondsRealtime(.08f);
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Verification/pause-entry.png"));
        yield return new WaitForSecondsRealtime(.15f);
        result.pauseStable = app.SongTime == paused;
        app.Resume();
        double resumeTimeout = Time.realtimeSinceStartupAsDouble + 2;
        while (!app.IsPlaying && Time.realtimeSinceStartupAsDouble < resumeTimeout) yield return null;
        result.resumed = app.IsPlaying;
        Directory.CreateDirectory("Verification");
        Capture(app.ui.director.sourceTexture, "Verification/gameplay-source.png");
        Capture(app.ui.director.postTexture, "Verification/gameplay-post.png");
        app.ui.director.runtime.cc["mod_fx_film"] = 1d;
        app.ui.director.runtime.cc["mod_fx_contrast"] = .5d;
        app.ui.director.runtime.cc["mod_fx_chroma_distort"] = 3d;
        app.ui.director.runtime.layers["FX_chroma"]["visible"] = true;
        yield return null;
        yield return null;
        Capture(app.ui.director.postTexture, "Verification/gameplay-filters.png");
        double ending = Math.Max(app.Session.chart.end, FmodAudio.For(app.ui.music).clip.length) + 5;
        // Advance the source simulation in normal steps so skipped particle emitters expire.
        app.Session.onEffect = null;
        app.Session.onJudge = null;
        for (double simulated = app.SongTime; simulated < ending; simulated += 1d / 60)
        {
            app.Session.Update(simulated, 0, 0, true);
            app.ui.director.Tick(simulated);
        }
        app.Session.Update(ending, 0, 0, true);
        app.ui.director.Tick(ending);
        app.TestAdvance(ending);
        yield return null;
        yield return null;
        result.resultTransition = app.ui.roomTransition.IsRunning && !app.IsResults;
        double resultTimeout = Time.realtimeSinceStartupAsDouble + 5;
        while (!app.IsResults && Time.realtimeSinceStartupAsDouble < resultTimeout) yield return null;
        if (!app.IsResults) throw new Exception("Original result diamond failed to enter results");
        yield return new WaitForSecondsRealtime(.4f);
        app.ui.resultBack.onClick.Invoke();
        double selectTimeout = Time.realtimeSinceStartupAsDouble + 5;
        while (!app.IsSelect && Time.realtimeSinceStartupAsDouble < selectTimeout) yield return null;
        result.returnedToSelection = app.IsSelect;
        if (!result.resultTransition || !result.returnedToSelection)
            throw new Exception("Original result transition/return flow failed");
        result.errors = errors.ToArray();
        File.WriteAllText("Verification/live-frames.json", JsonUtility.ToJson(result, true));
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Verification/live-gameplay.png"));
        yield return null;
        yield return null;
        Debug.Log("CODEX_LIVE_FPS " + JsonUtility.ToJson(result));
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
#else
        Application.Quit(errors.Count == 0 ? 0 : 1);
#endif
    }
    static void Capture(RenderTexture source, string path)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = source;
        var pixels = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        pixels.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        pixels.Apply();
        File.WriteAllBytes(path, pixels.EncodeToPNG());
        Destroy(pixels);
        RenderTexture.active = previous;
    }
    static void CaptureSelection(RhythmApp app, string path = "Verification/song-selection.png")
    {
        var canvas = app.ui.songSelect.GetComponentInParent<Canvas>();
        var camera = Camera.main;
        var target = new RenderTexture(640, 360, 24);
        var oldMask = camera.cullingMask;
        camera.cullingMask = 1;
        camera.orthographicSize = 90;
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        Directory.CreateDirectory("Verification");
        Capture(target, path);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        camera.targetTexture = null;
        camera.cullingMask = oldMask;
        target.Release();
        Destroy(target);
    }
}
