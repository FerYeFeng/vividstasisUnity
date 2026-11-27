using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifyPlaudite
{
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 4096 };
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }
    static GmlLibrary Library(string path)
    {
        var library = Json.Deserialize<GmlLibrary>(File.ReadAllText(path));
        var nodes = library.nodes.Select(n => new GmlNode { op = n.op, text = n.text, number = n.number }).ToArray();
        for (int i = 0; i < nodes.Length; i++)
            nodes[i].nodes = (library.nodes[i].children ?? new int[0]).Select(id => nodes[id]).ToArray();
        foreach (var definition in library.objects)
            foreach (var entry in definition.events) entry.ast = nodes[entry.root];
        foreach (var entry in library.globals) entry.ast = nodes[entry.root];
        return library;
    }
    static object Call(GmlRuntime runtime, string method, params object[] args) =>
        typeof(GmlRuntime).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(runtime, args);
    static IEnumerable<Dictionary<string, object>> Records(Dictionary<string, object> source, string field) =>
        source.TryGetValue(field, out var records) && records is System.Collections.IEnumerable sequence ?
            sequence.Cast<Dictionary<string, object>>() : Enumerable.Empty<Dictionary<string, object>>();
    public static void Main(string[] args)
    {
        string project = args[0];
        string source = @"E:/Documents/Codex/2026-10-12/ban/work/gml-all/CodeEntries";
        var library = Library(Path.Combine(project, "Assets/StreamingAssets/Effects/scripts.json"));
        var rooms = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Effects/rooms.json")));
        var room = ((System.Collections.IEnumerable)rooms["rooms"]).Cast<Dictionary<string, object>>()
            .Single(r => (string)r["name"] == "scene_gameplay_plaudite");
        var layers = ((System.Collections.IEnumerable)room["layers"]).Cast<Dictionary<string, object>>().ToArray();
        var spriteRecords = Json.Deserialize<Dictionary<string, object>[]>(File.ReadAllText(Path.Combine(project,
            "Assets/Original/sprite-origins.json"))).ToDictionary(s => (string)s["name"]);
        var availableTextures = new HashSet<string>(Regex.Matches(File.ReadAllText(Path.Combine(project,
            "Assets/Original/OriginalArt.asset")), @"(?m)^  - name: ([^\r\n]+)")
            .Cast<Match>().Select(match => match.Groups[1].Value));
        var external = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Story/Art/sprites.json")));
        availableTextures.UnionWith(((System.Collections.IEnumerable)external["sprites"])
            .Cast<Dictionary<string, object>>().Select(sprite => (string)sprite["name"]));
        availableTextures.UnionWith(Directory.GetFiles(Path.Combine(project,"Assets/StreamingAssets/Library/Art"),"*.png")
            .Select(file=>"song_"+Path.GetFileNameWithoutExtension(file)));
        string[] extra = Regex.Matches(File.ReadAllText(Path.Combine(source,
            "gml_Object_obj_plaudite_gimmick_Create_0.gml")), "addExtraMod\\(\"([^\"]+)\"")
            .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        foreach (string difficulty in new[] { "OPENING", "MIDDLE", "FINALE", "ENCORE" })
        {
            string relative = "Assets/StreamingAssets/Library/Charts/plaudite/" + difficulty + ".vsb";
            var chart = Chart.Load(Path.Combine(project, relative), 120);
            Check(File.ReadAllBytes(Path.Combine(project, relative)).SequenceEqual(File.ReadAllBytes(
                @"E:/SteamLibrary/steamapps/common/vividstasis/Charts/plaudite/" + difficulty + ".vsb")),
                "Imported chart differs from the original: " + difficulty);
            var runtime = new GmlRuntime(library);
            runtime.room = "scene_gameplay_plaudite";
            runtime.SpriteSize = name => spriteRecords.TryGetValue(name, out var s) ?
                new Vector2(Convert.ToSingle(s["width"]), Convert.ToSingle(s["height"])) : new Vector2(320, 180);
            runtime.SpriteOrigin = name => spriteRecords.TryGetValue(name, out var s) ?
                new Vector2(Convert.ToSingle(s["x"]), Convert.ToSingle(s["y"])) : Vector2.zero;
            runtime.MeasureText = (font, text) => text.Length * 4d;
            runtime.SpritePlayback = _ => 0;
            runtime.global["gamefps"] = 60d;
            runtime.global["df_load"] = difficulty;
            runtime.global["default_font"] = "fnt_phosphor";
            runtime.global["op_bgparticles"] = 1d;
            runtime.global["op_particles"] = 0d;
            runtime.global["op_text_judgements"] = true;
            runtime.global["op_mod_judgement"] = 2d;
            runtime.global["op_use_gamemaker_audio"] = false;
            runtime.global["loadjacket"] = "selected_jacket";
            runtime.cc["song_speed"] = 1d;
            runtime.cc["mod_scrollspeed"] = 2d;
            runtime.cc["bpmlist"] = chart.bpms.Select(b => (object)new Dictionary<string, object> {
                {"start_time", b.time}, {"start_beat", b.beat}, {"bpm", b.bpm}
            }).ToList();
            foreach (var name in GmlRuntime.GlobalMods) runtime.cc["mod_" + name] = 0d;
            foreach (var name in new[] { "scrollspeed", "velocity", "notealp", "uialpha", "bgalph", "scorealph",
                "holdoverlayalpha", "scrollind0", "scrollind1", "scrollind2", "scrollind3", "scrollind4", "scrollind5", "scrollind6" })
                runtime.cc["mod_" + name] = 1d;
            runtime.cc["mod_drawuntil"] = double.PositiveInfinity;
            foreach (var entry in layers)
            {
                var layer = (GmlObject)Call(runtime, "Layer", entry["name"]);
                foreach (var field in new[] { "depth", "visible", "x", "y", "effect" })
                    if (entry.ContainsKey(field)) layer[field] = entry[field];
                foreach (var parameter in Records(entry, "parameters"))
                {
                    double scalar;
                    layer[(string)parameter["name"]] = double.TryParse((string)parameter["value"],
                        NumberStyles.Float, CultureInfo.InvariantCulture, out scalar) ? (object)scalar : parameter["value"];
                }
            }
            foreach (var entry in layers)
                foreach (var instance in ((System.Collections.IEnumerable)entry["instances"]).Cast<Dictionary<string, object>>())
                {
                    string type = (string)instance["name"];
                    if (!runtime.definitions.ContainsKey(type) || type.StartsWith("obj_optimized_glow")) continue;
                    runtime.Create(type, Convert.ToDouble(instance["x"]), Convert.ToDouble(instance["y"]),
                        Convert.ToDouble(entry["depth"]));
                }
            Call(runtime, "CreateSpecialGimmick");
            Call(runtime, "SetupCoreDrawing", chart);
            Call(runtime, "InitializeChartController", chart.effects);
            Check(runtime.instances.Count(o => o.type == "obj_plaudite_gimmick") == 1,
                "Plaudite controller was created twice.");
            Check(runtime.instances.Count(o => o.type == "o_plaudite_cg") == 1, "Plaudite CG was created twice.");
            Check(runtime.extraNames.Count == extra.Length &&
                extra.Select((name, i) => runtime.extraNames[129 + i] == name).All(v => v),
                "Plaudite chart events differ from the original IDs.");
            typeof(GmlRuntime).GetField("program", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(runtime, chart.effects);
            foreach (var mod in chart.effects.mods)
                Check(mod.id < GmlRuntime.GlobalMods.Length || runtime.extraNames.ContainsKey(mod.id),
                    "Unregistered original chart event: " + mod.id);
            double sought = -1;
            double rate = 1;
            runtime.SeekAudio = value => sought = value;
            runtime.SpeedAudio = value => rate = value;
            runtime.VolumeAudio = (_, __) => { };
            var dialogue = new HashSet<string>();
            var textures = new HashSet<string>();
            var missingTextures = new HashSet<string>();
            var play = new PlaySession(chart);
            bool hiddenCombo = false, ending = false;
            for (int frame = 0; frame <= 790 * 60; frame++)
            {
                double seconds = frame / 60d;
                try
                {
                    runtime.Step(seconds, 1d / 60);
                    play.Update(seconds, 0, 0, true);
                    runtime.SyncPlay(play, false);
                    if (frame % 60 == 0)
                    {
                        runtime.Draw();
                        foreach (var command in runtime.draws)
                            if (command.texture != null) {
                                textures.Add(command.texture);
                                if (!availableTextures.Contains(command.texture) &&
                                    command.texture!="application_surface" && command.texture!="selected_jacket" &&
                                    !runtime.surfaceData.ContainsKey(command.texture) &&
                                    !runtime.generatedSprites.ContainsKey(command.texture))
                                    missingTextures.Add(command.owner+":"+command.texture);
                            }
                        Check(!runtime.draws.Any(d => d.owner == "background-particles"),
                            "Generic background diamonds overlap Plaudite's original particle system.");
                        Check(runtime.draws.Any(d => d.phase == 74 && d.shader == "shader_supernova_main"),
                            "Missing Plaudite fullscreen shader at " + seconds);
                        if (frame>0) {
                            var cg=runtime.draws.FirstOrDefault(d=>d.phase==64 && d.texture=="sp_plaudite_cg");
                            if (cg!=null)
                                Check(new[] {"sinm","cosm","tanm","move","glitchAmp"}.All(name=>
                                    cg.uniforms!=null && cg.uniforms.ContainsKey(name)),
                                    "Plaudite CG lost persistent fullscreen shader parameters at "+seconds);
                        }
                    }
                    if (!string.IsNullOrEmpty(runtime.storyText)) dialogue.Add(runtime.storyText);
                    hiddenCombo |= runtime.Mod("hide_combo") > 0;
                    ending |= runtime.instances.Any(o => !o.destroyed && o.type == "o_plaudite_finalplay");
                }
                catch (Exception error) { throw new Exception(difficulty + " at " + seconds + "s", error); }
            }
            Console.WriteLine(difficulty + ": seek=" + sought + ", dialogue=" + dialogue.Count +
                ", ending=" + ending + ", hiddenCombo=" + hiddenCombo + ", rate=" + rate +
                ", lastNote=" + chart.end + ", unresolved=" + string.Join(", ", runtime.missing));
            Check(Math.Abs(sought - 53.059) < .001, "Normal song replay must skip the original narrative intro.");
            Check(dialogue.Count > 40, "Plaudite section dialogue is missing.");
            Check(hiddenCombo && ending, "Plaudite hide-combo or ending event never fired.");
            Check(play.Complete && rate == 0 && GmlRuntime.Truth(GmlRuntime.Member(runtime.global, "paused")),
                "Original ending must stop playback after all notes, allowing results before the full audio length.");
            Check(runtime.missing.Count == 0, "Unresolved Plaudite calls: " + string.Join(", ", runtime.missing));
            Check(missingTextures.Count == 0,"Unresolved drawn textures (would render as white blocks): "+
                string.Join(", ",missingTextures));
        }
        Console.WriteLine("PASS: " + checks + " Plaudite checks; four original difficulty timelines.");
    }
}
