using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        public const double OriginalFrom = 573613;
        public sealed class Tween
        {
            public Dictionary<string, object> target;
            public string property, ease;
            public double start, duration, from, to;
            public bool ui;
        }
        public sealed class Callback
        {
            public GmlObject self;
            public object function;
            public object[] args;
            public double start;
        }
        readonly List<Tween> tweens = new List<Tween>();
        readonly List<Callback> callbacks = new List<Callback>();
        public readonly List<GmlDraw> draws = new List<GmlDraw>();
        int cursor;
        EffectProgram program;
        string drawShader;
        Dictionary<string, double[]> uniforms = new Dictionary<string, double[]>();
        readonly Dictionary<string, Dictionary<string, double[]>> shaderUniforms =
            new Dictionary<string, Dictionary<string, double[]>>();
        Color drawColor = Color.white;
        float drawAlpha = 1;
        int alignment;
        string drawFont = "fnt_phosphor";
        double drawingDepth;

        public static readonly string[] GlobalMods = {
            "unknown","prx","prxb","prxc","pry","pryb","pryc","prsx","pra","przm","przmb",
            "przx","przy","prrx","prry","prrz","prrzb","shxs","shxp","shxa","shys","shyp","shya",
            "scrollspeed","noterot","velocity","spinradius","spiny","spinx","driven","beat","wave","hom",
            "boost_distance","boost_time","yoffset","notealp","przmc","prxd","pryd","prct","prcb",
            "prcl","prcr","prvib","shct","shft","shcb","shfb","shcl","shfl","shcr","shfr",
            "scrollind0","scrollind1","scrollind2","scrollind3","scrollind4","scrollind5","scrollind6",
            "drawdist","pburstleft","pburstright","particlexpower","particleypower","uialpha",
            "fx_contrast","fx_chroma_distort","fx_film","fx_glow","fx_particleglow","pburstspeed","freeze","drawuntil"
        };
        public bool Multiplayer { get; set; }
        public Dictionary<string, object> InitialGlobals { get; set; }
        public void Start(Chart chart, Song song, ChartInfo difficulty, double speed)
        {
            global["songname"] = song.title; global["df_load"] = difficulty.difficulty;
            global["song_id_last"] = 0d;
            global["default_font"] = "fnt_phosphor";
            global["gamefps"] = 60d;
            global["lastDevice"] = 0d;
            global["op_minusscore"] = 1d;
            global["minusscore"] = 1010000d;
            global["accuracy"] = new Dictionary<string, object> { { "value", 100d } };
            global["x_accuracy"] = new Dictionary<string, object> { { "value", 100d } };
            global["op_bgparticles"] = 1d; global["op_particles"] = 0d;
            global["op_hitsound_ticks"] = false; global["op_autoplay"] = false;
            global["op_text_judgements"] = true;
            global["op_mod_judgement"] = 2d; global["op_mod_earlyplus"] = 1d;
            global["obscure_info"] = false; global["fade_in_track"] = false;
            global["decrypt_mode"] = new Dictionary<string, object> { { "bossfx", true } };
            global["paused"] = false;
            OriginalOptions.ApplyGlobals(this);
            global["multiplayerLobby"] = Multiplayer ? 1d : 0d;
            if (Multiplayer) global["op_autoplay"] = false;
            if (InitialGlobals != null)
                foreach (var entry in InitialGlobals) global[entry.Key] = entry.Value;
            cc["song_speed"] = 1d; cc["mod_scrollspeed"] = speed / 5 + 1;
            cc["ORIGINAL_FROM"] = OriginalFrom;
            cc["bpm"] = 120d; cc["bps"] = 2d;
            foreach (string name in GlobalMods) if (!cc.ContainsKey("mod_" + name)) cc["mod_" + name] = 0d;
            foreach (string name in new[] { "velocity", "notealp", "uialpha", "bgalph", "scorealph", "holdoverlayalpha",
                "scrollind0","scrollind1","scrollind2","scrollind3","scrollind4","scrollind5","scrollind6","pburstspeed" })
                cc["mod_" + name] = 1d;
            cc["mod_boost_time"] = 300d; cc["mod_drawuntil"] = double.PositiveInfinity;
            cc["mod_fx_contrast"] = 1d; cc["mod_fx_particleglow"] = .5d;
            cc["bpmlist"] = (chart.bpms ?? Array.Empty<BpmPoint>()).Select(b => (object)new Dictionary<string, object> {
                { "start_time", b.time }, { "start_beat", b.beat }, { "bpm", b.bpm } }).ToList();
            string requestedRoom=String(Member(global,"gameplay_room"));
            room = string.IsNullOrEmpty(requestedRoom)?SongRoom(song.title):requestedRoom;
            LoadRoom();
            CreateSpecialGimmick();
            SetupCoreDrawing(chart);
            program = chart.effects;
            if (song.title == "ASTELLION" || song.title == "SUPERNOVA") program = null;
            if (program == null) return;
            InitializeChartController(program);
        }
        void InitializeChartController(EffectProgram program)
        {
            controller = CreateChartController(program.controller);
            controller["shouldPixelate"] = true;
            if (!controller.ContainsKey("proxyMode00")) controller["proxyMode00"] = false;
            controller["aft"] = controller["pixelated_topscreen"] = controller["aftsprite"] = -1d;
            controller["main_shader"] = -1d;
            controller["i_matrix"] = Matrix4x4.identity;
            controller["MToOrigin"] = Matrix4x4.Translate(new Vector3(-47,-82));
            controller["MFromOrigin"] = Matrix4x4.identity;
            string[] shaderKeys = { "Time","Texel","xspd","xamp","xperiod","yspd","yamp","yperiod","ct","ft","cb","fb","cl","fl","cr","fr" };
            string[] shaderFields = { "uTime","uTexel","uXSpd","uXAmp","uXPer","uYSpd","uYAmp","uYPer","uCt","uFt","uCb","uFb","uCl","uFl","uCr","uFr" };
            for (int i = 0; i < shaderKeys.Length; i++)
                if (!controller.ContainsKey(shaderFields[i])) controller[shaderFields[i]] = shaderKeys[i];
            for (int i = 0; i < program.proxies; i++)
            {
                var proxy = new GmlObject { type = "obj_gimmick_proxy" };
                foreach (string field in GlobalMods) proxy[field] = 0d;
                foreach (string field in new[] { "przm", "przmb", "przmc", "przx", "przy" }) proxy[field] = 1d;
                proxy["prct"] = .08; proxy["prcl"] = proxy["prcr"] = .35;
                proxy["shxs"] = proxy["shys"] = .2; proxy["shxp"] = proxy["shyp"] = 10d;
                proxies.Add(proxy);
            }
            controller["proxies"] = proxies.Cast<object>().ToList();
            controller["proxyCount"] = (double)proxies.Count;
        }
        GmlObject CreateChartController(string type) =>
            instances.FirstOrDefault(instance => !instance.destroyed && instance.type == type) ??
                Create(type, 0, 0, 2);
        void CreateSpecialGimmick()
        {
            string type = room switch
            {
                "scene_gameplay_extendnova" => "obj_extendnova_gimmick",
                "scene_gameplay_plaudite" => "obj_plaudite_gimmick",
                "scene_gameplay_stopmotion" => "obj_stopmotion_gimmick",
                "scene_gameplay_starcrashers" => "obj_starcrashers_gimmick",
                _ => null
            };
            if (!string.IsNullOrEmpty(type) && definitions.ContainsKey(type) &&
                !instances.Any(o => !o.destroyed && o.type == type))
                Create(type, 0, 0, -100);
        }
        static string SongRoom(string name)
        {
            switch (name)
            {
                case "Options": return "scene_gameplay_opt";
                case "CITY RIDE IN THE JUNGLE": return "scene_gameplay_shw_hao";
                case "Faux Real (VIVID REDUX)": return "scene_gameplay_shw_faux";
                case "Last Wish (vivid/stasis ver.)": return "scene_gameplay_lastwish";
                case "acta est fabula, plaudite": return "scene_gameplay_plaudite";
                case "Angelstar": return "scene_gameplay_angelstar";
                case "Scarlet Death": case "Evaniscentia": return "scene_gameplay_scarletdeath";
                case "STARCRASHERS": return "scene_gameplay_starcrashers";
                case "SEKAISEN::OBSERVER": case "eachother": return "scene_gameplay_sekaisen";
                case "SUPERNOVA ~Life Cycle of a Star~": return "scene_gameplay_extendnova";
                default: return "scene_gameplay";
            }
        }
        public void Step(double songTime, double elapsed)
        {
            surfaceFrame++;
            foreach (var name in deletedSprites) generatedSprites.Remove(name);
            deletedSprites.Clear();
            time = songTime * 1000; delta = elapsed;
            cc["currentms"] = time; cc["cpos"] = songTime;
            cc["delta_s"] = elapsed; cc["delta_ms"] = elapsed * 1000; cc["timediff"] = elapsed;
            beat = BeatAt(songTime);
            cc["currentbeataccurate"] = beat;
            StepStoryTint();
            if (program != null)
            {
                while (cursor < program.mods.Length && program.mods[cursor].beat <= beat)
                {
                    var mod = program.mods[cursor++];
                    double start = TimeAt(mod.beat) * 1000;
                    double duration = mod.duration * 60000 / BpmAt(mod.beat);
                    string name = mod.id < 128 ? GlobalMods[mod.id] :
                        extraNames.TryGetValue(mod.id, out var extra) ? extra : "";
                    if (name == "") { missing.Add("mod:" + mod.id); continue; }
                    if (mod.id >= 128 && extraCallbacks.TryGetValue(mod.id, out var function) && function != null)
                    {
                        Invoke(function, controller, start, duration, mod.from, mod.to, EaseName(mod.ease));
                        if (extraEndCallbacks.TryGetValue(mod.id, out var end) && end != null)
                            callbacks.Add(new Callback { self = controller, start = start + duration,
                                function = end, args = new object[] { start, duration, mod.from, mod.to, EaseName(mod.ease) } });
                    }
                    else if (name == "pburstleft" || name == "pburstright")
                        BurstBackground(name == "pburstright", mod.to);
                    else if (name == "freeze")
                    {
                        cc["mod_freeze"] = mod.from == 0 ? 0d : start;
                        callbacks.Add(new Callback { self = cc, start = start + duration,
                            function = (GmlNative)((_, __) => cc["mod_freeze"] = mod.to == 0 ? 0d : start - duration),
                            args = Array.Empty<object>() });
                    }
                    else
                    {
                        var target = mod.proxy >= 0 && mod.proxy < proxies.Count ? proxies[mod.proxy] : cc;
                        tweens.Add(new Tween { target = target, property = (mod.proxy >= 0 ? "" : "mod_") + name,
                            start = start, duration = duration, from = mod.from, to = mod.to, ease = EaseName(mod.ease) });
                    }
                }
            }
            for (int i = 0; i < callbacks.Count;)
            {
                var callback = callbacks[i];
                if (callback.start > time) { i++; continue; }
                callbacks.RemoveAt(i);
                Invoke(callback.function, callback.self, callback.args);
            }
            for (int i = 0; i < tweens.Count;)
            {
                var tween = tweens[i];
                if (tween.ui) tween.start -= elapsed * 1000;
                double age = tween.ui ? -tween.start : time - tween.start;
                if (age < 0) { i++; continue; }
                // The original tween engine samples this sentinel when the tween starts.
                if (tween.from == OriginalFrom)
                    tween.from = Number(Member(tween.target, tween.property));
                tween.target[tween.property] = EaseByName(tween.ease, age, tween.from, tween.to - tween.from, tween.duration);
                if (age >= tween.duration) tweens.RemoveAt(i); else i++;
            }
            if (program != null && controller != null)
                foreach (var frame in program.perFrame)
                    if (beat > frame.begin && beat < frame.end)
                        Invoke(Member(Member(controller, "funcs"), frame.function), controller, beat);
            var frameInstances = instances.ToArray();
            if (OriginalEventTiming)
            {
                foreach (var instance in frameInstances) RunEvent(instance, "Step_1");
                StepAlarms(frameInstances);
                StepTimeSources(elapsed);
                foreach (var instance in frameInstances) RunEvent(instance, "Step_0");
                foreach (var instance in frameInstances) RunEvent(instance, "Step_2");
            }
            foreach (var instance in frameInstances)
            {
                if (instance.destroyed || instance.inactive || instance == cc) continue;
                if (!OriginalEventTiming)
                {
                    RunEvent(instance, "Step_1");
                    RunEvent(instance, "Step_0");
                    RunEvent(instance, "Step_2");
                }
                if (instance.TryGetValue("image_index", out var index))
                    instance["image_index"] = Number(index) + Number(Member(instance, "image_speed")) * elapsed *
                        (SpritePlayback?.Invoke(String(Member(instance,"sprite_index"))) ?? 0);
            }
            instances.RemoveAll(o => o.destroyed);
            if (layers.TryGetValue("FX_film", out var film)) film["visible"] = Mod("fx_film") != 0;
            StepStories();
            StepLayers(elapsed);
            StepExplorationCamera();
            if (GameplayContext) UpdateParticles(elapsed);
        }
        public double BeatAt(double seconds)
        {
            var list = Member(cc, "bpmlist") as List<object>;
            if (list == null || list.Count == 0) return seconds / 2;
            var point = list[0];
            foreach (var p in list) { if (Number(Member(p, "start_time")) > seconds) break; point = p; }
            double bpm = Number(Member(point, "bpm"));
            cc["bpm"] = bpm; cc["bps"] = bpm / 60;
            return Number(Member(point, "start_beat")) + (seconds - Number(Member(point, "start_time"))) * bpm / 60;
        }
        public double TimeAt(double requestedBeat)
        {
            var list = Member(cc, "bpmlist") as List<object>;
            if (list == null || list.Count == 0) return requestedBeat * 2;
            var point = list[0];
            foreach (var p in list) { if (Number(Member(p, "start_beat")) > requestedBeat) break; point = p; }
            return Number(Member(point, "start_time")) + (requestedBeat - Number(Member(point, "start_beat"))) *
                60 / Number(Member(point, "bpm"));
        }
        public double BpmAt(double requestedBeat)
        {
            var list = Member(cc, "bpmlist") as List<object>;
            if (list == null || list.Count == 0) return 30;
            var point = list[0];
            foreach (var p in list) { if (Number(Member(p, "start_beat")) > requestedBeat) break; point = p; }
            return Number(Member(point, "bpm"));
        }
        public double NoteX(double milliseconds)
        {
            double x = 0;
            if (Mod("beat") != 0)
            {
                double shifted = beat + .3, sign = shifted % 2 < 1 ? 1 : -1;
                shifted %= 1;
                if (shifted < .7)
                {
                    double amount = shifted < .3 ? Math.Pow(shifted / .3, 2) :
                        1 - Math.Pow(1 - (1 - (shifted - .3) / .4), 2);
                    x += Mod("beat") / 100 * 11 * amount * sign * Math.Sin(milliseconds / 60 + Math.PI / 2);
                }
            }
            return x;
        }
        public double TargetY => 144 - Mod("driven") * Number(Member(cc, "bps")) * Mod("scrollspeed", 3) * Mod("velocity", 1) * 22;
        public double NoteY(double milliseconds, int lane)
        {
            double y = 144 - ((milliseconds - Mod("yoffset")) * .1 + Mod("driven") * Number(Member(cc, "bps")) * 22) *
                Mod("scrollspeed", 3) * Mod("scrollind" + lane, 1) * Mod("velocity", 1) -
                Mod("wave") * .2 * Math.Sin(milliseconds * .006578947368421052);
            double boost = Mod("boost_time");
            return boost != 0 ? y + Mod("boost_distance") * (Math.Pow(Math.Max(0,1-milliseconds/boost),3)-1) :
                y - Mod("boost_distance");
        }
        public void Draw(bool replayIntermediate = false)
        {
            bool replayNova=replayIntermediate && room=="scene_gameplay_extendnova";
            draws.Clear();
            draws.AddRange(pendingDraws); pendingDraws.Clear();
            insideDraw = true;
            drawMatrix = Matrix4x4.identity; surfaceTarget = null;
            foreach (var obj in instances.OrderByDescending(o => Number(Member(o, "depth"))).ToArray())
            {
                if (obj == cc || obj.destroyed || obj.inactive ||
                    obj.TryGetValue("visible",out var visible) && !Truth(visible)) continue;
                string layer = String(Member(obj, "room_layer"));
                if (layer != "" && !Truth(Member(Layer(layer), "visible"))) continue;
                // In extendnova these two original Draw events only emit notes.
                // Other rooms can change skins here, so keep their events during replay.
                if (replayNova && ReplayOnlyDrawing(obj)) continue;
                drawColor = Color.white; drawAlpha = 1; drawShader = null; uniforms.Clear();
                drawingDepth = Number(Member(obj, "depth"));
                drawingOwner = obj.type;
                if (obj.TryGetValue("sprite_index", out var sprite) && !string.IsNullOrEmpty(String(sprite)) &&
                    !HasEvent(obj.type, "Draw_0"))
                    DrawSelf(obj);
                drawPhase = 0; RunEvent(obj, "Draw_0"); RunEvent(obj,"Draw_73");
            }
            drawPhase = 0;
            if (GameplayContext && !replayNova) DrawParticles();
            if(!replayNova) DrawLayers();
            // Original Draw GUI Begin (74), Draw GUI (64), then Draw GUI End (75).
            foreach (int phase in new[] { 74, 64, 75 })
            {
                drawPhase = phase;
                foreach(var obj in instances.OrderByDescending(o => Number(Member(o,"depth"))).ToArray()) {
                    if(obj==cc || obj.destroyed || obj.inactive ||
                        obj.TryGetValue("visible",out var guiVisible) && !Truth(guiVisible)) continue;
                    if(replayNova && ReplayOnlyDrawing(obj)) continue;
                    drawingDepth=Number(Member(obj,"depth"));
                    drawingOwner=obj.type;
                    RunEvent(obj,"Draw_"+phase);
                    if (!replayNova && phase == 64 && obj.type == "o_textbox") DrawStory();
                }
                if (!replayNova && phase == 64 && !instances.Any(o => !o.destroyed && !o.inactive && o.type == "o_textbox"))
                    DrawStory();
            }
            if (GameplayContext && !replayNova) {
                drawPhase = 64;
                DrawGameplayIndicators();
            }
            drawPhase = 0; insideDraw = false;
            if(!replayNova) {
                ProjectExploration();
                CollectSurfaceSnapshots();
            }
        }
        bool ReplayOnlyDrawing(GmlObject obj)
        {
            // These extendnova events only draw or set renderer state in the
            // original scripts. Stateful combo, textbox and lane events still run.
            return obj==noteRenderer || obj==heldRenderer ||
                obj.type=="o_extnova_whiteend" || obj.type=="o_extnova_slash_renderer" ||
                obj.type=="o_songgameplay_particlesystem";
        }
        static double Arg(object[] a, int i, double fallback = 0) => i < a.Length ? Number(a[i]) : fallback;
        static string TextArg(object[] a, int i) => i < a.Length ? String(a[i]) : "";
        void Register(string name, Func<object[], object> function) => natives[name] = (_, args) => function(args);
        void Math1(string name, Func<double, double> function) => Register(name, a => function(Arg(a, 0)));
        void SetupNatives()
        {
            Register("mouse_wheel_up", a => MouseWheel > 0);
            Register("mouse_wheel_down", a => MouseWheel < 0);
            Math1("sin", Math.Sin); Math1("cos", Math.Cos); Math1("tan", Math.Tan);
            Math1("abs", Math.Abs); Math1("sign", x => Math.Sign(x)); Math1("floor", Math.Floor);
            Math1("ceil", Math.Ceiling); Math1("round", x => Math.Round(x, MidpointRounding.AwayFromZero));
            Math1("sqrt", Math.Sqrt); Math1("degtorad", x => x * Math.PI / 180);
            Math1("arcsin", Math.Asin); Math1("arccos", Math.Acos);
            Register("is_nan", a => double.IsNaN(Arg(a, 0)));
            Math1("radtodeg", x => x * 180 / Math.PI); Math1("dcos", x => Math.Cos(x * Math.PI / 180));
            Math1("dsin", x => Math.Sin(x * Math.PI / 180));
            Register("min", a => a.Min(Number)); Register("max", a => a.Max(Number));
            Register("clamp", a => Math.Max(Arg(a, 1), Math.Min(Arg(a, 2), Arg(a, 0))));
            Register("lerp", a => Arg(a, 0) + (Arg(a, 1) - Arg(a, 0)) * Arg(a, 2));
            Register("power", a => Math.Pow(Arg(a, 0), Arg(a, 1)));
            Register("random", a => random.NextDouble() * Arg(a, 0));
            Register("irandom", a => (double)random.Next(Math.Max(1, (int)Arg(a, 0) + 1)));
            Register("random_range", a => Arg(a, 0) + random.NextDouble() * (Arg(a, 1) - Arg(a, 0)));
            Register("irandom_range", a => (double)random.Next((int)Arg(a, 0), (int)Arg(a, 1) + 1));
            Register("random_set_seed", a => { random = new System.Random((int)Arg(a, 0)); return null; });
            Register("randomize", a => { random = new System.Random(); return null; });
            natives["randomise"] = natives["randomize"];
            Register("string", a => TextArg(a, 0)); Register("real", a => Arg(a, 0));
            Register("chr", a => char.ConvertFromUtf32((int)Arg(a, 0)));
            Register("ord", a => TextArg(a, 0).Length == 0 ? 0d : (double)char.ConvertToUtf32(TextArg(a, 0), 0));
            Register("string_pos", a => (double)(TextArg(a, 1).IndexOf(TextArg(a, 0), StringComparison.Ordinal) + 1));
            Register("string_length", a => (double)TextArg(a, 0).Length);
            Register("string_count", a => {
                string needle=TextArg(a,0), text=TextArg(a,1);
                int count=0, position=0;
                if(needle.Length==0) return 0d;
                while((position=text.IndexOf(needle,position,StringComparison.Ordinal))>=0) {
                    count++; position+=needle.Length;
                }
                return (double)count;
            });
            Register("string_delete", a => {
                string text=TextArg(a,0);
                int start=Math.Min(text.Length,Math.Max(0,(int)Arg(a,1)-1));
                return text.Remove(start,Math.Max(0,Math.Min(text.Length-start,(int)Arg(a,2))));
            });
            Register("string_digits", a => new string(TextArg(a, 0).Where(c => c >= '0' && c <= '9').ToArray()));
            Register("string_split", a => {
                int count = a.Length > 3 && Arg(a, 3) >= 0 ?
                    (int)Math.Min(int.MaxValue - 1, Arg(a, 3)) + 1 : int.MaxValue;
                return TextArg(a, 0).Split(new[] { TextArg(a, 1) }, count,
                    a.Length > 2 && Truth(a[2]) ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.None)
                    .Cast<object>().ToList();
            });
            Register("string_char_at", a => {
                string text = TextArg(a, 0); int index = (int)Arg(a, 1) - 1;
                return index >= 0 && index < text.Length ? text.Substring(index, 1) : ""; });
            Register("string_trim", a => TextArg(a, 0).Trim());
            Register("string_format", a => Arg(a, 0).ToString("F" + (int)Arg(a, 2), CultureInfo.InvariantCulture));
            Register("string_lower", a => TextArg(a, 0).ToLowerInvariant());
            Register("string_upper", a => TextArg(a, 0).ToUpperInvariant());
            Register("string_starts_with", a => TextArg(a, 0).StartsWith(TextArg(a, 1), StringComparison.Ordinal));
            Register("string_ends_with", a => TextArg(a, 0).EndsWith(TextArg(a, 1), StringComparison.Ordinal));
            Register("color_get_red", a => (double)((uint)Arg(a, 0) & 255));
            Register("color_get_green", a => (double)(((uint)Arg(a, 0) >> 8) & 255));
            Register("color_get_blue", a => (double)(((uint)Arg(a, 0) >> 16) & 255));
            Register("color_get_saturation", a => {
                uint color=(uint)Arg(a,0);
                double red=color&255, green=(color>>8)&255, blue=(color>>16)&255;
                double high=Math.Max(red,Math.Max(green,blue)), low=Math.Min(red,Math.Min(green,blue));
                return high==0 ? 0d : (high-low)/high*255;
            });
            Register("color_get_hue", a => {
                uint color=(uint)Arg(a,0);
                double red=color&255, green=(color>>8)&255, blue=(color>>16)&255;
                double high=Math.Max(red,Math.Max(green,blue)), low=Math.Min(red,Math.Min(green,blue));
                double range=high-low;
                if(range==0) return 0d;
                double hue=high==red ? (green-blue)/range : high==green ? (blue-red)/range+2 : (red-green)/range+4;
                return (hue+6)%6/6*255;
            });
            Register("color_get_value", a => {
                uint color = (uint)Arg(a, 0);
                return (double)Math.Max(color & 255, Math.Max((color >> 8) & 255, (color >> 16) & 255));
            });
            Register("string_join", a => string.Join(TextArg(a, 1), ((List<object>)a[0]).Select(String)));
            Register("string_replace_all", a => TextArg(a, 0).Replace(TextArg(a, 1), TextArg(a, 2)));
            Register("string_copy", a => {
                string text = TextArg(a, 0);
                int start = Math.Min(text.Length, Math.Max(0, (int)Arg(a, 1) - 1));
                return text.Substring(start, Math.Max(0, Math.Min((int)Arg(a, 2), text.Length - start)));
            });
            Register("array_length", a => (double)((a[0] as List<object>)?.Count ?? 0));
            Register("array_pop", a => {
                if (!(a[0] is List<object> list) || list.Count == 0) return null;
                var value = list[list.Count - 1]; list.RemoveAt(list.Count - 1); return value; });
            Register("array_delete", a => {
                if (a[0] is List<object> list) {
                    int start = Math.Max(0, (int)Arg(a, 1));
                    if (start < list.Count) list.RemoveRange(start, Math.Max(0, Math.Min((int)Arg(a, 2), list.Count - start)));
                }
                return null; });
            Register("@@array_get@@", a => a[0] is List<object> list && (int)Arg(a, 1) >= 0 && (int)Arg(a, 1) < list.Count ?
                list[(int)Arg(a, 1)] : null);
            Register("array_push", a => { if (a[0] is List<object> list) list.AddRange(a.Skip(1)); return null; });
            Register("array_insert", a => {
                if (a[0] is List<object> list) {
                    int index = (int)Arg(a, 1);
                    if (index < 0) index = Math.Max(0, list.Count + index);
                    while (list.Count < index) list.Add(0d);
                    list.InsertRange(index, a.Skip(2));
                }
                return null;
            });
            Register("array_create", a => Enumerable.Repeat(a.Length > 1 ? a[1] : 0d, (int)Arg(a, 0)).ToList());
            Register("array_contains", a => (a[0] as List<object>)?.Contains(a[1]) ?? false);
            natives["array_foreach"] = (env, a) => {
                if (a[0] is List<object> list) for (int i = 0; i < list.Count; i++) Invoke(a[1], env.self, list[i], (double)i);
                return null; };
            Register("array_resize", a => { if (a[0] is List<object> list) {
                int length = (int)Arg(a, 1); if (length < list.Count) list.RemoveRange(length, list.Count - length);
                while (list.Count < length) list.Add(0d); } return null; });
            natives["array_map"] = (env,a) => {
                var result=new List<object>();
                if(a[0] is List<object> list) {
                    int start=a.Length>2?(int)Arg(a,2):0;
                    if(start<0) start=Math.Max(0,list.Count+start);
                    int length=a.Length>3?(int)Arg(a,3):list.Count-start;
                    int direction=length<0?-1:1;
                    for(int i=start,remaining=Math.Abs(length);remaining>0 && i>=0 && i<list.Count;i+=direction,remaining--)
                        result.Add(Invoke(a[1],env.self,list[i],(double)i));
                }
                return result;
            };
            Register("weak_ref_create", a => new WeakReference(a[0]));
            Register("weak_ref_alive", a => a[0] is WeakReference reference && reference.IsAlive);
            Register("struct_exists", a => a[0] is Dictionary<string, object> map && map.ContainsKey(TextArg(a, 1)));
            Register("variable_instance_exists", a => a[0] is Dictionary<string, object> map && map.ContainsKey(TextArg(a, 1)));
            Register("variable_struct_get", a => Member(a[0], TextArg(a, 1)));
            Register("struct_get", a => Member(a[0], TextArg(a, 1)));
            Register("variable_struct_set", a => { if (a[0] is Dictionary<string, object> map) map[TextArg(a, 1)] = a[2]; return null; });
            natives["struct_set"] = natives["variable_struct_set"];
            Register("struct_get_names", a => a[0] is Dictionary<string, object> map ?
                map.Keys.Cast<object>().ToList() : new List<object>());
            natives["variable_struct_get_names"] = natives["struct_get_names"];
            Register("struct_names_count", a => a[0] is Dictionary<string, object> map ? (double)map.Count : 0d);
            natives["struct_foreach"] = (env, a) => {
                if (a[0] is Dictionary<string, object> map)
                    foreach (var pair in map.ToArray()) Invoke(a[1], env.self, pair.Key, pair.Value);
                return null;
            };
            Register("variable_global_exists", a => global.ContainsKey(TextArg(a, 0)));
            Register("variable_global_get", a => Member(global, TextArg(a, 0)));
            Register("variable_global_set", a => { global[TextArg(a,0)]=a[1]; return null; });
            Register("variable_instance_get", a => Member(a[0], TextArg(a, 1)));
            natives["variable_instance_set"] = natives["variable_struct_set"];
            natives["variable_struct_exists"] = natives["struct_exists"];
            Register("file_text_open_read", a =>
            {
                string basePath = System.IO.Path.GetFullPath(System.IO.Path.Combine(ContentFiles.Root, "Library"));
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(basePath, TextArg(a, 0)));
                if (!path.StartsWith(basePath + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new System.IO.InvalidDataException("Effect file outside library");
                return new Queue<string>(System.IO.File.ReadAllLines(path));
            });
            Register("file_text_eof", a => ((Queue<string>)a[0]).Count == 0);
            Register("file_text_readln", a => ((Queue<string>)a[0]).Dequeue());
            Register("file_text_read_string", a => ((Queue<string>)a[0]).Peek());
            Register("file_text_close", a => null);
            Register("show_error", a => throw new InvalidOperationException("Original script error: "+TextArg(a,0)));
            Register("variable_get_hash", a => a[0]);
            Register("is_undefined", a => a[0] == null);
            Register("is_array", a => a[0] is List<object>);
            Register("is_struct", a => a[0] is WeakReference || (a[0] is GmlObject obj ? obj.type == null :
                a[0] is Dictionary<string, object>));
            natives["script_execute"] = (env, a) => Invoke(a[0], env.self, a.Skip(1).ToArray());
            natives["script_execute_ext"] = (env, a) => Invoke(a[0], env.self, ((List<object>)a[1]).ToArray());
            natives["method_call"] = (env, a) => Invoke(a[0], env.self, ((List<object>)a[1]).ToArray());
            Register("game_get_speed", a => TextArg(a, 0) == "gamespeed_microseconds" ?
                1000000d / Math.Max(1, Number(Member(global, "gamefps") ?? 60d)) :
                Number(Member(global, "gamefps") ?? 60d));
            Register("input_get_keyboard", a => new[] {"D","F","J","K"}[Math.Max(0,Math.Min(3,(int)Arg(a,0)))]);
            Register("get_keycode_name", a => TextArg(a,0));
            Register("ini_open", a => null);
            Register("ini_close", a => null);
            Register("ini_read_real", a => Arg(a,2));
            Register("is_method", a => a[0] is GmlFunction || a[0] is GmlNative);
            Register("method", a => { if (Callable(a[1]) is GmlFunction f) return new GmlFunction {
                parameters = f.parameters, body = f.body, closure = f.closure, bound = a[0] as GmlObject,
                statics = f.statics, constructor = f.constructor }; return a[1]; });
            Register("NewBPMListFromOld", a =>
            {
                var result = new List<object>(); double seconds = 0, oldBeat = 0, oldBpm = 60;
                foreach (var item in (List<object>)a[0])
                {
                    double b = Number(Member(item, "s")), bpm = Number(Member(item, "b"));
                    seconds += (b - oldBeat) / oldBpm * 60; oldBeat = b; oldBpm = bpm;
                    result.Add(new Dictionary<string, object> { { "start_time", seconds }, { "start_beat", b }, { "bpm", bpm } });
                }
                return result;
            });
            Register("TimeFromBPMListAndBeat", a => TimeAt(Arg(a, 1)));
            Register("BeatFromBPMListAndTime", a => BeatAt(Arg(a, 1)));
            Register("GetBPMAtBeat", a => BpmAt(Arg(a, 1)));
            Register("NoteModsX", a => NoteX(Arg(a, 0)));
            Register("NoteModsY", a => NoteY(Arg(a, 0), (int)Arg(a, 1, -1)));
            Register("NoteModsIsLaneDownscroll", a => Mod("scrollind" + (int)Arg(a, 0), 1) * Mod("scrollspeed", 3) * Mod("velocity", 1) >= 0);
            Register("TARGET_Y_POS", a => TargetY);
            natives["addExtraMod"] = (_, a) =>
            {
                int id = 129 + extraNames.Count; extraNames[id] = TextArg(a, 0);
                if (a.Length > 1) extraCallbacks[id] = a[1];
                if (a.Length > 2) extraEndCallbacks[id] = a[2];
                return null;
            };
            natives["event_inherited"] = (env, a) =>
            {
                var pieces = env.eventName.Split(':');
                if (definitions.TryGetValue(pieces[0], out var def)) RunEvent(env.self, pieces[1], def.parent);
                return null;
            };
            natives["event_user"] = (env, a) => { RunEvent(env.self, "Other_" + ((int)Arg(a, 0) + 10)); return null; };
            natives["instance_destroy"] = (env, a) =>
            {
                if (a.Length == 0) env.self.destroyed = true;
                else if (a[0] is GmlObject obj) obj.destroyed = true;
                else foreach (var obj2 in instances.Where(o => o.type == TextArg(a, 0))) obj2.destroyed = true;
                return null;
            };
            Register("instance_activate_object", a => {
                foreach (var instance in instances.Where(o => a[0] is GmlObject obj ? ReferenceEquals(o, obj) : o.type == TextArg(a, 0)))
                    instance.inactive = false;
                return null; });
            Register("instance_deactivate_object", a => {
                foreach (var instance in instances.Where(o => a[0] is GmlObject obj ? ReferenceEquals(o, obj) : o.type == TextArg(a, 0)))
                    instance.inactive = true;
                return null; });
            Register("instance_exists", a => a[0] is GmlObject obj ? !obj.destroyed && !obj.inactive :
                MatchingInstances(a[0]).Any());
            Register("instance_number", a => (double)MatchingInstances(a[0]).Count());
            Register("instance_find", a => (object)MatchingInstances(a[0]).Skip((int)Arg(a, 1)).FirstOrDefault() ?? -4d);
            Register("instance_create_depth", a => Create(TextArg(a, 3), Arg(a, 0), Arg(a, 1), Arg(a, 2),
                a.Length > 4 ? a[4] as Dictionary<string, object> : null));
            Register("instance_create_layer", a => Create(TextArg(a, 3), Arg(a, 0), Arg(a, 1), LayerDepth(a[2]),
                a.Length > 4 ? a[4] as Dictionary<string, object> : null));
            natives["CreateChartTween"] = (_, a) => AddTween(a, false);
            natives["CreateUiTween"] = (_, a) => AddTween(a, true);
            natives["CreateChartCallback"] = (env, a) =>
            {
                callbacks.Add(new Callback { self = env.self, start = Arg(a, 0), function = a[1],
                    args = new[] { a[0] }.Concat(a.Skip(2)).ToArray() }); return null;
            };
            SetupDrawingNatives();
            SetupLayerNatives();
            SetupParticleNatives();
            SetupStoryNatives();
            SetupTimeSourceNatives();
            SetupDataStructureNatives();
            SetupExplorationNatives();
        }
        object AddTween(object[] a, bool ui)
        {
            if (!(a[2] is Dictionary<string, object> target)) return null;
            tweens.Add(new Tween { target = target, property = TextArg(a, 3), ease = TextArg(a, 4),
                start = Arg(a, 0) * (ui ? 1000 : 1), duration = Arg(a, 1) * (ui ? 1000 : 1),
                from = Arg(a, 5), to = Arg(a, 6), ui = ui });
            return null;
        }
        public static string EaseName(int id) => new[] { "", "EaseLinear", "EaseOutElastic", "EaseInExpo", "EaseOutExpo",
            "EaseInOutExpo", "EaseInQuad", "EaseOutQuad", "EaseInOutQuad", "EaseInCubic", "EaseOutCubic",
            "EaseInOutCubic", "EaseOutBack", "EaseInSine", "EaseOutSine", "EaseInOutSine", "EaseOutQuart",
            "EaseInOutCirc", "EaseInCirc", "EaseOutCirc" }[id];
        public static double EaseByName(string name, double t, double b, double c, double d)
        {
            double x = d <= 0 ? 1 : Math.Max(0, Math.Min(1, t / d));
            string ease = name?.Replace("Ease", "") ?? "Linear";
            double y = x;
            switch (ease)
            {
                case "InExpo": y = x == 0 ? 0 : Math.Pow(2, 10 * x - 10); break;
                case "OutExpo": y = x == 1 ? 1 : 1 - Math.Pow(2, -10 * x); break;
                case "InOutExpo": y = x == 0 || x == 1 ? x : x < .5 ? Math.Pow(2, 20 * x - 10) / 2 : (2 - Math.Pow(2, -20 * x + 10)) / 2; break;
                case "InQuad": y = x * x; break;
                case "OutQuad": y = 1 - (1 - x) * (1 - x); break;
                case "InOutQuad": y = x < .5 ? 2 * x * x : 1 - Math.Pow(-2 * x + 2, 2) / 2; break;
                case "InCubic": y = x * x * x; break;
                case "OutCubic": y = 1 - Math.Pow(1 - x, 3); break;
                case "InOutCubic": y = x < .5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2; break;
                case "OutQuart": y = 1 - Math.Pow(1 - x, 4); break;
                case "InQuart": y = Math.Pow(x, 4); break;
                case "InQuint": y = Math.Pow(x, 5); break;
                case "OutQuint": y = 1 - Math.Pow(1 - x, 5); break;
                case "InSine": y = 1 - Math.Cos(x * Math.PI / 2); break;
                case "OutSine": y = Math.Sin(x * Math.PI / 2); break;
                case "InOutSine": y = -(Math.Cos(Math.PI * x) - 1) / 2; break;
                case "InCirc": y = 1 - Math.Sqrt(1 - x * x); break;
                case "OutCirc": y = Math.Sqrt(1 - (x - 1) * (x - 1)); break;
                case "InOutCirc": y = x < .5 ? (1 - Math.Sqrt(1 - Math.Pow(2 * x, 2))) / 2 :
                    (Math.Sqrt(1 - Math.Pow(-2 * x + 2, 2)) + 1) / 2; break;
                case "OutBack": y = 1 + 2.70158 * Math.Pow(x - 1, 3) + 1.70158 * Math.Pow(x - 1, 2); break;
                case "InBack": y = 2.70158 * x * x * x - 1.70158 * x * x; break;
                case "OutElastic": y = x == 0 || x == 1 ? x : Math.Pow(2, -10 * x) * Math.Sin((x * 10 - .75) * 2 * Math.PI / 3) + 1; break;
            }
            return b + c * y;
        }
    }
}
