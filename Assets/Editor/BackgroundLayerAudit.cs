using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

[InitializeOnLoad]
public static class BackgroundLayerAudit
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static int frames;
    static BackgroundLayerAudit() { EditorApplication.update+=Update; }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated background project.");
        SessionState.SetBool("BackgroundLayerAudit",true);
        SessionState.SetFloat("BackgroundLayerAudit.Tilt",PlayerPrefs.GetFloat("original.option.lane_mode"));
        SessionState.SetString("BackgroundLayerAudit.Skin",PlayerPrefs.GetString("osu.skin",""));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        SessionState.SetBool("BackgroundLayerAudit.Prepare",true);
    }
    static void Call(EffectDirector director,string method) => typeof(EffectDirector).GetMethod(method,Private)
        .Invoke(director,null);
    static GmlDraw Rectangle(string owner,Color color,double depth,int phase,float x,float y,float w,float h) =>
        new GmlDraw {kind="rectangle",owner=owner,color=color,depth=depth,phase=phase,
            points=new[] {new Vector2(x,y),new Vector2(x+w,y),new Vector2(x+w,y+h),new Vector2(x,y+h)}};
    static void Update()
    {
        if(SessionState.GetBool("BackgroundLayerAudit.Prepare",false) && !EditorApplication.isCompiling) {
            SessionState.SetBool("BackgroundLayerAudit.Prepare",false);
            try {
                var director=UnityEngine.Object.FindFirstObjectByType<EffectDirector>(FindObjectsInactive.Include);
                var graphics=UnityEngine.Object.FindObjectsByType<EffectGraphic>(FindObjectsInactive.Include,
                    FindObjectsSortMode.None).GroupBy(item=>item.name).ToDictionary(group=>group.Key,group=>group.First());
                var labels=UnityEngine.Object.FindObjectsByType<BitmapText>(FindObjectsInactive.Include,
                    FindObjectsSortMode.None).GroupBy(item=>item.name).ToDictionary(group=>group.Key,group=>group.First());
                void Rebind(EffectSlot[] slots,string prefix) {
                    for(int i=0;i<slots.Length;i++) {
                        slots[i].graphic=graphics[prefix+i.ToString("0000")];
                        slots[i].text=labels[prefix+"Text"+i.ToString("0000")];
                    }
                }
                Rebind(director.background,"BackgroundEffects");
                Rebind(director.foreground,"HitAndSongEffects");
                Rebind(director.composition,"ProxySurfaces");
                Rebind(director.post,"PostSurfaces");
                Rebind(director.surfaceSlots,"OriginalSurfaces");
                director.ConfigureGameplayLayers();
                foreach(var root in new[] {director.backgroundLayer,director.trackLayer,
                    director.hudLayer,director.dialogueLayer})
                    if(!new SerializedObject(root.GetComponent<Canvas>()).FindProperty("m_OverrideSorting").boolValue)
                        throw new Exception("Canvas sorting override was not applied: "+root.name+
                            " active="+root.gameObject.activeInHierarchy+" parents="+string.Join(",",
                            root.GetComponentsInParent<Canvas>(true).Select(c=>c.name+
                                "/root="+c.isRootCanvas+"/active="+c.isActiveAndEnabled+
                                "/order="+c.sortingOrder+"/override="+c.overrideSorting)));
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
                EditorSceneManager.SaveScene(director.gameObject.scene);
                EditorApplication.isPlaying=true;
            }
            catch(Exception error) {Debug.LogException(error);EditorApplication.Exit(1);}
            return;
        }
        if(!SessionState.GetBool("BackgroundLayerAudit",false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || ++frames<10) return;
        SessionState.SetBool("BackgroundLayerAudit",false);
        int exit=0;
        string folder="Verification/BackgroundLayers";
        Directory.CreateDirectory(folder);
        if(File.Exists(Path.Combine(folder,"failure.txt"))) File.Delete(Path.Combine(folder,"failure.txt"));
        try {
            var app=UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
            app.enabled=false;
            app.ui.songTransition.Cancel();
            app.ui.gameplay.SetActive(true);app.ui.gameplaySource.SetActive(true);app.ui.field.enabled=false;
            var director=app.ui.director; director.enabled=false;
            foreach(var root in new[] {director.backgroundLayer,director.trackLayer,
                director.hudLayer,director.dialogueLayer})
                if(!root.GetComponent<Canvas>().overrideSorting)
                    throw new Exception("Saved Canvas sorting override was lost: "+root.name);
            if(director.backgroundLayer.localPosition.z<=director.trackLayer.localPosition.z ||
                director.trackLayer.localPosition.z<=director.hudLayer.localPosition.z ||
                director.hudLayer.localPosition.z<=director.dialogueLayer.localPosition.z ||
                director.dialogue.Length==0 ||
                director.dialogue.Any(s=>s.graphic==null || s.text==null))
                throw new Exception("Serialized gameplay Z layers or dialogue pool are invalid.");
            var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Library/catalog.json")));
            var song=catalog.songs.First(s=>s.charts.Length>0);
            var info=song.charts[0];
            var chart=Chart.Load(Path.Combine(ContentFiles.Root,"Library",info.file),240);
            PlayerPrefs.SetFloat("original.option.lane_mode",0);
            director.Begin(new PlaySession(chart),song.ForChart(info),info,5,false);
            int backgroundIndex=director.backgroundLayer.GetSiblingIndex();
            int trackIndex=director.trackLayer.GetSiblingIndex();
            float hudAlpha=director.controllerHud.alpha;
            var apply=typeof(EffectDirector).GetMethod("ApplyCommands",Private);
            try {
                // Keep both groups visible, with deliberately wrong hierarchy order.
                director.backgroundLayer.SetAsLastSibling();
                director.trackLayer.SetAsFirstSibling();
                director.controllerHud.alpha=0;
                apply.Invoke(director,new object[] {director.background,
                    new[] {Rectangle("test-background",Color.red,0,0,0,0,320,180)},null,true});
                apply.Invoke(director,new object[] {director.foreground,
                    new[] {Rectangle("obj_note_rendering",Color.white,0,0,110,40,100,120)},null,true});
                Canvas.ForceUpdateCanvases();
                director.sourceCamera.Render();
                var output=director.sourceTexture;
                var previous=RenderTexture.active; RenderTexture.active=output;
                var image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                    var center=image.GetPixel(output.width/2,output.height/3);
                    if(center.r<.9f || center.g<.9f || center.b<.9f)
                        throw new Exception("Visible background Canvas covered the track despite its farther Z: "+center);
                    var corner=image.GetPixel(output.width/20,output.height*3/4);
                    if(corner.r<.9f || corner.g>.1f || corner.b>.1f)
                        throw new Exception("Background was hidden instead of sorted behind the track.");
                    File.WriteAllBytes(Path.Combine(folder,"canvas-order.png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
            }
            finally {
                director.backgroundLayer.SetSiblingIndex(backgroundIndex);
                director.trackLayer.SetSiblingIndex(trackIndex);
                director.controllerHud.alpha=hudAlpha;
            }
            foreach(int mode in new[] {0,1}) {
                PlayerPrefs.SetFloat("original.option.lane_mode",mode);
                PlayerPrefs.SetString("osu.skin","");
                director.Begin(new PlaySession(chart),song.ForChart(info),info,5,false);
                director.runtime.layers.Clear();director.runtime.draws.Clear();
                director.runtime.draws.Add(Rectangle("test-background",Color.red,-10000,0,0,0,320,180));
                director.runtime.draws.Add(Rectangle("test-background",Color.green,-10001,0,10.25f,10.25f,20,20));
                director.runtime.draws.Add(Rectangle("obj_note_rendering",Color.black,0,0,110,40,100,120));
                director.runtime.draws.Add(Rectangle("background-particles",Color.blue,-20000,64,110,40,100,120));
                director.runtime.draws.Add(Rectangle("obj_extendnova_gimmick",Color.blue,-20001,64,110,40,100,120));
                director.runtime.draws.Add(Rectangle("obj_extendnova_gimmick",Color.blue,-20002,74,110,40,100,120));
                var postSource=Rectangle("post-background",Color.white,0,75,0,0,320,180);
                postSource.kind="surface";postSource.texture="application_surface";
                postSource.blendSource=1;postSource.blendDestination=0;
                director.runtime.draws.Add(postSource);
                director.runtime.draws.Add(Rectangle("post-background",Color.blue,-20003,75,110,40,100,120));
                Call(director,"SourceCommands");
                Call(director,"RenderGameplayOutput");
                if(!director.backgroundLayer.GetComponent<Canvas>().overrideSorting ||
                    !director.trackLayer.GetComponent<Canvas>().overrideSorting)
                    throw new Exception("Rendering reset the gameplay Canvas sorting overrides.");
                var texture=(RenderTexture)director.display.texture;
                var previous=RenderTexture.active;
                RenderTexture.active=texture;
                var image=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
                try {
                    var center=image.GetPixel(texture.width/2,texture.height/3);
                    if(center.r>.02f || center.g>.02f || center.b>.02f)
                        throw new Exception("Background covered the "+(mode==0?"orthogonal":"perspective")+" track: "+center);
                    int scale=texture.width/320;
                    var first=image.GetPixel(10*scale,texture.height-11*scale);
                    for(int x=0;x<scale;x++) for(int y=0;y<scale;y++)
                        if(((Vector4)image.GetPixel(10*scale+x,texture.height-11*scale+y)-(Vector4)first).sqrMagnitude>.001f)
                            throw new Exception("Background was not rasterized on the 320x180 pixel grid.");
                    File.WriteAllBytes(Path.Combine(folder,mode==0?"orthogonal.png":"tilted.png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
                if(mode==0) {
                    var plane=(RenderTexture)typeof(EffectDirector).GetField("orthogonalPlaneTexture",Private)
                        .GetValue(director);
                    previous=RenderTexture.active;RenderTexture.active=plane;
                    image=new Texture2D(plane.width,plane.height,TextureFormat.RGBA32,false);
                    try {
                        image.ReadPixels(new Rect(0,0,plane.width,plane.height),0,0);image.Apply();
                        var opaque=image.GetPixel(160,60);
                        var transparent=image.GetPixel(10,60);
                        if(opaque.a<.99f || transparent.a>.01f)
                            throw new Exception("Orthogonal plane lost track coverage: opaque="+opaque+
                                ", transparent="+transparent);
                        File.WriteAllBytes(Path.Combine(folder,"orthogonal-plane.png"),image.EncodeToPNG());
                    }
                    finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
                }
            }
            foreach(int mode in new[] {0,1}) {
                PlayerPrefs.SetFloat("original.option.lane_mode",mode);
                director.Begin(new PlaySession(chart),song.ForChart(info),info,5,false);
                var runtime=director.runtime;
                runtime.layers.Clear();runtime.draws.Clear();
                var particles=(GmlRuntime.ParticleGroup)typeof(GmlRuntime).GetField("backgroundFast",Private)
                    .GetValue(runtime);
                particles.particles.Clear();
                particles.particles.Add(new GmlRuntime.Particle {x=160,y=110,sx=20,sy=20,
                    alpha=1,color=16777215});
                particles.particles.Add(new GmlRuntime.Particle {x=40,y=110,sx=10,sy=10,
                    alpha=1,color=16777215});
                var insideDraw=typeof(GmlRuntime).GetField("insideDraw",Private);
                insideDraw.SetValue(runtime,true);
                try {typeof(GmlRuntime).GetMethod("DrawParticles",Private).Invoke(runtime,null);}
                finally {insideDraw.SetValue(runtime,false);}
                if(!runtime.draws.Any(c=>c.owner=="background-particles" && c.kind=="sprite"))
                    throw new Exception("Original background particle drawing did not run.");
                runtime.draws.Add(Rectangle("test-background",Color.red,10000,0,0,0,320,180));
                runtime.draws.Add(Rectangle("obj_laneoverlay",Color.black,0,0,110,40,100,120));
                Call(director,"SourceCommands");Call(director,"RenderGameplayOutput");
                var output=(RenderTexture)director.display.texture;
                var previous=RenderTexture.active;RenderTexture.active=output;
                var image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                    int scale=output.width/320;
                    var center=image.GetPixel(output.width/2,output.height/3);
                    if(center.r>.02f || center.g>.02f || center.b>.02f)
                        throw new Exception("Original background particles leaked through black track: "+center);
                    bool visible=false;
                    for(int x=20*scale;x<60*scale;x++) for(int y=50*scale;y<90*scale;y++) {
                        var pixel=image.GetPixel(x,y);
                        visible|=pixel.g>.5f && pixel.b>.5f;
                    }
                    if(!visible) throw new Exception("Original background particles disappeared outside the track.");
                    File.WriteAllBytes(Path.Combine(folder,"particles-"+mode+".png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
            }
            foreach(var selected in catalog.songs.Where(s=>new[] {"aleph","plaudite","n7"}.Contains(s.id)))
                foreach(int mode in new[] {0,1}) {
                    PlayerPrefs.SetFloat("original.option.lane_mode",mode);
                    var difficulty=selected.charts.First(c=>c.difficulty=="FINALE");
                    var selectedSong=selected.ForChart(difficulty);
                    var selectedChart=Chart.Load(Path.Combine(ContentFiles.Root,"Library",difficulty.file),240);
                    var play=new PlaySession(selectedChart);
                    director.Begin(play,selectedSong,difficulty,5,false);
                    director.runtime.PlaySound=null;
                    director.runtime.SeekAudio=null;director.runtime.SpeedAudio=null;
                    director.Tick(30);
                    Call(director,"LateUpdate");
                    var output=(RenderTexture)director.display.texture;
                    var previous=RenderTexture.active;RenderTexture.active=output;
                    var image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                    try {
                        image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                        if(image.GetPixels32().Count(c=>c.r>32 || c.g>32 || c.b>32)<1000)
                            throw new Exception("Blank actual gameplay: "+selected.id);
                        File.WriteAllBytes(Path.Combine(folder,selected.id+"-"+mode+".png"),image.EncodeToPNG());
                    }
                    finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
                }
            director.AdditionalLibrary=GmlRuntime.LoadLibrary("Story/scripts.json");
            foreach(int mode in new[] {0,1}) {
                PlayerPrefs.SetFloat("original.option.lane_mode",mode);
                director.Begin(new PlaySession(chart),song.ForChart(info),info,5,false);
                var runtime=director.runtime;
                runtime.layers.Clear();
                var natives=(System.Collections.Generic.Dictionary<string,GmlNative>)typeof(GmlRuntime)
                    .GetField("natives",Private).GetValue(runtime);
                var context=new GmlEnvironment {self=runtime.global};
                natives["set_tint_color"](context,new object[] {0d,1d});
                natives["name_set"](context,new object[] {"Story"});
                natives["text"](context,new object[] {"Background stays behind the track."});
                runtime.Draw();
                var story=runtime.draws.Where(c=>c.owner=="gameplay-story").ToArray();
                if(!story.Any(c=>c.kind=="rectangle") ||
                    !story.Any(c=>c.kind=="text" && c.text.Contains("Background stays")))
                    throw new Exception("Story API did not produce tint and dialogue.");
                runtime.draws.Clear();
                runtime.draws.Add(Rectangle("test-background",Color.red,0,0,0,0,320,180));
                runtime.draws.Add(Rectangle("obj_note_rendering",Color.white,0,0,110,40,100,120));
                runtime.draws.AddRange(story);
                runtime.draws.Add(Rectangle("cc",Color.white,-99999,64,110,40,100,120));
                Call(director,"SourceCommands");Call(director,"RenderGameplayOutput");
                var output=(RenderTexture)director.display.texture;
                var previous=RenderTexture.active;RenderTexture.active=output;
                var image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                    var center=image.GetPixel(output.width/2,output.height/3);
                    if(center.r>.05f || center.g>.05f || center.b>.05f)
                        throw new Exception("Gameplay story tint failed to cover the track: "+center);
                    var corner=image.GetPixel(output.width/20,output.height*3/4);
                    if(corner.r>.05f || corner.g>.05f || corner.b>.05f)
                        throw new Exception("Gameplay story tint was lost: "+corner);
                    File.WriteAllBytes(Path.Combine(folder,"story-"+mode+".png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
                // Exercise the original fullscreen textbox draw event, not a fabricated fill command.
                natives["set_tint_color"](context,new object[] {0d,0d});
                natives["text_clear"](context,Array.Empty<object>());
                runtime.draws.Clear();
                // This rendering fixture runs the original Draw event without the room's tween bootstrap.
                var fullscreen=new GmlObject {type="o_fullscreen_textbox"};
                fullscreen["image_alpha"]=1d;fullscreen["depth"]=-2500d;
                fullscreen["messages"]=new System.Collections.Generic.List<object>();
                runtime.instances.Add(fullscreen);
                runtime.Draw();
                var fullscreenDraws=runtime.draws.Where(c=>c.owner=="o_fullscreen_textbox").ToArray();
                if(!fullscreenDraws.Any(c=>c.kind=="rectangle" && c.color.a>=.7f))
                    throw new Exception("Original fullscreen textbox backing was not drawn.");
                runtime.draws.Clear();
                runtime.draws.Add(Rectangle("test-background",Color.blue,0,0,0,0,320,180));
                runtime.draws.Add(Rectangle("obj_note_rendering",Color.white,0,0,110,40,100,120));
                runtime.draws.AddRange(fullscreenDraws);
                Call(director,"SourceCommands");Call(director,"RenderGameplayOutput");
                output=(RenderTexture)director.display.texture;
                previous=RenderTexture.active;RenderTexture.active=output;
                image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                    var center=image.GetPixel(output.width/2,output.height/3);
                    if(Mathf.Abs(center.r-.25f)>.04f || Mathf.Abs(center.g-.25f)>.04f ||
                        Mathf.Abs(center.b-.25f)>.04f)
                        throw new Exception("Original fullscreen story backing did not cover the track: "+center);
                    File.WriteAllBytes(Path.Combine(folder,"fullscreen-story-"+mode+".png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
                runtime.draws.Clear();
                runtime.draws.Add(Rectangle("test-background",Color.blue,0,0,0,0,320,180));
                runtime.draws.Add(Rectangle("obj_note_rendering",Color.white,0,0,110,40,100,120));
                runtime.draws.Add(Rectangle("o_bg",Color.red,1000,0,0,0,320,180));
                runtime.draws.Add(Rectangle("obj_storyportrait",Color.green,0,0,145,80,30,50));
                Call(director,"SourceCommands");Call(director,"RenderGameplayOutput");
                output=(RenderTexture)director.display.texture;
                previous=RenderTexture.active;RenderTexture.active=output;
                image=new Texture2D(output.width,output.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,output.width,output.height),0,0);image.Apply();
                    var center=image.GetPixel(output.width/2,output.height/3);
                    if(center.g<.9f || center.r>.1f || center.b>.1f)
                        throw new Exception("Gameplay story portrait was behind the track: "+center);
                    var top=image.GetPixel(output.width/2,output.height*2/3);
                    if(top.r<.9f || top.g>.1f || top.b>.1f)
                        throw new Exception("Gameplay story background was behind the track: "+top);
                    File.WriteAllBytes(Path.Combine(folder,"story-visuals-"+mode+".png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
            }
            File.WriteAllText(Path.Combine(folder,"result.txt"),
                "PASS: orthogonal and perspective modes: ordinary backgrounds stay behind an opaque BLACK track, including reversed hierarchy, GUI CGs, original background particle sprites and Draw74/75 effects. Particle sprites remain visible outside the track. Orthogonal intermediate alpha is 1 on opaque track and 0 outside. Gameplay story backgrounds, portraits, tint, dialogue and original fullscreen textbox backing draw ABOVE the track. Background uses the native pixel grid. Aleph, Plaudite and extended SUPERNOVA actual gameplay render smoke checks pass in both modes.");
        }
        catch(Exception error) {
            exit=1;File.WriteAllText(Path.Combine(folder,"failure.txt"),error.ToString());Debug.LogException(error);
        }
        finally {
            PlayerPrefs.SetFloat("original.option.lane_mode",SessionState.GetFloat("BackgroundLayerAudit.Tilt",0));
            PlayerPrefs.SetString("osu.skin",SessionState.GetString("BackgroundLayerAudit.Skin",""));PlayerPrefs.Save();
            EditorApplication.Exit(exit);
        }
    }
}
