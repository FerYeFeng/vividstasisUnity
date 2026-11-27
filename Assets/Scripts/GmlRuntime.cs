using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class GmlNode
    {
        public string op, text;
        public double number;
        public GmlNode[] nodes = Array.Empty<GmlNode>();
    }
    [Serializable] public sealed class GmlEvent { public string name; public int root; [NonSerialized] public GmlNode ast; }
    [Serializable] public sealed class GmlFlatNode { public string op, text; public double number; public int[] children; }
    [Serializable] public sealed class GmlDefinition
    {
        public string name, sprite, parent;
        public double depth;
        public GmlEvent[] events;
        public string[] emptyEvents;
    }
    [Serializable] public sealed class GmlLibrary
    {
        public GmlDefinition[] objects;
        public GmlFlatNode[] nodes;
        public GmlEvent[] globals;
    }
    public sealed class GmlObject : Dictionary<string, object>
    {
        public string type;
        public bool destroyed, inactive;
    }
    public sealed class GmlFunction
    {
        public GmlNode parameters, body;
        public GmlEnvironment closure;
        public GmlObject bound;
        public bool constructor;
        public Dictionary<string, object> statics = new Dictionary<string, object>();
    }
    public sealed class GmlEnvironment
    {
        public GmlObject self, other;
        public string eventName;
        public readonly Dictionary<string, object> locals = new Dictionary<string, object>();
        public GmlEnvironment parent;
        public Dictionary<string, object> statics;
        public bool constructor;
    }
    public delegate object GmlNative(GmlEnvironment context, object[] arguments);

    public sealed partial class GmlRuntime
    {
        public int RoomWidth=320, RoomHeight=180;
        // Ordinary script returns travel as results. Throw only for invalid
        // control flow, avoiding exception stack capture on every replay frame.
        sealed class Flow : Exception { public string kind; public object value; }
        public readonly GmlObject global = new GmlObject { type = "global" };
        public readonly GmlObject cc = new GmlObject { type = "cc" };
        public readonly List<GmlObject> instances = new List<GmlObject>();
        public readonly HashSet<string> missing = new HashSet<string>();
        public readonly Dictionary<string, GmlDefinition> definitions;
        readonly Dictionary<string, GmlNative> natives = new Dictionary<string, GmlNative>();
        public readonly Dictionary<int, string> extraNames = new Dictionary<int, string>();
        public readonly Dictionary<int, object> extraCallbacks = new Dictionary<int, object>();
        public readonly Dictionary<int, object> extraEndCallbacks = new Dictionary<int, object>();
        public readonly List<GmlObject> proxies = new List<GmlObject>();
        public GmlObject controller;
        public string room = "scene_gameplay";
        public double time, delta, beat;
        public double TimeSeconds => time / 1000;
        public bool OriginalEventTiming { get; set; }
        public bool GameplayContext { get; set; } = true;
        public int InstructionLimit { get; set; } = 200000;
        readonly Dictionary<string, object> globalFunctions = new Dictionary<string, object>();
        readonly Dictionary<string, object> hostValues = new Dictionary<string, object>();
        readonly Dictionary<string, GmlNative> hostFunctions = new Dictionary<string, GmlNative>();
        System.Random random = new System.Random(197);
        int operations, eventType, eventNumber;
        sealed class EventBinding
        {
            public GmlEvent entry;
            public string context;
            public int type, number;
            public bool declared;
            public GmlNode[] enums;
        }
        readonly Dictionary<(string,string),EventBinding> eventBindings =
            new Dictionary<(string,string),EventBinding>();

        public static GmlLibrary LoadLibrary(string relativePath = "Effects/scripts.json")
        {
            var library = JsonUtility.FromJson<GmlLibrary>(File.ReadAllText(
                Path.Combine(ContentFiles.Root, relativePath)));
            var nodes = library.nodes.Select(n => new GmlNode { op = n.op, text = n.text, number = n.number }).ToArray();
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].nodes = (library.nodes[i].children ?? Array.Empty<int>()).Select(id => nodes[id]).ToArray();
            foreach (var definition in library.objects)
                foreach (var entry in definition.events) entry.ast = nodes[entry.root];
            foreach (var entry in library.globals ?? Array.Empty<GmlEvent>()) entry.ast = nodes[entry.root];
            return library;
        }
        public static GmlLibrary Merge(GmlLibrary primary, GmlLibrary additional) => new GmlLibrary {
            objects = primary.objects.Concat(additional.objects.Where(entry =>
                primary.objects.All(original => original.name != entry.name))).ToArray(),
            globals = (primary.globals ?? Array.Empty<GmlEvent>()).Concat(
                (additional.globals ?? Array.Empty<GmlEvent>()).Where(entry =>
                    (primary.globals ?? Array.Empty<GmlEvent>()).All(original => original.name != entry.name))).ToArray()
        };

        public GmlRuntime(GmlLibrary library, bool isolateScriptScopes = false)
        {
            definitions = library.objects.ToDictionary(o => o.name);
            instances.Add(cc);
            SetupNatives();
            var env = new GmlEnvironment { self = global, eventName = "global" };
            foreach (var entry in library.globals ?? Array.Empty<GmlEvent>())
            {
                if (isolateScriptScopes) env = new GmlEnvironment { self = global, eventName = entry.name };
                operations = 0;
                try {
                    // Decompiled enum constants are available before any top-level script call.
                    foreach (var statement in entry.ast.nodes ?? Array.Empty<GmlNode>())
                        if (statement.op == "declare" && statement.text == "UnknownEnum") Eval(statement, env);
                    var result=Eval(entry.ast, env);
                    if(result is Flow flow && flow.kind!="exit" && flow.kind!="return") throw flow;
                }
                catch (Flow flow)
                {
                    if (flow.kind != "exit" && flow.kind != "return")
                        throw new InvalidDataException("Original global script failed: " + entry.name +
                            " (" + flow.kind + ": " + String(flow.value) + ")", flow);
                }
                catch (Exception error)
                {
                    throw new InvalidDataException("Original global script failed: " + entry.name, error);
                }
                foreach (var local in env.locals)
                    if (local.Key.StartsWith("Ease", StringComparison.Ordinal) &&
                        local.Key.EndsWith("_in_gml", StringComparison.Ordinal) && local.Value is GmlFunction)
                        globalFunctions[local.Key.Substring(0, local.Key.Length - "_in_gml".Length)] = local.Value;
            }
            foreach (var pair in global) if (pair.Value is GmlFunction) globalFunctions[pair.Key] = pair.Value;
        }
        public void BindNative(string name, Func<object[], object> implementation) => Register(name, implementation);
        public void BindHostFunction(string name, Func<object[], object> implementation)
        {
            var native = (GmlNative)((_, arguments) => implementation(arguments));
            globalFunctions[name] = native;
            global[name] = native;
            hostFunctions[name] = native;
        }
        public void BindHostValue(string name, object value) => hostValues[name] = value;
        public string KeyboardString { get; private set; } = "";
        public int MouseWheel { get; set; }
        public void AppendKeyboardInput(string input)
        {
            foreach (char character in input ?? "") {
                if (character == '\b') {
                    if (KeyboardString.Length == 0) continue;
                    int length = KeyboardString.Length;
                    KeyboardString = KeyboardString.Substring(0, length -
                        (length > 1 && char.IsSurrogatePair(KeyboardString, length - 2) ? 2 : 1));
                }
                else if (!char.IsControl(character)) KeyboardString += character;
            }
        }
        public void BindHostNative(string name) => hostFunctions[name] = natives[name];
        public Func<string, string> LocalizeString;
        public string ScriptName(object callable)
        {
            if (callable is string name) return name;
            return globalFunctions.FirstOrDefault(pair => ReferenceEquals(pair.Value, callable) ||
                pair.Value is GmlFunction function && callable is GmlFunction other &&
                ReferenceEquals(function.body, other.body)).Key ?? "";
        }
        public static double Number(object value)
        {
            if (value == null) return 0;
            if (value is DataHandle data) return data.id;
            if (value is double d) return d;
            if (value is bool b) return b ? 1 : 0;
            if (value is string s)
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0;
            try { return Convert.ToDouble(value, CultureInfo.InvariantCulture); } catch { return 0; }
        }
        public static string String(object value) => value is GmlObject obj ? obj.type : value is double d ?
            d.ToString("0.############", CultureInfo.InvariantCulture) : value is DataHandle data ?
            data.id.ToString(CultureInfo.InvariantCulture) : value?.ToString() ?? "";
        public static bool Truth(object value) => value is string s ? s.Length > 0 :
            value is GmlObject || value is GmlFunction || value is GmlNative || value is WeakReference || Number(value) != 0;
        public static object Member(object owner, string key)
        {
            if (owner is WeakReference reference && key == "ref") return reference.Target;
            if (owner is Dictionary<string, object> map && map.TryGetValue(key, out var value)) return value;
            if (key == "id" && owner is GmlObject instance && instance.type != null) return instance;
            return null;
        }
        public double Mod(string name, double fallback = 0) =>
            cc.TryGetValue("mod_" + name, out var value) ? Number(value) : fallback;
        public GmlObject Create(string type, double x = 0, double y = 0, double depth = 0,
            Dictionary<string, object> initial = null, string roomPreCreate = null)
        {
            var obj = new GmlObject { type = type };
            obj["x"] = x; obj["y"] = y; obj["depth"] = depth;
            obj["xstart"] = x; obj["ystart"] = y;
            obj["image_alpha"] = 1d; obj["image_xscale"] = 1d; obj["image_yscale"] = 1d;
            obj["image_angle"] = 0d; obj["image_index"] = 0d; obj["image_speed"] = 1d;
            obj["image_blend"] = 16777215d;
            obj["visible"] = exploration?.objects?.FirstOrDefault(o=>o.name==type)?.visible ?? true;
            obj["alarm"] = Enumerable.Repeat<object>(-1d, 12).ToList();
            obj["funcs"] = new Dictionary<string, object>();
            if (definitions.TryGetValue(type, out var definition)) obj["sprite_index"] = definition.sprite;
            instances.Add(obj);
            RunEvent(obj, "PreCreate_0");
            if (initial != null) foreach (var pair in initial) obj[pair.Key] = pair.Value;
            if (!string.IsNullOrEmpty(roomPreCreate)) Invoke("unity_" + roomPreCreate, obj);
            RunEvent(obj, "Create_0");
            if (!definitions.ContainsKey(type) && type != "obj_base_gimmick" &&
                type != "o_textbox" && type != "o_transition_diamond") missing.Add("object:" + type);
            return obj;
        }
        public void RunEvent(GmlObject self, string name, string type = null)
        {
            if (self == null || self.destroyed || self.inactive) return;
            var binding=ResolveEvent(type ?? self.type,name);
            if(binding.entry==null) return;
            operations = 0;
            var env = new GmlEnvironment { self = self, eventName = binding.context };
            int previousType = eventType, previousNumber = eventNumber;
            eventType=binding.type;eventNumber=binding.number;
            foreach (var statement in binding.enums) Eval(statement,env);
            try {
                var result=Eval(binding.entry.ast, env);
                if(result is Flow flow && flow.kind!="exit" && flow.kind!="return") throw flow;
            }
            catch (Flow flow) { if (flow.kind != "exit" && flow.kind != "return") throw; }
            finally { eventType = previousType; eventNumber = previousNumber; }
        }
        bool HasEvent(string type, string name)
        {
            return ResolveEvent(type,name).declared;
        }
        EventBinding ResolveEvent(string type,string name)
        {
            var key=(type ?? "",name);
            if(eventBindings.TryGetValue(key,out var cached)) return cached;
            var result=new EventBinding {enums=Array.Empty<GmlNode>()};
            while(!string.IsNullOrEmpty(type) && definitions.TryGetValue(type,out var definition)) {
                foreach(var entry in definition.events) {
                    if(entry.name!=name) continue;
                    result.entry=entry;result.declared=true;result.context=type+":"+name;
                    string[] parts=name.Split('_');
                    result.type=parts[0]=="Step"?3:parts[0]=="Draw"?8:
                        parts[0]=="Other"?7:parts[0]=="Alarm"?2:0;
                    int.TryParse(parts[parts.Length-1],out result.number);
                    result.enums=(entry.ast.nodes ?? Array.Empty<GmlNode>())
                        .Where(n=>n.op=="declare" && n.text=="UnknownEnum").ToArray();
                    eventBindings[key]=result;return result;
                }
                // An empty authored override still suppresses inherited code.
                if(Array.IndexOf(definition.emptyEvents ?? Array.Empty<string>(),name)>=0) {
                    result.declared=true;break;
                }
                type=definition.parent;
            }
            eventBindings[key]=result;return result;
        }
        public object Invoke(object function, GmlObject self, params object[] args)
        {
            function = Callable(function);
            if (function is string scriptName && globalFunctions.TryGetValue(scriptName, out var script))
                function = script;
            if (function is GmlNative native) return native(new GmlEnvironment { self = self }, args);
            if (!(function is GmlFunction f))
            {
                string name = String(function);
                if (natives.TryGetValue(name, out native)) return native(new GmlEnvironment { self = self }, args);
                if (name.StartsWith("Ease")) return EaseByName(name, Number(args[0]), Number(args[1]),
                    Number(args[2]), Number(args[3]));
                missing.Add("call:" + name);
                return null;
            }
            var env = new GmlEnvironment { self = f.bound ?? self ?? f.closure.self,
                parent = f.closure, eventName = f.closure.eventName, statics = f.statics, constructor = f.constructor };
            env.locals["argument_count"] = (double)args.Length;
            env.locals["argument"] = args.ToList();
            for (int i = 0; i < f.parameters.nodes.Length; i++)
            {
                var arg = f.parameters.nodes[i];
                env.locals[arg.text] = i < args.Length ? args[i] : Eval(arg.nodes[0], env);
            }
            try {
                var result=Eval(f.body, env);
                if(result is Flow flow) {
                    if(flow.kind=="return" || flow.kind=="exit") return flow.value;
                    throw flow;
                }
                return result;
            }
            catch (Flow flow) { if (flow.kind == "return" || flow.kind == "exit") return flow.value; throw; }
        }
        object Name(string name, GmlEnvironment env)
        {
            switch (name)
            {
                case "self": return env.self;
                case "id": return env.self;
                case "other": return env.other;
                case "global": return global;
                case "keyboard_string": return KeyboardString;
                case "sprite_width": return (double)DrawingSize(String(Member(env.self,"sprite_index"))).x *
                    Math.Abs(Number(Member(env.self,"image_xscale")));
                case "sprite_height": return (double)DrawingSize(String(Member(env.self,"sprite_index"))).y *
                    Math.Abs(Number(Member(env.self,"image_yscale")));
                case "cc": if (GameplayContext) return cc; break;
                case "true": return 1d;
                case "false": return 0d;
                case "undefined": return null;
                case "noone": return -4d;
                case "view_camera": return new List<object> {0d};
                case "sprite_xoffset": return (double)DrawingOrigin(String(Member(env.self,"sprite_index"))).x;
                case "sprite_yoffset": return (double)DrawingOrigin(String(Member(env.self,"sprite_index"))).y;
                case "async_load": return Member(global,"async_load");
                case "pi": return Math.PI;
                case "infinity": return double.PositiveInfinity;
                case "room": return room;
                case "room_speed": return global.TryGetValue("gamefps", out var fps) ? Number(fps) : 60d;
                case "current_time": return time;
                case "delta_time": return delta * 1000000;
                case "event_type": return (double)eventType;
                case "event_number": return (double)eventNumber;
                case "ev_step": return 3d;
                case "ev_draw": return 8d;
                case "ev_other": return 7d;
                case "room_width": return (double)RoomWidth;
                case "room_height": return (double)RoomHeight;
                case "view_wport": return new List<object>{320d};
                case "view_hport": return new List<object>{180d};
                case "application_surface": return "application_surface";
                case "current_hour": return (double)DateTime.Now.Hour;
                case "current_minute": return (double)DateTime.Now.Minute;
                case "c_white": return 16777215d;
                case "c_black": return 0d;
                case "c_yellow": return 65535d;
                case "c_lime": return 65280d;
                case "c_aqua": return 16776960d;
                case "c_red": return 255d;
                case "c_gray": return 8421504d;
                case "fa_left": return 0d;
                case "fa_top": return 0d;
                case "fa_middle": return 1d;
                case "fa_bottom": return 2d;
                case "fa_center": return 1d;
                case "fa_right": return 2d;
                case "bm_normal": return 0d;
                case "bm_add": return 1d;
                case "bm_max": return 2d;
                case "bm_subtract": return 3d;
                case "bm_zero": return 0d;
                case "bm_one": return 1d;
                case "bm_dest_color": return 2d;
                case "bm_src_color": return 3d;
                case "bm_src_alpha": return 5d;
                case "bm_inv_src_alpha": return 10d;
                case "bm_inv_src_color": return 6d;
                case "bm_dest_alpha": return 7d;
                case "bm_inv_dest_alpha": return 8d;
                case "bm_inv_dest_color": return (double)UnityEngine.Rendering.BlendMode.OneMinusDstColor;
                case "bm_src_alpha_sat": return (double)UnityEngine.Rendering.BlendMode.SrcAlphaSaturate;
            }
            if (hostFunctions.TryGetValue(name, out var hostFunction)) return hostFunction;
            for (var scope = env; scope != null; scope = scope.parent)
            {
                if (scope.locals.TryGetValue(name, out var local)) return local;
                if (scope.statics != null && scope.statics.TryGetValue(name, out var saved)) return saved;
            }
            if (env.self != null && env.self.TryGetValue(name, out var value)) return value;
            if (hostValues.TryGetValue(name, out var hostValue)) return hostValue;
            if (globalFunctions.TryGetValue(name, out var function)) return function;
            if (natives.TryGetValue(name, out var native)) return native;
            var instance = instances.FirstOrDefault(o => !o.destroyed && !o.inactive && IsObject(o,name));
            return instance != null ? (object)instance : name;
        }
        object Owner(GmlNode node, GmlEnvironment env) => node.op == "member" ? Eval(node.nodes[0], env) : env.self;
        void Set(GmlNode node, GmlEnvironment env, object value)
        {
            if (node.op == "name")
            {
                if (node.text == "keyboard_string") { KeyboardString = String(value); return; }
                for (var scope = env; scope != null; scope = scope.parent)
                {
                    if (scope.locals.ContainsKey(node.text)) { scope.locals[node.text] = value; return; }
                    if (scope.statics != null && scope.statics.ContainsKey(node.text)) {
                        scope.statics[node.text] = value; return;
                    }
                }
                env.self[node.text] = value;
            }
            else if (node.op == "member")
            {
                if (Eval(node.nodes[0], env) is Dictionary<string, object> map) map[node.text] = value;
            }
            else if (node.op == "index")
            {
                var owner = Eval(node.nodes[0], env);
                var key = Eval(node.nodes[1], env);
                if (owner == null || owner is string name && node.nodes[0].op == "name" && name == node.nodes[0].text)
                {
                    owner = new List<object>();
                    Set(node.nodes[0], env, owner);
                }
                if (owner is List<object> list)
                {
                    int i = (int)Number(key);
                    if (i < 0 || i > 10000) return;
                    while (list.Count <= i) list.Add(null);
                    list[i] = value;
                }
                else if (owner is Dictionary<string, object> map) map[String(key)] = value;
            }
        }
        object Binary(string op, object a, object b)
        {
            double x = Number(a), y = Number(b);
            switch (op)
            {
                case "+": return a is string || b is string ? (object)(String(a) + String(b)) : x + y;
                case "-": return x - y;
                case "*": return x * y;
                case "/": return x / y;
                case "%": case "mod": return x % y;
                case "div": return Math.Truncate(x / y);
                case "<": return x < y;
                case ">": return x > y;
                case "<=": return x <= y;
                case ">=": return x >= y;
                case "==": case "===": return Equals(a, b) || (a is bool || b is bool) && Number(a) == Number(b) || (a != null && b != null &&
                    !(a is Dictionary<string, object>) && !(b is Dictionary<string, object>) &&
                    !(a is GmlFunction) && !(b is GmlFunction) && !(a is GmlNative) && !(b is GmlNative) &&
                    !(a is List<object>) && !(b is List<object>) && String(a) == String(b));
                case "!=": case "!==": return !Truth(Binary("==", a, b));
                case "&": return (double)((long)x & (long)y);
                case "|": return (double)((long)x | (long)y);
                case "^": return (double)((long)x ^ (long)y);
                case "<<": return (double)((long)x << (int)y);
                case ">>": return (double)((long)x >> (int)y);
                case "xor": return Truth(a) != Truth(b);
            }
            throw new InvalidOperationException("Unknown GML operator " + op);
        }
        object Eval(GmlNode node, GmlEnvironment env)
        {
            if (++operations > InstructionLimit) throw new InvalidOperationException("Original script exceeded instruction budget: " + env.eventName);
            var children = node.nodes ?? Array.Empty<GmlNode>();
            switch (node.op)
            {
                case "number": return node.number;
                case "string": return LocalizeString?.Invoke(node.text ?? "") ?? node.text ?? "";
                case "undefined": return null;
                case "name": return Name(node.text, env);
                case "template":
                    return Regex.Replace(node.text, @"\{([^{}]+)\}", m =>
                    {
                        var key = m.Groups[1].Value;
                        return String(key.Contains(".") ? Member(Name(key.Split('.')[0], env), key.Split('.')[1]) : Name(key, env));
                    });
                case "array": return children.Select(c => Eval(c, env)).ToList();
                case "struct":
                    var map = new Dictionary<string, object>();
                    foreach (var field in children) map[field.text] = Eval(field.nodes[0], env);
                    return map;
                case "member":
                    var owner = Eval(children[0], env);
                    var member = Member(owner, node.text);
                    if (member is GmlFunction method && method.bound == null && owner is GmlObject receiver)
                        return new GmlFunction { parameters = method.parameters, body = method.body,
                            closure = method.closure, bound = receiver, statics = method.statics,
                            constructor = method.constructor };
                    if (member != null) return member;
                    if (natives.TryGetValue(node.text, out var native))
                        return (GmlNative)((context, args) => native(new GmlEnvironment { self = owner as GmlObject ?? context.self,
                            parent = env, eventName = env.eventName }, args));
                    return null;
                case "index":
                    var container = Eval(children[0], env);
                    var keyValue = Eval(children[1], env);
                    if (container is List<object> list)
                    {
                        int index = (int)Number(keyValue);
                        return index >= 0 && index < list.Count ? list[index] : null;
                    }
                    return Member(container, String(keyValue));
                case "function":
                    var declaredFunction = new GmlFunction { parameters = children[0], body = children[1],
                        closure = env, constructor = node.number != 0,
                        bound = node.number == 0 && env.self?.type != null && env.self.type != "global" ? env.self : null };
                    if (!string.IsNullOrEmpty(node.text)) env.self[node.text] = declaredFunction;
                    return declaredFunction;
                case "call":
                    var callable = Eval(children[0], env);
                    var arguments = children.Length == 1 ? Array.Empty<object>() : new object[children.Length - 1];
                    for (int i = 1; i < children.Length; i++) arguments[i - 1] = Eval(children[i], env);
                    if (callable == null) {
                        missing.Add("call:undefined:" + children[0].op + ":" + children[0].text +
                            " in " + env.eventName);
                        return null;
                    }
                    if (callable is GmlNative direct) {
                        try { return direct(env, arguments); }
                        catch (Exception error) when (!(error is Flow)) {
                            throw new InvalidOperationException("Original native " + children[0].text +
                                " in " + env.eventName + " (" + env.self?.type + ")", error);
                        }
                    }
                    return Invoke(callable, env.self, arguments);
                case "new":
                    var call = children[0];
                    if (call.op != "call") return null;
                    var obj = new GmlObject();
                    Invoke(Eval(call.nodes[0], env), obj, call.nodes.Skip(1).Select(c => Eval(c, env)).ToArray());
                    return obj;
                case "conditional": return Eval(children[Truth(Eval(children[0], env)) ? 1 : 2], env);
                case "assign":
                    if (node.text == "??=")
                    {
                        var existing = Eval(children[0], env);
                        if (existing != null) return existing;
                        var fallback = Eval(children[1], env);
                        Set(children[0], env, fallback); return fallback;
                    }
                    var right = Eval(children[1], env);
                    if (node.text != "=") right = Binary(node.text.Substring(0, 1), Eval(children[0], env), right);
                    Set(children[0], env, right); return right;
                case "post":
                    var old = Eval(children[0], env);
                    Set(children[0], env, Number(old) + (node.text == "++" ? 1 : -1)); return old;
                case "unary":
                    var unary = Eval(children[0], env);
                    switch (node.text)
                    {
                        case "-": return -Number(unary);
                        case "+": return Number(unary);
                        case "!": case "not": return !Truth(unary);
                        case "~": return (double)~(long)Number(unary);
                        case "++": case "--":
                            var changed = Number(unary) + (node.text == "++" ? 1 : -1);
                            Set(children[0], env, changed); return changed;
                    }
                    return null;
                case "binary":
                    var left = Eval(children[0], env);
                    if (node.text == "??") return left ?? Eval(children[1], env);
                    if (node.text == "&&" || node.text == "and") return Truth(left) && Truth(Eval(children[1], env));
                    if (node.text == "||" || node.text == "or") return Truth(left) || Truth(Eval(children[1], env));
                    return Binary(node.text, left, Eval(children[1], env));
                case "block":
                    foreach (var statement in children) {
                        var result=Eval(statement,env);
                        if(result is Flow) return result;
                    }
                    return null;
                case "eval": return Eval(children[0], env);
                case "declare":
                    var declared = Eval(children[0], env);
                    env.locals[node.text] = declared; return declared;
                case "static":
                    if (env.statics == null) throw new InvalidOperationException("Static declaration outside a function");
                    if (!env.statics.TryGetValue(node.text, out var staticValue))
                        env.statics[node.text] = staticValue = Eval(children[0], env);
                    if (env.constructor) env.self[node.text] = staticValue;
                    return staticValue;
                case "if": return Eval(children[Truth(Eval(children[0], env)) ? 1 : 2], env);
                case "while": case "repeat": case "until": case "for":
                    int count = node.op == "repeat" ? (int)Math.Ceiling(Number(Eval(children[0], env))) : int.MaxValue;
                    if (node.op == "for") Eval(children[0], env);
                    int conditionIndex = node.op == "for" ? 1 : 0;
                    for (int iteration = 0; iteration < count; iteration++)
                    {
                        if (node.op != "repeat" && node.op != "until" && !Truth(Eval(children[conditionIndex], env))) break;
                        object loopResult;
                        try { loopResult=Eval(children[node.op == "for" ? 3 : 1], env); }
                        catch (Flow flow) { loopResult=flow; }
                        if(loopResult is Flow loopFlow) {
                            if(loopFlow.kind=="break") break;
                            if(loopFlow.kind!="continue") return loopFlow;
                        }
                        if (node.op == "for") Eval(children[2], env);
                        if (node.op == "until" && Truth(Eval(children[0], env))) break;
                    }
                    return null;
                case "with":
                    var target = Eval(children[0], env);
                    bool className = children[0].op == "name" && (definitions.ContainsKey(children[0].text) || children[0].text == "o_textbox");
                    var targets = className ? MatchingInstances(children[0].text).ToArray() :
                        target is GmlObject go ? new[] { go } :
                        instances.Where(i => !i.destroyed && i.type == String(target)).ToArray();
                    foreach (var item in targets)
                    {
                        var inner = new GmlEnvironment { self = item, other = env.self, parent = env, eventName = env.eventName };
                        object withResult;
                        try { withResult=Eval(children[1], inner); }
                        catch (Flow flow) {withResult=flow;}
                        if(withResult is Flow withFlow) {
                            if(withFlow.kind=="break") break;
                            if(withFlow.kind!="exit" && withFlow.kind!="continue") return withFlow;
                        }
                    }
                    return null;
                case "switch":
                    var selected = Eval(children[0], env);
                    var cases = children.Skip(1).ToArray();
                    int firstCase = Array.FindIndex(cases, item => item.nodes[0].op != "default" &&
                        Truth(Binary("==", selected, Eval(item.nodes[0], env))));
                    if (firstCase < 0) firstCase = Array.FindIndex(cases, item => item.nodes[0].op == "default");
                    try
                    {
                        if (firstCase >= 0)
                            foreach (var item in cases.Skip(firstCase)) {
                                var result=Eval(item.nodes[1],env);
                                if(result is Flow flow) return flow.kind=="break"?null:result;
                            }
                    }
                    catch (Flow flow) { if (flow.kind != "break") throw; }
                    return null;
                case "exit": case "break": case "continue": case "return":
                    return new Flow { kind = node.op, value = children.Length > 0 ? Eval(children[0], env) : null };
                case "throw": throw new InvalidOperationException(String(Eval(children[0], env)));
            }
            throw new InvalidOperationException("Unknown GML AST " + node.op);
        }
    }
}
