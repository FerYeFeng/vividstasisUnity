using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using VividUnity;

// Advances only movie completion in deterministic script tests. Actual decoder
// and frame rendering are verified separately; this never runs in a player build.
public sealed class ContentVideoFixture
{
    readonly GmlRuntime runtime;
    readonly Dictionary<string,double> durations=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    double start, duration, pausedAt;
    int status;
    bool loop;
    public static void Bind(GmlRuntime runtime,string project)
    {
        var fixture=new ContentVideoFixture(runtime,project);
        runtime.global["__content_video_fixture"]=fixture;
    }
    ContentVideoFixture(GmlRuntime runtime,string project)
    {
        this.runtime=runtime;
        foreach(string line in File.ReadAllLines(Path.Combine(project,"Verification/movie-durations.tsv"))) {
            var parts=line.Split('\t'); durations[parts[0]]=double.Parse(parts[1],CultureInfo.InvariantCulture);
        }
        runtime.BindHostValue("working_directory",Path.Combine(project,"Assets/StreamingAssets"));
        runtime.BindNative("video_open",args=> {
            string file=Path.GetFileName(GmlRuntime.String(args[0]).Replace('\\','/'));
            duration=durations[file]; start=runtime.TimeSeconds; status=2; return 0d;
        });
        runtime.BindNative("video_close",args=> {status=0;return null;});
        runtime.BindNative("video_enable_loop",args=> {loop=GmlRuntime.Truth(args[0]);return null;});
        runtime.BindNative("video_set_volume",args=>null);
        runtime.BindNative("video_get_status",args=>(double)status);
        runtime.BindNative("video_get_position",args=>(runtime.TimeSeconds-start)*1000);
        runtime.BindNative("video_get_duration",args=>duration*1000);
        runtime.BindNative("video_pause",args=> {pausedAt=runtime.TimeSeconds;status=3;return null;});
        runtime.BindNative("video_resume",args=> {start+=runtime.TimeSeconds-pausedAt;status=2;return null;});
        runtime.BindNative("video_draw",args=>new List<object>{-1d,"",0d});
    }
    public static void Step(GmlRuntime runtime)
    {
        if(!(GmlRuntime.Member(runtime.global,"__content_video_fixture") is ContentVideoFixture fixture)) return;
        if(fixture.status==2 && !fixture.loop && runtime.TimeSeconds-fixture.start>=fixture.duration) {
            fixture.status=0; runtime.DispatchAsync("video_end");
        }
    }
}
