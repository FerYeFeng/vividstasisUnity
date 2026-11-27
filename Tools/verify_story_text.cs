using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class StoryTextVerification
{
    static int checks;
    static void Check(bool value, string label)
    {
        checks++;
        if (!value) throw new Exception(label);
    }
    public static void Main(string[] args)
    {
        try
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var library = serializer.Deserialize<GmlLibrary>(File.ReadAllText(args[0]));
            var nodes = library.nodes.Select(n => new GmlNode { op = n.op, text = n.text, number = n.number }).ToArray();
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].nodes = library.nodes[i].children.Select(id => nodes[id]).ToArray();
            foreach (var entry in library.globals) entry.ast = nodes[entry.root];
            foreach (var definition in library.objects)
                foreach (var entry in definition.events) entry.ast = nodes[entry.root];
            var runtime = new GmlRuntime(library);
            runtime.BindNative("mouse_check_button", a => false);
            runtime.MeasureText = (font, text) => text.Length * 5d;
            var caller = new GmlObject { type = "verification" };
            runtime.AppendKeyboardInput("A\U0001F600");
            runtime.AppendKeyboardInput("\bB");
            Check(GmlRuntime.String(runtime.Invoke("ReadKeyboard",caller))=="AB",
                "keyboard text is shared across instances and backspace retains whole characters");
            runtime.Invoke("ResetKeyboard",caller);
            Check(runtime.KeyboardString=="","original keyboard_string reset clears host text input");
            runtime.SpriteSize=name=>new UnityEngine.Vector2(100,80);
            runtime.Invoke("DrawingProbe",caller);
            runtime.Draw();
            var crop=runtime.draws.Single(command=>command.kind=="sprite" && command.texture=="probe");
            Check(crop.colorMask==14 && crop.frame==2 && Math.Abs(crop.uv.x-.1)<.00001 &&
                Math.Abs(crop.uv.y-.375)<.00001 && Math.Abs(crop.points[2].x-85)<.00001 &&
                Math.Abs(crop.points[2].y-96)<.00001,
                "original scaled jacket crop retains UV bounds, opacity and RGB-only write mask");
            var surface=runtime.draws.Single(command=>command.kind=="surface");
            Check(surface.colorMask==15 && Math.Abs(surface.points[2].x-45)<.00001 &&
                Math.Abs(surface.uv.width-.125)<.00001,
                "surface crop uses surface dimensions and restores the previous write mask");
            var label=runtime.draws.Single(command=>command.kind=="text");
            Check(label.verticalAlignment==1 && label.lineAdvance==12 && label.text=="ABCD\nEFGH",
                "wrapped labels use measured width and retain original vertical alignment and line spacing");
            caller["x"] = 10d; caller["y"] = 20d;
            var drawer = (GmlObject)runtime.Invoke(runtime.global["MakeDrawer"], caller,
                "A`c{red}B`e{jitter}C`rD``E");
            Check(GmlRuntime.String(drawer["fullText"]) == "ABCD`E", "literal text and escaped backtick preserved");
            Check(GmlRuntime.Number(drawer["maxCharacters"]) == 6, "markup excluded from character count");
            Check(GmlRuntime.Truth(drawer["gradual"]), "constructor methods chain on the new drawer");
            Check(!caller.ContainsKey("gradual"), "drawer methods do not write into the caller");
            var comps = (List<object>)drawer["comps"];
            var colored = comps.First(c => GmlRuntime.String(GmlRuntime.Member(c, "txt")) == "B");
            Check(GmlRuntime.Number(GmlRuntime.Member(colored, "color")) == 255, "original red packed color");
            var jitter = comps.First(c => GmlRuntime.String(GmlRuntime.Member(c, "txt")) == "C");
            Check(GmlRuntime.String(GmlRuntime.Member(jitter, "effect")) == "jitter", "original jitter effect retained");
            var reset = comps.First(c => GmlRuntime.String(GmlRuntime.Member(c, "txt")).StartsWith("D"));
            Check(GmlRuntime.Number(GmlRuntime.Member(reset, "color")) == 16777215 &&
                GmlRuntime.String(GmlRuntime.Member(reset, "effect")) == "normal", "original reset color and effect");
            var next = (GmlFunction)drawer["next"];
            Check(!GmlRuntime.Truth(runtime.Invoke(next, drawer)), "first reveal tick is incomplete");
            Check(GmlRuntime.Number(drawer["cursor"]) == 1, "original reveal advances one character");
            for (int i = 0; i < 5; i++) runtime.Invoke(next, drawer);
            Check(GmlRuntime.Number(drawer["cursor"]) == 6 &&
                GmlRuntime.Truth(runtime.Invoke(next, drawer)), "original reveal completes at visible character count");
            var wrapped = (GmlObject)runtime.Invoke(runtime.global["MakeDrawer"], caller, "AB CD EF");
            Check(GmlRuntime.Number(wrapped["lineCount"]) == 2, "word wrapping uses original lookahead and measured width");
            var multiline = (GmlObject)runtime.Invoke(runtime.global["MakeDrawer"], caller, "A\nB");
            Check(GmlRuntime.Number(multiline["lineCount"]) == 2, "explicit newline keeps original line count");
            var chinese = (GmlObject)runtime.Invoke(runtime.global["MakeDrawer"], caller,
                "\u4e2d\u6587\u6ca1\u6709\u7a7a\u683c\u4e5f\u5fc5\u987b\u6362\u884c\u3002");
            Check(GmlRuntime.Number(chinese["lineCount"]) >= 3, "Chinese text wraps without spaces");
            foreach (var component in (List<object>)chinese["comps"])
                Check(GmlRuntime.Number(GmlRuntime.Member(component, "_x")) +
                    GmlRuntime.String(GmlRuntime.Member(component, "txt")).Length * 5 <= 25,
                    "A Chinese rich text component exceeds its measured bounds");
            string rich = "\u4e2d\u6587`c{red}\u6362\u884c`e{jitter}\u6548\u679c\u4fdd\u7559\u3002`r\u7ed3\u675f";
            var pages = NarrativeTextLayout.Pages(rich, 20, 2, text => text.Length * 5);
            Check(pages.Count >= 2 && pages[1].Contains("`c{red}"),
                "A later dialogue page preserves the original color state");
            foreach (string page in pages)
                foreach (string line in page.Split('\n'))
                    Check(System.Text.RegularExpressions.Regex.Replace(line, @"`[a-z]\{[^}]*\}|`r", "").Length * 5 <= 20,
                        "A translated page exceeds the dialogue width");
            runtime.GameplayContext = false;
            runtime.Step(.5, .5); runtime.Draw();
            Check(!runtime.draws.Any(command => command.owner == "background-particles" ||
                command.owner == "lane-hit-particles"), "Story renders no gameplay diamonds or hit particles");
            var portrait = runtime.Create("obj_storyportrait", 30, 40);
            runtime.Invoke(runtime.global["CallPortrait"], caller, portrait);
            Check(GmlRuntime.Number(portrait["x"]) == 77 && GmlRuntime.Number(portrait["y"]) == 88 &&
                GmlRuntime.String(portrait["portrait"]) == "sat_neutral", "original portrait methods bind their receiver");
            Check(GmlRuntime.Number(caller["x"]) == 10 && GmlRuntime.Number(caller["y"]) == 20,
                "portrait call leaves conductor position unchanged");
            var explicitOwner = runtime.Create("obj_storyportrait");
            var method = (GmlFunction)portrait["setPosition"];
            portrait["explicit"] = new GmlFunction { parameters = method.parameters, body = method.body,
                closure = method.closure, bound = explicitOwner };
            runtime.Invoke(runtime.global["ChangeExplicit"], caller, portrait);
            Check(GmlRuntime.Number(explicitOwner["x"]) == 55 && GmlRuntime.Number(portrait["x"]) == 77,
                "explicit method receiver is preserved");
            var song = new Dictionary<string, object> { { "difficulty_display_2", "14+" } };
            Check(GmlRuntime.String(runtime.Invoke(runtime.global["FormatLevel"], caller, song, 1d)) == "Level 14+",
                "nested original interpolation evaluates expressions");
            Check(GmlRuntime.String(runtime.Invoke(runtime.global["FormatBlack"], caller, "Time.")) == "`c{black}Time.",
                "escaped original color tag survives interpolation");
            var packet = (GmlObject)runtime.Invoke(runtime.global["MakePacket"], caller, 12d);
            Check(GmlRuntime.Number(packet["value"]) == 12 && GmlRuntime.Truth(packet["ready"]),
                "inherited constructor initializes the same instance");
            var present = (List<object>)runtime.Invoke(runtime.global["Coalesce"], caller, 0d);
            Check(present.Select(GmlRuntime.Number).SequenceEqual(new[] { 0d, 0d, 0d }),
                "null coalescing preserves zero and skips fallback side effects");
            var absent = (List<object>)runtime.Invoke(runtime.global["Coalesce"], caller, new object[] { null });
            Check(absent.Select(GmlRuntime.Number).SequenceEqual(new[] { 99d, 99d, 2d }),
                "null coalescing and assignment evaluate fallback only for undefined values");
            Check(GmlRuntime.Number(runtime.Invoke(runtime.global["StaticCounter"], caller)) == 1 &&
                GmlRuntime.Number(runtime.Invoke(runtime.global["StaticCounter"], caller)) == 2,
                "function static variables initialize once and persist across calls");
            var firstBox = (GmlObject)runtime.Invoke(runtime.global["MakeStaticBox"], caller);
            var secondBox = (GmlObject)runtime.Invoke(runtime.global["MakeStaticBox"], caller);
            Check(ReferenceEquals(firstBox["increment"], secondBox["increment"]) &&
                GmlRuntime.Number(runtime.Invoke(firstBox["increment"], firstBox)) == 1 &&
                GmlRuntime.Number(runtime.Invoke(secondBox["increment"], secondBox)) == 2,
                "constructor static methods and their static storage are shared across instances");
            Check(GmlRuntime.Number(runtime.Invoke(runtime.global["DefaultFirst"], caller, 2d)) == 2 &&
                GmlRuntime.Number(runtime.Invoke(runtime.global["DefaultFirst"], caller, 3d)) == 9,
                "an earlier default label does not override a matching switch case");
            var equality = typeof(GmlRuntime).GetMethod("Binary",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Check(!GmlRuntime.Truth(equality.Invoke(runtime, new object[] { "==", new GmlFunction(), new GmlFunction() })),
                "distinct original functions do not share switch cases");
            Check(!GmlRuntime.Truth(equality.Invoke(runtime, new object[] { "==", new List<object>(), new List<object>() })),
                "distinct original arrays compare by identity");
            Check(ReferenceEquals(GmlRuntime.Member(caller, "id"), caller),
                "original instance id resolves to the actual tween target");
            Check(GmlRuntime.Truth(runtime.Invoke("is_nan", caller, double.NaN)) &&
                !GmlRuntime.Truth(runtime.Invoke("is_nan", caller, 1d)),
                "original tween NaN validation distinguishes real numbers");
            runtime.OriginalEventTiming = true;
            runtime.global["op_textsfx"] = false;
            runtime.global["story_paused"] = false;
            runtime.global["skip"] = false;
            bool confirm = false;
            runtime.BindNative("input_check_pressed", a => confirm);
            var handler = runtime.Create("obj_textboxHandler");
            handler["feedstr"] = "ABC";
            runtime.RunEvent(handler, "Other_10");
            var timedDrawer = (GmlObject)handler["drawer"];
            runtime.Step(.01, .01);
            Check(GmlRuntime.Number(timedDrawer["cursor"]) == 0, "original 20ms timer does not reveal early");
            runtime.Step(.02, .01);
            Check(GmlRuntime.Number(timedDrawer["cursor"]) == 1, "original timer invokes the owning textbox");
            runtime.global["story_paused"] = true;
            for (int i = 3; i <= 6; i++) runtime.Step(i * .01, .01);
            Check(GmlRuntime.Number(timedDrawer["cursor"]) == 1, "original pause blocks timer-based reveal");
            runtime.global["story_paused"] = false;
            for (int i = 7; i <= 10; i++) runtime.Step(i * .01, .01);
            Check(GmlRuntime.Number(timedDrawer["cursor"]) == 3 && GmlRuntime.Truth(handler["done"]),
                "original timer marks text done and destroys itself");
            runtime.Step(.12, .02);
            Check(GmlRuntime.Number(timedDrawer["cursor"]) == 3, "destroyed original timer does not run again");
            confirm = true;
            runtime.Step(.13, .01);
            Check(GmlRuntime.Truth(handler["confirmed"]), "original confirm advances completed text");
            confirm = false;
            var skipped = runtime.Create("obj_textboxHandler");
            skipped["feedstr"] = "ABCDE";
            runtime.RunEvent(skipped, "Other_10");
            confirm = true;
            runtime.Step(.14, .01);
            Check(!GmlRuntime.Truth(skipped["confirmed"]) &&
                GmlRuntime.Number(GmlRuntime.Member(skipped["drawer"], "cursor")) == 5,
                "first confirm reveals original text without advancing the dialogue");
            runtime.Step(.16, .02);
            Check(GmlRuntime.Truth(skipped["done"]) && GmlRuntime.Truth(skipped["confirmed"]),
                "second confirm advances after original reveal completion");
            confirm = false;
            var paged = runtime.Create("obj_textboxHandler");
            paged["feedstr"] = new string('\u4e2d', 700);
            runtime.RunEvent(paged, "Other_10");
            Check(((List<object>)paged["unity_pages"]).Count == 2,
                "Long dialogue is split into pages within the original ten-line frame");
            confirm = true;
            runtime.RunEvent(paged, "Step_0");
            Check(!GmlRuntime.Truth(paged["confirmed"]) && GmlRuntime.Number(paged["unity_page"]) == 0,
                "First confirm reveals the page instead of skipping its remaining text");
            runtime.Invoke("FinishBox", caller, paged);
            runtime.RunEvent(paged, "Step_0");
            Check(!GmlRuntime.Truth(paged["confirmed"]) && GmlRuntime.Number(paged["unity_page"]) == 1 &&
                GmlRuntime.Number(GmlRuntime.Member(paged["drawer"], "cursor")) == 0,
                "Confirm moves to the next page without advancing the story coroutine");
            runtime.Invoke("FinishBox", caller, paged);
            runtime.RunEvent(paged, "Step_0");
            Check(GmlRuntime.Truth(paged["confirmed"]), "Only the last page confirms the original dialogue");
            confirm = false;
            var automatic = runtime.Create("obj_textboxHandler");
            automatic["feedstr"] = new string('\u4e2d', 700);
            runtime.RunEvent(automatic, "Other_10");
            runtime.Invoke("FinishBox", caller, automatic);
            Check(!GmlRuntime.Truth(runtime.Invoke("AutoPage", caller, automatic)) &&
                GmlRuntime.Number(automatic["unity_page"]) == 1,
                "Automatic dialogue waits for every translated page");
            runtime.Invoke("FinishBox", caller, automatic);
            Check(GmlRuntime.Truth(runtime.Invoke("AutoPage", caller, automatic)),
                "Automatic dialogue completes after its last translated page");
            var fullscreen = runtime.Create("o_fullscreen_textbox");
            runtime.Invoke(GmlRuntime.Member(fullscreen, "addMessage"), fullscreen, new string('\u4e2d', 1000), 1d);
            Check(((List<object>)fullscreen["unity_pages"]).Count == 2,
                "Fullscreen translated dialogue is paginated to its own viewport height");
            runtime.Invoke("FinishBox", caller, fullscreen);
            confirm = true;
            runtime.global["story_paused"] = true;
            runtime.RunEvent(fullscreen, "Step_0");
            Check(GmlRuntime.Number(fullscreen["unity_page"]) == 0,
                "Pause prevents fullscreen translated page advancement");
            runtime.global["story_paused"] = false;
            runtime.RunEvent(fullscreen, "Step_0");
            Check(GmlRuntime.Number(fullscreen["unity_page"]) == 1 && !GmlRuntime.Truth(fullscreen["confirmed"]),
                "Fullscreen confirm advances a page without confirming the full dialogue");
            var fullDrawer = (GmlObject)fullscreen["currentDrawer"];
            fullDrawer["cursor"] = fullDrawer["maxCharacters"];
            runtime.Draw();
            var fullText = runtime.draws.Where(command => command.owner == "o_fullscreen_textbox" &&
                command.kind == "text" && !string.IsNullOrEmpty(command.text)).ToArray();
            Check(fullText.Length > 0 && fullText.All(command => command.points[0].y >= 29 &&
                command.points[0].y + 10 <= 180),
                "Fullscreen history stays within the visible dialogue viewport");
            runtime.Invoke("FinishBox", caller, fullscreen);
            Check(GmlRuntime.Truth(runtime.Invoke(GmlRuntime.Member(fullscreen, "finishedLine"), fullscreen, true)),
                "Fullscreen automatic playback completes only after the last page");
            confirm = false;
            var pause = runtime.Create("o_story_pause");
            pause["active"] = false;
            ((List<object>)pause["alarm"])[1] = 35d;
            for (int i = 0; i < 34; i++) runtime.Step(.2 + i / 60d, 1d / 60);
            Check(!GmlRuntime.Truth(pause["active"]), "original pause input stays blocked for 34 frames");
            runtime.Step(.2 + 34 / 60d, 1d / 60);
            Check(GmlRuntime.Truth(pause["active"]), "original pause alarm enables input on frame 35");
            runtime.Step(1, .01);
            runtime.Invoke(drawer["draw"], drawer, 0d, 0d);
            Check(Math.Abs(GmlRuntime.Number(drawer["timeElapsed"]) - .01) < 1e-9,
                "original animated text receives delta_time in microseconds");
            Check(runtime.missing.Count == 0, "unsupported original calls: " + string.Join(", ", runtime.missing));
            Console.WriteLine("PASS: " + checks + " original narrative execution checks.");
        }
        catch (Exception error)
        {
            Console.WriteLine("FAIL: " + error);
            Environment.ExitCode = 1;
        }
    }
}
