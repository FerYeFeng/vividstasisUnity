using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

[InitializeOnLoad]
public static class NarrativeLaunchAudit
{
    [Serializable] sealed class Result { public string chart, audio, status, error; }
    [Serializable] sealed class Report { public List<Result> results=new List<Result>(); }
    static readonly Report report=new Report();
    static readonly List<string> errors=new List<string>();
    static readonly string folder=Path.GetFullPath("Verification/NarrativeLaunch");
    static readonly MethodInfo launch=typeof(RhythmApp).GetMethod("StartNarrativeSong",
        BindingFlags.Instance|BindingFlags.NonPublic);
    static RhythmApp app;
    static int index;
    static double deadline;
    static Result current;
    static NarrativeLaunchAudit() { EditorApplication.update+=Update; }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated background project.");
        Directory.CreateDirectory(folder);
        SessionState.SetBool("NarrativeLaunchAudit.Armed",true);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying=true;
    }
    static void Log(string text,string stack,LogType type)
    {
        if(type==LogType.Error || type==LogType.Exception) errors.Add(text+"\n"+stack);
    }
    static void Update()
    {
        if(!Application.isBatchMode || !SessionState.GetBool("NarrativeLaunchAudit.Armed",false) ||
            !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try {
            if(app==null) {
                app=UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
                if(app==null || app.ui==null) return;
                app.enabled=false;
                FmodAudio.Core.Master.setMute(true);
                Application.logMessageReceived+=Log;
            }
            if(current==null) {
                if(index>=3) { Finish();return; }
                errors.Clear();
                app.ui.songTransition.Cancel();app.ui.roomTransition.Cancel();
                app.ui.field.session=null;
                app.ui.narrative.Initialize();
                app.ui.narrative.Session.Open("scene_story","ss_c1_e1_1");
                var runtime=app.ui.narrative.Session.Runtime;
                if(index!=1) {
                    string difficulty=index==0?"OPENING_STORY":"FINALE_STORY";
                    current=new Result {chart="Charts/convergence/"+difficulty+".vsb",status="running"};
                    launch.Invoke(app,new object[] {126,index==0?0:2,new Dictionary<string,object> {
                        {"force_chart",difficulty},{"gameplay_room","scene_gameplay_convergence"},
                        {"skip_intro",index==2},
                        {"clear_room","scene_convergence_postclear"},{"actually_skip_results",true}
                    }});
                }
                else {
                    runtime.Invoke("create_shatter_list",runtime.global);
                    var songs=(List<object>)runtime.global["shatter_list"];
                    int shatter=songs.FindIndex(song=>GmlRuntime.String(GmlRuntime.Member(song,"chart_id"))=="dual");
                    if(shatter<0) throw new InvalidDataException("Original Dual SHATTER entry is missing.");
                    current=new Result {chart="Charts/dual/SHATTER.vsb",status="running"};
                    runtime.Invoke("start_song_shatter",runtime.global,(double)shatter);
                    app.ui.narrative.Session.Step(1d/60);
                }
                deadline=EditorApplication.timeSinceStartup+30;
                return;
            }
            if(errors.Count>0) throw new InvalidOperationException(string.Join("\n",errors));
            if(app.ui.field.session!=null && app.ui.gameplay.activeInHierarchy) {
                var info=(ChartInfo)typeof(RhythmApp).GetField("difficulty",
                    BindingFlags.Instance|BindingFlags.NonPublic).GetValue(app);
                var song=(Song)typeof(RhythmApp).GetField("playing",
                    BindingFlags.Instance|BindingFlags.NonPublic).GetValue(app);
                if(info.file!=current.chart) throw new InvalidDataException("Started the wrong original chart: "+info.file);
                current.audio=song.audio;
                if(!File.Exists(Path.Combine(Application.streamingAssetsPath,"Library",song.audio)))
                    throw new FileNotFoundException("Started with missing original audio",song.audio);
                if(app.ui.director.runtime.missing.Count>0)
                    throw new InvalidOperationException(string.Join(", ",app.ui.director.runtime.missing)+
                        "\nEmpty texture owners: "+string.Join(", ",app.ui.director.runtime.draws
                            .Where(draw=>string.IsNullOrEmpty(draw.texture) &&
                                (draw.kind=="sprite" || draw.kind=="surface")).Select(draw=>draw.owner)));
                if(index!=1 && app.ui.director.runtime.room!="scene_gameplay_convergence")
                    throw new InvalidOperationException("Ignored the original gameplay room override.");
                if(index==2 && app.ui.songTransition.IsRunning)
                    throw new InvalidOperationException("Ignored the original skip_intro flag.");
                if(index==1 && !GmlRuntime.Truth(GmlRuntime.Member(app.ui.director.runtime.global,"song_shatter")))
                    throw new InvalidOperationException("SHATTER gameplay lost its original mode.");
                Complete("pass");
            }
            else if(EditorApplication.timeSinceStartup>deadline)
                throw new TimeoutException("Original narrative chart did not enter gameplay.");
        }
        catch(Exception error) {
            if(current==null) {
                File.WriteAllText(Path.Combine(folder,"fatal.txt"),error.ToString());
                Finish();return;
            }
            current.error=error.ToString();Complete("fail");
        }
    }
    static void Complete(string status)
    {
        current.status=status;report.results.Add(current);
        File.WriteAllText(Path.Combine(folder,"report.json"),JsonUtility.ToJson(report,true));
        foreach(var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,
            FindObjectsSortMode.None)) FmodAudio.StopAll(source);
        app.StopAllCoroutines();app.ui.songTransition.Cancel();
        current=null;index++;
    }
    static void Finish()
    {
        SessionState.SetBool("NarrativeLaunchAudit.Armed",false);
        Application.logMessageReceived-=Log;
        EditorApplication.Exit(report.results.Count!=3 || report.results.Exists(item=>item.status!="pass")?1:0);
    }
}
