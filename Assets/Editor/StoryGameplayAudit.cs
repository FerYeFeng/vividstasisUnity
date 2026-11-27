using System;
using System.Collections.Generic;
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
public static class StoryGameplayAudit
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly List<string> rows=new List<string>();
    static readonly string Folder=Environment.GetEnvironmentVariable("VIVID_STORY_OUTPUT") ??
        "Verification/StoryGameplay";
    static RhythmApp app;
    static int stage,wait;
    static double deadline;
    static double seekStarted;
    static double expectedTarget, wheelFrom;
    static bool wheelTweenSeen, wheelBlendSeen;
    static float wheelHudAlpha;
    static float seekHudAlpha;
    static GmlRuntime previousRuntime;
    static PlaySession previousSession;
    static StoryGameplayAudit() {EditorApplication.update+=Update;}
    public static void Run() => Start(false);
    public static void RunWheel() => Start(true);
    public static void RunHud()
    {
        Start(true);
        SessionState.SetBool("StoryGameplayAudit.HudOnly",true);
    }
    static void Start(bool wheelOnly)
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated project.");
        Directory.CreateDirectory(Folder);
        SessionState.SetBool("StoryGameplayAudit",true);
        SessionState.SetBool("StoryGameplayAudit.HudOnly",false);
        SessionState.SetBool("StoryGameplayAudit.WheelOnly",wheelOnly);
        SessionState.SetString("StoryGameplayAudit.Skin",PlayerPrefs.GetString("osu.skin",""));
        SessionState.SetFloat("StoryGameplayAudit.Tilt",PlayerPrefs.GetFloat("original.option.lane_mode"));
        PlayerPrefs.SetString("osu.skin","");
        PlayerPrefs.SetFloat("original.option.lane_mode",0);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying=true;
        deadline=EditorApplication.timeSinceStartup+300;
    }
    static void Check(bool value,string message)
    {
        if(!value) throw new Exception(message);
        rows.Add("PASS,"+message);
    }
    static bool Rebuilding => (bool)typeof(RhythmApp).GetField("autoplayRebuilding",Private).GetValue(app);
    static void Seek(double target)
    {
        previousSession=app.Session;
        expectedTarget=target;
        seekStarted=EditorApplication.timeSinceStartup;
        seekHudAlpha=app.ui.director.controllerHud.alpha;
        var slider=app.ui.autoplayProgress;
        var pointer=new PointerEventData(EventSystem.current) {button=PointerEventData.InputButton.Left};
        var input=slider.GetComponents<MonoBehaviour>().Single(component=>
            component.GetType().Name=="AutoplayProgressInput");
        ((IPointerDownHandler)input).OnPointerDown(pointer);
        slider.value=(float)(Math.Max(0,target-1)/FmodAudio.For(app.ui.music).clip.length);
        slider.value=(float)(target/FmodAudio.For(app.ui.music).clip.length);
        Check(!Rebuilding && app.Session==previousSession,
            "drag updates coalesce until pointer release at "+target);
        ((IPointerUpHandler)input).OnPointerUp(pointer);
        Check(Rebuilding,"pointer release starts complete scene replay at "+target);
    }
    static void Update()
    {
        if(!SessionState.GetBool("StoryGameplayAudit",false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || ++wait<10) return;
        try {
            if(deadline==0) deadline=EditorApplication.timeSinceStartup+300;
            if(EditorApplication.timeSinceStartup>deadline) throw new TimeoutException("Story seek audit timed out.");
            if(app==null) {
                app=UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
                if(app==null) return;
                app.TestStart(SessionState.GetBool("StoryGameplayAudit.HudOnly",false)?"terabyte":"n7","ENCORE");
                return;
            }
            if(!app.IsPlaying || app.Session==null) return;
            app.enabled=false;
            if(SessionState.GetBool("StoryGameplayAudit.HudOnly",false)) {
                app.ui.songTransition.Cancel();
                if(stage==0) {
                    var normalDirector=app.ui.director;
                    normalDirector.Tick(3);
                    app.Session.Update(3,0,0,true);
                    typeof(RhythmApp).GetMethod("RefreshGameplayHud",Private).Invoke(app,null);
                    typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(normalDirector,null);
                    Check(normalDirector.runtime.room=="scene_gameplay","ordinary chart uses the original normal gameplay room");
                    VerifyScoreGlyphs(normalDirector);
                    CheckProgressLayout();
                    CaptureScreen("ordinary-hud.png",image=>
                        Check(image.GetPixel(200,8).r>.1f && image.GetPixel(1000,8).r>.1f,
                            "progress rail is visible along both sides of the screen bottom"));
                    previousSession=app.Session;
                    app.enabled=true;
                    app.TestStart("n7","ENCORE");
                    stage=10;return;
                }
                if(stage==10) {
                    if(ReferenceEquals(previousSession,app.Session)) {app.enabled=true;return;}
                    app.ui.autoplayProgress.gameObject.SetActive(true);
                    Seek(20);
                    stage=11;return;
                }
                if(Rebuilding) return;
                VerifyHudLayering(app.ui.director);
                CheckProgressLayout();
                Check(app.ui.director.controllerHud.alpha==0,
                    "original opening story still hides score HUD");
                CaptureScreen("story-bottom-progress.png");
                Finish(0);return;
            }
            if(stage==0) {
                app.ui.autoplay.SetIsOnWithoutNotify(true);
                app.ui.autoplayProgress.gameObject.SetActive(true);
                bool wheelOnly=SessionState.GetBool("StoryGameplayAudit.WheelOnly",false);
                Seek(wheelOnly?3:840);
                stage=wheelOnly?3:1;
                return;
            }
            if(stage==4) {
                double preview=app.ui.autoplayProgress.value*FmodAudio.For(app.ui.music).clip.length;
                wheelTweenSeen|=preview< wheelFrom-.001 && preview>expectedTarget+.001;
                var transition=GameObject.Find("AutoplaySeekTransition")?.GetComponent<RawImage>();
                wheelBlendSeen|=transition!=null && transition.color.a>.01f && transition.color.a<.99f;
            }
            if(Rebuilding) {
                if(!app.ui.director.enabled && Math.Abs(app.ui.director.controllerHud.alpha-seekHudAlpha)>.001)
                    throw new Exception("Seek reconstruction unexpectedly hides or changes the displayed HUD.");
                return;
            }
            if((bool)typeof(RhythmApp).GetField("wheelSeekRunning",Private).GetValue(app)) return;
            rows.Add("SEEK_SECONDS,"+(EditorApplication.timeSinceStartup-seekStarted).ToString("F3"));
            Check(Math.Abs(app.ui.director.runtime.TimeSeconds-expectedTarget)<.02,
                "notes and original effect runtime reach the requested time");
            Check(app.ui.score.text==app.Session.Score.ToString() &&
                app.ui.exScore.text==app.Session.ExScore.ToString(),
                "score text refreshes at seek completion without an Update frame");
            Check(Math.Abs(app.ui.director.controllerHud.alpha-
                app.ui.director.runtime.Mod("uialpha",1))<.001,
                "HUD alpha commits immediately without a rendering frame");
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(app.ui.director,null);
            var director=app.ui.director;
            var runtime=director.runtime;
            rows.Add("STATE,stage="+stage+",time="+runtime.TimeSeconds+
                ",uialpha="+runtime.Mod("uialpha",1)+",white="+runtime.Mod("en_whiteoverlay")+
                ",cg="+runtime.Mod("supernova_cg_alpha")+",missing="+string.Join(";",runtime.missing));
            Check(runtime.missing.Count==0,"replay has no missing original calls or resources");
            Check(Mathf.Abs(director.controllerHud.alpha-(float)runtime.Mod("uialpha",1))<.001f,
                "score HUD follows original visibility after seek");
            Check(!app.ui.autoplayProgress.transform.IsChildOf(director.controllerHud.transform),
                "progress control remains independent of story score visibility");
            CheckProgressRay();
            if(stage==5 || stage==6) {
                Check(EditorApplication.timeSinceStartup-seekStarted<3,
                    "historical forward/backward click reuses retained checkpoints within three seconds");
                if(stage==5) {Seek(600);stage=6;return;}
                CaptureScreen("cached-hud-restored.png");
                Finish(0);return;
            }
            if(stage==4) {
                Check(ReferenceEquals(previousRuntime,runtime) && ReferenceEquals(previousSession,app.Session),
                    "short wheel rewind restores a nearby checkpoint without restarting the scene");
                Check(EditorApplication.timeSinceStartup-seekStarted<3,
                    "two-notch rewind completes within three seconds including smoothing");
                Check(wheelTweenSeen,"wheel progress moves through intermediate positions");
                Check(wheelBlendSeen,"wheel seek blends the rendered gameplay instead of cutting");
                Check(Math.Abs(director.controllerHud.alpha-wheelHudAlpha)<.001 &&
                    runtime.Mod("en_whiteoverlay")==0,
                    "short rewind preserves original HUD and background state");
                CaptureScreen("wheel-restored.png");
                if(SessionState.GetBool("StoryGameplayAudit.WheelOnly",false)) Finish(0);
                else {Seek(840);stage=5;}
                return;
            }
            if(stage==1) {
                Check(runtime.Mod("en_whiteoverlay")!=0,"forward seek reconstructs the white-background event");
                VerifyWhiteNotes(director);
                Check(app.ui.autoplayProgress.fillRect.GetComponent<Graphic>().color==Color.black,
                    "progress control uses black ink in the white-background section");
                CaptureScreen("white-screen.png");
                Seek(20);
                stage=2;
                return;
            }
            if(stage==2) {
                Check(runtime.Mod("en_whiteoverlay")==0 &&
                    !GmlRuntime.Truth(GmlRuntime.Member(runtime.layers["whiteoverlay_bg"],"visible")),
                    "backward seek clears future white-background state");
                Check(director.controllerHud.alpha==0 && !director.controllerHud.blocksRaycasts,
                    "opening story hides score HUD while progress stays clickable");
                CaptureScreen("story-screen.png");
                Seek(600);
                stage=3;
                return;
            }
            Check(runtime.Mod("en_whiteoverlay")==0,
                "seeking out of the white section restores the dark-background state");
            Check(app.ui.autoplayProgress.fillRect.GetComponent<Graphic>().color==Color.white,
                "progress control restores light ink on the dark background");
            VerifyHudLayering(director);
            // Exercise the original fade-in variable separately to verify input.
            double originalAlpha=runtime.Mod("uialpha",1);
            runtime.cc["mod_uialpha"]=1d;
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            Check(director.controllerHud.alpha==1 && director.controllerHud.blocksRaycasts,
                "original uialpha fade-in restores HUD visibility and input");
            var slider=app.ui.autoplayProgress;
            var center=slider.transform.TransformPoint(slider.GetComponent<RectTransform>().rect.center);
            var point=RectTransformUtility.WorldToScreenPoint(null,center);
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) {position=point},hits);
            Check(hits.Count>0 && ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject)==slider.gameObject,
                "restored progress control receives mouse drag rays");
            runtime.cc["mod_uialpha"]=originalAlpha;
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            CaptureScreen("restored-screen.png");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var checkpoint=new GameplayCheckpoint(director,app.Session,1,FmodAudio.For(app.ui.music).volume);
            rows.Add("CHECKPOINT_MS,"+timer.Elapsed.TotalMilliseconds.ToString("F3")+",objects="+checkpoint.ObjectCount);
            var timeline=(SongTimeline)typeof(RhythmApp).GetField("songTimeline",Private).GetValue(app);
            double dsp=(double)typeof(RhythmApp).GetProperty("TimelineDsp",Private).GetValue(app);
            timeline.Seek(dsp,runtime.TimeSeconds);
            timeline.SetRate(dsp,0);
            typeof(RhythmApp).GetField("autoplayPaused",Private).SetValue(app,true);
            wheelFrom=runtime.TimeSeconds;
            wheelHudAlpha=director.controllerHud.alpha;
            seekHudAlpha=wheelHudAlpha;
            expectedTarget=wheelFrom-.5;
            previousSession=app.Session;
            previousRuntime=runtime;
            seekStarted=EditorApplication.timeSinceStartup;
            typeof(RhythmApp).GetMethod("SeekAutoplayWheel",Private).Invoke(app,new object[] {-1f});
            typeof(RhythmApp).GetMethod("SeekAutoplayWheel",Private).Invoke(app,new object[] {-1f});
            Check(!Rebuilding,"successive wheel notches wait for one combined seek");
            stage=4;
        }
        catch(Exception error) {
            rows.Add(error.ToString());
            Debug.LogException(error);
            Finish(1);
        }
    }
    static void CheckProgressRay()
    {
        Canvas.ForceUpdateCanvases();
        var slider=app.ui.autoplayProgress;
        var center=slider.transform.TransformPoint(slider.GetComponent<RectTransform>().rect.center);
        var point=RectTransformUtility.WorldToScreenPoint(null,center);
        rows.Add("PROGRESS_RAY,screen="+point+",active="+slider.gameObject.activeInHierarchy+
            ",canvas="+slider.GetComponentInParent<Canvas>().rootCanvas.name);
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) {position=point},hits);
        Check(hits.Count>0 && ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject)==slider.gameObject,
            "progress receives mouse rays even with original story HUD hidden");
    }
    static void CheckProgressLayout()
    {
        var rect=(RectTransform)app.ui.autoplayProgress.transform;
        var parent=(RectTransform)rect.parent;
        Check(app.ui.autoplayProgress.gameObject.activeInHierarchy,"bottom progress is active during autoplay");
        Check(rect.anchorMin==Vector2.zero && rect.anchorMax==new Vector2(1,0),
            "progress is anchored to the bottom and stretches horizontally");
        foreach(float width in new[] {320f,480f}) {
            var size=parent.sizeDelta;
            try {
                parent.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                Canvas.ForceUpdateCanvases();
                Check(Math.Abs(rect.rect.width-(width-8))<.01,
                    "progress follows parent width with equal four-pixel side margins at "+width);
                CheckProgressRay();
            }
            finally {parent.sizeDelta=size;Canvas.ForceUpdateCanvases();}
        }
        CheckProgressRay();
    }
    static void VerifyScoreGlyphs(EffectDirector director)
    {
        foreach(var graphic in director.controllerHud.GetComponentsInChildren<Graphic>(true))
            Check((director.sourceCamera.cullingMask & (1<<graphic.gameObject.layer))!=0,
                "source camera includes HUD graphic "+graphic.name);
        var score=app.ui.score;var ex=app.ui.exScore;
        var oldScore=score.text;var oldEx=ex.text;
        var scoreColor=score.color;var exColor=ex.color;
        bool scoreEnabled=score.enabled,exEnabled=ex.enabled;
        Texture2D visible=null,hidden=null;
        try {
            score.text="1234567";ex.text="7654321";
            score.color=Color.green;ex.color=Color.magenta;
            score.enabled=ex.enabled=true;
            for(int i=0;i<2;i++) typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            visible=Read(director.postTexture);
            CaptureScreen("hud-glyphs-"+director.runtime.room+".png",image=> {
                int green=0,magenta=0;
                for(int y=image.height*135/180;y<image.height;y++)
                    for(int x=image.width*250/320;x<image.width;x++) {
                        var color=image.GetPixel(x,y);
                        if(color.g>.9f && color.r<.1f && color.b<.1f) green++;
                        if(color.r>.9f && color.b>.9f && color.g<.1f) magenta++;
                    }
                Check(green>20 && magenta>20,"score and EX score glyphs are visible on the actual screen");
            });
            score.enabled=ex.enabled=false;
            for(int i=0;i<2;i++) typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            hidden=Read(director.postTexture);
            int scorePixels=0,exPixels=0;
            for(int y=visible.height*135/180;y<visible.height;y++)
                for(int x=visible.width*250/320;x<visible.width;x++) {
                    var a=visible.GetPixel(x,y);var b=hidden.GetPixel(x,y);
                    if(a==b) continue;
                    if(a.g>.9f && a.r<.1f && a.b<.1f) scorePixels++;
                    if(a.r>.9f && a.b>.9f && a.g<.1f) exPixels++;
                }
            rows.Add("GLYPH_PIXELS,score="+scorePixels+",ex="+exPixels);
            Check(scorePixels>20 && exPixels>20,
                "both score and EX score glyphs reach the final gameplay texture");
        }
        finally {
            score.text=oldScore;ex.text=oldEx;
            score.color=scoreColor;ex.color=exColor;
            score.enabled=scoreEnabled;ex.enabled=exEnabled;
            if(visible!=null) UnityEngine.Object.Destroy(visible);
            if(hidden!=null) UnityEngine.Object.Destroy(hidden);
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
        }
    }
    static void VerifyWhiteNotes(EffectDirector director)
    {
        var plane=(RenderTexture)typeof(EffectDirector).GetField("orthogonalPlaneTexture",Private).GetValue(director);
        var image=Read(plane);
        try {
            File.WriteAllBytes(Path.Combine(Folder,"white-track.png"),image.EncodeToPNG());
            // Leave the judgement, held-note glow and hit-particle area out of
            // this color sample; those original effects can cover a chip.
            var commands=director.runtime.draws.Where(command=>command.owner=="obj_note_rendering" &&
                command.texture=="sp_note_chip_extendnova" &&
                command.points.All(p=>p.y>50 && p.y<director.runtime.TargetY-44)).ToArray();
            int black=0;
            foreach(var command in commands) {
                var center=command.points.Aggregate(Vector2.zero,(sum,p)=>sum+p)/command.points.Length;
                var color=image.GetPixel(Mathf.FloorToInt(center.x),179-Mathf.FloorToInt(center.y));
                if(Mathf.Max(color.r,color.g,color.b)<.1f && color.a>.9f) black++;
            }
            Check(commands.Length>0 && black==commands.Length,
                "actual raster contains black original notes above white track: "+black+"/"+commands.Length);
            Check(image.GetPixel(20,100).r>.9f,"depth-151 white layer covers the opaque track plane");
        }
        finally {UnityEngine.Object.Destroy(image);}
    }
    static Texture2D Read(RenderTexture target)
    {
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);image.Apply();
        RenderTexture.active=previous;
        return image;
    }
    static void VerifyHudLayering(EffectDirector director)
    {
        var runtime=director.runtime;
        var checkpoint=new GameplayCheckpoint(director,app.Session,1,FmodAudio.For(app.ui.music).volume);
        const string type="audit_story_hud_occlusion";
        try {
            runtime.cc["mod_uialpha"]=1d;
            runtime.cc["mod_supernova_cg_alpha"]=0d;
            runtime.storyText="";
            var isStory=typeof(EffectDirector).GetMethod("GameplayStory",Private);
            foreach(var instance in runtime.instances)
                if((bool)isStory.Invoke(director,new object[] {new GmlDraw {owner=instance.type}}))
                    instance["visible"]=false;
            VerifyScoreGlyphs(director);
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            var visible=Read(director.sourceTexture);
            runtime.cc["mod_uialpha"]=0d;
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            var hidden=Read(director.sourceTexture);
            int changed=0;
            for(int y=0;y<visible.height*40/180;y++)
                for(int x=visible.width*259/320;x<visible.width;x++)
                    if(visible.GetPixel(x,visible.height-1-y)!=hidden.GetPixel(x,hidden.height-1-y)) changed++;
            UnityEngine.Object.Destroy(visible);UnityEngine.Object.Destroy(hidden);
            Check(changed>20,"score HUD is present in the application surface before story composition");
            runtime.cc["mod_uialpha"]=1d;
            runtime.BindNative("audit_story_hud_draw",args=> {
                runtime.draws.Add(new GmlDraw {kind="rectangle",owner=type,phase=64,depth=-100000,
                    color=Color.red,points=new[] {new Vector2(250,0),new Vector2(320,0),
                        new Vector2(320,40),new Vector2(250,40)}});
                return null;
            });
            runtime.definitions[type]=new GmlDefinition {name=type,parent="o_story_tint",events=new[] {
                new GmlEvent {name="Draw_64",ast=new GmlNode {op="block",nodes=new[] {
                    new GmlNode {op="call",nodes=new[] {new GmlNode {op="name",text="audit_story_hud_draw"}}}
                }}}
            }};
            runtime.Create(type,0,0,-100000);
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
            CaptureScreen("story-layering.png",image=> {
                int obstructed=0;
                for(int y=580;y<710;y++)
                    for(int x=1020;x<1260;x++) {
                        var color=image.GetPixel(x,y);
                        if(color.r<.95f || color.g>.05f || color.b>.05f) obstructed++;
                    }
                Check(obstructed==0,"opaque story pixels cover the complete score HUD on the actual screen");
            });
        }
        finally {
            checkpoint.Restore();
            runtime.definitions.Remove(type);
            typeof(EffectDirector).GetMethod("LateUpdate",Private).Invoke(director,null);
        }
    }
    static void CaptureScreen(string name,Action<Texture2D> verify=null)
    {
        var root=app.ui.director.display.canvas.rootCanvas;
        var mode=root.renderMode;
        var camera=root.worldCamera;
        float distance=root.planeDistance;
        var output=new RenderTexture(1280,720,24);
        var capture=new GameObject("StoryAuditCamera",typeof(Camera)).GetComponent<Camera>();
        capture.enabled=false;capture.targetTexture=output;
        capture.orthographic=true;capture.orthographicSize=90;
        capture.clearFlags=CameraClearFlags.SolidColor;capture.backgroundColor=Color.black;
        try {
            root.renderMode=RenderMode.ScreenSpaceCamera;root.worldCamera=capture;root.planeDistance=100;
            Canvas.ForceUpdateCanvases();capture.Render();
            var image=Read(output);
            File.WriteAllBytes(Path.Combine(Folder,name),image.EncodeToPNG());
            verify?.Invoke(image);
            UnityEngine.Object.Destroy(image);
        }
        finally {
            root.renderMode=mode;root.worldCamera=camera;root.planeDistance=distance;
            Canvas.ForceUpdateCanvases();
            UnityEngine.Object.Destroy(capture.gameObject);
            output.Release();UnityEngine.Object.Destroy(output);
        }
    }
    static void Finish(int code)
    {
        File.WriteAllLines(Path.Combine(Folder,"result.txt"),rows);
        SessionState.SetBool("StoryGameplayAudit",false);
        PlayerPrefs.SetString("osu.skin",SessionState.GetString("StoryGameplayAudit.Skin",""));
        PlayerPrefs.SetFloat("original.option.lane_mode",SessionState.GetFloat("StoryGameplayAudit.Tilt",0));
        EditorApplication.Exit(code);
    }
}
