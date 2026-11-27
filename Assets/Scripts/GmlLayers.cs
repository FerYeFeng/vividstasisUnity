using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        [Serializable] sealed class Rooms { public RoomRecord[] rooms; }
        [Serializable] sealed class RoomRecord { public string name; public LayerRecord[] layers; }
        [Serializable] sealed class LayerRecord
        {
            public string name; public double depth, x, y, hspeed, vspeed; public bool visible;
            public string effect;
            public bool solid;
            public bool tilemapLayer;
            public GmlTilemapRecord tilemap;
            public double color;
            public ParameterRecord[] parameters;
            public AssetRecord[] assets; public InstanceRecord[] instances;
        }
        [Serializable] sealed class ParameterRecord { public string name, value; }
        [Serializable] sealed class AssetRecord
        {
            public string name, sprite;
            public double x, y, sx, sy, color, frame, angle;
            public double speed;
            public int speedType;
            public bool hasSpeed;
            public bool stretch, tiled;
        }
        [Serializable] sealed class InstanceRecord
        {
            public string name; public double x, y, sx, sy, frame;
        }
        public readonly Dictionary<string, GmlObject> layers = new Dictionary<string, GmlObject>();
        public void LoadRoom(string relativePath = "Effects/rooms.json", bool createInstances = true)
        {
            var data = JsonUtility.FromJson<Rooms>(File.ReadAllText(Path.Combine(ContentFiles.Root, relativePath)));
            var record = data.rooms.FirstOrDefault(r => r.name == room);
            if (record == null) throw new InvalidDataException("Missing original room: " + room);
            tilemaps.Clear();
            foreach (var entry in record.layers)
            {
                var layer = Layer(entry.name);
                layer["depth"] = entry.depth; layer["visible"] = entry.visible;
                layer["x"] = entry.x; layer["y"] = entry.y;
                layer["hspeed"] = entry.hspeed; layer["vspeed"] = entry.vspeed;
                layer["effect"] = entry.effect;
                layer["solid"] = entry.solid;
                LoadLayerTilemap(entry.name, entry.tilemap, entry.tilemapLayer);
                if (entry.solid) layer["blend"] = entry.color;
                foreach (var parameter in entry.parameters ?? Array.Empty<ParameterRecord>())
                {
                    object value = double.TryParse(parameter.value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double scalar) ? (object)scalar : parameter.value;
                    if (layer.TryGetValue(parameter.name, out var prior) && value is double next)
                        value = prior is double[] vector ? vector.Concat(new[] { next }).ToArray() :
                            new[] { Number(prior), next };
                    layer[parameter.name] = value;
                }
                foreach (var asset in entry.assets)
                {
                    string id = asset.name == "" ? entry.name : entry.name + "/" + asset.name;
                    var graphic = Layer(id);
                    graphic["parent"] = entry.name;
                    graphic["depth"] = entry.depth; graphic["sprite"] = asset.sprite;
                    graphic["x"] = asset.x; graphic["y"] = asset.y;
                    graphic["xscale"] = asset.sx; graphic["yscale"] = asset.sy;
                    graphic["blend"] = asset.color; graphic["alpha"] = asset.color > 16777215 ? Math.Floor(asset.color / 16777216) / 255 : 1d;
                    graphic["index"] = asset.frame; graphic["angle"] = asset.angle;
                    graphic["stretch"] = asset.stretch; graphic["tiled"] = asset.tiled;
                    if(asset.hasSpeed) {
                        graphic["animation_speed"]=asset.speed;
                        graphic["animation_speed_type"]=(double)asset.speedType;
                    }
                }
                foreach (var instance in entry.instances)
                {
                    if (!createInstances) continue;
                    // These two objects are represented by the persistent hit/background particle groups.
                    if (instance.name == "o_songgameplay_particlesystem") {
                        backgroundFast.depth = backgroundSlow.depth = entry.depth;
                        continue;
                    }
                    if (!definitions.ContainsKey(instance.name)) continue;
                    if (instance.name.StartsWith("obj_optimized_glow")) continue;
                    Create(instance.name, instance.x, instance.y, entry.depth,
                        new Dictionary<string, object> { { "image_xscale", instance.sx }, { "image_yscale", instance.sy },
                            { "image_index", instance.frame }, { "room_layer", entry.name } });
                }
            }
        }
        void StepLayers(double elapsed)
        {
            foreach (var layer in layers.Values)
            {
                layer["x"] = Number(Member(layer, "x")) + Number(Member(layer, "hspeed")) * elapsed * 60;
                layer["y"] = Number(Member(layer, "y")) + Number(Member(layer, "vspeed")) * elapsed * 60;
                string sprite=String(Member(layer,"sprite"));
                if(sprite.Length>0) {
                    double rate=layer.TryGetValue("animation_speed",out var speed)?
                        Number(speed)*(Number(Member(layer,"animation_speed_type"))==1?60:1):
                        SpritePlayback?.Invoke(sprite) ?? 0;
                    layer["index"]=Number(Member(layer,"index"))+rate*elapsed;
                }
            }
        }
        void DrawLayers()
        {
            foreach (var pair in layers.ToArray())
            {
                var layer = pair.Value;
                if (!Truth(Member(layer, "visible"))) continue;
                drawingOwner = "room-layer:" + pair.Key;
                drawShader = null;
                uniforms.Clear(); samplers.Clear();
                DrawTilemap(pair.Key, layer);
                string sprite = String(Member(layer, "sprite"));
                if (sprite == "" && Truth(Member(layer, "solid")))
                {
                    double packed = Number(Member(layer, "blend"));
                    var solidColor = PackedColor(packed);
                    solidColor.a = (float)(Math.Floor(packed / 16777216) / 255 * Number(Member(layer, "alpha")));
                    draws.Add(new GmlDraw {
                        kind = "rectangle", depth = Number(Member(layer, "depth")),
                        owner = pair.Key == "Background" ? "original-solid-background" : drawingOwner,
                        points = new[] { new Vector2(0, 0), new Vector2(320, 0), new Vector2(320, 180), new Vector2(0, 180) },
                        color = solidColor, blendSource = 5, blendDestination = 10, blendOperation = 0
                    });
                    continue;
                }
                if (sprite == "" || !Truth(Member(layer, "visible"))) continue;
                string parent = String(Member(layer, "parent"));
                var owner = parent == "" ? layer : Layer(parent);
                if (!Truth(Member(owner, "visible"))) continue;
                drawingDepth = Number(Member(layer, "depth")); drawShader = null;
                var size = SpriteSize?.Invoke(sprite) ?? Vector2.zero;
                if (size.x <= 0 || size.y <= 0) continue;
                double sx = Number(Member(layer, "xscale")), sy = Number(Member(layer, "yscale"));
                if (Truth(Member(layer, "stretch"))) { sx = 320 / size.x; sy = 180 / size.y; }
                double x = Number(Member(layer, "x")), y = Number(Member(layer, "y"));
                if (owner != layer) { x += Number(Member(owner, "x")); y += Number(Member(owner, "y")); }
                var color = layer.ContainsKey("blend") ? PackedColor(Number(layer["blend"])) : Color.white;
                color.a = (float)Number(Member(layer, "alpha"));
                if (Truth(Member(layer, "tiled")))
                {
                    double width = Math.Max(1, size.x * Math.Abs(sx)), height = Math.Max(1, size.y * Math.Abs(sy));
                    x %= width; y %= height;
                    for (double px = x - width; px < 320; px += width)
                        for (double py = y - height; py < 180; py += height)
                            Sprite(sprite, Number(Member(layer, "index")), px, py, sx, sy, Number(Member(layer, "angle")), color);
                }
                else Sprite(sprite, Number(Member(layer, "index")), x, y, sx, sy, Number(Member(layer, "angle")), color);
            }
        }
        double LayerDepth(object id) => layers.TryGetValue(String(id), out var layer) ? Number(Member(layer, "depth")) : 250;
        GmlObject Layer(string id)
        {
            if (!layers.TryGetValue(id, out var layer))
            {
                layer = new GmlObject { type = "layer" };
                layer["alpha"] = 1d; layer["visible"] = true; layer["xscale"] = layer["yscale"] = 1d;
                layer["x"] = layer["y"] = layer["index"] = 0d; layers[id] = layer;
            }
            return layer;
        }
        void LayerSet(object[] a, string field) => Layer(TextArg(a, 0))[field] = a[1];
        void SetupLayerNatives()
        {
            SetupTilemapNatives();
            foreach (string name in new[] { "layer_get_id", "layer_background_get_id", "layer_sprite_get_id", "layer_get_fx" })
                Register(name, a => a.Length > 1 ? TextArg(a, 0) + "/" + TextArg(a, 1) : a[0]);
            Register("layer_exists", a => layers.ContainsKey(TextArg(a, 0)));
            foreach (var field in new[] { "alpha", "index", "sprite", "xscale", "yscale", "x", "y", "angle", "visible", "blend", "hspeed", "vspeed" })
            {
                string captured = field;
                Register("layer_sprite_" + field, a => { LayerSet(a, captured); return null; });
                Register("layer_background_" + field, a => { LayerSet(a, captured); return null; });
            }
            Register("layer_set_visible", a => { LayerSet(a, "visible"); return null; });
            Register("layer_get_visible", a => Member(Layer(TextArg(a, 0)), "visible"));
            Register("layer_x", a => { LayerSet(a, "x"); return null; });
            Register("layer_y", a => { LayerSet(a, "y"); return null; });
            Register("layer_get_x", a => Member(Layer(TextArg(a, 0)), "x"));
            Register("layer_get_y", a => Member(Layer(TextArg(a, 0)), "y"));
            Register("layer_hspeed", a => { LayerSet(a, "hspeed"); return null; });
            Register("layer_vspeed", a => { LayerSet(a, "vspeed"); return null; });
            Register("layer_get_hspeed", a => Number(Member(Layer(TextArg(a, 0)), "hspeed")));
            Register("layer_get_vspeed", a => Number(Member(Layer(TextArg(a, 0)), "vspeed")));
            foreach(string kind in new[] {"background","sprite"}) {
                Register("layer_"+kind+"_speed", a => {LayerSet(a,"animation_speed");return null;});
                Register("layer_"+kind+"_speedtype", a => {LayerSet(a,"animation_speed_type");return null;});
                Register("layer_"+kind+"_get_speed", a => Number(Member(Layer(TextArg(a,0)),"animation_speed")));
            }
            Register("layer_create", a => {
                string name = a.Length > 1 ? TextArg(a, 1) : "dynamic-layer-" + layers.Count;
                Layer(name)["depth"] = Arg(a, 0); return name; });
            Register("layer_background_create", a => {
                Layer(TextArg(a, 0))["sprite"] = a[1]; return a[0]; });
            Register("layer_background_vtiled", a => { LayerSet(a, "tiled"); return null; });
            Register("layer_background_htiled", a => { LayerSet(a, "tiled"); return null; });
            Register("fx_get_parameters", a => Layer(TextArg(a, 0)));
            Register("fx_get_name", a => Member(Layer(TextArg(a, 0)), "effect") ?? TextArg(a, 0));
            Register("fx_set_parameters", a => {
                if (a[1] is Dictionary<string, object> map) foreach (var pair in map.ToArray()) Layer(TextArg(a, 0))[pair.Key] = pair.Value;
                return null; });
            Register("fx_set_parameter", a => { Layer(TextArg(a, 0))[TextArg(a, 1)] = a[2]; return null; });
            Register("layer_sprite_exists", a => layers.ContainsKey(TextArg(a, 0)));
            Register("asset_get_name", a => a[0] is GmlObject o ? o.type : a[0]);
            Register("window_get_x", a => 0d); Register("window_get_y", a => 0d);
            Register("window_get_width", a => 1280d); Register("window_get_height", a => 720d);
            Register("window_get_fullscreen", a => false);
            Register("window_has_focus", a => true);
        }
    }
}
