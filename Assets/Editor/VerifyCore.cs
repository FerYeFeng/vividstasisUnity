using System;
using System.IO;
using System.Linq;
using UnityEngine;
using VividUnity;

public static class VerifyCore
{
    static void Assert(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    public static void Run()
    {
        string library = Path.Combine(Application.streamingAssetsPath, "Library");
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(library, "catalog.json")));
        int count = 0, total = 0, max = 0;
        foreach (var song in catalog.songs)
        {
            Assert(File.Exists(Path.Combine(library, song.audio)), song.id + " missing music");
            Assert(File.Exists(Path.Combine(library, song.preview)), song.id + " missing preview");
            double.TryParse(song.bpm, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double bpm);
            foreach (var info in song.charts)
            {
                var chart = Chart.Load(Path.Combine(library, info.file), bpm * 2);
                Assert(chart.total > 0, song.id + " empty chart");
                if (song.id == "aleph" && info.difficulty == "OPENING")
                    Assert(chart.total == 640, "Aleph opening agrees with original chart statistics");
                var play = new PlaySession(chart);
                for (double t = -.5; t <= chart.end + .5; t += 1.0 / 120)
                    play.Update(t, 0, 0, true);
                Assert(play.Complete, info.file + " unresolved autoplay " + play.resolved + "/" + chart.total);
                Assert(play.Score == 1010000, info.file + " autoplay score " + play.Score);
                Assert(play.counts[4] == 0, info.file + " autoplay misses");
                count++; total += chart.total; max = Math.Max(max, chart.total);
            }
        }
        Assert(PlaySession.Timing(.035) == Judge.ACritical, "35 ms window");
        Assert(PlaySession.Timing(.071) == Judge.Great, "71 ms window");
        Assert(PlaySession.Timing(-.160) == Judge.Failed, "Early fail");
        Assert(PlaySession.Timing(.160) == Judge.Good, "Late good");
        var simple = new Chart
        {
            notes = new[]
            {
                new Note { kind=0, lane=0, time=1, end=1, index=0 },
                new Note { kind=1, lane=2, time=2, end=2, index=1 },
                new Note { kind=2, lane=1, time=3, end=4, index=2, tick=.5, parts=1 },
                new Note { kind=6, lane=3, time=5, end=5, index=3 }
            }, total = 6, end = 5
        };
        var manual = new PlaySession(simple);
        manual.Update(1, 1, 1, false);
        manual.Update(2, 8, 8, false);
        manual.Update(3, 2, 2, false);
        manual.Update(3.5, 2, 0, false);
        manual.Update(4, 2, 0, false);
        manual.Update(5.04, 0, 0, false);
        Assert(manual.Complete && manual.Score == 1010000, "Manual chip/bumper/hold/mine");
        var misses = new PlaySession(simple);
        for (double t = 0; t < 6; t += .01) misses.Update(t, 0, 0, false);
        Assert(misses.Complete && misses.counts[4] == 5, "Missed hold resolves head, tick and tail");
        var mine = new PlaySession(simple);
        mine.Update(5, 8, 0, false);
        Assert(mine.counts[4] >= 1, "Mine penalizes held key");
        var close = new Chart
        {
            notes = new[]
            {
                new Note { kind=0, lane=0, time=1, end=1, index=0 },
                new Note { kind=0, lane=0, time=1.21, end=1.21, index=1 }
            }, total=2, end=1.21
        };
        var lateFrame = new PlaySession(close);
        lateFrame.Update(1.21, 1, 1, false);
        Assert(lateFrame.counts[0] == 1 && lateFrame.counts[4] == 1,
            "Expired note does not eat a current input");
        var shared = new Chart
        {
            notes = new[]
            {
                new Note { kind=0, lane=0, time=1, end=1, index=0 },
                new Note { kind=1, lane=0, time=1, end=1, index=1 }
            }, total=2, end=1
        };
        var bumperPriority = new PlaySession(shared);
        bumperPriority.Update(1, 1, 1, false);
        Assert(bumperPriority.states[0] == 0 && bumperPriority.states[1] == 2,
            "Bumper wins a shared-key tie");
        var release = new PlaySession(simple);
        release.Update(3, 2, 2, false);
        release.Update(3.1, 0, 0, false);
        Assert(release.counts[3] == 1, "Early hold release awards GOOD tail");
        var deadline = new PlaySession(close);
        deadline.Update(1.2,1,1,false);
        Assert(deadline.states[0] == 2 && deadline.counts[4] == 1,
            "At +200ms expiration precedes the input pass");
        var tie = new Chart {
            notes = new[] {
                new Note { kind=0,lane=0,time=1,end=1,index=0 },
                new Note { kind=0,lane=1,time=1,end=1,index=1 },
                new Note { kind=1,lane=0,time=1,end=1,index=2 } }, total=3,end=1 };
        var snapshot = new PlaySession(tie);
        snapshot.Update(1,3,3,false);
        Assert(snapshot.resolved==1 && snapshot.states[0]==0 && snapshot.states[1]==0 && snapshot.states[2]==2,
            "Both adjacent chips remain blocked for the entire shared-key frame");
        snapshot.Update(1.01,3,3,false);
        Assert(snapshot.resolved==3, "Frozen blocking is recomputed on the following frame");
        var mineOnly = new Chart {
            notes=new[] { new Note {kind=6,lane=0,time=1,end=1,index=0} },total=1,end=1 };
        var mineBoundary = new PlaySession(mineOnly);
        mineBoundary.Update(.965,1,0,false);
        Assert(mineBoundary.counts[4]==1, "Mine tests held input at the -35ms boundary");
        var mineSafe = new PlaySession(mineOnly);
        mineSafe.Update(1.035,0,0,false);
        Assert(mineSafe.counts[0]==1, "Mine resolves at the +35ms boundary");
        Assert(Math.Abs(manual.Accuracy-100)<1e-8 && Math.Abs(manual.XAccuracy-100)<1e-8,
            "Accuracy and X accuracy use their original distinct weights");
        string summary = "Verified " + catalog.songs.Length + " songs, " + count +
            " charts, " + total + " scoring events; largest chart " + max +
            ". All autoplay scores 1010000. Manual input and misses verified.";
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/core.txt", summary);
        Debug.Log("VIVID_CORE_PASS " + summary);
    }
}
