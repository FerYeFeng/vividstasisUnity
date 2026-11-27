using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class StoryLibraryVerification
{
    public static void Main(string[] args)
    {
        try
        {
            var library = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 4096 }
                .Deserialize<GmlLibrary>(File.ReadAllText(args[0]));
            var nodes = library.nodes.Select(n => new GmlNode { op = n.op, text = n.text, number = n.number }).ToArray();
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].nodes = library.nodes[i].children.Select(id => nodes[id]).ToArray();
            foreach (var entry in library.globals) entry.ast = nodes[entry.root];
            foreach (var definition in library.objects)
                foreach (var entry in definition.events) entry.ast = nodes[entry.root];
            var runtime = new GmlRuntime(library, true);
            runtime.InstructionLimit = 2000000;
            string curvesFile = Path.Combine(Path.GetDirectoryName(args[0]),"animation-curves.json");
            if (File.Exists(curvesFile))
                runtime.LoadAnimationCurves(new JavaScriptSerializer { MaxJsonLength=int.MaxValue }
                    .Deserialize<GmlAnimationLibrary>(File.ReadAllText(curvesFile)).curves);
            Console.WriteLine("Initialized " + library.globals.Length + " original global scripts.");
            Console.WriteLine("Unresolved initialization calls: " + string.Join(", ", runtime.missing.OrderBy(s => s)));
            if (runtime.missing.Count > 0) Environment.ExitCode = 1;
            if (args.Length > 1 && args[1] == "--episode-one")
            {
                runtime.OriginalEventTiming = true;
                runtime.GameplayContext = false;
                runtime.instances.Remove(runtime.cc);
                runtime.global["gamefps"] = 60d;
                runtime.global["profile_file"] = "offline-verification";
                runtime.global["load_scene"] = "ss_c1_e1_1";
                runtime.global["last_episode_name"] = "Episode 1";
                runtime.global["op_bgm_volume"] = 1d;
                runtime.global["op_se_volume"] = 1d;
                runtime.global["op_textsfx"] = false;
                runtime.global["op_access_contentwarnings"] = false;
                runtime.global["still_in_prologue"] = false;
                runtime.BindNative("ini_read_real", a => GmlRuntime.String(a[0]) == "profile" &&
                    GmlRuntime.String(a[1]) == "story_progress" ? 34d : a[2]);
                runtime.BindNative("ini_read_string", a => a[2]);
                runtime.BindNative("ini_write_real", a => null);
                runtime.BindNative("steam_set_achievement", a => {
                    Console.WriteLine("Original achievement trigger: " + GmlRuntime.String(a[0])); return null; });
                runtime.BindNative("audio_is_playing", a => false);
                runtime.BindNative("audio_stop_sound", a => null);
                runtime.BindNative("audio_play_sound", a => {
                    Console.WriteLine("Original audio request: " + GmlRuntime.String(a[0])); return 1d; });
                runtime.BindNative("input_check_pressed", a => false);
                runtime.BindNative("input_check", a => false);
                runtime.BindNative("mouse_check_button", a => false);
                runtime.BindNative("keyboard_check", a => false);
                runtime.BindNative("keyboard_check_pressed", a => false);
                runtime.Create("o_bg");
                runtime.Create("o_story_tint");
                var conductor = runtime.Create("o_cutsceneConductor");
                runtime.Create("oCoroutineManager");
                for (int frame = 1; frame <= 180; frame++) {
                    runtime.Step(frame / 60d, 1d / 60);
                }
                var textbox = GmlRuntime.Member(runtime.global, "textbox") as GmlObject;
                Console.WriteLine("Original conductor location: " + GmlRuntime.String(conductor["location"]));
                Console.WriteLine("Original dialogue: " + GmlRuntime.String(GmlRuntime.Member(textbox, "feedstr")));
                var frameBox = runtime.instances.Single(instance => !instance.destroyed && instance.type == "o_textbox");
                double y = GmlRuntime.Number(frameBox["y"]);
                Console.WriteLine("Original textbox animation final Y: "+y);
                double lines = GmlRuntime.Number(frameBox["linecount"]);
                double expectedY = 162 - Math.Max(2, Math.Min(10, lines)) * 10;
                Console.WriteLine("Unresolved episode startup calls: " + string.Join(", ", runtime.missing.OrderBy(s => s)));
                if (runtime.missing.Count > 0 || textbox == null ||
                    GmlRuntime.String(textbox["feedstr"]) != "The Tanegashima Precinct." || Math.Abs(y-expectedY)>.001)
                    Environment.ExitCode = 1;
            }
        }
        catch (Exception error)
        {
            Console.WriteLine("FAIL: " + error);
            Environment.ExitCode = 1;
        }
    }
}
