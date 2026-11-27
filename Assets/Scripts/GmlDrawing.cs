using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed class GmlDraw
    {
        public string kind, texture, text, font, shader, target, owner;
        public int skinLane = -1;
        public int skinHoldIndex = -1;
        public string skinPart;
        public bool skinHoldStitched;
        public double frame, depth;
        public Vector2[] points;
        public Vector2 scale = Vector2.one;
        public Rect uv = new Rect(0, 0, 1, 1);
        public Color color = Color.white;
        public Color[] colors;
        public int alignment;
        public int verticalAlignment;
        public double lineAdvance;
        public int phase;
        public int blendSource = 5, blendDestination = 10, blendOperation;
        public int colorMask = 15;
        public Dictionary<string, double[]> uniforms;
        public Dictionary<string, string> samplers;
        public GmlDraw Copy() => (GmlDraw)MemberwiseClone();
    }
    public sealed partial class GmlRuntime
    {
        public sealed class SurfaceData
        {
            public string id;
            public int width, height, revision, frame = -1;
            public readonly List<GmlDraw> commands = new List<GmlDraw>();
        }
        public sealed class GeneratedSprite
        {
            public string id, surface;
            public Rect crop;
            public Vector2 origin;
        }
        public readonly Dictionary<string, SurfaceData> surfaceData = new Dictionary<string, SurfaceData>();
        public readonly Dictionary<string, GeneratedSprite> generatedSprites = new Dictionary<string, GeneratedSprite>();
        readonly HashSet<string> deletedSprites = new HashSet<string>();
        readonly List<GmlDraw> pendingDraws = new List<GmlDraw>();
        bool insideDraw;
        int surfaceFrame;
        Matrix4x4 drawMatrix = Matrix4x4.identity;
        string surfaceTarget;
        int surfaceIndex;
        int drawPhase;
        string drawingOwner;
        int blendSource=5,blendDestination=10,blendOperation;
        int colorMask = 15;
        int verticalAlignment;
        readonly HashSet<string> surfaces = new HashSet<string>();
        readonly HashSet<string> surfaceSnapshots = new HashSet<string>();
        void CollectSurfaceSnapshots()
        {
            if(surfaceSnapshots.Count==0) return;
            var referenced=new HashSet<string>();
            void Visit(string id) {
                if(id==null || !surfaceSnapshots.Contains(id) || !referenced.Add(id)) return;
                if(surfaceData.TryGetValue(id,out var snapshot))
                    foreach(var command in snapshot.commands) VisitCommand(command);
            }
            void VisitCommand(GmlDraw command) {
                Visit(command.texture);
                if(command.samplers!=null) foreach(var name in command.samplers.Values) Visit(name);
            }
            foreach(var data in surfaceData.Values.Where(data=>!surfaceSnapshots.Contains(data.id)))
                foreach(var command in data.commands) VisitCommand(command);
            foreach(var command in draws.Concat(pendingDraws)) VisitCommand(command);
            foreach(var sprite in generatedSprites.Values) Visit(sprite.surface);
            foreach(var id in surfaceSnapshots.Where(id=>!referenced.Contains(id)).ToArray()) {
                surfaceSnapshots.Remove(id); surfaceData.Remove(id); surfaces.Remove(id);
            }
        }
        readonly Dictionary<string, string> samplers = new Dictionary<string, string>();
        public readonly Dictionary<string, bool> samplerRepeat = new Dictionary<string, bool>();
        public Func<string, Vector2> SpriteSize;
        public Func<string, Vector2> SpriteOrigin;
        public Func<string, string, double> MeasureText;
        public Func<string, string, double> MeasureTextHeight;
        public int TextLayoutRevision;
        public Func<string, double> SpritePlayback;
        public Func<string, Texture> DynamicTexture;
        public static Color PackedColor(double value)
        {
            uint bits = (uint)value;
            return new Color32((byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), 255);
        }
        GmlDraw Command(string kind, string texture, Vector2[] points, Color? color = null)
        {
            if (!drawMatrix.Equals(Matrix4x4.identity)) {
                var transformed = new Vector2[points.Length];
                for (int i = 0; i < points.Length; i++)
                    transformed[i] = drawMatrix.MultiplyPoint3x4(points[i]);
                points = transformed;
            }
            var command = new GmlDraw { kind = kind, texture = texture, points = points, depth = drawingDepth,
                color = color ?? new Color(drawColor.r, drawColor.g, drawColor.b, drawAlpha),
                shader = drawShader, target = surfaceTarget, phase = drawPhase, owner=drawingOwner,
                blendSource=blendSource,blendDestination=blendDestination,blendOperation=blendOperation,
                colorMask=colorMask, verticalAlignment=verticalAlignment,
                uniforms = uniforms.Count == 0 ? null : uniforms.ToDictionary(p => p.Key, p => p.Value.ToArray()),
                samplers = samplers.Count == 0 ? null : new Dictionary<string, string>(samplers) };
            if (GameplayContext && (drawingOwner == "o_noteoverlay" ||
                (drawingOwner?.StartsWith("o_holdnote_overlay", StringComparison.Ordinal) ?? false)))
                command.depth = Math.Max(command.depth, Math.Max(
                    Number(Member(noteRenderer,"depth")),Number(Member(heldRenderer,"depth"))) + 1);
            if (surfaceTarget != null && surfaceData.TryGetValue(surfaceTarget, out var data))
            {
                if (data.frame != surfaceFrame) { data.commands.Clear(); data.frame = surfaceFrame; }
                if (kind == "clear") data.commands.Clear();
                data.commands.Add(command); data.revision++;
            }
            else if (insideDraw) draws.Add(command);
            else pendingDraws.Add(command);
            return command;
        }
        Vector2 DrawingSize(string name)
        {
            var dynamicTexture=DynamicTexture?.Invoke(name);
            if(!ReferenceEquals(dynamicTexture,null)) return new Vector2(dynamicTexture.width,dynamicTexture.height);
            if (name == "application_surface") return new Vector2(320,180);
            if (surfaceData.TryGetValue(name, out var surface)) return new Vector2(surface.width, surface.height);
            if (generatedSprites.TryGetValue(name, out var sprite)) return sprite.crop.size;
            return SpriteSize?.Invoke(name) ?? new Vector2(320,180);
        }
        Vector2 DrawingOrigin(string name) => generatedSprites.TryGetValue(name, out var sprite) ?
            sprite.origin : SpriteOrigin?.Invoke(name) ?? Vector2.zero;
        GmlDraw Sprite(string name, double frame, double x, double y, double sx, double sy, double angle, Color color)
        {
            var size = DrawingSize(name);
            var origin = DrawingOrigin(name);
            double radians = -angle * Math.PI / 180;
            var corners = new[] { -origin, new Vector2(size.x - origin.x, -origin.y),
                size - origin, new Vector2(-origin.x, size.y - origin.y) };
            for (int i = 0; i < corners.Length; i++)
            {
                double px = corners[i].x * sx, py = corners[i].y * sy;
                corners[i] = new Vector2((float)(x + px * Math.Cos(radians) - py * Math.Sin(radians)),
                    (float)(y + px * Math.Sin(radians) + py * Math.Cos(radians)));
            }
            var command = Command(name == "application_surface" || name.StartsWith("surface:") ? "surface" : "sprite",
                name, corners, color);
            command.frame = frame;
            return command;
        }
        void DrawSelf(GmlObject obj)
        {
            string sprite=String(Member(obj,"sprite_index"));
            if (string.IsNullOrEmpty(sprite) || sprite=="-1") return;
            var color = PackedColor(Number(Member(obj, "image_blend")));
            color.a = (float)Number(Member(obj, "image_alpha"));
            Sprite(sprite, Number(Member(obj, "image_index")),
                Number(Member(obj, "x")), Number(Member(obj, "y")), Number(Member(obj, "image_xscale")),
                Number(Member(obj, "image_yscale")), Number(Member(obj, "image_angle")), color);
        }
        void Rectangle(double x, double y, double right, double bottom, bool outline, Color? color = null,
            Color[] colors = null)
        {
            if (!outline)
                Command("rectangle", null, new[] { new Vector2((float)x, (float)y), new Vector2((float)right, (float)y),
                    new Vector2((float)right, (float)bottom), new Vector2((float)x, (float)bottom) }, color).colors = colors;
            else
            {
                Rectangle(x, y, right, y + 1, false, color, colors);
                Rectangle(x, bottom - 1, right, bottom, false, color, colors);
                Rectangle(x, y + 1, x + 1, bottom - 1, false, color, colors);
                Rectangle(right - 1, y + 1, right, bottom - 1, false, color, colors);
            }
        }
        void SetupDrawingNatives()
        {
            Register("unity_story_wrap", a => NarrativeTextLayout.Wrap(TextArg(a, 0), Arg(a, 1, -1),
                text => MeasureText?.Invoke(drawFont, text) ?? text.Length * 5d));
            Register("unity_story_pages", a => NarrativeTextLayout.Pages(TextArg(a, 0), Arg(a, 1, 308),
                (int)Arg(a, 2, 10), text => MeasureText?.Invoke(drawFont, text) ?? text.Length * 5d)
                .Select(page => (object)page).ToList());
            Register("unity_story_auto_done", a => {
                var box = a[0] as GmlObject;
                if (box == null || !Truth(Member(box, "done"))) return false;
                var pages = Member(box, "unity_pages") as List<object>;
                int page = (int)Number(Member(box, "unity_page"));
                if (pages == null || page + 1 >= pages.Count) return true;
                box["unity_page"] = (double)(page + 1);
                box["done"] = box["confirmed"] = false;
                RunEvent(box, "Other_10");
                return false;
            });
            Register("unity_story_fullscreen_next", a => AdvanceFullscreenPage(a[0] as GmlObject));
            Register("unity_story_fullscreen_done", a => {
                var box = a[0] as GmlObject;
                return Truth(Member(box, "done")) && !AdvanceFullscreenPage(box);
            });
            Register("draw_set_alpha", a => { drawAlpha = (float)Math.Max(0, Math.Min(1, Arg(a, 0))); return null; });
            Register("draw_get_alpha", a => (double)drawAlpha);
            Register("draw_get_halign", a => (double)alignment);
            Register("draw_get_color", a => {
                var color=(Color32)drawColor; return (double)(color.r | color.g<<8 | color.b<<16); });
            Register("string_width", a => MeasureText?.Invoke(drawFont,TextArg(a,0)) ?? TextArg(a,0).Length*5d);
            Register("string_height", a => MeasureTextHeight?.Invoke(drawFont, TextArg(a,0)) ??
                (TextArg(a,0).Count(ch => ch == '\n') + 1) * 10d);
            Register("draw_set_color", a => { drawColor = PackedColor(Arg(a, 0)); return null; });
            natives["draw_set_colour"] = natives["draw_set_color"];
            Register("draw_set_halign", a => { alignment = (int)Arg(a, 0); return null; });
            Register("draw_set_valign", a => { verticalAlignment=(int)Arg(a,0); return null; });
            Register("draw_get_valign", a => (double)verticalAlignment);
            Register("draw_set_font", a => { drawFont = TextArg(a, 0); return null; });
            Register("font_add_sprite", a => TextArg(a,0)=="sp_combofont_newer" ? "fnt_combo" : "fnt_phosphor");
            Register("draw_set_default", a => { drawColor = Color.white; drawAlpha = 1; alignment = 0; return null; });
            natives["draw_sprite_ext"] = (env, a) =>
            {
                Color color = PackedColor(Arg(a, 7, 16777215)); color.a = (float)Arg(a, 8, 1);
                var command = Sprite(TextArg(a, 0), Arg(a, 1), Arg(a, 2), Arg(a, 3), Arg(a, 4, 1), Arg(a, 5, 1), Arg(a, 6), color);
                if (drawingOwner == "obj_note_rendering" || drawingOwner == "obj_pressed_holds") {
                    command.skinLane = (int)Number(Name("i", env));
                    bool hold = drawingOwner == "obj_pressed_holds" || Number(Member(Name("note", env), "type")) == 3;
                    var laneSprites = Member(noteRenderer, "lane_sprites") as List<object>;
                    var sprites = laneSprites != null && command.skinLane >= 0 && command.skinLane < laneSprites.Count ?
                        laneSprites[command.skinLane] as List<object> : null;
                    bool body = sprites != null && sprites.Count > 2 && String(sprites[2]) == command.texture;
                    command.skinPart = !hold ? "Note" : body ? "Body" :
                        Math.Abs(Arg(a, 3) - Number(Name("endypos", env))) < .01 ? "Tail" : "Head";
                    if (hold) command.skinHoldIndex = (int)Number(drawingOwner == "obj_pressed_holds" ?
                        Member(Name("hold",env),"j") : Name("j",env));
                }
                return null;
            };
            Register("draw_sprite", a =>
            {
                Sprite(TextArg(a, 0), Arg(a, 1), Arg(a, 2), Arg(a, 3), 1, 1, 0,
                    new Color(drawColor.r, drawColor.g, drawColor.b, drawAlpha)); return null;
            });
            Register("draw_sprite_stretched", a =>
            {
                var size = SpriteSize?.Invoke(TextArg(a, 0)) ?? new Vector2(320, 180);
                Sprite(TextArg(a, 0), Arg(a, 1), Arg(a, 2), Arg(a, 3),
                    Arg(a, 4) / size.x, Arg(a, 5) / size.y, 0,
                    new Color(drawColor.r, drawColor.g, drawColor.b, drawAlpha)); return null;
            });
            natives["draw_self"] = (env, a) => { DrawSelf(env.self); return null; };
            Register("draw_rectangle", a => { Rectangle(Arg(a, 0), Arg(a, 1), Arg(a, 2), Arg(a, 3), Truth(a[4])); return null; });
            Register("draw_rectangle_colour", a =>
            {
                var colors = a.Skip(4).Take(4).Select(v => { var c = PackedColor(Number(v)); c.a = drawAlpha; return c; }).ToArray();
                Rectangle(Arg(a, 0), Arg(a, 1), Arg(a, 2), Arg(a, 3), Truth(a[8]), colors: colors);
                return null;
            });
            natives["draw_rectangle_color"] = natives["draw_rectangle_colour"];
            Register("draw_line_width", a =>
            {
                var from = new Vector2((float)Arg(a, 0), (float)Arg(a, 1));
                var to = new Vector2((float)Arg(a, 2), (float)Arg(a, 3));
                var normal = new Vector2(-(to.y - from.y), to.x - from.x).normalized * (float)Arg(a, 4, 1) / 2;
                Command("rectangle", null, new[] { from - normal, to - normal, to + normal, from + normal });
                return null;
            });
            natives["draw_line"] = (env, a) => natives["draw_line_width"](env, a.Concat(new object[] { 1d }).ToArray());
            Register("draw_line_width_color", a => {
                var from=new Vector2((float)Arg(a,0),(float)Arg(a,1));
                var to=new Vector2((float)Arg(a,2),(float)Arg(a,3));
                var normal=new Vector2(-(to.y-from.y),to.x-from.x).normalized*(float)Arg(a,4)/2;
                var first=PackedColor(Arg(a,5)); first.a=drawAlpha;
                var last=PackedColor(Arg(a,6)); last.a=drawAlpha;
                Command("rectangle",null,new[] {from-normal,to-normal,to+normal,from+normal}).colors=
                    new[] {first,last,last,first};
                return null;
            });
            natives["draw_line_width_colour"]=natives["draw_line_width_color"];
            Register("draw_triangle", a =>
            {
                Command("triangle", null, new[] { new Vector2((float)Arg(a, 0), (float)Arg(a, 1)),
                    new Vector2((float)Arg(a, 2), (float)Arg(a, 3)), new Vector2((float)Arg(a, 4), (float)Arg(a, 5)) });
                return null;
            });
            Register("draw_circle", a =>
            {
                var points = new Vector2[32];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector2(
                    (float)(Arg(a, 0) + Math.Cos(i * Math.PI / 16) * Arg(a, 2)),
                    (float)(Arg(a, 1) + Math.Sin(i * Math.PI / 16) * Arg(a, 2)));
                Command("polygon", null, points); return null;
            });
            Register("draw_text", a =>
            {
                var command = Command("text", null, new[] { new Vector2((float)Arg(a, 0), (float)Arg(a, 1)) });
                command.text = TextArg(a, 2); command.font = drawFont; command.alignment = alignment;
                return null;
            });
            natives["draw_text_o"] = (env,a) => natives["draw_text"](env,new object[] { a[0],Arg(a,1)-1,a[2] });
            natives["draw_text_offset"] = natives["draw_text_o"];
            Register("draw_text_ext", a => {
                var command=Command("text",null,new[] {new Vector2((float)Arg(a,0),(float)Arg(a,1))});
                command.text=WrapText(TextArg(a,2),Arg(a,4,320)); command.font=drawFont; command.alignment=alignment;
                command.lineAdvance=Arg(a,3);
                return null; });
            Register("draw_text_outlined_wrap", a => {
                var command=Command("text",null,new[] {new Vector2((float)Arg(a,0),(float)Arg(a,1))});
                command.text=WrapText(TextArg(a,2),Arg(a,4,320)); command.font=drawFont; command.alignment=alignment;
                command.lineAdvance=Arg(a,3);
                return null; });
            Register("draw_text_transformed", a =>
            {
                var command = Command("text", null, new[] { new Vector2((float)Arg(a, 0), (float)Arg(a, 1)) });
                command.text = TextArg(a, 2); command.font = drawFont; command.alignment = alignment;
                command.scale = new Vector2((float)Arg(a, 3), (float)Arg(a, 4)); return null;
            });
            Register("draw_text_outlined", a =>
            {
                var color = PackedColor(Arg(a, 3));
                color.a = drawAlpha;
                var command = Command("text", null, new[] { new Vector2((float)Arg(a, 0), (float)Arg(a, 1)) }, color);
                command.text = TextArg(a, 2); command.font = drawFont; command.alignment = alignment; return null;
            });
            Register("draw_sprite_part", a =>
            {
                var size = DrawingSize(TextArg(a, 0));
                var command = Command("sprite", TextArg(a, 0), new[] {
                    new Vector2((float)Arg(a,6),(float)Arg(a,7)),
                    new Vector2((float)(Arg(a,6)+Arg(a,4)),(float)Arg(a,7)),
                    new Vector2((float)(Arg(a,6)+Arg(a,4)),(float)(Arg(a,7)+Arg(a,5))),
                    new Vector2((float)Arg(a,6),(float)(Arg(a,7)+Arg(a,5))) });
                command.frame = Arg(a,1);
                command.uv = new Rect((float)Arg(a,2)/size.x,1-(float)(Arg(a,3)+Arg(a,5))/size.y,
                    (float)Arg(a,4)/size.x,(float)Arg(a,5)/size.y);
                return null;
            });
            Register("draw_sprite_part_ext", a => {
                var size = DrawingSize(TextArg(a, 0));
                double x = Arg(a,6), y = Arg(a,7), width = Arg(a,4)*Arg(a,8), height = Arg(a,5)*Arg(a,9);
                var color = PackedColor(Arg(a,10,16777215)); color.a = (float)Arg(a,11,1);
                var command = Command("sprite", TextArg(a,0), new[] {
                    new Vector2((float)x,(float)y), new Vector2((float)(x+width),(float)y),
                    new Vector2((float)(x+width),(float)(y+height)), new Vector2((float)x,(float)(y+height))
                }, color);
                command.frame = Arg(a,1);
                command.uv = new Rect((float)Arg(a,2)/size.x,1-(float)(Arg(a,3)+Arg(a,5))/size.y,
                    (float)Arg(a,4)/size.x,(float)Arg(a,5)/size.y);
                return null;
            });
            Register("sprite_get_width", a => (double)DrawingSize(TextArg(a, 0)).x);
            Register("sprite_get_height", a => (double)DrawingSize(TextArg(a, 0)).y);
            Register("sprite_get_texture", a => a[0]);
            // The scene renderer owns the final application-surface presentation.
            Register("application_surface_draw_enable", a => null);
            Register("gpu_set_texrepeat_ext", a => { samplerRepeat[TextArg(a,0)] = Truth(a[1]); return null; });
            Register("sprite_exists", a => DrawingSize(TextArg(a, 0)).x > 0);
            Register("sprite_get_xoffset", a => (double)DrawingOrigin(TextArg(a, 0)).x);
            Register("sprite_get_yoffset", a => (double)DrawingOrigin(TextArg(a, 0)).y);
            Register("shader_get_uniform", a => a[1]); Register("shader_get_sampler_index", a => a[1]);
            Register("shader_set", a => {
                drawShader = TextArg(a,0);
                uniforms.Clear();
                if (shaderUniforms.TryGetValue(drawShader,out var saved))
                    foreach (var pair in saved) uniforms[pair.Key]=pair.Value;
                return null;
            });
            Register("shader_reset", a => { drawShader = null; uniforms.Clear(); samplers.Clear(); return null; });
            Register("shader_set_uniform_f", a => {
                string name=TextArg(a,0);
                var values=a.Skip(1).Select(Number).ToArray();
                uniforms[name]=values;
                if (drawShader!=null) {
                    if (!shaderUniforms.TryGetValue(drawShader,out var saved))
                        shaderUniforms[drawShader]=saved=new Dictionary<string,double[]>();
                    saved[name]=values;
                }
                return null;
            });
            natives["shader_set_uniform_i"] = natives["shader_set_uniform_f"];
            natives["shader_set_uniform_f_array"] = (env,a) =>
                natives["shader_set_uniform_f"](env,new[] {a[0]}.Concat((List<object>)a[1]).ToArray());
            natives["shader_set_uniform_i_array"]=natives["shader_set_uniform_f_array"];
            Register("texture_set_stage", a => { samplers[TextArg(a, 0)] = TextArg(a, 1); return null; });
            Register("surface_create", a => {
                string id = "surface:" + (++surfaceIndex); surfaces.Add(id);
                surfaceData[id] = new SurfaceData { id = id, width = Math.Max(1,(int)Arg(a,0)),
                    height = Math.Max(1,(int)Arg(a,1)) };
                return id; });
            Register("surface_exists", a => TextArg(a, 0) == "application_surface" || surfaces.Contains(TextArg(a, 0)));
            Register("surface_target", a => { surfaceTarget = TextArg(a, 0); return null; });
            natives["surface_set_target"] = natives["surface_target"];
            Register("surface_untarget", a => { surfaceTarget = null; return null; });
            natives["surface_reset_target"] = natives["surface_untarget"];
            Register("surface_free", a => { surfaces.Remove(TextArg(a, 0)); surfaceData.Remove(TextArg(a,0)); return null; });
            Register("sprite_create_from_surface", a => {
                string id = "generated:" + (++surfaceIndex);
                generatedSprites[id] = new GeneratedSprite { id=id, surface=TextArg(a,0),
                    crop=new Rect((float)Arg(a,1),(float)Arg(a,2),(float)Arg(a,3),(float)Arg(a,4)),
                    origin=new Vector2((float)Arg(a,7),(float)Arg(a,8)) };
                return id; });
            Register("sprite_delete", a => { deletedSprites.Add(TextArg(a,0)); return null; });
            Register("surface_get_texture", a => a[0]);
            Register("surface_get_width", a => (double)DrawingSize(TextArg(a,0)).x);
            Register("surface_get_height", a => (double)DrawingSize(TextArg(a,0)).y);
            Register("surface_resize", a => {
                if(surfaceData.TryGetValue(TextArg(a,0),out var data)) { data.width=(int)Arg(a,1); data.height=(int)Arg(a,2); data.revision++; }
                return null; });
            Register("draw_surface", a =>
            {
                Sprite(TextArg(a, 0), 0, Arg(a, 1), Arg(a, 2), 1, 1, 0,
                    new Color(drawColor.r, drawColor.g, drawColor.b, drawAlpha)); return null;
            });
            Register("draw_surface_part", a => {
                var size = DrawingSize(TextArg(a,0));
                double x=Arg(a,5), y=Arg(a,6), width=Arg(a,3), height=Arg(a,4);
                var command=Command("surface",TextArg(a,0),new[] {
                    new Vector2((float)x,(float)y),new Vector2((float)(x+width),(float)y),
                    new Vector2((float)(x+width),(float)(y+height)),new Vector2((float)x,(float)(y+height))
                });
                command.uv=new Rect((float)Arg(a,1)/size.x,1-(float)(Arg(a,2)+height)/size.y,
                    (float)width/size.x,(float)height/size.y);
                return null;
            });
            Register("draw_surface_stretched", a =>
            {
                var size = DrawingSize(TextArg(a,0));
                Sprite(TextArg(a, 0), 0, Arg(a, 1), Arg(a, 2), Arg(a, 3) / size.x, Arg(a, 4) / size.y, 0,
                    new Color(drawColor.r, drawColor.g, drawColor.b, drawAlpha)); return null;
            });
            Register("draw_surface_part_ext", a =>
            {
                var size=DrawingSize(TextArg(a,0));
                double x=Arg(a,5),y=Arg(a,6),width=Arg(a,3)*Arg(a,7),height=Arg(a,4)*Arg(a,8);
                var color=PackedColor(Arg(a,9,16777215)); color.a=(float)Arg(a,10,1);
                var command=Command("surface",TextArg(a,0),new[] {
                    new Vector2((float)x,(float)y),new Vector2((float)(x+width),(float)y),
                    new Vector2((float)(x+width),(float)(y+height)),new Vector2((float)x,(float)(y+height))
                },color);
                command.uv=new Rect((float)Arg(a,1)/size.x,1-(float)(Arg(a,2)+Arg(a,4))/size.y,
                    (float)Arg(a,3)/size.x,(float)Arg(a,4)/size.y);
                return null;
            });
            Register("surface_copy", a =>
            {
                string source=TextArg(a,3), target=TextArg(a,0);
                if(source=="application_surface" && surfaceData.ContainsKey(target)) {
                    string previousTarget=surfaceTarget;
                    var previousMatrix=drawMatrix; drawMatrix=Matrix4x4.identity; surfaceTarget=target;
                    var command=Sprite(source,0,Arg(a,1),Arg(a,2),1,1,0,Color.white);
                    command.blendSource=1; command.blendDestination=0;
                    drawMatrix=previousMatrix; surfaceTarget=previousTarget;
                    return null;
                }
                if(!surfaceData.TryGetValue(source,out var data) || !surfaceData.ContainsKey(target)) return null;
                var snapshot="surface:"+(++surfaceIndex);
                var copy=new SurfaceData {id=snapshot,width=data.width,height=data.height,revision=1,frame=surfaceFrame};
                copy.commands.AddRange(data.commands.Select(c=>c.Copy()));
                surfaceData[snapshot]=copy; surfaces.Add(snapshot);
                surfaceSnapshots.Add(snapshot);
                string previous=surfaceTarget;
                var matrix=drawMatrix; drawMatrix=Matrix4x4.identity; surfaceTarget=target;
                Sprite(snapshot,0,Arg(a,1),Arg(a,2),1,1,0,Color.white);
                drawMatrix=matrix; surfaceTarget=previous;
                return null;
            });
            Register("draw_surface_ext", a =>
            {
                var color = PackedColor(Arg(a, 6, 16777215)); color.a = (float)Arg(a, 7, 1);
                Sprite(TextArg(a, 0), 0, Arg(a, 1), Arg(a, 2), Arg(a, 3), Arg(a, 4), Arg(a, 5), color); return null;
            });
            Register("draw_clear_alpha", a =>
            {
                var color = PackedColor(Arg(a, 0)); color.a = (float)Arg(a, 1);
                var size = surfaceTarget != null ? DrawingSize(surfaceTarget) : new Vector2(320,180);
                Command("clear", null, new[] { Vector2.zero, new Vector2(size.x,0), size, new Vector2(0,size.y) }, color);
                return null;
            });
            natives["draw_clear"] = (env,a) => natives["draw_clear_alpha"](env,new object[] {a[0],1d});
            Register("draw_surface_general", a =>
            {
                var size = DrawingSize(TextArg(a,0));
                double sx=Arg(a,7), sy=Arg(a,8), radians=-Arg(a,9)*Math.PI/180;
                var points = new[] { Vector2.zero, new Vector2((float)Arg(a,3),0),
                    new Vector2((float)Arg(a,3),(float)Arg(a,4)), new Vector2(0,(float)Arg(a,4)) };
                for(int i=0;i<points.Length;i++) {
                    double x=points[i].x*sx,y=points[i].y*sy;
                    points[i]=new Vector2((float)(Arg(a,5)+x*Math.Cos(radians)-y*Math.Sin(radians)),
                        (float)(Arg(a,6)+x*Math.Sin(radians)+y*Math.Cos(radians))); }
                var command=Command("surface",TextArg(a,0),points);
                command.uv=new Rect((float)Arg(a,1)/size.x,1-(float)(Arg(a,2)+Arg(a,4))/size.y,
                    (float)Arg(a,3)/size.x,(float)Arg(a,4)/size.y);
                command.colors=a.Skip(10).Take(4).Select(c => { var color=PackedColor(Number(c)); color.a=(float)Arg(a,14); return color; }).ToArray();
                return null;
            });
            Register("matrix_build_identity", a => Matrix4x4.identity);
            Register("MatrixTranslate", a => Matrix4x4.Translate(new Vector3((float)Arg(a, 0), (float)Arg(a, 1), (float)Arg(a, 2))));
            Register("MatrixScale", a => Matrix4x4.Scale(new Vector3((float)Arg(a, 0), (float)Arg(a, 1), 1)));
            Register("MatrixScaleTrans", a => Matrix4x4.Translate(new Vector3((float)Arg(a,0),(float)Arg(a,1))) *
                Matrix4x4.Scale(new Vector3((float)Arg(a,2),(float)Arg(a,3),1)));
            Register("MatrixRotateZ", a => {
                double radians = -Arg(a, 0) * Math.PI / 180;
                var matrix = Matrix4x4.identity;
                matrix.m00 = matrix.m11 = (float)Math.Cos(radians);
                matrix.m10 = (float)Math.Sin(radians);
                matrix.m01 = -matrix.m10;
                return matrix;
            });
            Register("MatrixSkew", a => { var m = Matrix4x4.identity; m.m01 = (float)Arg(a, 0); m.m10 = (float)Arg(a, 1); return m; });
            Register("matrix_multiply", a => a[1] is Matrix4x4 b && a[0] is Matrix4x4 x ? (object)(b * x) : Matrix4x4.identity);
            Register("matrix_set", a =>
            {
                if (a[1] is Matrix4x4 m) drawMatrix = m;
                else if (a[1] is List<object> values && values.Count == 16)
                {
                    var matrix = new Matrix4x4();
                    for (int i = 0; i < 16; i++) matrix[i] = (float)Number(values[i]);
                    drawMatrix = matrix;
                }
                return null;
            });
            Register("make_color_hsv", a =>
            {
                var color = (Color32)Color.HSVToRGB((float)(Arg(a, 0) / 255), (float)(Arg(a, 1) / 255), (float)(Arg(a, 2) / 255));
                return (double)(color.r | color.g << 8 | color.b << 16);
            });
            natives["make_colour_hsv"] = natives["make_color_hsv"];
            Register("make_color_rgb", a => (double)((int)Arg(a, 0) | (int)Arg(a, 1) << 8 | (int)Arg(a, 2) << 16));
            natives["make_colour_rgb"] = natives["make_color_rgb"];
            Register("merge_colour", a => { var c = Color32.Lerp((Color32)PackedColor(Arg(a, 0)),
                (Color32)PackedColor(Arg(a, 1)), (float)Arg(a, 2)); return (double)(c.r | c.g << 8 | c.b << 16); });
            Register("texture_get_texel_width", a => 1d / Math.Max(1,DrawingSize(TextArg(a,0)).x));
            natives["merge_color"]=natives["merge_colour"];
            Register("texture_get_texel_height", a => 1d / Math.Max(1,DrawingSize(TextArg(a,0)).y));
            Register("gpu_set_blendmode", a => {
                int mode=(int)Arg(a,0); blendOperation=0;
                blendSource=mode==3 ? 0 : 5;
                blendDestination=mode==1 ? 1 : mode==2 || mode==3 ? 6 : 10;
                return null; });
            Register("gpu_set_blendmode_ext", a => { blendSource=(int)Arg(a,0); blendDestination=(int)Arg(a,1); blendOperation=0; return null; });
            Register("gpu_get_colorwriteenable", a => new List<object> {
                (colorMask & 8) != 0, (colorMask & 4) != 0, (colorMask & 2) != 0, (colorMask & 1) != 0
            });
            Register("gpu_set_colorwriteenable", a => {
                var channels = a.Length == 1 ? ((List<object>)a[0]).ToArray() : a;
                colorMask = (Truth(channels[0]) ? 8 : 0) | (Truth(channels[1]) ? 4 : 0) |
                    (Truth(channels[2]) ? 2 : 0) | (Truth(channels[3]) ? 1 : 0);
                return null;
            });
            Register("display_get_gui_width", a => 320d); Register("display_get_gui_height", a => 180d);
            Register("display_get_width", a => 1280d); Register("display_get_height", a => 720d);
            SetupCalendarNatives();
            // Window jokes are drawn inside the reconstruction; scripts never alter the desktop.
            foreach (string name in new[] { "gpu_set_tex_filter",
                "draw_enable_alphablend", "window_set_caption", "window_set_position", "window_set_size",
                "window_set_fullscreen", "window_set_cursor", "show_debug_message" })
                Register(name, a => null);
        }
        bool AdvanceFullscreenPage(GmlObject box)
        {
            if (box == null || !Truth(Member(box, "done")) || Truth(Member(global, "story_paused"))) return false;
            var pages = Member(box, "unity_pages") as List<object>;
            int page = (int)Number(Member(box, "unity_page"));
            if (pages == null || page + 1 >= pages.Count) return false;
            box["unity_page"] = (double)(page + 1);
            box["unity_keep_pages"] = true;
            Invoke(Member(box, "addMessage"), box, "", Number(Member(box, "unity_page_speed")));
            return true;
        }
    }
}
