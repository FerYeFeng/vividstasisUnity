using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifySupernova
{
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 4096 };
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    static object Call(GmlRuntime runtime, string method, params object[] args) =>
        typeof(GmlRuntime).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(runtime, args);
    static IEnumerable<Dictionary<string, object>> Rows(Dictionary<string, object> source, string key) =>
        source.TryGetValue(key, out var value) && value is IEnumerable sequence ?
            sequence.Cast<Dictionary<string, object>>() : Enumerable.Empty<Dictionary<string, object>>();
    public static void Main(string[] args)
    {
        string project = args[0];
        var library = Json.Deserialize<GmlLibrary>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Effects/scripts.json")));
        var nodes = library.nodes.Select(n => new GmlNode { op=n.op, text=n.text, number=n.number }).ToArray();
        for (int i=0; i<nodes.Length; i++)
            nodes[i].nodes = (library.nodes[i].children ?? new int[0]).Select(id => nodes[id]).ToArray();
        foreach (var entry in library.objects.SelectMany(o => o.events).Concat(library.globals))
            entry.ast = nodes[entry.root];
        var rooms = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Effects/rooms.json")));
        var room = Rows(rooms, "rooms").Single(r => (string)r["name"] == "scene_gameplay_extendnova");
        var layers = Rows(room, "layers").ToArray();
        foreach (string name in new[] { "chorusbg", "enddropbg" }) {
            var layer = layers.Single(l => (string)l["name"] == name);
            Check((string)layer["effect"] == "_filter_heathaze", name + ": missing original heat haze.");
            Check(Rows(layer, "parameters").Count(p => (string)p["name"]=="g_Distort1Scale")==2,
                name + ": preserve both components of original distortion scale.");
        }
        var sprites = Json.Deserialize<Dictionary<string, object>[]>(File.ReadAllText(Path.Combine(project,
            "Assets/Original/sprite-origins.json"))).ToDictionary(s => (string)s["name"]);
        var textures = new HashSet<string>(Regex.Matches(File.ReadAllText(Path.Combine(project,
            "Assets/Original/OriginalArt.asset")), @"(?m)^  - name: ([^\r\n]+)")
            .Cast<Match>().Select(m => m.Groups[1].Value));
        var storyArt = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Story/Art/sprites.json")));
        textures.UnionWith(Rows(storyArt, "sprites").Select(s => (string)s["name"]));
        foreach (string difficulty in new[] { "OPENING", "MIDDLE", "FINALE", "ENCORE" })
        {
            string chartPath = Path.Combine(project, "Assets/StreamingAssets/Library/Charts/n7", difficulty + ".vsb");
            Check(File.ReadAllBytes(chartPath).SequenceEqual(File.ReadAllBytes(
                Path.Combine("E:/SteamLibrary/steamapps/common/vividstasis/Charts/n7", difficulty + ".vsb"))),
                difficulty + ": chart must match the original.");
            var chart = Chart.Load(chartPath, 252);
            var runtime = new GmlRuntime(library) { room="scene_gameplay_extendnova" };
            runtime.SpriteSize = name => sprites.TryGetValue(name, out var sprite) ?
                new Vector2(Convert.ToSingle(sprite["width"]), Convert.ToSingle(sprite["height"])) : new Vector2(320,180);
            runtime.SpriteOrigin = name => sprites.TryGetValue(name, out var sprite) ?
                new Vector2(Convert.ToSingle(sprite["x"]), Convert.ToSingle(sprite["y"])) : Vector2.zero;
            runtime.SpritePlayback = _ => 0;
            runtime.MeasureText = (_, text) => text.Length * 4d;
            runtime.global["gamefps"] = 60d;
            runtime.global["df_load"] = difficulty;
            runtime.global["op_bgparticles"] = 1d;
            runtime.global["op_particles"] = 0d;
            runtime.global["op_text_judgements"] = true;
            runtime.global["op_mod_judgement"] = 2d;
            runtime.global["loadjacket"] = "selected_jacket";
            runtime.cc["song_speed"] = 1d;
            runtime.cc["mod_scrollspeed"] = 2d;
            runtime.cc["bpmlist"] = chart.bpms.Select(b => (object)new Dictionary<string, object> {
                {"start_time",b.time}, {"start_beat",b.beat}, {"bpm",b.bpm}
            }).ToList();
            foreach (string name in GmlRuntime.GlobalMods) runtime.cc["mod_" + name] = 0d;
            foreach (string name in new[] { "scrollspeed","velocity","notealp","bgalph","scorealph","holdoverlayalpha",
                "scrollind0","scrollind1","scrollind2","scrollind3","scrollind4","scrollind5","scrollind6" })
                runtime.cc["mod_" + name] = 1d;
            runtime.cc["mod_drawuntil"] = double.PositiveInfinity;
            foreach (var entry in layers)
            {
                var layer = (GmlObject)Call(runtime, "Layer", entry["name"]);
                foreach (string field in new[] { "depth","visible","x","y","effect","solid","color" })
                    if (entry.ContainsKey(field)) layer[field] = entry[field];
                foreach (var parameter in Rows(entry, "parameters"))
                    layer[(string)parameter["name"]] = double.TryParse((string)parameter["value"],
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double scalar) ? (object)scalar : parameter["value"];
            }
            foreach (var entry in layers)
                foreach (var instance in Rows(entry, "instances"))
                {
                    string type = (string)instance["name"];
                    if (type == "o_songgameplay_particlesystem") continue;
                    if (!runtime.definitions.ContainsKey(type) || type.StartsWith("obj_optimized_glow")) continue;
                    runtime.Create(type, Convert.ToDouble(instance["x"]), Convert.ToDouble(instance["y"]),
                        Convert.ToDouble(entry["depth"]));
                }
            Call(runtime, "CreateSpecialGimmick");
            Call(runtime, "SetupCoreDrawing", chart);
            Call(runtime, "InitializeChartController", chart.effects);
            typeof(GmlRuntime).GetField("program", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(runtime, chart.effects);
            Check(runtime.instances.Count(o => o.type == "obj_extendnova_gimmick") == 1, "Duplicate controller.");
            Check(runtime.instances.Count(o => o.type == "o_extnova_cg") == 1, "Missing or duplicate extended CG.");
            foreach (var mod in chart.effects.mods)
                Check(mod.id < GmlRuntime.GlobalMods.Length || runtime.extraNames.ContainsKey(mod.id),
                    "Unregistered chart event: " + mod.id);
            var dialogue = new HashSet<string>();
            var missingTextures = new HashSet<string>();
            var seen = new HashSet<string>();
            var play = new PlaySession(chart);
            bool posterize=false, edge=false, chorus=false, ending=false, hidden=false;
            double sought=-1, rate=1;
            runtime.SeekAudio = value => sought=value;
            runtime.SpeedAudio = value => rate=value;
            runtime.VolumeAudio = (_, __) => {};
            for (int frame=0; frame<=960*60; frame++)
            {
                double seconds = frame/60d;
                try {
                    runtime.Step(seconds, 1d/60);
                    play.Update(seconds, 0, 0, true);
                    runtime.SyncPlay(play, false);
                    if (!string.IsNullOrEmpty(runtime.storyText)) dialogue.Add(runtime.storyText);
                    posterize |= runtime.Mod("en_posterize_vis") > 0;
                    edge |= runtime.Mod("fx_edge") > 0;
                    chorus |= runtime.Mod("en_chorus_bg_alpha") > 0;
                    ending |= runtime.Mod("en_enddrop_bg_alpha") > 0;
                    hidden |= runtime.Mod("hide_combo") > 0;
                    if (frame%60 != 0) continue;
                    runtime.Draw();
                    if(frame>0 && frame%9000==0) {
                        var checkpoint=new GameplayCheckpoint(runtime,play,rate,1);
                        string AdvanceCheckpoint(bool replay=false) {
                            for(int sample=1;sample<=12;sample++) {
                                double at=seconds+sample/60d;
                                runtime.Step(at,1d/60);
                                play.Update(at,0,0,true);
                                runtime.SyncPlay(play,false);
                                runtime.Draw(replay && sample<12);
                            }
                            return string.Join("|",runtime.draws.Select(draw=>
                                draw.owner+":"+draw.texture+":"+draw.text+":"+draw.shader+":"+draw.frame+":"+
                                draw.color+":"+string.Join(";",draw.points.Select(p=>p.x+","+p.y))+":"+
                                (draw.uniforms==null?"":string.Join(";",draw.uniforms.OrderBy(p=>p.Key)
                                    .Select(p=>p.Key+"="+string.Join(",",p.Value))))))+
                                runtime.storyName+runtime.storyText+play.Score+play.combo;
                        }
                        string expected=AdvanceCheckpoint();
                        checkpoint.Restore();
                        Check(AdvanceCheckpoint()==expected,
                            "Checkpoint must reproduce original events, particles and draw output at "+seconds);
                        checkpoint.Restore();
                        string replayed=AdvanceCheckpoint(true);
                        if(replayed!=expected) {
                            int difference=Enumerable.Range(0,Math.Min(expected.Length,replayed.Length))
                                .FirstOrDefault(i=>expected[i]!=replayed[i]);
                            Console.WriteLine("DRAW DIFFERENCE at "+difference+"\nEXPECTED: "+
                                expected.Substring(Math.Max(0,difference-100),Math.Min(400,expected.Length-Math.Max(0,difference-100)))+
                                "\nREPLAY: "+replayed.Substring(Math.Max(0,difference-100),
                                    Math.Min(400,replayed.Length-Math.Max(0,difference-100))));
                        }
                        Check(replayed==expected,
                            "Intermediate replay must preserve full Draw output and state at "+seconds);
                        checkpoint.Restore();
                    }
                    Check(runtime.draws.Any(d => d.phase==74 && d.shader=="shader_supernova_main"),
                        "Missing fullscreen effect at " + seconds);
                    Check(runtime.draws.First(d => d.phase==74 && d.texture=="application_surface").color.a == 1,
                        "GUI Begin must not inherit the transparent ending overlay's alpha at " + seconds);
                    int begin = runtime.draws.FindLastIndex(d => d.phase==74);
                    int gui = runtime.draws.FindIndex(d => d.phase==64);
                    Check(gui < 0 || begin < gui, "GUI Begin must precede CG and dialogue.");
                    foreach (var draw in runtime.draws) {
                        seen.Add(draw.owner ?? "");
                        if (draw.texture != null && !textures.Contains(draw.texture) &&
                            draw.texture!="application_surface" && draw.texture!="selected_jacket" &&
                            !runtime.surfaceData.ContainsKey(draw.texture) && !runtime.generatedSprites.ContainsKey(draw.texture))
                            missingTextures.Add(draw.owner + ":" + draw.texture);
                    }
                    Check(runtime.draws.Where(d => d.owner=="background-particles").All(d => d.phase==0),
                        "Original background particles must remain below GUI CG and dialogue.");
                } catch (Exception error) { throw new Exception(difficulty + " at " + seconds + "s", error); }
            }
            Console.WriteLine(difficulty + ": dialogue=" + dialogue.Count + ", seek=" + sought + ", rate=" + rate +
                ", posterize=" + posterize + ", edge=" + edge + ", chorus=" + chorus + ", ending=" + ending +
                ", hide=" + hidden + ", lastNote=" + chart.end + ", missing=" + string.Join(",", runtime.missing) +
                ", textures=" + string.Join(",", missingTextures) + ", owners=" + string.Join(",", seen.Where(n=>n.Contains("extnova"))));
            Check(dialogue.Count > 60, "Missing extended story sequences.");
            int posterizeId = runtime.extraNames.Single(p => p.Value=="en_posterize_vis").Key;
            bool expectedPosterize = chart.effects.mods.Any(m => m.id==posterizeId && (m.from!=0 || m.to!=0));
            Check(posterize == expectedPosterize, "Posterization must follow the selected difficulty's original events.");
            Check(edge && chorus && ending, "Missing original extended-song effects.");
            Check(runtime.missing.Count==0, "Unresolved calls: " + string.Join(",", runtime.missing));
            Check(missingTextures.Count==0, "Missing drawn textures: " + string.Join(",", missingTextures));
        }
        Console.WriteLine("PASS: " + checks + " extended SUPERNOVA checks across all four difficulties.");
    }
}
