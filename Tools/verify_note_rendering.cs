using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifyNoteRendering
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        var json = new JavaScriptSerializer { MaxJsonLength=int.MaxValue, RecursionLimit=4096 };
        var library = json.Deserialize<GmlLibrary>(File.ReadAllText(Path.Combine(args[0],
            "Assets/StreamingAssets/Effects/scripts.json")));
        var nodes = library.nodes.Select(n=>new GmlNode {op=n.op,text=n.text,number=n.number}).ToArray();
        for (int i=0;i<nodes.Length;i++) nodes[i].nodes=(library.nodes[i].children??new int[0]).Select(id=>nodes[id]).ToArray();
        foreach(var definition in library.objects)
            foreach(var entry in definition.events) entry.ast=nodes[entry.root];
        foreach(var entry in library.globals) entry.ast=nodes[entry.root];
        var origins = json.Deserialize<Dictionary<string, object>[]>(File.ReadAllText(Path.Combine(args[0],
            "Assets/Original/sprite-origins.json"))).ToDictionary(s=>(string)s["name"]);
        var runtime = new GmlRuntime(library);
        runtime.SpriteSize = name=>origins.TryGetValue(name,out var s) ?
            new Vector2(Convert.ToSingle(s["width"]),Convert.ToSingle(s["height"])) : new Vector2(320,180);
        runtime.SpriteOrigin = name=>origins.TryGetValue(name,out var s) ?
            new Vector2(Convert.ToSingle(s["x"]),Convert.ToSingle(s["y"])) : Vector2.zero;
        foreach(var mod in GmlRuntime.GlobalMods) runtime.cc["mod_"+mod]=0d;
        foreach(var mod in new[] {"notealp","bgalph","scrollspeed","velocity","scrollind0","scrollind1","scrollind2",
            "scrollind3","scrollind4","scrollind5","scrollind6"}) runtime.cc["mod_"+mod]=1d;
        runtime.cc["mod_drawuntil"]=double.PositiveInfinity;
        runtime.cc["song_speed"]=1d; runtime.cc["bps"]=2d; runtime.cc["currentms"]=0d;
        runtime.global["op_particles"]=0d; runtime.global["op_bgparticles"]=0d;
        runtime.global["op_timing_offset"]=runtime.global["op_visual_offset"]=runtime.global["op_note_alignment"]=0d;
        runtime.global["op_mod_judgement"]=0d;
        runtime.cc["bpmlist"]=new List<object> {new Dictionary<string,object> {
            {"start_time",0d},{"start_beat",0d},{"bpm",120d}
        }};
        var chart=new Chart {notes=new[] {
            new Note {index=0,lane=0,time=-.1,end=-.1,parts=1},
            new Note {index=1,lane=1,kind=2,time=.2,end=1.2,parts=3},
            new Note {index=2,lane=2,kind=1,time=.1,end=.1,parts=1}
        },total=5};
        var overlay=runtime.Create("o_noteoverlay",0,0,0);
        var holdOverlay=runtime.Create("o_holdnote_overlay",0,0,0);
        typeof(GmlRuntime).GetMethod("SetupCoreDrawing",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(runtime,new object[] {chart});
        Check(runtime.LaneWidth(chart.notes[0])==22,"Regular particle width reads the adapted lane layout.");
        Check(runtime.LaneWidth(chart.notes[2])==45,"LR particle width must ignore transparent sprite canvas padding.");
        var lanes=(List<object>)runtime.cc["lanes"];
        foreach(bool mirrored in new[] {false,true}) {
            for(int lane=0;lane<4;lane++)
                ((Dictionary<string,object>)lanes[lane])["position"]=126d+(mirrored?3-lane:lane)*34;
            Check(runtime.LaneWidth(chart.notes[0])==33 && runtime.LaneWidth(chart.notes[2])==67,
                "Particle width follows changed lane spacing and mirrored layouts.");
        }
        for(int lane=0;lane<4;lane++)
            ((Dictionary<string,object>)lanes[lane])["position"]=126d+lane*23;
        Check(GmlRuntime.Number(overlay["depth"])>GmlRuntime.Number(runtime.noteRenderer["depth"]),
            "Lower note overlay must draw before notes.");
        Check(GmlRuntime.Number(holdOverlay["depth"])>GmlRuntime.Number(runtime.heldRenderer["depth"]),
            "Hold overlay must draw before sustained holds.");
        runtime.Draw();
        var chips=runtime.draws.Where(draw=>draw.owner=="obj_note_rendering").ToArray();
        Check(chips.Any(draw=>draw.skinLane==0 && draw.points.Any(point=>point.y>144)),
            "Notes below the judgement line must remain drawn.");
        Check(chips.Any(draw=>draw.skinLane==1 && draw.skinPart=="Head"),"Hold head skin mapping.");
        Check(chips.Any(draw=>draw.skinLane==1 && draw.skinPart=="Body"),"Hold body skin mapping.");
        Check(chips.Any(draw=>draw.skinLane==1 && draw.skinPart=="Tail"),"Hold tail skin mapping.");
        Check(chips.Any(draw=>draw.skinLane==6 && draw.skinPart=="Note"),"Wide note skin mapping.");
        Check(chips.Where(draw=>draw.skinLane==0).All(draw=>Math.Abs(draw.points[1].x-draw.points[0].x)==22),
            "Skin substitution must keep 22-unit original chip geometry.");
        Check(chips.Where(draw=>draw.skinLane==1).All(draw=>draw.skinHoldIndex>=0),
            "Hold parts need a stable index for seam stitching.");
        var lateOverlay=runtime.Create("o_noteoverlay",0,0,0);
        overlay["depth"]=-999d;
        holdOverlay["depth"]=-999d;
        runtime.Draw();
        var covers=runtime.draws.Where(draw=>draw.owner=="o_noteoverlay"||
            draw.owner.StartsWith("o_holdnote_overlay",StringComparison.Ordinal)).ToArray();
        Check(covers.Length>0,"Bottom overlay draw commands must be exercised.");
        Check(covers.All(draw=>draw.depth>GmlRuntime.Number(runtime.heldRenderer["depth"])&&
            draw.depth>GmlRuntime.Number(runtime.noteRenderer["depth"])),
            "Late-created and reordered bottom overlays must remain behind all notes.");
        Check(runtime.draws.Any(draw=>draw.owner=="obj_note_rendering"&&draw.skinLane==0&&
            draw.points.Any(point=>point.y>144)),"Bottom depth enforcement must not clip notes.");
        runtime.ReplaceHitParticles=true;
        runtime.Hit(chart.notes[0],Judge.ACritical,HitVisual.Indicator|HitVisual.Squares|HitVisual.Diamonds,false);
        runtime.Draw();
        Check(!runtime.draws.Any(draw=>draw.owner=="lane-hit-particles"),"Skin effects must replace original hit particles.");
        var play = new PlaySession(chart);
        play.RebuildAutoplay(5);
        runtime.SyncPlay(play, false);
        Check(GmlRuntime.Number(((Dictionary<string, object>)lanes[1])["nextNote"]) == 1,
            "Forward seek consumes the hold visual cursor.");
        play.RebuildAutoplay(0);
        runtime.SyncPlay(play, false);
        runtime.Draw();
        Check(GmlRuntime.Number(((Dictionary<string, object>)lanes[1])["nextNote"]) == 0 &&
            runtime.draws.Any(draw=>draw.owner=="obj_note_rendering" && draw.skinLane==1 && draw.skinPart=="Head"),
            "Rewinding restores both the cursor and actual rendered hold notes.");
        runtime.global["op_fcacindicator"] = 1d;
        runtime.global["op_autoplay"] = 1d;
        runtime.cc["mod_uialpha"]=0d;
        runtime.Draw();
        Check(!runtime.draws.Any(draw=>draw.texture=="sp_fc_indicator"),
            "Story HUD hiding also hides completion indicators.");
        runtime.cc["mod_uialpha"]=.25d;
        runtime.Draw();
        Check(runtime.draws.Count(draw=>draw.texture=="sp_fc_indicator")==3 &&
            runtime.draws.Where(draw=>draw.texture=="sp_fc_indicator").All(draw=>Math.Abs(draw.color.a-.25f)<.001f),
            "Completion indicators follow the original fractional HUD alpha.");
        runtime.cc["mod_uialpha"]=1d;
        runtime.Draw();
        Check(runtime.draws.Count(draw=>draw.texture=="sp_fc_indicator")==3,
            "FC, AC and AutoPlay indicators render together.");
        play.counts[2] = 1;
        runtime.SyncPlay(play, false); runtime.Draw();
        Check(!runtime.draws.Any(draw=>draw.texture=="sp_fc_indicator" && draw.frame==1),
            "A Great removes the AC indicator.");
        play.counts[4] = 1;
        runtime.SyncPlay(play, false); runtime.Draw();
        Check(runtime.draws.Count(draw=>draw.texture=="sp_fc_indicator")==1 &&
            runtime.draws.Single(draw=>draw.texture=="sp_fc_indicator").frame==2,
            "A Miss leaves only the AutoPlay indicator.");
        runtime.global["op_autoplay"] = 0d;
        runtime.Draw();
        Check(!runtime.draws.Any(draw=>draw.texture=="sp_fc_indicator"),
            "Manual play after a Miss has no completion indicator.");
        VerifyStoryLayoutCache(runtime);
        VerifyCheckpoint(runtime,play);
        VerifyWheel();
        Console.WriteLine("PASS: "+checks+" note geometry, indicators, overlay and story-layout checks.");
    }
    static void VerifyStoryLayoutCache(GmlRuntime runtime)
    {
        var drawStory=typeof(GmlRuntime).GetMethod("DrawStory",BindingFlags.Instance|BindingFlags.NonPublic);
        int measures=0;
        runtime.MeasureText=(_,text)=>{measures++;return text.Length*5d;};
        runtime.MeasureTextHeight=(_,text)=>(text.Count(ch=>ch=='\n')+1)*10d;
        runtime.storyText="This original dialogue keeps its words and line breaks when its layout is cached.";
        var inside=typeof(GmlRuntime).GetField("insideDraw",BindingFlags.Instance|BindingFlags.NonPublic);
        Action draw=()=>{
            runtime.draws.Clear();
            inside.SetValue(runtime,true);
            try {drawStory.Invoke(runtime,null);}
            finally {inside.SetValue(runtime,false);}
        };
        draw();
        string expected=NarrativeTextLayout.Wrap(runtime.storyText,294,text=>text.Length*5d);
        Check(runtime.draws.Last().text==expected,"Cached dialogue uses the existing wrap algorithm.");
        int firstMeasures=measures;
        draw();
        Check(measures==firstMeasures && runtime.draws.Last().text==expected,
            "An unchanged dialogue reuses its measured layout.");
        runtime.storyText+=" New line.";
        draw();
        Check(measures>firstMeasures,"A changed dialogue invalidates the layout cache.");
        firstMeasures=measures;
        runtime.MeasureText=(_,text)=>{measures++;return text.Length*9d;};
        draw();
        Check(measures>firstMeasures && runtime.draws.Last().text==
            NarrativeTextLayout.Wrap(runtime.storyText,294,text=>text.Length*9d),
            "Changing font measurement recomputes the original wrapping.");
        runtime.MeasureTextHeight=(_,text)=>80d;
        draw();
        Check(Math.Abs(runtime.draws.First().points[2].y-runtime.draws.First().points[0].y-98)<.001,
            "Changing font height updates the dialogue panel.");
        firstMeasures=measures;
        runtime.TextLayoutRevision++;
        draw();
        Check(measures>firstMeasures,"A language revision invalidates the layout cache.");
        runtime.storyText="";
        draw();
        Check(runtime.draws.Count==0,"Cleared dialogue leaves no cached panel or text.");
    }
    static void VerifyCheckpoint(GmlRuntime runtime,PlaySession play)
    {
        var closure=new GmlEnvironment {self=runtime.noteRenderer};
        closure.locals["counter"]=17d;
        var function=new GmlFunction {closure=closure,bound=runtime.noteRenderer};
        function.statics["counter"]=19d;
        runtime.global["checkpoint_function"]=function;
        var queue=new Queue<object>();
        queue.Enqueue(closure);
        runtime.global["checkpoint_queue"]=queue;
        runtime.Draw();
        int drawCount=runtime.draws.Count,instanceCount=runtime.instances.Count,score=play.Score;
        var point=new GameplayCheckpoint(runtime,play,1,.75f);
        var random=(System.Random)typeof(GmlRuntime).GetField("random",BindingFlags.Instance|BindingFlags.NonPublic)
            .GetValue(runtime);
        int nextRandom=random.Next();
        runtime.cc["mod_notealp"]=.1d;
        runtime.noteRenderer.destroyed=true;
        runtime.instances.Add(new GmlObject {type="checkpoint_future"});
        runtime.draws.Clear();
        runtime.missing.Add("future");
        closure.locals["counter"]=-1d;
        function.statics["counter"]=-1d;
        queue.Dequeue();
        play.RebuildAutoplay(5);
        point.Restore();
        Check(runtime.Mod("notealp")==1 && !runtime.noteRenderer.destroyed &&
            runtime.instances.Count==instanceCount,"Checkpoint restores the original instance graph and mods.");
        Check(runtime.draws.Count==drawCount && !runtime.missing.Contains("future"),
            "Checkpoint restores rendered commands and removes future diagnostics.");
        Check(GmlRuntime.Number(closure.locals["counter"])==17 &&
            GmlRuntime.Number(function.statics["counter"])==19 &&
            ReferenceEquals(function.bound,runtime.noteRenderer),
            "Checkpoint preserves bound functions, closures and static variables.");
        Check(random.Next()==nextRandom,"Checkpoint restores the original particle random sequence.");
        Check(queue.Count==1 && ReferenceEquals(queue.Peek(),closure),
            "Checkpoint restores original data queues and their object references.");
        Check(play.Score==score && play.states[1]==0,"Checkpoint restores judgement and hold state.");
        point.Restore();
        Check(random.Next()==nextRandom,"The same checkpoint supports repeated short rewinds.");
        Console.WriteLine("Checkpoint objects: "+point.ObjectCount);
    }
    static void VerifyWheel()
    {
        var wheel=new AutoplayWheelSeek();
        wheel.Add(1,600,960,10);
        Check(wheel.Target==600.25,"One wheel notch moves a fixed quarter second on long songs.");
        Check(wheel.Preview(10)==600 && wheel.Preview(10.09)>600 &&
            wheel.Preview(10.09)<wheel.Target,"Wheel preview interpolates instead of snapping.");
        Check(!wheel.Ready(10.1) && wheel.Ready(10.13),"Wheel input waits for the short quiet interval.");
        double preview=wheel.Preview(10.1);
        wheel.Add(-2,601,960,10.1);
        Check(wheel.Target==599.75 && wheel.Preview(10.1)==preview,
            "Successive notches accumulate without a discontinuity.");
        Check(!wheel.Ready(10.2) && wheel.Ready(10.23),"Repeated wheel input is coalesced.");
        Check(wheel.Take()==599.75 && !wheel.Pending,"A settled gesture submits one target.");
        wheel.Reset();wheel.Add(-10,0,960,20);
        Check(wheel.Target==0,"Wheel seek clamps at the song start.");
        wheel.Reset();wheel.Add(10,959.9,960,20);
        Check(wheel.Target==960,"Wheel seek clamps at the song end.");
    }
}
