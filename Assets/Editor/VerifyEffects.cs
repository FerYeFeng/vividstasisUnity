using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VividUnity;

public static class VerifyEffects
{
    [Serializable] sealed class Report
    {
        public int charts, mods, objects, commands;
        public int maxBackground, maxForeground, maxComposition, maxPost, maxSurface;
        public string densest, densityOwners;
        public string[] missing, failures;
    }
    static bool sample;
    public static void RunPygmalion()
    {
        string library = Path.Combine(Application.streamingAssetsPath, "Library");
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(library, "catalog.json")));
        var song = catalog.songs.Single(s => s.id == "pygmalion");
        var scripts = GmlRuntime.LoadLibrary();
        var tweenTest = new GmlRuntime(scripts);
        tweenTest.Start(new Chart {
            notes = Array.Empty<Note>(),
            bpms = new[] { new BpmPoint { time = 0, beat = 0, bpm = 120 } },
            effects = new EffectProgram { proxies = 0, perFrame = Array.Empty<FrameMod>(), mods = new[] {
                new ChartMod { beat = 0, duration = 2, from = 1, to = 3, id = 25, proxy = -1, ease = 1 },
                new ChartMod { beat = 1, duration = 1, from = GmlRuntime.OriginalFrom, to = 4, id = 25, proxy = -1, ease = 1 }
            } }
        }, song, song.charts[0], 3);
        tweenTest.Step(0, 0);
        tweenTest.Step(.5, .5);
        if (Math.Abs(tweenTest.Mod("velocity") - 2) > .000001)
            throw new Exception("ORIGINAL_FROM must sample the preceding tween at its start");
        tweenTest.Step(.75, .25);
        if (Math.Abs(tweenTest.Mod("velocity") - 3) > .000001)
            throw new Exception("ORIGINAL_FROM must retain its sampled value during interpolation");
        var origins = JsonUtility.FromJson<OriginList>(File.ReadAllText(
            Path.Combine(Application.streamingAssetsPath, "Effects/origins.json"))).sprites.ToDictionary(o => o.name);
        foreach (var info in song.charts)
        {
            var chart = Chart.Load(Path.Combine(library, info.file), 280);
            var session = new PlaySession(chart);
            var runtime = new GmlRuntime(scripts) {
                SpriteSize = name => origins.TryGetValue(name, out var s) ? new Vector2(s.width, s.height) : Vector2.zero,
                SpriteOrigin = name => origins.TryGetValue(name, out var s) ? new Vector2(s.x, s.y) : Vector2.zero };
            runtime.Start(chart, song.ForChart(info), info, 3);
            for (int frame = -120; frame <= (chart.end + 2) * 60; frame++)
            {
                double t = frame / 60.0;
                session.Update(t, 0, 0, true);
                runtime.Step(t, 1.0 / 60);
                runtime.SyncPlay(session, false);
                if (frame % 30 == 0) runtime.Draw();
            }
            if (!session.Complete || session.Score != 1010000 || runtime.missing.Count != 0)
                throw new Exception(info.file + ": incomplete scoring or unsupported effects: " +
                    string.Join(", ", runtime.missing));
            runtime.cc["mod_velocity"] = 1d;
            runtime.cc["mod_scrollspeed"] = 3d;
            for (int lane = 0; lane < 7; lane++)
            {
                foreach (double direction in new[] { -1d, 0d, 1d })
                {
                    runtime.cc["mod_scrollind" + lane] = direction;
                    bool down = GmlRuntime.Truth(runtime.Invoke("NoteModsIsLaneDownscroll", runtime.cc, (double)lane));
                    if (down != (direction >= 0))
                        throw new Exception("Incorrect culling direction in lane " + lane);
                }
            }
        }
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/pygmalion.txt",
            "PASS: four difficulties, full autoplay scoring, effects, seven lanes in both scrolling directions.");
        Debug.Log("VIVID_PYGMALION_PASS");
    }
    public static void RunSample() { sample = true; Run(); }
    public static void Run()
    {
        string library = Path.Combine(Application.streamingAssetsPath, "Library");
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(library, "catalog.json")));
        var scripts = GmlRuntime.LoadLibrary();
        var missing = new HashSet<string>();
        var failures = new List<string>();
        var report = new Report { objects = scripts.objects.Length };
        var seen = new HashSet<string>();
        var originJson = JsonUtility.FromJson<OriginList>(File.ReadAllText(
            Path.Combine(Application.streamingAssetsPath, "Effects/origins.json")));
        var origins = originJson.sprites.ToDictionary(o => o.name);
        foreach (var song in catalog.songs)
            foreach (var info in song.charts)
            {
                var effective = song.ForChart(info);
                double.TryParse(effective.bpm, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double bpm);
                var chart = Chart.Load(Path.Combine(library, info.file), bpm * 2);
                if (chart.effects == null) continue;
                if (sample && !seen.Add(chart.effects.controller)) continue;
                GmlRuntime runtime = null;
                try
                {
                    runtime = new GmlRuntime(scripts) {
                        SpriteSize = name => origins.TryGetValue(name,out var s) ? new Vector2(s.width,s.height) : Vector2.zero,
                        SpriteOrigin = name => origins.TryGetValue(name,out var s) ? new Vector2(s.x,s.y) : Vector2.zero };
                    runtime.Start(chart, effective, info, 3);
                    var session = new PlaySession(chart);
                    double end = Math.Max(chart.end, song.duration);
                    int step = 0;
                    for (double t = -2; t <= end + 1; t += .5)
                    {
                        runtime.Step(t, .5);
                        session.Update(t,0,0,true); runtime.SyncPlay(session,false);
                        if (step++ % (sample ? 4 : 16) != 0 && t < end) continue;
                        runtime.Draw();
                        report.commands += runtime.draws.Count;
                        report.maxBackground = Math.Max(report.maxBackground, runtime.draws.Count(c => c.phase == 0 && c.depth >= 300));
                        int density=runtime.draws.Count(c => c.phase==0 && c.depth<300);
                        if(density>report.maxForeground) {
                            report.maxForeground=density; report.densest=song.id+"/"+info.difficulty+" @"+t;
                            report.densityOwners=string.Join(", ", runtime.draws.Where(c=>c.phase==0 && c.depth<300)
                                .GroupBy(c=>c.owner).OrderByDescending(g=>g.Count()).Take(8).Select(g=>g.Key+":"+g.Count()));
                        }
                        report.maxComposition = Math.Max(report.maxComposition, runtime.draws.Count(c => c.phase == 64));
                        report.maxPost = Math.Max(report.maxPost, runtime.draws.Count(c => c.phase == 74));
                        report.maxSurface = Math.Max(report.maxSurface, runtime.surfaceData.Values.Select(s => s.commands.Count).DefaultIfEmpty(0).Max());
                    }
                    report.charts++;
                    report.mods += chart.effects.mods.Length;
                }
                catch (Exception error) { failures.Add(song.id + "/" + info.difficulty + ": " + error); }
                finally { if(runtime!=null) missing.UnionWith(runtime.missing.Select(s => chart.effects.controller + ":" + s)); }
            }
        report.missing = missing.OrderBy(s => s).ToArray(); report.failures = failures.ToArray();
        Directory.CreateDirectory("Verification");
        File.WriteAllText(sample ? "Verification/effects-sample.json" : "Verification/effects.json", JsonUtility.ToJson(report, true));
        Debug.Log("VIVID_EFFECT_AUDIT " + report.charts + " charts, " + report.mods + " mods, " +
            report.missing.Length + " missing, " + failures.Count + " failures");
    }
    [Serializable] sealed class OriginList { public Origin[] sprites; }
    [Serializable] sealed class Origin { public string name; public int x, y, width, height; }
}
