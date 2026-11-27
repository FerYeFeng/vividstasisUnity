using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VividUnity;

public static class VerifyLanePresentation
{
    [MenuItem("VividStasis/Verification/Capture Results And Tilt %&g")]
    public static void Capture()
    {
        var ui = UnityEngine.Object.FindFirstObjectByType<SceneBindings>();
        if (ui == null) throw new Exception("Open an authored scene before capturing.");
        OriginalUiBindings.Restore(ui.originalResults,"Results",ui.originalResults.view);
        var previousScene = SceneManager.GetActiveScene();
        bool playing = Application.isPlaying;
        var scene = playing ? SceneManager.CreateScene("PresentationVerification") :
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        GameObject canvasObject = null;
        Texture2D jacket = null;
        try {
            canvasObject = new GameObject("VerificationCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            canvasObject.SetActive(false);
            canvasObject.layer = 26;
            SceneManager.MoveGameObjectToScene(canvasObject,scene);
            var cameraObject = new GameObject("VerificationCamera",typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true; camera.orthographicSize = 90;
            camera.transform.position = new Vector3(0,0,-10); camera.cullingMask = 1<<26;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(320,180);
            var clone = UnityEngine.Object.Instantiate(ui.originalResults.view,canvasObject.transform,false);
            clone.SetActive(false);
            foreach (var node in clone.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 26;
            var result = canvasObject.AddComponent<OriginalResults>();
            UnityEngine.Object Remap(UnityEngine.Object old)
            {
                var oldTransform = old is Component component ? component.transform : (old as GameObject)?.transform;
                if (oldTransform == null || !oldTransform.IsChildOf(ui.originalResults.view.transform)) return old;
                string path = AnimationUtility.CalculateTransformPath(oldTransform,ui.originalResults.view.transform);
                var target = path.Length == 0 ? clone.transform : clone.transform.Find(path);
                return old is GameObject ? (UnityEngine.Object)target.gameObject : target.GetComponent(old.GetType());
            }
            foreach (var field in typeof(OriginalResults).GetFields(BindingFlags.Public|BindingFlags.Instance)) {
                object value = field.GetValue(ui.originalResults);
                if (value is UnityEngine.Object old) value = Remap(old);
                else if (value is Array array && typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType.GetElementType())) {
                    var copy = (Array)array.Clone();
                    for (int i=0;i<copy.Length;i++) copy.SetValue(Remap(copy.GetValue(i) as UnityEngine.Object),i);
                    value = copy;
                }
                field.SetValue(result,value);
            }
            var song = new Song {title="LORELEI",artist="Camellia",art="Art/collab_7boss.png"};
            var chart = new ChartInfo {difficulty="FINALE",level="14+",constant=14.7f};
            jacket = new Texture2D(2,2);
            jacket.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Library",song.art)));
            var row = new CourseResult {title=song.title,score=1010000,exScore=3000,maxCombo=1000,noteCount=1000,
                counts=new[] {900,100,0,0,0},detailedCounts=new[] {0,0,100,800,100,0,0}};
            clone.SetActive(true);
            canvasObject.SetActive(true);
            result.Show(row,song,chart,jacket,false,0,"BASIC",new ResultReward(),animate:false);
            var targetTexture = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
            camera.targetTexture = targetTexture; targetTexture.Create();
            typeof(OriginalResults).GetMethod("LateUpdate",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(result,null);
            Canvas.ForceUpdateCanvases(); camera.Render();
            Directory.CreateDirectory("Verification/lane-presentation");
            var resultPixels = Save(targetTexture,"Verification/lane-presentation/results-gpu.png");
            int brightLetters = 0;
            for (int y=55*4;y<108*4;y++) for (int x=122*4;x<184*4;x++) {
                var pixel = resultPixels[(719-y)*1280+x];
                if (pixel.r>220 && pixel.g>220 && pixel.b>220) brightLetters++;
            }
            if (brightLetters<80) throw new Exception("Result judgement lettering is missing or black.");
            if (Enumerable.Range(0,720).Select(y=>resultPixels[y*1280+2]).Distinct().Count()<20)
                throw new Exception("Results background is still a flat single texel.");
            var diagnostics = new System.Text.StringBuilder();
            foreach (var image in clone.GetComponentsInChildren<RawImage>(true)) {
                if (image.texture == null) continue;
                string path = AssetDatabase.GetAssetPath(image.texture);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                diagnostics.AppendLine(image.name+" "+path+" "+image.texture.width+"x"+image.texture.height+
                    " tint="+image.color+" renderer="+image.canvasRenderer.GetColor()+
                    " uv="+image.uvRect+" material="+image.material.name+" alpha="+image.canvasRenderer.GetInheritedAlpha()+
                    " import="+(importer == null ? "" : importer.textureType+" alpha="+importer.alphaSource+" shape="+importer.textureShape));
            }
            File.WriteAllText("Verification/lane-presentation/textures.txt",diagnostics.ToString());
            var textureTarget = new RenderTexture(444,300,0,RenderTextureFormat.ARGB32);
            Graphics.Blit(result.judgeFrames[0],textureTarget);
            Save(textureTarget,"Verification/lane-presentation/judges-import-gpu.png");
            RenderTexture.active = null; textureTarget.Release(); UnityEngine.Object.DestroyImmediate(textureTarget);
            var heat = Shader.Find("Vivid/Original/_filter_heathaze_shader");
            var tilt = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/TiltedGameplay.shader");
            if (ShaderUtil.ShaderHasError(heat) || ShaderUtil.ShaderHasError(tilt))
                throw new Exception("Presentation shader compilation failed.");
            camera.targetTexture = null; targetTexture.Release(); UnityEngine.Object.DestroyImmediate(targetTexture);
            File.WriteAllText("Verification/lane-presentation/gpu.txt","PASS: actual results Canvas and heat-haze GPU capture; heat and tilt shader compilation.");
            Debug.Log("VIVID_LANE_GPU_CAPTURE_PASS");
        }
        finally {
            if (jacket != null) UnityEngine.Object.DestroyImmediate(jacket);
            if (canvasObject != null) UnityEngine.Object.DestroyImmediate(canvasObject);
            if (playing) SceneManager.UnloadSceneAsync(scene);
            else EditorSceneManager.CloseScene(scene,true);
            SceneManager.SetActiveScene(previousScene);
        }
    }
    static Color32[] Save(RenderTexture texture,string path)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        var pixels = new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
        pixels.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0); pixels.Apply();
        var colors = pixels.GetPixels32();
        if (colors.Count(c=>c.r>32 || c.g>32 || c.b>32)<1000)
            throw new Exception("GPU capture is blank: "+path);
        File.WriteAllBytes(path,pixels.EncodeToPNG());
        RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(pixels);
        return colors;
    }
    [MenuItem("VividStasis/Verification/Run Lane Checks %&t")]
    public static async void RunLaneChecks()
    {
        var app = UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
        if (!Application.isPlaying || app == null) { Debug.LogError("Enter Play mode before lane checks."); return; }
        var keys = new[] {"scrollSpeed","tiltedScrollSpeed","original.option.note_speed",
            "original.option.tilted_note_speed","original.option.lane_mode"};
        var existed = keys.Select(PlayerPrefs.HasKey).ToArray();
        var saved = keys.Select(k=>PlayerPrefs.GetFloat(k)).ToArray();
        var testing = typeof(RhythmApp).GetField("testing",BindingFlags.Instance|BindingFlags.NonPublic);
        bool wasTesting = (bool)testing.GetValue(app);
        var selectedField = typeof(RhythmApp).GetField("selected",BindingFlags.Instance|BindingFlags.NonPublic);
        var selected = selectedField.GetValue(app);
        string search = app.ui.search.text;
        var difficultyField = typeof(RhythmApp).GetField("difficultyIndex",BindingFlags.Instance|BindingFlags.NonPublic);
        int difficulty = (int)difficultyField.GetValue(app);
        try {
            Directory.CreateDirectory("Verification/lane-presentation");
            app.SelectScreen();
            app.ui.selectionSettings.onClick.Invoke();
            if (!app.ui.settings.activeSelf) throw new Exception("Selection settings click did not open settings.");
            var options = app.ui.systemOptions;
            options.ChangeTab(2-options.Tab);
            if (options.SelectedId != OriginalOptions.LaneSettings) throw new Exception("Gameplay settings have no lane entry.");
            options.rowButtons[0].onClick.Invoke();
            if (options.SelectedId != OriginalOptions.LaneMode) throw new Exception("Lane mode option is inaccessible.");
            OriginalOptions.Set(OriginalOptions.NormalSpeed,5.4f);
            OriginalOptions.Set(OriginalOptions.TiltedSpeed,8.2f);
            for (int mode=0;mode<2;mode++) {
                OriginalOptions.Set(OriginalOptions.LaneMode,mode);
                options.Changed(OriginalOptions.LaneMode); options.Refresh();
                float expected = mode==0 ? 5.4f : 8.2f;
                if (Math.Abs(OriginalOptions.Get(4)-expected)>.001 || Math.Abs(app.ui.speed.value-expected)>.001)
                    throw new Exception("Lane modes are sharing scroll speed.");
                if (mode==1) {
                    await Task.Delay(200);
                    CaptureScreen("settings-lanes");
                }
                app.ui.closeSettings.onClick.Invoke();
                app.TestStart("acolyte","OPENING");
                double deadline = EditorApplication.timeSinceStartup+35;
                while (!app.IsPlaying && EditorApplication.timeSinceStartup<deadline) await Task.Delay(100);
                if (!app.IsPlaying) throw new Exception("Gameplay did not start.");
                while (app.ui.songTransition.IsRunning && EditorApplication.timeSinceStartup<deadline)
                    await Task.Delay(100);
                if (app.ui.songTransition.IsRunning) throw new Exception("Gameplay transition did not finish.");
                if (Math.Abs(app.ui.field.scrollSpeed-expected)>.001)
                    throw new Exception("Independent speed did not reach gameplay.");
                if (app.ui.director.Tilted != (mode==1) ||
                    app.ui.director.display.material.shader.name=="Vivid/TiltedGameplay")
                    throw new Exception("Tilt mode is incorrect or the HUD is still tilted.");
                if (mode==1) {
                    var tracks = typeof(EffectDirector).GetMethod("TrackCommand",BindingFlags.Static|BindingFlags.NonPublic);
                    if (!(bool)tracks.Invoke(null,new object[] {new GmlDraw {owner="o_combodisplay"}}) ||
                        !(bool)tracks.Invoke(null,new object[] {new GmlDraw {owner="o_judgement_ingame"}}))
                        throw new Exception("Combo and judgement must both follow the track.");
                    if (app.ui.director.tiltedCamera == null || app.ui.director.tiltedCamera.orthographic ||
                        !app.ui.director.RenderedWithPerspective || Math.Abs(app.ui.director.TiltAngle-TiltedLaneProjection.TiltAngle)>.001)
                        throw new Exception("The road must use the perspective camera.");
                }
                double noteTime = app.Session.chart.notes.Min(n=>n.time);
                app.TestAdvance(noteTime+.001);
                app.Session.Update(noteTime+.001,0,0,true);
                app.ui.director.Tick(noteTime+.001);
                await Task.Delay(100);
                CaptureScreen(mode==0 ? "gameplay-orthogonal" : "gameplay-tilted");
                Save(app.ui.director.postTexture,"Verification/lane-presentation/"+
                    (mode==0 ? "gameplay-orthogonal-gpu.png" : "gameplay-tilted-gpu.png"));
                var hudColor = typeof(EffectDirector).GetMethod("WithHudOpacity",BindingFlags.NonPublic|BindingFlags.Instance)
                    .Invoke(app.ui.director,new object[] {new GmlDraw {owner="o_combodisplay",color=Color.white}}) as GmlDraw;
                if (Math.Abs(hudColor.color.a-(mode==0 ? 1 : .4))>.001)
                    throw new Exception("Combo opacity does not match the lane mode.");
                app.SelectScreen();
                app.ui.selectionSettings.onClick.Invoke();
                options.ChangeTab(OriginalOptions.Library.categories.Length-1);
            }
            File.WriteAllText("Verification/lane-presentation/runtime.txt",
                "PASS: selection settings mouse entry; Gameplay > Tilted Lane Settings mouse entry; independently saved 5.4/8.2 speeds; "+
                "both modes entered actual gameplay; road uses near-wide far-narrow perspective; combo and judgement follow track; other HUD upright; 40% feedback opacity; screenshots captured.");
            Debug.Log("VIVID_LANE_RUNTIME_PASS");
        }
        catch (Exception error) {
            File.WriteAllText("Verification/lane-presentation/runtime-failure.txt",error.ToString()); Debug.LogException(error);
        }
        finally {
            for (int i=0;i<keys.Length;i++) {
                if (existed[i]) PlayerPrefs.SetFloat(keys[i],saved[i]); else PlayerPrefs.DeleteKey(keys[i]);
            }
            PlayerPrefs.Save();
            if (app != null) {
                optionsChanged(app,OriginalOptions.LaneMode);
                app.ui.settings.SetActive(false); app.SelectScreen();
                app.ui.autoplay.SetIsOnWithoutNotify(OriginalOptions.Get(31)!=0);
                difficultyField.SetValue(app,difficulty);
                app.ui.search.text = search;
                typeof(RhythmApp).GetMethod("Choose",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(app,new[] {selected,(object)false});
                testing.SetValue(app,wasTesting);
            }
        }
    }
    static void optionsChanged(RhythmApp app,int id) => app.ui.systemOptions.Changed(id);
    static void CaptureScreen(string name)
    {
        var pixels = ScreenCapture.CaptureScreenshotAsTexture();
        if (pixels == null) throw new Exception("No rendered frame for "+name);
        File.WriteAllBytes("Verification/lane-presentation/"+name+".png",pixels.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(pixels);
    }
    [MenuItem("VividStasis/Verification/Build Current Scenes %&b")]
    public static void Build()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] {"Assets/Scenes/Main.unity"},
            locationPathName = "VerificationBuild/VividStasisUnity.exe",
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
        });
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new Exception("Verification build failed.");
        Debug.Log("VIVID_VERIFICATION_BUILD_PASS");
    }
}
