using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VividUnity;

[InitializeOnLoad]
public static class GameplayRepairAudit
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly List<string> rows = new List<string>();
    static readonly List<double> samples = new List<double>();
    static readonly List<double> tickSamples = new List<double>();
    static readonly List<double> renderSamples = new List<double>();
    static RhythmApp app;
    static EffectDirector director;
    static PlaySession play;
    static int wait, scenario, frame, pauseFrame;
    static readonly string Folder = Environment.GetEnvironmentVariable("VIVID_REPAIR_OUTPUT") ??
        "Verification/GameplayRepair";
    static bool Baseline => Environment.GetEnvironmentVariable("VIVID_REPAIR_BASELINE") == "1";
    static GameplayRepairAudit() { EditorApplication.update += Update; }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Use the isolated audit project.");
        SessionState.SetBool("GameplayRepairAudit", true);
        SessionState.SetFloat("GameplayRepairAudit.Tilt", PlayerPrefs.GetFloat("original.option.lane_mode"));
        SessionState.SetString("GameplayRepairAudit.Skin", PlayerPrefs.GetString("osu.skin", ""));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying = true;
    }
    static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Private).Invoke(target, args);
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        rows.Add("PASS," + message);
    }
    static void Begin()
    {
        int tilt = scenario % 2;
        string id = scenario < 2 ? "pygmalion" : "n7";
        PlayerPrefs.SetFloat("original.option.lane_mode", tilt);
        PlayerPrefs.SetString("osu.skin", "");
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(ContentFiles.Root, "Library/catalog.json")));
        var song = catalog.songs.Single(s => s.id == id);
        var info = song.charts.First(c => c.difficulty == "ENCORE");
        play = new PlaySession(Chart.Load(Path.Combine(ContentFiles.Root, "Library", info.file), 252));
        director.Begin(play, song.ForChart(info), info, 5, false);
        director.runtime.PlaySound = null;
        director.runtime.SeekAudio = null;
        director.runtime.SpeedAudio = null;
        director.runtime.VolumeAudio = null;
        for (int i = 0; i <= 1200; i++) {
            double time = i / 60d;
            play.Update(time, 0, 0, true);
            director.Tick(time);
        }
        samples.Clear();
        tickSamples.Clear();
        renderSamples.Clear();
        frame = 0;
    }
    static void Update()
    {
        if (!SessionState.GetBool("GameplayRepairAudit", false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || ++wait < 10) return;
        try {
            if (pauseFrame > 0) {
                if (++pauseFrame < 5) return;
                VerifyPause();
                PlauditeVisualProbe.VerifyPostAndStoryResolution(director);
                Check(true,"post effects and story preserve presentation resolution");
                File.WriteAllLines(Path.Combine(Folder, "result.txt"), rows);
                Finish(0);
                return;
            }
            if (app == null) {
                Directory.CreateDirectory(Folder);
                app = UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
                app.enabled = false;
                app.ui.songTransition.Cancel();
                app.ui.gameplay.SetActive(true);
                app.ui.gameplaySource.SetActive(true);
                app.ui.field.enabled = false;
                director = app.ui.director;
                director.enabled = false;
                Begin();
                if (Environment.GetEnvironmentVariable("VIVID_REPAIR_PAUSE") == "1") {
                    Call(director, "LateUpdate");
                    VerifyPause();
                    return;
                }
            }
            var clock = Stopwatch.StartNew();
            double time = 20 + frame / 60d;
            play.Update(time, 0, 0, true);
            director.Tick(time);
            double tickMs = clock.Elapsed.TotalMilliseconds;
            Call(director, "LateUpdate");
            Canvas.ForceUpdateCanvases();
            clock.Stop();
            if (frame >= 15) {
                samples.Add(clock.Elapsed.TotalMilliseconds);
                tickSamples.Add(tickMs);
                renderSamples.Add(clock.Elapsed.TotalMilliseconds-tickMs);
            }
            if (frame == 50) Save(director.postTexture, "scenario-" + scenario + ".png");
            if (++frame < 95) return;
            samples.Sort();
            tickSamples.Sort();
            renderSamples.Sort();
            rows.Add("TIMING,scenario=" + scenario + ",medianMs=" + samples[samples.Count / 2] +
                ",p95Ms=" + samples[(int)(samples.Count * .95)] + ",draws=" + director.runtime.draws.Count +
                ",tickMedianMs=" + tickSamples[tickSamples.Count/2] +
                ",renderMedianMs=" + renderSamples[renderSamples.Count/2]);
            if (!Baseline) VerifyRuntime();
            if (++scenario < 4) { Begin(); return; }
            if (!Baseline) { VerifyPause(); return; }
            File.WriteAllLines(Path.Combine(Folder, "result.txt"), rows);
            Finish(0);
        }
        catch (Exception error) {
            Directory.CreateDirectory(Folder);
            rows.Add(error.ToString());
            File.WriteAllLines(Path.Combine(Folder, "result.txt"), rows);
            UnityEngine.Debug.LogException(error);
            Finish(1);
        }
    }
    static void VerifyRuntime()
    {
        var runtime = director.runtime;
        float originalHud=(float)runtime.Mod("uialpha",1);
        Check(Mathf.Abs(director.controllerHud.alpha-Mathf.Clamp01(originalHud))<.001f,
            "score HUD follows original mod_uialpha");
        Check(scenario<2 ? director.controllerHud.alpha==1 : director.controllerHud.alpha==0,
            "ordinary play restores HUD; SUPERNOVA opening hides it");
        Check(app.ui.autoplayProgress.transform.IsChildOf(director.controllerHud.transform),
            "seek slider inherits the story HUD fade");
        runtime.Draw();
        rows.Add("DRAW,"+scenario+","+string.Join(";",runtime.draws.GroupBy(c=>c.owner).Select(g=>
            g.Key+":"+g.Count()+":"+g.First().texture+":"+g.First().depth+":"+g.First().color)));
        if (scenario == 0) {
            VerifyTransparentBlending();
            var prior = RenderTexture.active; RenderTexture.active=director.postTexture;
            var pixels=new Texture2D(director.postTexture.width,director.postTexture.height,TextureFormat.RGBA32,false);
            try {
                pixels.ReadPixels(new Rect(0,0,pixels.width,pixels.height),0,0);pixels.Apply();
                int visible=0;
                for(int y=0;y<180;y++) for(int x=0;x<320;x++) {
                    if(x>=80 && x<=240) continue;
                    var color=pixels.GetPixel(x*pixels.width/320,y*pixels.height/180);
                    if(Mathf.Max(color.r,color.g,color.b)>.025f) visible++;
                }
                Check(visible>10,"background particles survive final track composition: "+visible+" pixels");
            }
            finally {RenderTexture.active=prior;UnityEngine.Object.Destroy(pixels);}
            var textures = (Dictionary<string,RenderTexture>)typeof(EffectDirector).GetField("surfaceTextures",Private).GetValue(director);
            foreach (var entry in textures.Where(entry=>entry.Key.StartsWith("gameplay-background:") ||
                entry.Key.StartsWith("room-filter:")))
                Save(entry.Value,entry.Key.Replace(':','-')+".png");
        }
        Check(!string.IsNullOrEmpty(runtime.storyText) ||
            runtime.draws.Any(c => c.owner == "background-particles" && c.color.a > .01f),
            "background particles present outside story scenario " + scenario);
        Check(runtime.draws.Where(c => c.owner == "background-particles").All(c =>
            c.depth == (scenario < 2 ? 800 : 600)),
            "background particle depth matches original room");
        Check(runtime.draws.Where(c => c.owner == "lane-hit-particles").All(c =>
            c.texture == "sp_pixel" || c.texture == "pt_diamonddust" || c.kind == "rectangle"),
            "background layers retain their own owner");
        if (scenario == 2) VerifyFullscreenEffect();
        play.RebuildAutoplay(5);
        runtime.SyncPlay(play, false);
        var lanes = (List<object>)runtime.cc["lanes"];
        Check(lanes.Cast<Dictionary<string, object>>().Select((lane, i) =>
            new { lane, i }).Where(pair => pair.i < 4).Any(pair =>
                GmlRuntime.Number(pair.lane["nextNote"]) < ((List<object>)pair.lane["notes"]).Count),
            "rewind restores future note cursors");
        runtime.global["op_fcacindicator"] = 1d;
        runtime.global["op_autoplay"] = 1d;
        runtime.cc["mod_uialpha"]=0d;
        runtime.Draw();
        Check(!runtime.draws.Any(c=>c.texture=="sp_fc_indicator"),
            "hidden story HUD has no floating completion indicators");
        runtime.cc["mod_uialpha"]=.25d;
        runtime.Draw();
        Check(runtime.draws.Where(c=>c.texture=="sp_fc_indicator").All(c=>Mathf.Abs(c.color.a-.25f)<.001f),
            "completion indicators follow original HUD fade");
        runtime.cc["mod_uialpha"]=1d;
        runtime.SyncPlay(play, false);
        runtime.Draw();
        Check(runtime.draws.Count(c => c.texture == "sp_fc_indicator") >= 3, "FC AC AutoPlay indicators");
        play.counts[2] = 1;
        runtime.SyncPlay(play, false); runtime.Draw();
        Check(!runtime.draws.Any(c => c.texture == "sp_fc_indicator" && c.frame == 1), "Great clears AC indicator");
        play.counts[4] = 1;
        runtime.SyncPlay(play, false); runtime.Draw();
        Check(!runtime.draws.Any(c => c.texture == "sp_fc_indicator" && c.frame == 0), "Miss clears FC indicator");
        play.counts[2] = play.counts[4] = 0;
        runtime.cc["mod_uialpha"]=(double)originalHud;
    }
    static void VerifyTransparentBlending()
    {
        var data = new GmlRuntime.SurfaceData {id="repair-transparent-blend",width=320,height=180,revision=1};
        data.commands.Add(new GmlDraw {kind="clear",color=Color.black});
        foreach (bool replace in new[] {true,false}) {
            float x=replace?40:200;
            data.commands.Add(new GmlDraw {kind="rectangle",color=new Color(1,0,0,0),
                blendSource=replace?1:5,blendDestination=replace?0:10,
                points=new[] {new Vector2(x,40),new Vector2(x+40,40),
                    new Vector2(x+40,80),new Vector2(x,80)}});
        }
        Call(director,"RenderSurface",data,false);
        var textures=(Dictionary<string,RenderTexture>)typeof(EffectDirector)
            .GetField("surfaceTextures",Private).GetValue(director);
        var target=textures[data.id];
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        try {
            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();
            var replace=image.GetPixel(image.width*60/320,image.height*120/180);
            var transparent=image.GetPixel(image.width*220/320,image.height*120/180);
            Check(replace.r>.9f && transparent.r<.1f,
                "zero-alpha replacement blend is retained; ordinary transparency stays invisible: "+
                replace+" / "+transparent);
        }
        finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
    }
    static void VerifyFullscreenEffect()
    {
        var runtime = director.runtime;
        runtime.draws.Clear();
        runtime.draws.Add(new GmlDraw { kind="rectangle", owner="original-solid-background", depth=1000,
            color=Color.black, points=new[] {new Vector2(0,0),new Vector2(320,0),new Vector2(320,180),new Vector2(0,180)} });
        runtime.draws.Add(new GmlDraw { kind="rectangle", owner="obj_note_rendering", depth=150,
            color=Color.white, points=new[] {new Vector2(120,60),new Vector2(140,60),new Vector2(140,80),new Vector2(120,80)} });
        runtime.draws.Add(new GmlDraw { kind="surface", texture="application_surface",
            owner="obj_extendnova_gimmick", phase=74, shader="shader_supernova_main",
            uniforms=new Dictionary<string,double[]> {{"move",new[] {.125,0d}}},
            points=new[] {new Vector2(0,0),new Vector2(320,0),new Vector2(320,180),new Vector2(0,180)} });
        foreach (var layer in runtime.layers.Values) layer["visible"] = false;
        Call(director, "SourceCommands");
        Call(director, "RenderGameplayOutput");
        Save(director.postTexture, "fullscreen-note-transform.png");
        var previous = RenderTexture.active; RenderTexture.active=director.postTexture;
        var image = new Texture2D(director.postTexture.width,director.postTexture.height,TextureFormat.RGBA32,false);
        try {
            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0); image.Apply();
            var shifted=image.GetPixel(image.width*90/320,image.height*110/180);
            var original=image.GetPixel(image.width*130/320,image.height*110/180);
            Check(shifted.r>.8f && original.r<.2f, "fullscreen SUPERNOVA distortion moves the rendered note");
            var shader=director.art.Shader("shader_supernova_main");
            Check(shader.HasProperty("aberrationx") && shader.HasProperty("aberrationy"),
                "original chromatic aberration uniform names resolve");
        }
        finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
    }
    static void VerifyPause()
    {
        if (pauseFrame == 0) {
            typeof(RhythmApp).GetField("session", Private).SetValue(app, play);
            var mode = typeof(RhythmApp).GetField("mode", Private);
            mode.SetValue(app, Enum.Parse(mode.FieldType, "Play"));
            app.Pause();
            pauseFrame = 1;
            return;
        }
        app.ui.pauseAnimator.Sample(.5f);
        Canvas.ForceUpdateCanvases();
        Check(app.ui.pause.GetComponent<GraphicRaycaster>() != null, "pause has nested Canvas raycaster");
        foreach (var button in new[] { app.ui.resume, app.ui.pauseRetry, app.ui.pauseBack }) {
            var center = button.transform.TransformPoint(button.GetComponent<RectTransform>().rect.center);
            var canvas = button.GetComponentInParent<Canvas>();
            var point = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ?
                null : canvas.worldCamera, center);
            var data = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            rows.Add("RAYCAST,"+button.name+",point="+point+",active="+button.gameObject.activeInHierarchy+
                ",depth="+button.targetGraphic.depth+",camera="+canvas.worldCamera+
                ",cull="+button.targetGraphic.canvasRenderer.cull+
                ",hits="+string.Join(";",hits.Select(hit=>hit.gameObject.name+"/"+hit.sortingOrder+"/"+hit.depth)));
            Check(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                "mouse raycast reaches " + button.name);
        }
        ExecuteEvents.Execute(app.ui.resume.gameObject,
            new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
            ExecuteEvents.pointerClickHandler);
        Check((bool)typeof(RhythmApp).GetField("resuming", Private).GetValue(app), "mouse click resumes gameplay");
        app.StopAllCoroutines();
    }
    static void Save(RenderTexture texture, string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        try {
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name), image.EncodeToPNG());
        }
        finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(image); }
    }
    static void Finish(int code)
    {
        SessionState.SetBool("GameplayRepairAudit", false);
        PlayerPrefs.SetFloat("original.option.lane_mode", SessionState.GetFloat("GameplayRepairAudit.Tilt", 0));
        PlayerPrefs.SetString("osu.skin", SessionState.GetString("GameplayRepairAudit.Skin", ""));
        PlayerPrefs.Save();
        EditorApplication.Exit(code);
    }
}
