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
public static class ContentRuntimeAudit
{
    [Serializable] public sealed class Result
    {
        public string id, kind, status, error, destination;
        public int language, frames, renders, dialogue;
        public double seconds;
        public string[] missing;
    }
    [Serializable] public sealed class Report
    {
        public int songs, charts, effects, storyScripts;
        public List<Result> results=new List<Result>();
    }
    sealed class ChartCase { public Song song; public ChartInfo info; public Chart chart; }
    sealed class StoryCase { public string room, script; public int language; }
    [Serializable] sealed class DrawSnapshot { public string[] commands; }
    static readonly string Folder=Path.GetFullPath(
        Environment.GetEnvironmentVariable("VIVID_CONTENT_REPORT") ?? "Verification/ContentAudit");
    static readonly MethodInfo Render=typeof(EffectDirector).GetMethod("LateUpdate",
        BindingFlags.Instance|BindingFlags.NonPublic);
    static readonly Report report=new Report();
    static readonly List<ChartCase> charts=new List<ChartCase>();
    static readonly List<StoryCase> stories=new List<StoryCase>();
    static RhythmApp app;
    static EffectDirector director;
    static OriginalNarrative narrative;
    static OriginalRoomSession story;
    static Result current;
    static PlaySession play;
    static int index, frame;
    static double end, nextRender;
    static bool initialized, storyPhase, running;
    static readonly HashSet<string> dialogue=new HashSet<string>();
    static readonly List<string> errors=new List<string>();
    static readonly Dictionary<string,object> saved=new Dictionary<string,object>();
    static int previousLanguage;
    static string previousSkin;
    static float previousTilt;
    static bool hadTilt;
    static Action<GmlRuntime> configureStory;
    static GmlLibrary storyLibrary;
    static OriginalRoomEntries roomEntries;
    static int restoreAfter;
    static ContentRuntimeAudit() { EditorApplication.update+=Update; }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated background project.");
        Directory.CreateDirectory(Folder);
        SessionState.SetBool("ContentRuntimeAudit.Armed",true);
        previousLanguage=PlayerPrefs.GetInt("language",0);
        previousSkin=PlayerPrefs.GetString("osu.skin","");
        hadTilt=PlayerPrefs.HasKey("original.option.lane_mode");
        previousTilt=PlayerPrefs.GetFloat("original.option.lane_mode",0);
        // Persist across the domain reload caused by entering play mode.
        SessionState.SetInt("ContentRuntimeAudit.Language",previousLanguage);
        SessionState.SetString("ContentRuntimeAudit.Skin",previousSkin);
        SessionState.SetBool("ContentRuntimeAudit.HadTilt",hadTilt);
        SessionState.SetFloat("ContentRuntimeAudit.Tilt",previousTilt);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying=true;
    }
    static void Log(string message,string stack,LogType type)
    {
        if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)
            errors.Add(message+"\n"+stack);
    }
    static void Initialize()
    {
        app=UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
        if(app==null || app.ui==null) return;
        app.enabled=false;
        app.ui.songTransition.Cancel();
        app.ui.gameplay.SetActive(true);
        app.ui.gameplaySource.SetActive(true);
        app.ui.field.enabled=false;
        foreach(var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,
            FindObjectsSortMode.None)) FmodAudio.StopAll(source);
        director=app.ui.director; director.enabled=false;
        narrative=app.ui.narrative; narrative.Initialize(); narrative.enabled=false;
        configureStory=narrative.Session.Configure;
        storyLibrary=GmlRuntime.LoadLibrary("Story/scripts.json");
        roomEntries=JsonUtility.FromJson<OriginalRoomEntries>(File.ReadAllText(
            Path.Combine(Application.streamingAssetsPath,"Story/room-entries.json")));
        PlayerPrefs.SetString("osu.skin","");
        PlayerPrefs.SetFloat("original.option.lane_mode",0);
        PlayerPrefs.SetInt("language",1);
        Application.logMessageReceived+=Log;
        var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(
            Path.Combine(Application.streamingAssetsPath,"Library/catalog.json")));
        report.songs=catalog.songs.Length;
        foreach(var song in catalog.songs)
            foreach(var info in song.charts) {
                report.charts++;
                var result=new Result {id=song.id+"/"+info.difficulty,kind="chart-files",status="pass"};
                try {
                    var selected=song.ForChart(info);
                    foreach(string path in new[] {info.file,selected.audio})
                        if(string.IsNullOrEmpty(path) || !File.Exists(Path.Combine(Application.streamingAssetsPath,"Library",path)))
                            throw new FileNotFoundException("Missing chart resource: "+path);
                    if(!File.Exists(Path.Combine(Application.streamingAssetsPath,"Library",selected.art)) &&
                        !File.Exists(Path.Combine(Application.streamingAssetsPath,"Library/Art/generic.png")))
                        throw new FileNotFoundException("Missing chart jacket and generic fallback: "+selected.art);
                    double bpm=double.TryParse(selected.bpm,System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out var value)?value:120;
                    var chart=Chart.Load(Path.Combine(Application.streamingAssetsPath,"Library",info.file),bpm*2);
                    if(chart.notes.Any(n=>double.IsNaN(n.time) || double.IsNaN(n.end) || n.end<n.time || n.lane<0 || n.lane>6))
                        throw new InvalidDataException("Invalid note geometry or time.");
                    string room=(string)typeof(GmlRuntime).GetMethod("SongRoom",BindingFlags.Static|BindingFlags.NonPublic)
                        .Invoke(null,new object[] {selected.title});
                    if(chart.hasGimmicks || room!="scene_gameplay")
                        charts.Add(new ChartCase {song=selected,info=info,chart=chart});
                }
                catch(Exception exception) {result.status="fail";result.error=exception.ToString();}
                report.results.Add(result);
            }
        report.effects=charts.Count;
        var scripts=storyLibrary.nodes.Where(n=>n.op=="declare" &&
            n.text.StartsWith("ss_",StringComparison.Ordinal)).Select(n=>n.text)
            .Distinct().OrderBy(s=>s,StringComparer.Ordinal).ToArray();
        report.storyScripts=scripts.Length;
        var contextual=new HashSet<string>(new[] {"ss_gate","ss_legacy_map","ss_map","ss_reward",
            "ss_reward_substitute","ss_memories"}.Concat(Enumerable.Range(1,8).Select(i=>"ss_en_story"+i)));
        foreach(int language in new[] {0,1,2}) {
            foreach(string script in scripts.Where(s=>!contextual.Contains(s)))
                stories.Add(new StoryCase {room="scene_story",script=script,language=language});
            foreach(var room in roomEntries.rooms.Where(r=>r.name!="scene_story" &&
                (r.name.Contains("story") || r.name=="scene_nh_postclear" ||
                    r.name=="scene_convergence_postclear")))
                stories.Add(new StoryCase {room=room.name,script="",language=language});
        }
        string scope=Environment.GetEnvironmentVariable("VIVID_CONTENT_SCOPE") ?? "";
        if(scope=="effects") stories.Clear();
        if(scope=="stories") charts.Clear();
        if(scope=="rpg") {
            charts.Clear(); stories.Clear();
            foreach(int language in new[]{0,1,2})
                foreach(var room in roomEntries.rooms.Where(r=>r.name.StartsWith("rpg_",StringComparison.Ordinal)))
                    stories.Add(new StoryCase {room=room.name,script="",language=language});
        }
        string selectedCases=Environment.GetEnvironmentVariable("VIVID_CONTENT_ONLY");
        if(!string.IsNullOrEmpty(selectedCases)) {
            var ids=new HashSet<string>(selectedCases.Split(';'));
            charts.RemoveAll(c=>!ids.Contains(c.song.id));
            stories.RemoveAll(s=>!ids.Contains(s.script) && !ids.Contains(s.room));
        }
        initialized=true;
        string existing=Path.Combine(Folder,"report.json");
        if(File.Exists(existing) && Environment.GetEnvironmentVariable("VIVID_CONTENT_RESUME")=="1") {
            var completed=JsonUtility.FromJson<Report>(File.ReadAllText(existing)).results
                .Where(r=>r.kind!="chart-files").ToArray();
            report.results.AddRange(completed);
            charts.RemoveAll(c=>completed.Any(r=>r.kind=="effect-runtime" &&
                r.id==c.song.id+"/"+c.info.difficulty));
            stories.RemoveAll(s=>completed.Any(r=>r.kind=="story-runtime" &&
                r.id==s.room+"/"+s.script && r.language==s.language));
        }
        Save();
    }
    static void StartChart()
    {
        var item=charts[index];
        current=new Result {id=item.song.id+"/"+item.info.difficulty,kind="effect-runtime",status="running",language=1};
        play=new PlaySession(item.chart);
        director.Begin(play,item.song,item.info,OriginalOptions.Get(4),false);
        var runtime=director.runtime;
        runtime.SeekAudio=null; runtime.SpeedAudio=null; runtime.VolumeAudio=null; runtime.PlaySound=null;
        runtime.global["op_autoplay"]=true;
        // A missing shared room asset already prevents these difficulties from running correctly.
        foreach(var previous in report.results.Where(r=>r.kind=="effect-runtime" &&
            r.status=="missing" && r.id.StartsWith(item.song.id+"/",StringComparison.Ordinal)))
            foreach(string missing in previous.missing ?? Array.Empty<string>())
                if(missing.StartsWith("texture:sp_",StringComparison.Ordinal) &&
                    director.art.Texture(missing.Substring(8))==null) {
                    runtime.missing.Add(missing);
                    current.error="Blocked by the same absent room texture observed in "+previous.id;
                }
        end=Math.Max(item.chart.end,item.song.duration);
        // Persistent modifiers can outlive the audio by hours; the playable timeline ends with the song.
        if(item.song.id=="n7" || item.song.id=="plaudite") end=Math.Max(end,960);
        end+=5;
    }
    static void StartStory()
    {
        var item=stories[index];
        current=new Result {id=item.room+"/"+item.script,kind="story-runtime",
            status="running",language=item.language};
        PlayerPrefs.SetInt("language",item.language);
        saved.Clear();
        story=new OriginalRoomSession(storyLibrary,roomEntries) {
            Exploration=narrative.Session.Exploration,
            Input=(id,pressed)=>id==9 && !pressed || (id==4 || id==20 ||
                id==0 && story?.Runtime?.instances.Any(o=>o.type=="o_e26_dualbumper")==true) && frame%6==0,
            Read=(section,key,fallback)=>saved.TryGetValue(section+"."+key,out var found)?found:
                section=="profile" && key=="story_progress"?50d:
                section=="profile" && key=="alpha_story_progress"?30d:fallback,
            Write=(section,key,value)=>saved[section+"."+key]=value,
            Delete=(section,key)=>saved.Remove(section+"."+key),
            DeleteFile=_=>false,
            Audio=(operation,args)=>operation=="audio_group_is_loaded"?(object)true:
                operation=="audio_sound_length" || operation=="precise_audio_get_length"?180d:
                operation=="audio_sound_get_track_position" || operation=="precise_audio_get_time"?frame/60d:0d,
            LoadLayers=runtime=>runtime.LoadRoom("Story/rooms.json",false),
            RoomRequested=room=>current.destination=room,
            SongRequested=(id,diff,options)=>current.destination="song:"+id+"/"+diff,
            Configure=runtime=> {
                configureStory(runtime);
                ContentVideoFixture.Bind(runtime,Path.GetFullPath("."));
                runtime.BindNative("steam_set_achievement",_=>null);
                runtime.BindNative("steam_upload_score",_=>false);
                runtime.BindNative("url_open",_=>null);
                runtime.BindNative("keyboard_check",_=>false);
                runtime.BindNative("keyboard_check_pressed",_=>false);
                runtime.BindNative("keyboard_check_released",_=>false);
                runtime.BindNative("mouse_check_button",_=>false);
                runtime.BindNative("mouse_check_button_pressed",_=>false);
            }
        };
        story.Open(item.room,item.script,item.script);
        string actor=Environment.GetEnvironmentVariable("VIVID_RPG_INTERACT");
        if(!string.IsNullOrEmpty(actor)) {
            var instance=story.Runtime.instances.FirstOrDefault(o=>o.type==actor);
            if(instance==null) throw new InvalidDataException("Missing interaction fixture: "+actor);
            story.Runtime.Invoke(GmlRuntime.Member(instance,"interact"),instance);
        }
        director.BeginRoom(story.Runtime);
        director.RoomTexture=(name,number)=> {
            if(name==null || !name.StartsWith("unity_jacket_",StringComparison.Ordinal)) return null;
            var parts=name.Substring(13).Split('_');
            if(!int.TryParse(parts[0],out int id)) return null;
            return parts.Length>1 && int.TryParse(parts[1],out int difficulty)?
                narrative.ChartJacket?.Invoke(id,difficulty) ?? narrative.Jacket?.Invoke(id):
                narrative.Jacket?.Invoke(id);
        };
        end=item.room.StartsWith("rpg_",StringComparison.Ordinal)?6:600;
    }
    static void Update()
    {
        if(!Application.isBatchMode || !SessionState.GetBool("ContentRuntimeAudit.Armed",false) ||
            !EditorApplication.isPlaying || EditorApplication.isCompiling || running) return;
        running=true;
        try {
            if(!initialized) {Initialize();return;}
            if(current==null) {
                if(index>=(storyPhase?stories.Count:charts.Count)) {
                    if(!storyPhase) {storyPhase=true;index=0;}
                    else {Finish();return;}
                }
                errors.Clear();dialogue.Clear();frame=0;nextRender=0;
                if(storyPhase) StartStory(); else StartChart();
                restoreAfter=0;
            }
            var watch=Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<150) {
                double seconds=frame/60d;
                if(storyPhase) {
                    ContentVideoFixture.Step(story.Runtime);
                    story.Step(1d/60);
                    var box=GmlRuntime.Member(story.Runtime.global,"textbox") as GmlObject;
                    string text=GmlRuntime.String(GmlRuntime.Member(box,"feedstr"));
                    if(text.Length>0) dialogue.Add(text);
                }
                else {
                    director.Tick(seconds);
                    play.Update(seconds,0,0,true);
                    director.SyncLaneInput(play.AutoplayHeldMask);
                    if(!string.IsNullOrEmpty(director.runtime.storyText)) dialogue.Add(director.runtime.storyText);
                }
                if(seconds>=nextRender) {
                    Render.Invoke(director,null);
                    ValidateCommands(director.runtime);
                    if(storyPhase && story.Runtime.room.StartsWith("rpg_",StringComparison.Ordinal) &&
                        current.language==1 && current.renders==1) {
                        var buffer=RenderTexture.GetTemporary(640,360,0,RenderTextureFormat.ARGB32);
                        var previous=RenderTexture.active;
                        var image=new Texture2D(640,360,TextureFormat.RGBA32,false);
                        try {
                            Graphics.Blit(director.display.texture,buffer);
                            RenderTexture.active=buffer;
                            image.ReadPixels(new Rect(0,0,640,360),0,0);image.Apply();
                            if(story.Runtime.draws.Any(c=>c.owner=="o_ch0_tally" && c.text=="SONG CRYSTALS")) {
                                int visibleTitlePixels=0;
                                for(int y=292;y<312;y++)
                                    for(int x=240;x<400;x++) {
                                        var pixel=image.GetPixel(x,y);
                                        if(pixel.r>.8f && pixel.g>.8f && pixel.b>.8f) visibleTitlePixels++;
                                    }
                                if(visibleTitlePixels<80)
                                    throw new InvalidOperationException("RPG tally title is not visibly rendered.");
                            }
                            File.WriteAllBytes(Path.Combine(Folder,story.Runtime.room+".png"),image.EncodeToPNG());
                            if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VIVID_RPG_INTERACT")))
                                File.WriteAllText(Path.Combine(Folder,story.Runtime.room+"-draws.json"),
                                    JsonUtility.ToJson(new DrawSnapshot {commands=story.Runtime.draws.Select(c=>
                                        c.owner+" | "+c.kind+" | "+c.texture+" | "+c.text+" | "+c.font+" | "+
                                        c.color+" | "+c.points[0]+" | phase "+c.phase).Concat(
                                        director.composition.Where(s=>s.text.gameObject.activeInHierarchy).Take(8).Select(s=>
                                            "SLOT "+s.text.text+" color "+s.text.color+" scale "+s.text.scale+" local "+
                                            s.text.transform.localScale+" canvas "+s.text.canvas+" font "+s.text.font+
                                            " verts "+s.text.canvasRenderer.GetMesh()?.vertexCount+" cull "+s.text.canvasRenderer.cull+
                                            " alpha "+s.text.canvasRenderer.GetInheritedAlpha()+" layer "+s.text.gameObject.layer+
                                            " pos "+s.text.rectTransform.anchoredPosition+" world "+s.text.transform.position+
                                            " bounds "+s.text.canvasRenderer.GetMesh()?.bounds+" atlas "+s.text.mainTexture.name+
                                            " sibling "+s.text.transform.GetSiblingIndex())).ToArray()},true));
                        }
                        finally {
                            RenderTexture.active=previous;RenderTexture.ReleaseTemporary(buffer);
                            UnityEngine.Object.Destroy(image);
                        }
                    }
                    current.renders++;
                    nextRender=seconds+2;
                }
                frame++;
                if(errors.Count>0) throw new InvalidOperationException(string.Join("\n",errors.Take(5)));
                if(!string.IsNullOrEmpty(current.destination) || seconds>=end ||
                    director.runtime.missing.Count>0) {
                    current.seconds=seconds;
                    current.frames=frame;current.dialogue=dialogue.Count;
                    current.missing=director.runtime.missing.OrderBy(s=>s).ToArray();
                    current.status=current.missing.Length>0?"missing":
                        storyPhase && !story.Runtime.room.StartsWith("rpg_",StringComparison.Ordinal) &&
                            string.IsNullOrEmpty(current.destination)?"incomplete":"pass";
                    Complete();
                    return;
                }
                // Let Unity process deferred texture destruction between render samples.
                if(++restoreAfter>=120) {
                    restoreAfter=0;
                    File.WriteAllText(Path.Combine(Folder,"current.json"),JsonUtility.ToJson(new Result {
                        id=current.id,kind=current.kind,frames=frame,seconds=frame/60d,
                        status="running",destination="timeline limit: "+end},true));
                    return;
                }
            }
        }
        catch(Exception exception) {
            if(current==null) {File.WriteAllText(Path.Combine(Folder,"fatal.txt"),exception.ToString());Finish();return;}
            current.status="fail";
            current.error=exception.ToString();
            current.seconds=frame/60d;current.frames=frame;
            current.missing=director.runtime?.missing.OrderBy(s=>s).ToArray();
            Complete();
        }
        finally {running=false;}
    }
    static void ValidateCommands(GmlRuntime runtime)
    {
        foreach(var command in runtime.draws.Concat(runtime.surfaceData.Values.SelectMany(s=>s.commands))) {
            if(command.points.Any(p=>float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsInfinity(p.x)||float.IsInfinity(p.y)))
                throw new InvalidDataException("Non-finite drawing coordinates: "+command.owner+"/"+command.texture);
            if(command.kind=="text" && command.text=="null")
                throw new InvalidDataException("Visible null text: "+command.owner);
        }
        foreach(var filter in runtime.layers.Values) {
            string effect=GmlRuntime.String(GmlRuntime.Member(filter,"effect"));
            if(effect=="" || !GmlRuntime.Truth(GmlRuntime.Member(filter,"visible"))) continue;
            var material=director.art.Shader(effect+"_shader");
            if(material==null || ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidDataException("Missing or broken room shader: "+effect);
        }
    }
    static void Complete()
    {
        report.results.Add(current);
        File.AppendAllText(Path.Combine(Folder,"progress.log"),
            DateTime.Now.ToString("s")+" "+current.kind+" "+current.id+" lang="+current.language+" "+
            current.status+" t="+current.seconds.ToString("F2")+" renders="+current.renders+"\n");
        current=null;index++;
        Save();
    }
    static void Save()
    {
        File.WriteAllText(Path.Combine(Folder,"report.json"),JsonUtility.ToJson(report,true));
        File.WriteAllText(Path.Combine(Folder,"progress.json"),JsonUtility.ToJson(new Result {
            id=current?.id??"",kind=storyPhase?"stories":"effects",frames=frame,seconds=frame/60d,
            status=index+"/"+(storyPhase?stories.Count:charts.Count)},true));
    }
    static void Finish()
    {
        SessionState.SetBool("ContentRuntimeAudit.Armed",false);
        Application.logMessageReceived-=Log;
        PlayerPrefs.SetInt("language",SessionState.GetInt("ContentRuntimeAudit.Language",0));
        PlayerPrefs.SetString("osu.skin",SessionState.GetString("ContentRuntimeAudit.Skin",""));
        if(SessionState.GetBool("ContentRuntimeAudit.HadTilt",false))
            PlayerPrefs.SetFloat("original.option.lane_mode",SessionState.GetFloat("ContentRuntimeAudit.Tilt",0));
        else PlayerPrefs.DeleteKey("original.option.lane_mode");
        Save();
        EditorApplication.Exit(report.results.Any(r=>r.status!="pass")?1:0);
    }
}
