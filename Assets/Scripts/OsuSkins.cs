using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public static class OsuSkins
    {
        static readonly List<OsuSkinProfile> skins = new List<OsuSkinProfile>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<BitmapFont, BitmapFont> fonts = new Dictionary<BitmapFont, BitmapFont>();
        static OsuSkinProfile selected;
        static string RemovedKey(string id) => "osu.skin.removed." + id;
        static bool ready;
        static bool track, notes, judgements, combo, sounds, effects;
        public static string[] Names { get { Ensure(); return new[] { "Original" }.Concat(skins.Select(s => s.Name)).ToArray(); } }
        public static OsuSkinProfile Selected { get { Ensure(); return selected; } }
        public static bool HasHitEffect => Selected != null && effects && selected.Lighting(false).Length != 0;
        public static bool HasHoldEffect => Selected != null && effects && selected.Lighting(true).Length != 0;
        public static bool HasTrack => Selected != null && track;
        public static bool HasTypography => Selected != null && (combo || judgements);
        public static bool HasPressLight => HasTrack;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Release(); ready = false; skins.Clear(); selected = null; }
        static void Ensure()
        {
            if (ready) return;
            ready = true;
            foreach (string root in new[] { Path.Combine(ContentFiles.Root, "OsuSkins"),
                Path.Combine(Application.persistentDataPath, "OsuSkins") })
                if (Directory.Exists(root))
                    foreach (string folder in Directory.GetDirectories(root).OrderBy(path => path, StringComparer.Ordinal))
                        try {
                            if (!folder.EndsWith(".importing") && !PlayerPrefs.HasKey(RemovedKey(Path.GetFileName(folder))) &&
                                skins.All(s => Path.GetFileName(s.Folder) != Path.GetFileName(folder)))
                                skins.Add(new OsuSkinProfile(folder));
                        }
                        catch (IOException error) { Debug.LogWarning("Skin: " + error.Message); }
            Configure();
        }
        public static void Configure()
        {
            if (!ready) { Ensure(); return; }
            string id = PlayerPrefs.GetString("osu.skin", "");
            var next = skins.FirstOrDefault(s => Path.GetFileName(s.Folder) == id);
            if (next != selected) { Release(); selected = next; }
            track = Toggle("track"); notes = Toggle("notes"); judgements = Toggle("judgements");
            combo = Toggle("combo"); sounds = Toggle("sounds"); effects = Toggle("effects");
        }
        static bool Toggle(string key) => PlayerPrefs.GetFloat("original.option.osu_" + key, 1) != 0;
        public static int Index { get { Ensure(); return selected == null ? 0 : skins.IndexOf(selected) + 1; } }
        public static void Select(int index)
        {
            Ensure();
            index = Math.Max(0, Math.Min(skins.Count, index));
            PlayerPrefs.SetString("osu.skin", index == 0 ? "" : Path.GetFileName(skins[index - 1].Folder));
            PlayerPrefs.Save(); Configure();
        }
        public static void Import(string path)
        {
            string folder = OsuSkinArchive.Import(path, Path.Combine(Application.persistentDataPath, "OsuSkins"));
            PlayerPrefs.DeleteKey(RemovedKey(Path.GetFileName(folder)));
            Reset(); Ensure();
            Select(skins.FindIndex(s => Path.GetFileName(s.Folder) == Path.GetFileName(folder)) + 1);
        }
        public static bool DeleteSelected()
        {
            Ensure();
            if (selected == null) return false;
            string id = Path.GetFileName(selected.Folder);
            // Bundled skins are read-only in builds; a tombstone also hides duplicate imports.
            string imported = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "OsuSkins", id));
            string root = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "OsuSkins")) +
                Path.DirectorySeparatorChar;
            if (!imported.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrEmpty(id) || id == "." || id == "..")
                throw new IOException("Invalid skin directory.");
            FmodAudio.ReleaseFiles(selected.Folder);
            FmodAudio.ReleaseFiles(imported);
            if (Directory.Exists(imported)) Directory.Delete(imported, true);
            PlayerPrefs.SetInt(RemovedKey(id), 1);
            Select(0);
            skins.RemoveAll(s => Path.GetFileName(s.Folder) == id);
            PlayerPrefs.Save();
            return true;
        }
        public static void Prepare(BitmapFont originalCombo)
        {
            if (Selected == null) return;
            if (notes)
                for (int lane = 0; lane < 4; lane++)
                    foreach (string part in new[] {"Note", "Head", "Body", "Tail"})
                        foreach (string file in selected.NoteAnimation(lane,part)) Load(file,false);
            if (judgements)
                foreach (string judgement in new[] {"mania-hit300g", "mania-hit300", "mania-hit200", "mania-hit100", "mania-hit0"}) {
                    string key = "Hit" + judgement.Substring("mania-hit".Length);
                    foreach (string image in selected.Animation(selected.Setting(key, judgement))) Load(image);
                }
            if (effects) {
                foreach (bool hold in new[] {false,true})
                    foreach (string frame in selected.Lighting(hold)) Load(frame, false);
            }
            if (track) {
                foreach(var frame in selected.StageLight()) Load(frame,false);
                foreach(var frame in selected.Animation(selected.Setting("StageHint","mania-stage-hint")))
                    Load(frame,false);
                PressLight(0);
                Track(); Bottom();
                for (int lane = 0; lane < 4; lane++)
                    Load(KeyFile(lane,true),false);
            }
            ComboFont(originalCombo);
            string sound = sounds ? selected.HitSound(SoundBank) : null;
            if (sound != null) FmodAudio.FileClip(sound);
        }
        static void Release()
        {
            foreach (var pair in fonts) if (pair.Value != null && pair.Value != pair.Key) UnityEngine.Object.Destroy(pair.Value);
            fonts.Clear();
            foreach (var texture in textures.Values) if (texture != null) UnityEngine.Object.Destroy(texture);
            textures.Clear();
        }
        static Texture2D Load(string file, bool crop = true)
        {
            if (file == null) return null;
            string key = file + (crop ? ":crop" : ":full");
            if (textures.TryGetValue(key, out var cached)) return cached;
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false) {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var bytes=File.ReadAllBytes(file);
            if(OsuSkinPng.Reduce(bytes,Math.Min(4096,Math.Max(1,SystemInfo.maxTextureSize)),
                out int width,out int height,out var rgba)) {
                UnityEngine.Object.Destroy(image);
                image=new Texture2D(width,height,TextureFormat.RGBA32,false) {
                    filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
                image.LoadRawTextureData(rgba); image.Apply();
            }
            else if (!image.LoadImage(bytes)) { UnityEngine.Object.Destroy(image); textures[key] = null; return null; }
            if (crop) {
                var pixels = image.GetPixels32();
                int left = image.width, bottom = image.height, right = -1, top = -1;
                for (int y = 0; y < image.height; y++)
                    for (int x = 0; x < image.width; x++)
                        if (pixels[y * image.width + x].a > 2) {
                            left = Math.Min(left, x); right = Math.Max(right, x);
                            bottom = Math.Min(bottom, y); top = Math.Max(top, y);
                        }
                if (right < left) {
                    UnityEngine.Object.Destroy(image); textures[key]=null; return null;
                }
                if (left != 0 || bottom != 0 || right != image.width - 1 || top != image.height - 1) {
                    var trimmed = new Texture2D(right - left + 1, top - bottom + 1, TextureFormat.RGBA32, false) {
                        filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    trimmed.SetPixels(image.GetPixels(left, bottom, trimmed.width, trimmed.height));
                    trimmed.Apply(); UnityEngine.Object.Destroy(image); image = trimmed;
                }
            }
            textures[key] = image; return image;
        }
        public static Texture Override(string name, double frame, int lane, string part)
        {
            if (Selected == null || name == null) return null;
            if(name=="osu-transparent") return TransparentBottomCover();
            if(name=="osu-judgement-line") {
                var frames=selected.Animation(selected.Setting("StageHint","mania-stage-hint"));
                return frames.Length==0?TransparentBottomCover():Load(frames[Math.Max(0,(int)frame)%frames.Length],false);
            }
            if (name=="osu-presslight") return PressLight(frame);
            if (name.StartsWith("osu-judgement:", StringComparison.Ordinal)) {
                int index = int.Parse(name.Substring("osu-judgement:".Length));
                var animation = JudgementAnimation(index);
                return animation.Length == 0 ? null : Load(animation[Math.Min(animation.Length-1,Math.Max(0,(int)frame))]);
            }
            if (name.StartsWith("osu-hit:", StringComparison.Ordinal)) {
                bool looping = name.EndsWith("lightingL");
                var animation = selected.Lighting(looping);
                return animation.Length == 0 ? null : Load(animation[looping ? Math.Max(0, (int)frame) % animation.Length :
                    Math.Min(animation.Length - 1, Math.Max(0, (int)frame))], false);
            }
            if (name.StartsWith("osu-key:", StringComparison.Ordinal)) {
                int column = int.Parse(name.Substring("osu-key:".Length));
                return Load(KeyFile(column,true),false);
            }
            if (name.StartsWith("osu-note:", StringComparison.Ordinal)) {
                var parts=name.Split(':');
                var animation=selected.NoteAnimation(int.Parse(parts[1]),parts[2]);
                return animation.Length==0?null:Load(animation[Math.Max(0,(int)frame)%animation.Length],false);
            }
            if (track && name.StartsWith("sp_pressindicator_iidxstyle",StringComparison.Ordinal))
                return TransparentBottomCover();
            if (judgements && (name == "sp_judgements" || name == "sp_judgements_2")) {
                int index = (int)frame;
                var names = new[] { null, "mania-hit300g", "mania-hit300", "mania-hit200", "mania-hit100", "mania-hit0" };
                var keys = new[] { null, "Hit300g", "Hit300", "Hit200", "Hit100", "Hit0" };
                if (index > 0 && index < names.Length) {
                    var animation = selected.Animation(selected.Setting(keys[index], names[index]));
                    return animation.Length == 0 ? null : Load(animation[0]);
                }
            }
            if (notes && OsuSkinLayout.UsesSkinNote(name,lane))
                return Load(selected.Note(lane, part),false);
            if (track && (name == "sp_laneOverlay" || name=="osu-track")) return Track();
            if (track && name == "sp_noteoverlay") return Bottom();
            if (track && OsuSkinLayout.IsBottomCover(name)) return TransparentBottomCover();
            return null;
        }
        static Texture2D TransparentBottomCover()
        {
            if (textures.TryGetValue(":bottom-cover",out var cached)) return cached;
            var image=new Texture2D(1,1,TextureFormat.RGBA32,false);
            image.SetPixel(0,0,Color.clear);
            image.Apply();
            textures[":bottom-cover"]=image;
            return image;
        }
        static Texture2D PressLight(double frame)
        {
            var animation=selected.StageLight();
            if(animation.Length>0) {
                string file=animation[Math.Max(0,(int)frame)%animation.Length];
                // A transparent placeholder should not suppress input feedback.
                var light=Load(file);
                if(light!=null && (light.width>1 || light.height>1)) return Load(file,false);
            }
            if(textures.TryGetValue(":press-fallback",out var cached)) return cached;
            var image=new Texture2D(32,192,TextureFormat.RGBA32,false) {
                filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            var pixels=new Color[32*192];
            for(int y=0;y<192;y++) for(int x=0;x<32;x++) {
                float fade=1-y/191f;
                pixels[y*32+x]=new Color(1,1,1,fade*fade);
            }
            image.SetPixels(pixels); image.Apply(); textures[":press-fallback"]=image;
            return image;
        }
        public static GmlDraw LanePress(int lane,float center,float width,double targetY,double time,
            float amount,float heightScale,float opacity,double depth)
        {
            if(!HasPressLight || amount<=0) return null;
            double frame=Math.Max(0,time*selected.StageLightRate);
            var image=PressLight(frame);
            var tint=OsuSkinLayout.ColumnColor(selected.Setting("ColourLight"+(lane+1),"255,255,255,255"),false);
            if(tint.a<=0) tint.a=1;
            float hit=402,light=413;
            if(float.TryParse(selected.Setting("HitPosition","402"),System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out float hitPosition)) hit=hitPosition;
            if(float.TryParse(selected.Setting("LightPosition","413"),System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out float lightPosition)) light=lightPosition;
            float bottom=(float)targetY+(light-hit)*(width+1)/selected.ColumnWidth(lane);
            return OsuSkinLayout.PressCommand(center,width,bottom,new Vector2(image.width,image.height),
                tint,opacity,amount,heightScale,frame,depth);
        }
        static Texture2D Track()
        {
            if (textures.TryGetValue(":track", out var cached)) return cached;
            var image = new Texture2D(320, 180, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color[320 * 180];
            for (int lane = 0; lane < 4; lane++) {
                var color=OsuSkinLayout.ColumnColor(selected.Setting("Colour"+(lane+1),"0,0,0,230"));
                for (int y = 0; y < 180; y++) for (int x = 114 + lane * 23; x < 137 + lane * 23; x++)
                    pixels[y * 320 + x] = color;
            }
            var lineColor=OsuSkinLayout.ColumnColor(selected.Setting("ColourColumnLine","255,255,255,255"));
            var widths=selected.Setting("ColumnLineWidth","1,1,1,1,1").Split(',');
            for(int line=0;line<5;line++) {
                if(line<widths.Length&&float.TryParse(widths[line],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out float lineWidth)&&lineWidth<=0) continue;
                int x=114+line*23;
                for(int y=0;y<180;y++) pixels[y*320+x]=lineColor;
            }
            image.SetPixels(pixels);
            foreach(bool right in new[] {false,true}) {
                string file=selected.Image(selected.Setting(right?"StageRight":"StageLeft",
                    right?"mania-stage-right":"mania-stage-left"));
                var side=Load(file,false);
                if(side==null) continue;
                int lane=right?3:0;
                float width=side.width*(file.Contains("@2x")?.3125f:.625f)*22/selected.ColumnWidth(lane);
                var rect=StageBounds(126,22,lane,144,side,file);
                rect.x=right?207:114-width; rect.width=width;
                StampRect(image,side,rect,true);
            }
            var bottomFrames=selected.Animation(selected.Setting("StageBottom","mania-stage-bottom"));
            Stamp(image,bottomFrames.Length==0?null:Load(bottomFrames[0]),114,0,93,36);
            for(int lane=0;lane<4;lane++) {
                string file=KeyFile(lane,false);
                var key=Load(file,false);
                if(key!=null) StampRect(image,key,StageBounds(126+lane*23,22,lane,144,key,file),true);
            }
            image.Apply(); textures[":track"] = image; return image;
        }
        static Texture2D Bottom()
        {
            if (textures.TryGetValue(":bottom", out var cached)) return cached;
            var image = new Texture2D(320, 180, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            image.SetPixels(new Color[320 * 180]);
            image.Apply(); textures[":bottom"] = image; return image;
        }
        static string KeyFile(int lane,bool pressed) => selected.Image(selected.Setting(
            "KeyImage"+lane+(pressed?"D":""),"mania-key"+(lane==0||lane==3?"1":"2")+(pressed?"D":"")));
        static Rect StageBounds(float center,float width,int lane,float targetY,Texture2D image,string file)
        {
            float hit=selected.ColumnValue("HitPosition",0,402);
            return OsuSkinLayout.StageRect(center,width,selected.ColumnWidth(lane),targetY,hit,
                new Vector2(image.width,image.height),file.Contains("@2x"));
        }
        public static Vector2[] PressedKeyQuad(int lane,float center,float width,double targetY)
        {
            string file=KeyFile(lane,true);
            var image=Load(file,false);
            if(image==null) return null;
            var rect=StageBounds(center,width,lane,(float)targetY,image,file);
            return new[] {new Vector2(rect.xMin,rect.yMin),new Vector2(rect.xMax,rect.yMin),
                new Vector2(rect.xMax,rect.yMax),new Vector2(rect.xMin,rect.yMax)};
        }
        static void StampRect(Texture2D target,Texture2D source,Rect rect,bool screenCoordinates=false)
        {
            if(rect.width<=0||rect.height<=0) return;
            for(int y=0;y<target.height;y++) for(int x=Math.Max(0,(int)Math.Floor(rect.xMin));
                x<Math.Min(target.width,(int)Math.Ceiling(rect.xMax));x++) {
                float sourceY=screenCoordinates?180-y-.5f:y+.5f;
                if(sourceY<rect.yMin||sourceY>=rect.yMax) continue;
                float v=(sourceY-rect.yMin)/rect.height;
                Color color=source.GetPixelBilinear((x+.5f-rect.xMin)/rect.width,screenCoordinates?1-v:v);
                Color back=target.GetPixel(x,y);
                float alpha=color.a+back.a*(1-color.a);
                target.SetPixel(x,y,alpha<=0?Color.clear:new Color(
                    (color.r*color.a+back.r*back.a*(1-color.a))/alpha,
                    (color.g*color.a+back.g*back.a*(1-color.a))/alpha,
                    (color.b*color.a+back.b*back.a*(1-color.a))/alpha,alpha));
            }
        }
        static void Stamp(Texture2D target, Texture2D source, int left, int bottom, int width, int height)
        {
            if (source == null) return;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) {
                    Color color = source.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                    Color back = target.GetPixel(left + x, bottom + y);
                    float alpha = color.a + back.a * (1 - color.a);
                    target.SetPixel(left + x, bottom + y, alpha == 0 ? Color.clear :
                        new Color((color.r * color.a + back.r * back.a * (1 - color.a)) / alpha,
                            (color.g * color.a + back.g * back.a * (1 - color.a)) / alpha,
                            (color.b * color.a + back.b * back.a * (1 - color.a)) / alpha, alpha));
                }
        }
        public static BitmapFont ComboFont(BitmapFont original)
        {
            if (Selected == null || !combo || original == null) return original;
            if (fonts.TryGetValue(original, out var cached)) return cached;
            var digits = Enumerable.Range(0, 10).Select(i => Load(selected.Image(selected.ComboPrefix + "-" + i),false)).ToArray();
            if (digits.Any(digit => digit == null)) { fonts[original] = original; return original; }
            // Share the canvas crop and baseline, so narrow digits retain their spacing.
            var bounds = new Rect(1,1,0,0);
            float left=1,bottom=1,right=0,top=0;
            foreach(var digit in digits) {
                var pixels=digit.GetPixels32();
                for(int y=0;y<digit.height;y++) for(int x=0;x<digit.width;x++)
                    if(pixels[y*digit.width+x].a>2) {
                        left=Math.Min(left,x/(float)digit.width); right=Math.Max(right,(x+1)/(float)digit.width);
                        bottom=Math.Min(bottom,y/(float)digit.height); top=Math.Max(top,(y+1)/(float)digit.height);
                    }
            }
            if(right<=left||top<=bottom) {fonts[original]=original;return original;}
            bounds=new Rect(left,bottom,right-left,top-bottom);
            var sourceSize=new Vector2(bounds.width*digits[0].width,bounds.height*digits[0].height);
            var glyphs=OsuSkinLayout.ComboMetrics(original.glyphs,sourceSize,
                selected.ComboOverlap*(selected.Image(selected.ComboPrefix+"-0").Contains("@2x")?2:1));
            const int atlasScale=4;
            var image = new Texture2D(original.atlas.width*atlasScale, original.atlas.height*atlasScale, TextureFormat.RGBA32, false) {
                filterMode = FilterMode.Bilinear };
            var previous=RenderTexture.active;
            var temporary=RenderTexture.GetTemporary(image.width,image.height,0,RenderTextureFormat.ARGB32);
            try {
                Graphics.Blit(original.atlas,temporary);
                RenderTexture.active=temporary;
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
            }
            finally { RenderTexture.active=previous; RenderTexture.ReleaseTemporary(temporary); }
            foreach(var old in original.glyphs)
                if(old.character>='0'&&old.character<='9')
                    image.SetPixels(old.x*atlasScale,image.height-(old.y+old.height)*atlasScale,
                        old.width*atlasScale,old.height*atlasScale,new Color[old.width*old.height*atlasScale*atlasScale]);
            foreach(var glyph in glyphs)
                if(glyph.character>='0'&&glyph.character<='9')
                    for(int y=0;y<glyph.height*atlasScale;y++) for(int x=0;x<glyph.width*atlasScale;x++)
                        image.SetPixel(glyph.x*atlasScale+x,image.height-(glyph.y+glyph.height)*atlasScale+y,
                            digits[glyph.character-'0'].GetPixelBilinear(bounds.x+(x+.5f)/(glyph.width*atlasScale)*bounds.width,
                                bounds.y+(y+.5f)/(glyph.height*atlasScale)*bounds.height));
            image.Apply(); textures[":combo"] = image;
            var font = ScriptableObject.CreateInstance<BitmapFont>();
            font.atlas = image; font.atlasScale=atlasScale; font.glyphs = glyphs;
            font.lineHeight = original.lineHeight; font.verticalOffset = original.verticalOffset;
            fonts[original] = font; return font;
        }
        static string[] JudgementAnimation(int index)
        {
            if (Selected == null || !judgements || index<1 || index>5) return Array.Empty<string>();
            string name=new[] {"mania-hit300g","mania-hit300","mania-hit200","mania-hit100","mania-hit0"}[index-1];
            string key="Hit"+name.Substring("mania-hit".Length);
            return selected.Animation(selected.Setting(key,name));
        }
        public static bool StyleCommands(List<GmlDraw> commands, OriginalArt art, double judgeAge, bool mirror = false,
            double targetY = 144, double animationTime = 0)
        {
            if (Selected == null) return false;
            bool changed=false;
            if(notes)
                foreach(var hold in commands.Where(command=>command.skinHoldIndex>=0&&
                    !command.skinHoldStitched&&OsuSkinLayout.UsesSkinNote(command.texture,command.skinLane))
                    .GroupBy(command=>(command.owner,command.skinLane,command.skinHoldIndex))) {
                    var body=hold.FirstOrDefault(command=>command.skinPart=="Body");
                    var head=hold.FirstOrDefault(command=>command.skinPart=="Head");
                    var tail=hold.FirstOrDefault(command=>command.skinPart=="Tail");
                    if(body==null||tail==null) continue;
                    int lane=mirror?3-body.skinLane:body.skinLane;
                    var tailImage=Load(selected.Note(lane,"Tail"),false);
                    var bodyImage=Load(selected.Note(lane,"Body"),false);
                    var headImage=head==null?null:Load(selected.Note(lane,"Head"),false);
                    if(tailImage==null||bodyImage==null||head!=null&&headImage==null) continue;
                    tail.points=OsuSkinLayout.NoteQuad(tail.points,new Vector2(tailImage.width,tailImage.height));
                    if(head!=null) head.points=OsuSkinLayout.NoteQuad(head.points,new Vector2(headImage.width,headImage.height));
                    OsuSkinLayout.StitchHold(body,head,tail,headImage==null?Vector2.zero:
                        new Vector2(headImage.width,headImage.height),new Vector2(tailImage.width,tailImage.height));
                    changed=true;
                }
            bool pressLight=HasPressLight;
            for(int i=0;i<commands.Count;i++) {
                var command=commands[i];
                if(command.texture?.StartsWith("osu-note:",StringComparison.Ordinal)==true) {
                    var parts=command.texture.Split(':');
                    int skinFrame=selected.NoteFrame(int.Parse(parts[1]),parts[2],animationTime);
                    if(command.frame!=skinFrame) {command.frame=skinFrame;changed=true;}
                }
                if (notes && OsuSkinLayout.UsesSkinNote(command.texture, command.skinLane) &&
                    command.texture.EndsWith("_extendnova", StringComparison.Ordinal)) {
                    command.color = new Color(0, 0, 0, command.color.a);
                    if (command.colors != null)
                        command.colors = command.colors.Select(color => new Color(0, 0, 0, color.a)).ToArray();
                    changed = true;
                }
                if(notes && OsuSkinLayout.UsesSkinNote(command.texture,command.skinLane)) {
                    int lane=mirror?3-command.skinLane:command.skinLane;
                    string part=command.skinPart??"Note";
                    var noteImage=Load(selected.Note(lane,part),false);
                    if(noteImage!=null) {
                        if(part=="Note") command.points=OsuSkinLayout.NoteQuad(command.points,
                            new Vector2(noteImage.width,noteImage.height));
                        command.texture="osu-note:"+lane+":"+part;
                        command.frame=selected.NoteFrame(lane,part,animationTime);
                        changed=true;
                    }
                }
                if(track && command.texture=="sp_laneOverlay") {
                    command.texture="osu-track";
                    command.color=Color.white;command.colors=null;
                    var frames=selected.Animation(selected.Setting("StageHint","mania-stage-hint"));
                    var lineImage=frames.Length==0?null:Load(frames[0],false);
                    if(lineImage!=null && (lineImage.width>1 || lineImage.height>1)) {
                        var line=OsuSkinLayout.JudgementLine(command,targetY,new Vector2(lineImage.width,lineImage.height));
                        commands.Insert(++i,line);
                    }
                    else {
                        var line=OsuSkinLayout.JudgementLine(command,targetY,new Vector2(93,1));
                        line.texture="sp_pixel";
                        commands.Insert(++i,line);
                    }
                    changed=true;
                }
                if(track && command.owner=="obj_laneoverlay" && command.texture=="sp_pixel") {
                    command.texture="osu-transparent"; changed=true;
                }
                // Post-draw note flashes can be emitted after the normal note pass.
                // Keep their original geometry, but use the selected skin's hit-effect
                // animation instead of leaving the original particle texture behind.
                if(effects && command.owner=="lane-hit-particles" &&
                    command.kind=="sprite" && command.texture!="osu-hit:lightingN" &&
                    command.texture!="osu-hit:lightingL" &&
                    command.texture!="sp_pixel") {
                    float left=command.points.Min(point=>point.x), right=command.points.Max(point=>point.x);
                    float center=(left+right)/2;
                    int lane=Mathf.Clamp(Mathf.RoundToInt((center-126)/23),0,3);
                    bool hold=command.texture.IndexOf("hold",StringComparison.OrdinalIgnoreCase)>=0;
                    var size=HitSize(hold,lane,22);
                    if(size != Vector2.zero) {
                        command.texture=hold ? "osu-hit:lightingL" : "osu-hit:lightingN";
                        command.frame=HitFrame(animationTime,hold);
                        command.points=new[] {
                            new Vector2(center-size.x/2, command.points.Min(point=>point.y)+
                                (command.points.Max(point=>point.y)-command.points.Min(point=>point.y))/2-size.y/2),
                            new Vector2(center+size.x/2, command.points.Min(point=>point.y)+
                                (command.points.Max(point=>point.y)-command.points.Min(point=>point.y))/2-size.y/2),
                            new Vector2(center+size.x/2, command.points.Min(point=>point.y)+
                                (command.points.Max(point=>point.y)-command.points.Min(point=>point.y))/2+size.y/2),
                            new Vector2(center-size.x/2, command.points.Min(point=>point.y)+
                                (command.points.Max(point=>point.y)-command.points.Min(point=>point.y))/2+size.y/2)
                        };
                        changed=true;
                    }
                }
                if(pressLight && OsuSkinLayout.IsOriginalPress(command)) {
                    commands.RemoveAt(i--); changed=true; continue;
                }
                if(!judgements) continue;
                bool text=command.kind=="text" && command.owner=="obj_judgement_display";
                int frame=text ? OsuSkinLayout.JudgementFrame(command.text) :
                    command.kind=="sprite" && (command.texture=="sp_judgements" || command.texture=="sp_judgements_2") ?
                        (int)command.frame : 0;
                if(frame<1||frame>5) continue;
                var animation=JudgementAnimation(frame);
                if(animation.Length==0) continue;
                int animationFrame=Math.Min(animation.Length-1,Math.Max(0,(int)(judgeAge*selected.FrameRate)));
                var image=Load(animation[animationFrame]);
                if(image==null) continue;
                if(text) {
                    string suffix=command.text.Substring(command.text.LastIndexOf(' ')+1);
                    float suffixWidth=suffix==command.text ? 0 : (float)art.Measure(command.font,suffix);
                    var replacements=OsuSkinLayout.TextJudgement(command,new Vector2(image.width,image.height),
                        art.Font(command.font).lineHeight,suffixWidth);
                    replacements[0].frame=animationFrame;
                    commands.RemoveAt(i); commands.InsertRange(i,replacements); i+=replacements.Length-1;
                }
                else {
                    command.texture="osu-judgement:"+frame; command.frame=animationFrame;
                    command.color=new Color(1,1,1,command.color.a); command.colors=null;
                    command.points=OsuSkinLayout.FitQuad(command.points,new Vector2(image.width,image.height),
                        OsuSkinLayout.JudgementScale);
                    command.uv=new Rect(0,0,1,1);
                }
                changed=true;
            }
            return changed;
        }
        public static bool HasPressedKey(int lane) => HasTrack && Load(KeyFile(lane,true),false) != null;
        public static bool PlayHit(FmodAudioSource source, float volume)
        {
            string file = Selected != null && sounds ? selected.HitSound(SoundBank) : null;
            if (file == null) return false;
            source.PlayFile(file, volume); return true;
        }
        static int SoundBank => Mathf.Clamp((int)PlayerPrefs.GetFloat("original.option.osu_sound_bank",0),0,2);
        public static double HitDuration => HasHitEffect ? Math.Max(.2,selected.Lighting(false).Length / selected.LightingRate(false)) : 0;
        public static double HitFrame(double age, bool hold = false) => Selected == null ? 0 : age * selected.LightingRate(hold);
        public static Vector2 HitSize(bool hold, int lane, float adaptedWidth, bool wide = false)
        {
            if(Selected==null) return Vector2.zero;
            var animation=selected.Lighting(hold);
            if(animation.Length==0) return Vector2.zero;
            var image=Load(animation[0],false);
            if(image==null) return Vector2.zero;
            return OsuSkinLayout.EffectSize(new Vector2(image.width,image.height),
                selected.ColumnWidth(lane),selected.LightingWidth(hold,lane),adaptedWidth,wide,hold);
        }
    }
}
