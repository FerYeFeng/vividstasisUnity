using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;
using UnityEngine;

public static class PressEffectVerification
{
    public static void Main(string[] args)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 512 };
        var library = serializer.Deserialize<GmlLibrary>(File.ReadAllText(args[0]));
        var nodes = library.nodes.Select(n => new GmlNode { op = n.op, text = n.text, number = n.number }).ToArray();
        for (int i = 0; i < nodes.Length; i++)
            nodes[i].nodes = (library.nodes[i].children ?? new int[0]).Select(id => nodes[id]).ToArray();
        foreach (var definition in library.objects)
            foreach (var entry in definition.events) entry.ast = nodes[entry.root];
        library.globals = new GmlEvent[0];
        var runtime = new GmlRuntime(library);
        runtime.global["op_lanebeamopacity"] = .5d;
        runtime.cc["mod_bgalph"] = 1d;
        runtime.SpriteSize = _ => new Vector2(22, 144);
        runtime.SpriteOrigin = _ => new Vector2(11, 144);
        var beam = runtime.Create("o_pressindicator", 126, 144, -360);
        runtime.Invoke(GmlRuntime.Member(beam, "set"), beam, true);
        runtime.Step(.0625, .0625);
        Assert(GmlRuntime.Number(beam["image_yscale"]) == 1, "press grows to full height");
        runtime.Draw();
        var command = runtime.draws.First(d => d.owner == "o_pressindicator");
        Assert(command.texture == "sp_pressindicator_iidxstyle", "original beam sprite");
        Assert(Math.Abs(command.color.a - .125) < .0001, "original opacity");
        Assert(command.points[2].y - command.points[0].y == 144, "visible beam geometry");
        Console.WriteLine("PASS: press expands in 62.5 ms and produces the original visible beam.");
        runtime.Invoke(GmlRuntime.Member(beam, "set"), beam, false);
        runtime.Step(.3125, .25);
        Assert(GmlRuntime.Number(beam["image_xscale"]) == 0, "release shrinks beam");
        runtime.Invoke(GmlRuntime.Member(beam, "set"), beam, true);
        runtime.Step(.375, .0625);
        Assert(GmlRuntime.Number(beam["image_xscale"]) == 1, "repress restores width");
        Console.WriteLine("PASS: release fades and subsequent press restores the beam.");
        var beams = (GmlObject[])typeof(GmlRuntime).GetField("laneBeams",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(runtime);
        for (int i = 0; i < beams.Length; i++)
            beams[i] = runtime.Create("o_pressindicator", 126 + i * 23, 144, -360);
        foreach (bool mirrored in new[] { false, true })
            for (int i = 0; i < 4; i++)
            {
                runtime.SyncInput(1 << (mirrored ? 3 - i : i), mirrored);
                runtime.Step(1, .25);
                for (int j = 0; j < 4; j++)
                {
                    Assert(GmlRuntime.Truth(beams[j]["pressed"]) == (i == j), "lane input correspondence");
                    Assert(runtime.LanePressed(j)==(i==j),"osu press state receives the mirrored physical input.");
                }
            }
        Console.WriteLine("PASS: all four lanes, including mirrored input.");
        CheckSkinClock(runtime);
        CheckEmptySprites(library);
        CheckShaderState(library);
        CheckSurfaceRectangles(library);
        CheckStoryPanel(library);
        try { CheckControllers(library); }
        catch (Exception error)
        {
            Console.WriteLine("Controller test failed: " + error.GetType().FullName + ": " + error.Message);
            Environment.ExitCode = 1;
        }
    }
    static void CheckStoryPanel(GmlLibrary library)
    {
        var runtime = new GmlRuntime(library);
        runtime.MeasureText = (_, text) => text.Length * 10d;
        runtime.MeasureTextHeight = (_, text) => text.Split('\n').Length * 10d;
        foreach (char glyph in new[] { '\u4e2d', '\u3042' })
        {
            runtime.storyName = new string(glyph, 3);
            runtime.storyText = new string(glyph, 180);
            runtime.Draw();
            var commands = runtime.draws.Where(c => c.owner == "gameplay-story").ToArray();
            Assert(commands.All(c => c.phase == 64), "Gameplay dialogue draws in the original textbox GUI phase.");
            var panel = commands.Single(c => c.kind == "rectangle");
            var dialogue = commands.Last(c => c.kind == "text");
            Assert(panel.points[0].y < 132 && panel.points[2].y == 180,
                "Long CJK dialogue expands the panel upwards and retains its bottom edge.");
            Assert(dialogue.points[0].y + runtime.MeasureTextHeight(dialogue.font, dialogue.text) <= 176,
                "All wrapped Chinese/Japanese lines fit vertically inside the panel.");
            Assert(dialogue.text.Split('\n').All(line => runtime.MeasureText(dialogue.font, line) <= 294),
                "Long Chinese/Japanese dialogue stays inside horizontal margins.");
            runtime.draws.Clear();
        }
        var layered = new GmlRuntime(library);
        layered.SpriteSize = _ => new Vector2(320, 180);
        layered.Create("o_story_tint", 0, 0, -800);
        layered.Create("o_textbox", 0, 132, -900);
        layered.storyText = "Visible dialogue";
        layered.Draw();
        Assert(layered.draws.FindIndex(c => c.owner == "gameplay-story") >
            layered.draws.FindLastIndex(c => c.owner == "o_story_tint"),
            "Original textbox GUI depth places dialogue in front of the story tint and CG.");
        Console.WriteLine("PASS: long Chinese/Japanese gameplay dialogue fits its expanding panel on both axes.");
    }
    static void CheckSurfaceRectangles(GmlLibrary library)
    {
        var runtime = new GmlRuntime(library);
        string surface = (string)runtime.Invoke("surface_create", runtime.cc, 320d, 180d);
        runtime.Invoke("surface_set_target", runtime.cc, surface);
        runtime.Invoke("draw_set_alpha", runtime.cc, .4d);
        foreach (bool outline in new[] { false, true })
            runtime.Invoke("draw_rectangle_colour", runtime.cc, 0d, 0d, 320d, 180d,
                0d, 0d, 0d, 0d, outline);
        runtime.Invoke("surface_reset_target", runtime.cc);
        Assert(runtime.surfaceData[surface].commands.Count == 5, "Filled rectangle and four outline edges are routed to the surface.");
        Assert(runtime.surfaceData[surface].commands.All(c => c.colors != null &&
            c.colors.Length == 4 && c.colors.All(color => color.r == 0 && color.g == 0 &&
                color.b == 0 && Math.Abs(color.a - .4f) < .0001)),
            "Plaudite's offscreen black fills must keep their vertex colors and opacity.");
        runtime.Invoke("draw_rectangle_colour", runtime.cc, 0d, 0d, 320d, 180d,
            255d, 65280d, 16711680d, 16777215d, false);
        runtime.Draw();
        var pending = runtime.draws.First(c => c.kind == "rectangle");
        Assert(pending.colors[0].r == 1 && pending.colors[1].g == 1 && pending.colors[2].b == 1,
            "Queued colored rectangles keep their four corners before Draw starts.");
        Console.WriteLine("PASS: surface, outline and queued rectangle colors; no white fallback for black proxy fills.");
        string destination=(string)runtime.Invoke("surface_create",runtime.cc,320d,180d);
        for(int frame=1;frame<=100;frame++) {
            runtime.Step(frame/60d,1d/60);
            runtime.Invoke("surface_set_target",runtime.cc,surface);
            runtime.Invoke("draw_clear",runtime.cc,255d);
            runtime.Invoke("surface_reset_target",runtime.cc);
            runtime.Invoke("surface_copy",runtime.cc,destination,0d,0d,surface);
            runtime.Invoke("surface_set_target",runtime.cc,surface);
            runtime.Invoke("draw_clear",runtime.cc,16711680d);
            runtime.Invoke("surface_reset_target",runtime.cc);
            runtime.Draw();
            var copied=runtime.surfaceData[destination].commands.Single();
            var snapshot=runtime.surfaceData[copied.texture];
            Assert(snapshot.commands.Single().color.r==1 && snapshot.commands.Single().color.b==0,
                "Surface copy changes when the original is subsequently cleared.");
            Assert(runtime.surfaceData.Count==3,"Repeated surface copies leak obsolete snapshots.");
        }
        Console.WriteLine("PASS: surface copies retain captured pixels and release superseded snapshots.");
    }
    static void CheckShaderState(GmlLibrary library)
    {
        var runtime=new GmlRuntime(library);
        runtime.SpriteSize=_=>new Vector2(320,180);
        runtime.Invoke("shader_set",runtime.cc,"shader_supernova_main");
        runtime.Invoke("shader_set_uniform_f",runtime.cc,"sinm",.2d,1d,.5d);
        runtime.Invoke("shader_reset",runtime.cc);
        runtime.Invoke("shader_set",runtime.cc,"shader_unraveling_main");
        runtime.Invoke("shader_set_uniform_f",runtime.cc,"sinm",.9d,2d,3d);
        runtime.Invoke("shader_reset",runtime.cc);
        runtime.Invoke("shader_set",runtime.cc,"shader_supernova_main");
        runtime.Invoke("shader_set_uniform_f",runtime.cc,"fish",.1d);
        runtime.Invoke("draw_sprite",runtime.cc,"sp_plaudite_cg",0d,160d,0d);
        runtime.Invoke("shader_set_uniform_f",runtime.cc,"sinm",.4d,1d,0d);
        runtime.Invoke("shader_reset",runtime.cc);
        runtime.Invoke("draw_sprite",runtime.cc,"sp_plaudite_cg",0d,160d,0d);
        runtime.Draw();
        var draw=runtime.draws.First(command=>command.texture=="sp_plaudite_cg");
        Assert(draw.uniforms["sinm"].SequenceEqual(new[] {.2d,1d,.5d})&&draw.uniforms["fish"][0]==.1,
            "Plaudite CG must retain the shader's prior fullscreen parameters without borrowing another shader's values.");
        Assert(runtime.draws.Last(command=>command.texture=="sp_plaudite_cg").shader==null,
            "shader_reset restores normal drawing while preserving the shader's saved uniforms.");
        Console.WriteLine("PASS: persistent per-shader uniforms, isolated shader switching and immutable draw snapshots.");
    }
    static void CheckEmptySprites(GmlLibrary library)
    {
        var runtime=new GmlRuntime(library);
        runtime.SpriteSize=_=>new Vector2(320,180);
        runtime.SpriteOrigin=_=>Vector2.zero;
        runtime.Create("o_plaudite_finalplay");
        runtime.Draw();
        Assert(!runtime.draws.Any(draw=>draw.owner=="o_plaudite_finalplay"),
            "Plaudite draw_self without a sprite must not create an opaque full-screen rectangle.");
        var sprite=new GmlObject {type="empty"};
        sprite["sprite_index"]=-1d;
        typeof(GmlRuntime).GetMethod("DrawSelf",System.Reflection.BindingFlags.NonPublic|
            System.Reflection.BindingFlags.Instance).Invoke(runtime,new object[] {sprite});
        runtime.Draw();
        Assert(!runtime.draws.Any(draw=>draw.texture=="-1"),
            "GameMaker's absent-sprite sentinel must never become a white texture fallback.");
        Console.WriteLine("PASS: absent sprites and Plaudite's final draw_self produce no white blocks.");
    }
    static void CheckSkinClock(GmlRuntime runtime)
    {
        foreach(double start in new[] {5d,60d,180d})
        foreach(int fps in new[] {30,60,144})
        {
            var press=new OsuSkinPress();
            runtime.SyncInput(1,false);
            runtime.Step(start,0);
            Assert(Math.Abs(runtime.time-start*1000)<.0001,"GML clock retains milliseconds.");
            press.Set(runtime.LanePressed(0),runtime.TimeSeconds);
            Assert(press.Height(runtime.TimeSeconds)==0,"First input frame starts collapsed, including late in a song.");
            for(int frame=1;frame<=Math.Ceiling(.08*fps);frame++)
            {
                runtime.Step(start+(double)frame/fps,1d/fps);
                press.Set(runtime.LanePressed(0),runtime.TimeSeconds);
                float height=press.Height(runtime.TimeSeconds);
                float expected=(float)Math.Min(1,frame/(fps*.08));
                Assert(Math.Abs(height-expected)<.0001,"Runtime milliseconds must not complete the skin animation instantly.");
                var command=OsuSkinLayout.PressCommand(126,22,144,new Vector2(128,1280),
                    Color.white,1,press.Sample(runtime.TimeSeconds),height,0,151.5);
                Assert(Math.Abs(command.points[3].y-command.points[0].y-220*expected)<.001,
                    "Rendered Arcaea light grows on successive frames.");
                Assert(command.points[2].y==144&&command.points[3].y==144,
                    "Both bottom corners stay fixed throughout expansion.");
            }
            double releasedAt=runtime.TimeSeconds;
            runtime.SyncInput(0,false);
            press.Set(runtime.LanePressed(0),runtime.TimeSeconds);
            runtime.Step(releasedAt+.125,.125);
            Assert(Math.Abs(press.Height(runtime.TimeSeconds)-.5)<.0001,
                "Runtime-clock release shrinks gradually instead of disappearing immediately.");
            runtime.Step(releasedAt+.25,.125);
            Assert(press.Height(runtime.TimeSeconds)==0,"Release completes after 250 milliseconds.");
        }
        Console.WriteLine("PASS: skin input-to-geometry timing at 30/60/144 FPS, at 5/60/180 seconds; bottom stays fixed.");
    }
    static void CheckControllers(GmlLibrary library)
    {
        var runtime = new GmlRuntime(library);
        runtime.global["df_load"] = "FINALE";
        Console.WriteLine("Checking Aleph original controller...");
        var aleph = runtime.Create("obj_aleph_gimmick");
        Console.WriteLine("Aleph created; checking draw commands...");
        runtime.Draw();
        Assert(!runtime.draws.Any(d => d.phase == 64), "Aleph must not clear the track through a proxy");
        Assert(runtime.draws.Any(d => d.phase == 74 && d.shader == "shader_supernova_main" &&
            d.texture == "application_surface"), "Aleph original post effect");
        Console.WriteLine("PASS: Aleph uses its full gameplay surface and original post effect.");

        runtime = new GmlRuntime(library);
        var plaudite = runtime.Create("obj_plaudite_gimmick");
        plaudite["proxyCount"] = 1d;
        runtime.Draw();
        Assert(runtime.definitions["obj_plaudite_gimmick"].emptyEvents.Contains("Draw_64"),
            "Plaudite's explicitly empty original Draw GUI event is preserved.");
        Assert(!runtime.draws.Any(d => d.owner == "obj_plaudite_gimmick" && d.phase == 64),
            "An empty child event must not execute the parent's track-clearing proxy renderer.");
        Console.WriteLine("PASS: original empty Draw GUI override suppresses inherited Plaudite proxy clearing.");

        runtime = new GmlRuntime(library);
        var controller = runtime.Create("obj_00_gimmick");
        var proxy = runtime.Create("obj_gimmick_proxy");
        proxy["pra"] = 1d;
        controller["proxyMode00"] = true;
        controller["shouldPixelate"] = false;
        controller["proxyCount"] = 1d;
        controller["proxies"] = new System.Collections.Generic.List<object> { proxy };
        controller["aft"] = -1d;
        controller["i_matrix"] = Matrix4x4.identity;
        string[] names = { "Time", "Texel", "xspd", "xamp", "xperiod", "yspd", "yamp", "yperiod",
            "ct", "ft", "cb", "fb", "cl", "fl", "cr", "fr" };
        string[] fields = { "uTime", "uTexel", "uXSpd", "uXAmp", "uXPer", "uYSpd", "uYAmp", "uYPer",
            "uCt", "uFt", "uCb", "uFb", "uCl", "uFl", "uCr", "uFr" };
        for (int i = 0; i < names.Length; i++) controller[fields[i]] = names[i];
        runtime.Draw();
        var draw = runtime.draws.Single(d => d.shader == "shader_00_sine");
        Assert(draw.phase == 64 && draw.points.All(p => !float.IsNaN(p.x) && !float.IsNaN(p.y)),
            "00 inherited proxy draw produces finite track geometry");
        Assert(draw.uniforms["xperiod"][0] == 10 && draw.uniforms["yperiod"][0] == 10,
            "source proxy wave periods");
        Assert(draw.blendSource == 5 && draw.blendDestination == 10, "proxy preserves its shader alpha mask");
        Console.WriteLine("PASS: 00 inherited proxy event, wave periods and alpha blending.");
    }
    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
