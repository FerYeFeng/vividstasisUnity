using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

[InitializeOnLoad]
public static class SupernovaStoryAudit
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly List<string> rows=new List<string>();
    static readonly List<string> failures=new List<string>();
    static EffectDirector director;
    static int wait, frame, mode;
    const string Folder="Verification/SupernovaStory";
    static SupernovaStoryAudit() {EditorApplication.update+=Update;}
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated background project.");
        SessionState.SetBool("SupernovaStoryAudit",true);
        SessionState.SetFloat("SupernovaStoryAudit.Mode",PlayerPrefs.GetFloat("original.option.lane_mode"));
        SessionState.SetString("SupernovaStoryAudit.Skin",PlayerPrefs.GetString("osu.skin",""));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying=true;
    }
    static void Call(string method) => typeof(EffectDirector).GetMethod(method,Private).Invoke(director,null);
    static void Begin()
    {
        PlayerPrefs.SetFloat("original.option.lane_mode",mode);
        PlayerPrefs.SetString("osu.skin","");
        var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Library/catalog.json")));
        var song=catalog.songs.Single(s=>s.id=="n7");
        var info=song.charts.Single(c=>c.difficulty=="FINALE");
        var chart=Chart.Load(Path.Combine(ContentFiles.Root,"Library",info.file),252);
        var clock=Stopwatch.StartNew();
        director.Begin(new PlaySession(chart),song.ForChart(info),info,5,false);
        director.runtime.PlaySound=null;director.runtime.SeekAudio=null;director.runtime.SpeedAudio=null;
        rows.Add("begin,"+mode+","+clock.Elapsed.TotalMilliseconds.ToString("F2",CultureInfo.InvariantCulture)+
            ",cgLoaded="+director.art.IsSpriteLoaded("sp_extnova_cg")+
            ",dialogueLoaded="+director.art.IsSpriteLoaded("sp_dialogue"));
    }
    static void Update()
    {
        if(!SessionState.GetBool("SupernovaStoryAudit",false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || ++wait<10) return;
        try {
            if(director==null) {
                Directory.CreateDirectory(Folder);
                var app=UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
                app.enabled=false;app.ui.songTransition.Cancel();
                app.ui.gameplay.SetActive(true);app.ui.gameplaySource.SetActive(true);app.ui.field.enabled=false;
                director=app.ui.director;director.enabled=false;
                Begin();
            }
            var clock=Stopwatch.StartNew();
            double time=frame/60d;
            director.Tick(time);Call("LateUpdate");
            double elapsed=clock.Elapsed.TotalMilliseconds;
            var cg=director.runtime.draws.Where(c=>c.target==null && c.owner=="o_extnova_cg" &&
                c.color.a>.001f && c.points.Max(p=>p.x)-c.points.Min(p=>p.x)>.01f).ToArray();
            bool foreground=cg.All(c=>(bool)typeof(EffectDirector).GetMethod("GameplayStory",Private)
                .Invoke(director,new object[] {c}));
            rows.Add(string.Join(",",mode,frame,time.ToString("F4",CultureInfo.InvariantCulture),
                elapsed.ToString("F2",CultureInfo.InvariantCulture),cg.Length,foreground,
                director.runtime.storyText.Length,director.art.IsSpriteLoaded("sp_extnova_cg"),
                director.art.IsSpriteLoaded("sp_dialogue")));
            if(!foreground) failures.Add("CG behind track: mode="+mode+" frame="+frame+" time="+time);
            if(new[] {0,1,30,31,32,33,34,36,60}.Contains(frame)) {
                var texture=(RenderTexture)director.display.texture;
                var previous=RenderTexture.active;RenderTexture.active=texture;
                var image=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
                try {
                    image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
                    File.WriteAllBytes(Path.Combine(Folder,"intro-"+mode+"-"+frame+".png"),image.EncodeToPNG());
                }
                finally {RenderTexture.active=previous;UnityEngine.Object.Destroy(image);}
            }
            if(++frame<=72) return;
            if(mode++==0) {frame=0;Begin();return;}
            File.WriteAllLines(Path.Combine(Folder,"frames.csv"),rows);
            File.WriteAllText(Path.Combine(Folder,"result.txt"),failures.Count==0 ?
                "PASS: original extended SUPERNOVA CG stays above track on every visible intro frame in orthogonal and perspective modes." :
                string.Join("\n",failures));
            Finish(failures.Count==0?0:1);
        }
        catch(Exception error) {
            Directory.CreateDirectory(Folder);
            File.WriteAllLines(Path.Combine(Folder,"frames.csv"),rows);
            File.WriteAllText(Path.Combine(Folder,"failure.txt"),error.ToString());
            UnityEngine.Debug.LogException(error);Finish(1);
        }
    }
    static void Finish(int code)
    {
        SessionState.SetBool("SupernovaStoryAudit",false);
        PlayerPrefs.SetFloat("original.option.lane_mode",SessionState.GetFloat("SupernovaStoryAudit.Mode",0));
        PlayerPrefs.SetString("osu.skin",SessionState.GetString("SupernovaStoryAudit.Skin",""));
        PlayerPrefs.Save();
        EditorApplication.Exit(code);
    }
}
