using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifyEvan
{
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        string project = args[0], original = args[1];
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 512 };
        var library = json.Deserialize<GmlLibrary>(File.ReadAllText(
            Path.Combine(project, "Assets/StreamingAssets/Effects/scripts.json")));
        var nodes = library.nodes.Select(n => new GmlNode { op=n.op, text=n.text, number=n.number }).ToArray();
        for (int i=0; i<nodes.Length; i++)
            nodes[i].nodes = (library.nodes[i].children ?? new int[0]).Select(id => nodes[id]).ToArray();
        foreach (var definition in library.objects)
            foreach (var entry in definition.events) entry.ast = nodes[entry.root];
        library.globals = new GmlEvent[0];
        string[] extra = Regex.Matches(File.ReadAllText(Path.Combine(original,
            "gml_Object_obj_scarletdeath_gimmick_Create_0.gml")), "addExtraMod\\(\"([^\"]+)\"")
            .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        foreach (string difficulty in new[] { "OPENING", "MIDDLE", "FINALE", "ENCORE" })
        {
            var chart = Chart.Load(Path.Combine(project, "Assets/StreamingAssets/Library/Charts/eva", difficulty+".vsb"), 185);
            Check(chart.effects != null && chart.effects.controller == "obj_scarletdeath_gimmick",
                difficulty+": original Scarlet controller is missing.");
            var runtime = new GmlRuntime(library);
            runtime.global["gamefps"] = 60d;
            runtime.global["df_load"] = difficulty;
            runtime.SpriteSize = _ => new Vector2(320,180);
            runtime.SpriteOrigin = _ => Vector2.zero;
            runtime.cc["bpmlist"] = chart.bpms.Select(b => (object)new Dictionary<string,object> {
                {"start_time",b.time}, {"start_beat",b.beat}, {"bpm",b.bpm}
            }).ToList();
            runtime.cc["mod_scrollspeed"] = 3d;
            runtime.cc["mod_velocity"] = 1d;
            runtime.controller = runtime.Create(chart.effects.controller);
            Check(extra.Select((name,i) => runtime.extraNames[129+i] == name).All(v=>v),
                difficulty+": original extra event IDs do not match.");
            typeof(GmlRuntime).GetField("program",BindingFlags.NonPublic|BindingFlags.Instance)
                .SetValue(runtime,chart.effects);
            foreach (var mod in chart.effects.mods)
                Check(mod.id < GmlRuntime.GlobalMods.Length || runtime.extraNames.ContainsKey(mod.id),
                    difficulty+": unknown chart event "+mod.id);
            double end = Math.Max(chart.end, chart.effects.mods.Max(m =>
                runtime.TimeAt(m.beat) + m.duration * 60 / runtime.BpmAt(m.beat)));
            for (double seconds=0; seconds<=end+1; seconds+=1d/60)
                runtime.Step(seconds,1d/60);
            Check(!runtime.missing.Any(m=>m.StartsWith("mod:")), difficulty+": dropped chart event.");
            foreach (int mode in new[] {0,1,2})
            {
                runtime.cc["mod_shadermode"] = (double)mode;
                runtime.Draw();
                string shader = new[] {"shader_unraveling_main","shader_supernova_main","shader_ram_main"}[mode];
                Check(runtime.draws.Any(d => d.phase==74 && d.shader==shader && d.texture=="application_surface"),
                    difficulty+": missing fullscreen shader mode "+mode);
            }
            var underwater = runtime.layers["FX_underwater"];
            runtime.cc["mod_fx_underwater"] = .75d;
            runtime.cc["mod_fx_chroma_distort"] = .2d;
            runtime.Step(end+2,1d/60);
            Check(Math.Abs(OriginalFilterMetadata.UnderwaterAmount(runtime,"FX_underwater",underwater)-.75)<.00001,
                "Scarlet underwater amplitude was overwritten by chromatic distortion.");
            Check(Math.Abs(OriginalFilterMetadata.UnderwaterAmount(runtime,"FX_chroma",underwater)-.2)<.00001,
                "Common chromatic layer lost its chart amplitude.");
            Console.WriteLine("PASS: Evaniscentia "+difficulty+", "+chart.effects.mods.Length+
                " events, three post shaders, independent underwater parameters.");
        }
        var planRuntime = new GmlRuntime(library);
        var rooms = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Effects/rooms.json")));
        var allRooms = ((System.Collections.IEnumerable)rooms["rooms"]).Cast<Dictionary<string,object>>().ToArray();
        var filters = allRooms.SelectMany(r =>
            ((System.Collections.IEnumerable)r["layers"]).Cast<Dictionary<string,object>>())
            .Where(l => l.ContainsKey("effect") && !string.IsNullOrEmpty((string)l["effect"]))
            .Select(l => (string)l["effect"]).Distinct().ToArray();
        foreach (var filter in filters)
        {
            string name = filter + "_shader";
            string path = Path.Combine(project, "Assets/Shaders/Original", name + ".shader");
            Check(File.Exists(path), "Missing gameplay room shader: " + filter);
            string guid = Regex.Match(File.ReadAllText(path + ".meta"), @"guid: (\w+)").Groups[1].Value;
            string material = Path.Combine(project, "Assets/Resources/OriginalNarrative", name + ".mat");
            bool referenced = File.Exists(material) && File.ReadAllText(material).Contains(guid);
            if (!referenced)
            {
                material = Path.Combine(project, "Assets/Original/Materials", name + ".mat");
                if (File.Exists(material))
                {
                    string materialGuid = Regex.Match(File.ReadAllText(material + ".meta"), @"guid: (\w+)").Groups[1].Value;
                    referenced = File.ReadAllText(material).Contains(guid) &&
                        File.ReadAllText(Path.Combine(project, "Assets/Original/OriginalArt.asset")).Contains(materialGuid);
                }
            }
            Check(referenced,
                "Room filter is missing its build-referenced material: " + filter);
        }
        var spriteManifest = json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(project,
            "Assets/StreamingAssets/Story/Art/sprites.json")));
        var noise = ((System.Collections.IEnumerable)spriteManifest["sprites"]).Cast<Dictionary<string,object>>()
            .Single(s => (string)s["name"] == "_filter_large_blur_noise");
        var png = File.ReadAllBytes(Path.Combine(project, "Assets/StreamingAssets/Story/Art/_filter_large_blur_noise_0.png"));
        Check(png.Length > 32 && png[0] == 137 && png[1] == 80 && png[2] == 78 && png[3] == 71,
            "Large blur is missing its original noise PNG.");
        int pngWidth = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19];
        int pngHeight = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23];
        Check(pngWidth == Convert.ToInt32(noise["width"]) && pngHeight == Convert.ToInt32(noise["height"]),
            "Large blur noise dimensions differ from the original sprite manifest.");
        Console.WriteLine("PASS: " + filters.Length + " gameplay room filters have build-referenced materials; original blur noise exported.");
        var room = allRooms.Single(r => (string)r["name"]=="scene_gameplay_scarletdeath");
        foreach (var entry in ((System.Collections.IEnumerable)room["layers"]).Cast<Dictionary<string,object>>())
        {
            var layer = new GmlObject();
            foreach (var pair in entry) layer[pair.Key] = pair.Value;
            planRuntime.layers[(string)entry["name"]] = layer;
        }
        var plan = OriginalFilterMetadata.SourceFilters(planRuntime).Select(p=>p.Key).ToArray();
        Check(plan.SequenceEqual(new[] {"Effect_1","glow","FX_zoom"}),
            "Scarlet background filters must process contrast, particle glow, then zoom; foreground stays separate.");
        planRuntime.layers["glow"]["visible"]=false;
        Check(OriginalFilterMetadata.SourceFilters(planRuntime).Select(p=>p.Key)
            .SequenceEqual(new[] {"Effect_1","FX_zoom"}),"Disabling glow removes unrelated background filters.");
        Console.WriteLine("PASS: "+checks+" Evaniscentia checks.");
    }
}
