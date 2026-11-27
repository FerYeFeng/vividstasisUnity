using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using VividUnity;

public static class VerifyResults
{
    static int assertions;
    static void Assert(bool condition, string name) {
        if (!condition) throw new Exception(name);
        assertions++;
    }
    public static void Main(string[] args)
    {
        int[] thresholds = {1010000,1009000,1008000,1004000,1000000,990000,980000,950000,900000,850000,800000,600000};
        for (int i=0;i<thresholds.Length;i++) {
            Assert(ResultsState.Grade(thresholds[i])==i,"grade boundary");
            Assert(ResultsState.Grade(thresholds[i]-1)==i+1,"grade below boundary");
        }
        Assert(ResultsState.Grade(0)==12,"zero-score E in modern results");
        Assert(ResultsState.ScoreAt(1000000,0,3)==500000,"lead-in starts at half");
        Assert(ResultsState.ScoreAt(1000000,3,3)==1000000,"lead-in ends at score");
        Assert(ResultsState.ScoreAt(1000000,1.5,3)==984375,"original quint easing");
        Assert(ResultsState.ScoreText(0)=="000000","zero score keeps six digits");
        Assert(ResultsState.ScoreText(999.5)=="001000","score rounds halfway away from zero");
        Assert(ResultsState.ScoreText(1010000)=="1010000","maximum score keeps seven digits");
        Assert(ResultsState.GroupedScore(999.5)=="1,000","original multiplayer rounding before grouping");
        Assert(ResultsState.GroupedScore(1000000.25)=="1,000,000","multiplayer score omits fractional digits");
        Assert(ResultsState.GroupedScore(0)=="0","multiplayer zero score remains visible");
        Assert(ResultsState.ScoreBetween(900000,800000,0,1)==900000,"course page starts at current score");
        Assert(ResultsState.ScoreBetween(900000,800000,1,1)==800000,"course page reaches new score");
        var course = new CourseRun(new CourseDefinition { id="test",songs=new[] {new CourseTrack(),new CourseTrack()} });
        var courseChart = new Chart {total=1,notes=new[] {new Note {time=1,lane=0,index=0}}};
        var coursePlay = new PlaySession(courseChart);
        coursePlay.Update(1,1,1,false);
        var first = CourseResult.Capture(coursePlay,"one","FINALE",100);
        first.resultRating=14000; first.resultExRating=15000;
        course.Finish(first); course.Advance();
        var second = CourseResult.Capture(coursePlay,"two","FINALE",100);
        second.resultRating=16000; second.resultExRating=17000;
        course.Finish(second);
        Assert(course.Overall().resultRating==30000 && course.Overall().resultExRating==32000,
            "overall result sums track ratings from original course rules");
        double[] errors={-.13,-.09,-.05,.02,.05,.09,.13};
        for (int i=0;i<errors.Length;i++) {
            var chart = new Chart { total=1,notes=new[] {new Note {time=1,lane=0,index=0}} };
            var play = new PlaySession(chart);
            play.Update(1+errors[i],1,1,false);
            Assert(play.detailedCounts[i]==1 && play.detailedCounts.Sum()==1,"detailed early/late category "+i);
            var row = CourseResult.Capture(play,"test","FINALE",100);
            Assert(row.detailedCounts[i]==1 && !ReferenceEquals(row.detailedCounts,play.detailedCounts),"result snapshot "+i);
        }
        var reward=ResultsState.Reward(1010000,14.7,203.16,new[]{100,0,0,0,0},0,false,0,0);
        var auto=ResultsState.Reward(1010000,14.7,203.16,new[]{100,0,0,0,0},0,true,0,0);
        Assert(Math.Abs(auto.points-reward.points/2d)<=.5,"autoplay points halved");
        Assert(Math.Abs(auto.battery-reward.battery/2d)<=.5,"autoplay battery halved");
        var capped=ResultsState.Reward(1010000,14.7,203.16,new[]{100,0,0,0,0},0,false,0,3,10.75,5.75);
        Assert(capped.points==11 && capped.battery==6,"original accessibility caps apply before rounding");
        var regular=ResultsState.Reward(1010000,14.7,203.16,new[]{100,0,0,0,0},0,false,0,0,10.75,5.75);
        Assert(regular.points==reward.points && regular.battery==reward.battery,"normal rewards do not apply accessibility per-play caps");
        CheckLorelei(args[0],args[1]);
        Console.WriteLine("PASS: "+assertions+" assertions for result grades, animation, split judgements, rewards, and original LORELEI UI events.");
    }
    static void CheckLorelei(string project,string originals)
    {
        string source=File.ReadAllText(Path.Combine(originals,"gml_Object_obj_distortedfate_gimmick_Create_0.gml"));
        var extras=Regex.Matches(source,@"addExtraMod\(""([^""]+)""").Cast<Match>().Select(m=>m.Groups[1].Value).ToArray();
        Assert(Array.IndexOf(extras,"uialpha")>=0,"original gimmick registers uialpha");
        int extraId=129+Array.IndexOf(extras,"uialpha");
        int globalId=Array.IndexOf(GmlRuntime.GlobalMods,"uialpha");
        foreach (string file in Directory.GetFiles(Path.Combine(project,"Assets/StreamingAssets/Library/Charts/collab_7boss"),"*.vsb")) {
            var chart=Chart.Load(file,215);
            var mods=chart.effects.mods.Where(m=>m.id==extraId || m.id==globalId).ToArray();
            Assert(mods.Length>0,Path.GetFileName(file)+" contains UI events");
            var runtime=new GmlRuntime(new GmlLibrary {objects=new GmlDefinition[0],globals=new GmlEvent[0]});
            foreach (var extra in extras) runtime.Invoke("addExtraMod",runtime.cc,extra);
            Assert(runtime.extraNames[extraId]=="uialpha","source-order UI registration");
            runtime.cc["mod_uialpha"]=1d;
            runtime.cc["bpmlist"]=chart.bpms.Select(b=>(object)new Dictionary<string,object>{
                {"start_time",b.time},{"start_beat",b.beat},{"bpm",b.bpm}}).ToList();
            var program=new EffectProgram {mods=mods,perFrame=new FrameMod[0]};
            typeof(GmlRuntime).GetField("program",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(runtime,program);
            bool hidden=false,restored=false,fading=false;
            double previous=0;
            foreach (var mod in mods) {
                double start=runtime.TimeAt(mod.beat);
                double end=start+mod.duration*60/runtime.BpmAt(mod.beat);
                foreach (double moment in new[]{start,(start+end)/2,end+.000001}) {
                    runtime.Step(moment,Math.Max(0,moment-previous)); previous=moment;
                    double value=runtime.Mod("uialpha",1);
                    hidden |= value<=.0001; restored |= hidden && value>=.9999;
                    fading |= value>.0001 && value<.9999;
                }
            }
            Assert(hidden,Path.GetFileName(file)+" hides the UI");
            Assert(restored,Path.GetFileName(file)+" restores the UI");
            Assert(fading,Path.GetFileName(file)+" interpolates UI alpha");
            Assert(runtime.missing.Count==0,Path.GetFileName(file)+" resolves original UI events");
            Console.WriteLine(Path.GetFileName(file)+": "+mods.Length+" original UI events; hidden/restored; continuous fade="+fading);
        }
    }
}
