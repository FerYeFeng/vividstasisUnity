using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

[InitializeOnLoad]
public static class PlauditeVisualProbe
{
    [Serializable] public sealed class Request { public string action; public double time; public int language = -1; }
    static readonly string Song = Environment.GetEnvironmentVariable("VIVID_PROBE_SONG") ?? "plaudite";
    static readonly string Skin = Environment.GetEnvironmentVariable("VIVID_PROBE_SKIN");
    static readonly string Tilt = Environment.GetEnvironmentVariable("VIVID_PROBE_TILT");
    static readonly string SampleTimes = Environment.GetEnvironmentVariable("VIVID_PROBE_TIMES");
    static readonly string Folder = Path.GetFullPath("Verification/" + Song + "Visual-" +
        (Environment.GetEnvironmentVariable("VIVID_PROBE_LANGUAGE") ?? "1") +
        (string.IsNullOrEmpty(Skin) ? "" : "-" + Skin) +
        (Tilt==null?"":"-tilt"+Tilt));
    static Request pending;
    static RhythmApp app;
    static int settle, captureIndex;
    static readonly double[] Times = !string.IsNullOrEmpty(SampleTimes) ?
        SampleTimes.Split(',').Select(value=>double.Parse(value,System.Globalization.CultureInfo.InvariantCulture)).ToArray() :
        !string.IsNullOrEmpty(Skin) ? new double[] {1,5,10,15,20} : Song == "n7" ?
        new double[] { 1, 30, 60, 120, 180, 240, 300, 360, 420, 480, 540, 600, 630, 660, 720, 780, 785, 840, 900, 950 } :
        new double[] { 1, 60, 180, 250, 400, 420, 480, 550, 600, 650, 740 };
    static PlauditeVisualProbe() { EditorApplication.update += Update; }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate background test project.");
        Directory.CreateDirectory(Folder);
        foreach (string name in new[] {"error.txt","complete.txt"}) {
            string path=Path.Combine(Folder,name);
            if(File.Exists(path)) File.Delete(path);
        }
        SessionState.SetBool("PlauditeVisualProbe.Armed", true);
        SessionState.SetInt("PlauditeVisualProbe.PreviousLanguage", PlayerPrefs.GetInt("language", 0));
        SessionState.SetString("PlauditeVisualProbe.PreviousSkin",PlayerPrefs.GetString("osu.skin",""));
        SessionState.SetBool("PlauditeVisualProbe.HadTilt",PlayerPrefs.HasKey("original.option.lane_mode"));
        SessionState.SetFloat("PlauditeVisualProbe.PreviousTilt",PlayerPrefs.GetFloat("original.option.lane_mode",0));
        if(!string.IsNullOrEmpty(Skin)) PlayerPrefs.SetString("osu.skin",Skin);
        if(Tilt!=null) PlayerPrefs.SetFloat("original.option.lane_mode",float.Parse(Tilt));
        PlayerPrefs.SetInt("language", int.Parse(Environment.GetEnvironmentVariable("VIVID_PROBE_LANGUAGE") ?? "1"));
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.isPlaying = true;
    }
    static void Update()
    {
        if (!Application.isBatchMode || !SessionState.GetBool("PlauditeVisualProbe.Armed", false)) return;
        try {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (pending == null) pending = new Request { action = "start", time = Times[captureIndex] };
            app = app != null ? app : UnityEngine.Object.FindFirstObjectByType<RhythmApp>();
            if (app == null) return;
            if (!app.IsPlaying && pending.action == "start") {
                if (++settle == 5) app.TestStart(Song, "ENCORE");
                return;
            }
            if (app.Session == null || app.ui.director.runtime == null) return;
            if(!string.IsNullOrEmpty(Skin) && (OsuSkins.Selected==null ||
                Path.GetFileName(OsuSkins.Selected.Folder)!=Skin))
                throw new InvalidOperationException("Requested skin was not selected.");
            app.enabled = false;
            FmodAudio.For(app.ui.music).Pause();
            var director = app.ui.director;
            director.runtime.SeekAudio = null;
            director.runtime.SpeedAudio = null;
            director.runtime.VolumeAudio = null;
            director.runtime.PlaySound = null;
            double current = director.runtime.TimeSeconds;
            for (int i = 0; i < 120 && current < pending.time; i++) {
                current = Math.Min(pending.time, current + 1d / 60);
                director.Tick(current);
                app.Session.Update(current, 0, 0, true);
                director.SyncLaneInput(app.Session.AutoplayHeldMask);
            }
            if (current < pending.time) return;
            if (++settle < 8) return;
            typeof(EffectDirector).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(director, null);
            if (Song == "n7") {
                var begin = director.runtime.draws.First(command => command.phase == 74 &&
                    command.texture == "application_surface");
                if (begin.color.a != 1) throw new InvalidOperationException("Transparent fullscreen song output.");
                if (director.runtime.draws.Any(command => command.owner == "background-particles" && command.phase != 0))
                    throw new InvalidOperationException("Background particles must precede the original GUI story.");
                foreach (var command in director.runtime.draws.Where(command =>
                    command.texture != null && command.texture.EndsWith("_extendnova") &&
                    OsuSkinLayout.UsesSkinNote(command.texture, command.skinLane))) {
                    if (OsuSkins.Override(command.texture, command.frame, command.skinLane, command.skinPart) != null &&
                        (command.color.r != 0 || command.color.g != 0 || command.color.b != 0))
                        throw new InvalidOperationException("Skin note lost the original dark white-background variant.");
                }
            }
            Directory.CreateDirectory(Folder);
            string prefix = Path.Combine(Folder, pending.time.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            Save(director.sourceTexture, prefix + "-source.png");
            Save(director.compositionTexture, prefix + "-composition.png");
            Save(director.postTexture, prefix + "-post.png");
            if(Tilt=="1") {
                VerifyTiltFeedback(director);
                var plane=(RenderTexture)typeof(EffectDirector).GetField("tiltedPlaneTexture",
                    BindingFlags.Instance|BindingFlags.NonPublic).GetValue(director);
                if(plane==null || plane.width!=320 || plane.height!=180 || director.postTexture.width<1280)
                    throw new InvalidOperationException("Tilted plane must be pixelated before full-resolution projection.");
                Save(plane,prefix+"-flat-plane.png");
            }
            if(Tilt=="0" && OsuSkins.HasTypography) {
                var plane=(RenderTexture)typeof(EffectDirector).GetField("orthogonalPlaneTexture",
                    BindingFlags.Instance|BindingFlags.NonPublic).GetValue(director);
                if(plane==null || plane.width!=320 || plane.height!=180 ||
                    plane.filterMode!=FilterMode.Point || plane.antiAliasing!=1)
                    throw new InvalidOperationException("Orthogonal skin track lost its original pixel grid.");
                Save(plane,prefix+"-flat-plane.png");
            }
            if(!string.IsNullOrEmpty(Skin)) {
                var font=OsuSkins.ComboFont(director.art.Font("fnt_combo"));
                if(OsuSkins.HasTypography && (director.postTexture.width<1280 || font.atlasScale!=4))
                    throw new InvalidOperationException("Skin typography lost its high-resolution render path.");
                if(Tilt=="1" && (!director.RenderedWithPerspective ||
                    Math.Abs(director.TiltAngle-TiltedLaneProjection.TiltAngle)>.001 ||
                    Math.Abs(director.RenderedTiltAngle-TiltedLaneProjection.TiltAngle)>.001 ||
                    Math.Abs(director.tiltedCamera.fieldOfView-
                        TiltedLaneProjection.FieldOfView(TiltedLaneProjection.TiltAngle,director.runtime.TargetY))>.001))
                    throw new InvalidOperationException("Incorrect perspective viewing angle.");
                File.WriteAllBytes(prefix+"-combo.png",font.atlas.EncodeToPNG());
                if(director.runtime.draws.Any(c=>c.texture?.StartsWith("osu-note:")==true &&
                    OsuSkins.Override(c.texture,c.frame,c.skinLane,c.skinPart)==null))
                    throw new InvalidOperationException("Missing skin note frame.");
            }
            var surfaces = (System.Collections.Generic.Dictionary<string, RenderTexture>)typeof(EffectDirector)
                .GetField("surfaceTextures", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(director);
            foreach (var pair in surfaces) Save(pair.Value, prefix + "-" + pair.Key.Replace(':', '_') + ".png");
            File.WriteAllText(prefix + "-commands.txt", string.Join("\n", director.runtime.draws.Select(c =>
                $"{c.phase} {c.depth} {c.owner} {c.kind} {c.texture} frame={c.frame} color={c.color} shader={c.shader} blend={c.blendSource}/{c.blendDestination} mask={c.colorMask} points={string.Join(",", c.points.Select(p => p.ToString()))} text={c.text}")));
            File.WriteAllText(prefix + "-status.txt", "Captured " + director.runtime.TimeSeconds + "\n" +
                string.Join("\n", director.runtime.missing));
            File.WriteAllText(prefix + "-dialogue.txt", director.runtime.storyName + "\n" + director.runtime.storyText);
            File.WriteAllText(prefix + "-surfaces.txt", string.Join("\n", director.runtime.surfaceData.Values.SelectMany(s =>
                new[] { s.id }.Concat(s.commands.Select(c => $"{c.owner} {c.kind} {c.texture} {c.shader} alpha={c.color.a} " +
                    $"points={string.Join(",", c.points.Select(p => p.ToString()))} colors={string.Join(",", c.colors ?? new Color[0])}")))));
            File.WriteAllText(prefix + "-objects.txt", string.Join("\n", director.runtime.instances
                .Where(o => o.type.EndsWith("_gimmick") || o.type.StartsWith("o_extnova") ||
                    o.type == "obj_gimmick_proxy").Concat(director.runtime.proxies)
                .Select(o => o.type + " " + string.Join(" ", o.Select(p => p.Key + "=" + p.Value)))));
            File.WriteAllText(prefix + "-mods.txt", "beat=" + director.runtime.beat + "\n" +
                (app.Session.chart.effects?.mods==null ? "" :
                    string.Join("\n", app.Session.chart.effects.mods.Where(m => m.id == 9).Select(m =>
                        $"{m.beat}/{m.duration} proxy={m.proxy} {m.from}->{m.to}"))));
            pending = null;
            settle = 0;
            if (++captureIndex == Times.Length) {
                if(Tilt=="1") VerifyTiltLayering(director);
                if(Tilt=="0" && OsuSkins.HasTypography) VerifyOrthogonalRaster(director);
                VerifyPostAndStoryResolution(director);
                File.WriteAllText(Path.Combine(Folder,"complete.txt"),
                    "PASS: sampled timeline and render-resolution checks completed.");
                SessionState.SetBool("PlauditeVisualProbe.Armed", false);
                PlayerPrefs.SetInt("language", SessionState.GetInt("PlauditeVisualProbe.PreviousLanguage", 0));
                PlayerPrefs.SetString("osu.skin",SessionState.GetString("PlauditeVisualProbe.PreviousSkin",""));
                RestoreTilt();
                RenderTexture.active = null;
                EditorApplication.Exit(0);
            }
        }
        catch (Exception error) {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "error.txt"), error.ToString());
            pending = null;
            Debug.LogException(error);
            SessionState.SetBool("PlauditeVisualProbe.Armed", false);
            PlayerPrefs.SetInt("language", SessionState.GetInt("PlauditeVisualProbe.PreviousLanguage", 0));
            PlayerPrefs.SetString("osu.skin",SessionState.GetString("PlauditeVisualProbe.PreviousSkin",""));
            RestoreTilt();
            EditorApplication.Exit(1);
        }
    }
    static void VerifyTiltFeedback(EffectDirector director)
    {
        var tracks=typeof(EffectDirector).GetMethod("TrackCommand",BindingFlags.Static|BindingFlags.NonPublic);
        var place=typeof(EffectDirector).GetMethod("PlaceTiltedFeedback",BindingFlags.Instance|BindingFlags.NonPublic);
        foreach(string owner in new[] {"o_combodisplay","o_judgement_ingame","obj_judgement_display","o_earlylate_display"})
            if(!(bool)tracks.Invoke(null,new object[] {new GmlDraw {owner=owner}}))
                throw new InvalidOperationException("Feedback is detached from the track: "+owner);
        var originals=director.runtime.draws.Where(c=>c.target==null &&
            (c.owner=="o_combodisplay" && c.kind=="text" || c.owner=="o_judgement_ingame" ||
             c.owner=="obj_judgement_display")).ToArray();
        var originalPoints=originals.Select(c=>c.points.ToArray()).ToArray();
        var placed=(GmlDraw[])place.Invoke(director,new object[] {originals});
        for(int i=0;i<placed.Length;i++) {
            if(!originals[i].points.SequenceEqual(originalPoints[i]))
                throw new InvalidOperationException("Feedback placement modifies original chart commands.");
            double center=placed[i].points.Average(p=>p.y);
            double fov=TiltedLaneProjection.FieldOfView(TiltedLaneProjection.TiltAngle,director.runtime.TargetY);
            double screen=TiltedLaneProjection.ScreenY(center,director.runtime.TargetY,
                TiltedLaneProjection.TiltAngle,fov);
            if(screen<85 || screen>144)
                throw new InvalidOperationException("Feedback is outside the lower middle of the road: "+screen);
        }
        File.WriteAllText(Path.Combine(Folder,"tilt-feedback.txt"),
            "PASS: combo, judgement and timing share the track plane; feedback lies in the lower middle; source commands unchanged.");
    }
    static void VerifyTiltLayering(EffectDirector director)
    {
        var original=director.runtime.draws.ToArray();
        var previous=RenderTexture.active;
        Texture2D image=null;
        GmlDraw Rectangle(string owner,double depth,float left,float right,Color color) =>
            new GmlDraw {kind="rectangle",owner=owner,depth=depth,color=color,
                points=new[] {new Vector2(left,0),new Vector2(right,0),
                    new Vector2(right,180),new Vector2(left,180)}};
        try {
            image=new Texture2D(director.sourceTexture.width,director.sourceTexture.height,TextureFormat.RGBA32,false);
            foreach(int phase in new[] {0,64}) {
                director.runtime.draws.Clear();
                // Background depth and GUI draw phase must not bring it in front of the road.
                var backdrop=Rectangle(phase==0?"original-solid-background":"background-particles",
                    phase==0?-900:800,0,320,Color.magenta);
                backdrop.phase=phase;
                director.runtime.draws.Add(backdrop);
                director.runtime.draws.Add(Rectangle("obj_laneoverlay",200,115,207,Color.green));
                typeof(EffectDirector).GetMethod("RenderTiltedSource",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(director,new object[] {false});
                Save(director.sourceTexture,Path.Combine(Folder,"tilt-layer-order-"+phase+".png"));
                RenderTexture.active=director.sourceTexture;
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                image.Apply();
                int y=Mathf.Clamp(Mathf.RoundToInt((180-(float)director.runtime.TargetY)*image.height/180),0,image.height-1);
                var road=image.GetPixel(image.width/2,y);
                var background=image.GetPixel(image.width/20,y);
                if(road.g<.9f || road.r>.1f || road.b>.1f ||
                    background.r<.9f || background.b<.9f || background.g>.1f)
                    throw new InvalidOperationException("Background obscures the perspective road, phase "+phase+
                        ": "+road+" / "+background);
            }
            File.WriteAllText(Path.Combine(Folder,"tilt-layer-order.txt"),
                "PASS: opaque road covers backgrounds in both world and GUI draw phases, regardless of depth.");
        }
        finally {
            director.runtime.draws.Clear();
            director.runtime.draws.AddRange(original);
            RenderTexture.active=previous;
            if(image!=null) UnityEngine.Object.DestroyImmediate(image);
        }
    }
    static void VerifyOrthogonalRaster(EffectDirector director)
    {
        var original=director.runtime.draws.ToArray();
        var layers=director.runtime.layers.ToArray();
        var previous=RenderTexture.active;
        float hudAlpha=director.controllerHud.alpha;
        Texture2D image=null;
        try {
            director.runtime.layers.Clear();
            director.runtime.draws.Clear();
            director.runtime.draws.Add(new GmlDraw {kind="rectangle",owner="obj_laneoverlay",depth=200,
                color=Color.green,points=new[] {new Vector2(115.3f,0),new Vector2(207.7f,0),
                    new Vector2(207.7f,180),new Vector2(115.3f,180)}});
            director.controllerHud.alpha=0;
            foreach(string method in new[] {"SourceCommands","RenderPixelatedOrthogonalSource"})
                typeof(EffectDirector).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(director,method=="SourceCommands"?null:new object[] {false});
            Save(director.sourceTexture,Path.Combine(Folder,"orthogonal-pixel-grid.png"));
            RenderTexture.active=director.sourceTexture;
            image=new Texture2D(director.sourceTexture.width,director.sourceTexture.height,TextureFormat.RGBA32,false);
            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
            image.Apply();
            int scale=image.width/320;
            var pixels=image.GetPixels32();
            for(int y=0;y<image.height;y++)
                for(int x=0;x<image.width;x++) {
                    var actual=pixels[y*image.width+x];
                    var first=pixels[(y/scale*scale)*image.width+x/scale*scale];
                    if(!actual.Equals(first))
                        throw new InvalidOperationException("Orthogonal track has subpixel detail at "+x+","+y);
                }
            if(image.GetPixel(image.width/2,image.height/2).g<.9f ||
                image.GetPixel(image.width/20,image.height/2).g>.1f)
                throw new InvalidOperationException("Orthogonal pixel-grid test rendered a blank or covered track.");
            File.WriteAllText(Path.Combine(Folder,"orthogonal-pixel-grid.txt"),
                "PASS: 320x180 point-filtered road, uniform output pixel blocks, sharp skin typography retained.");
        }
        finally {
            director.runtime.draws.Clear();
            director.runtime.draws.AddRange(original);
            director.runtime.layers.Clear();
            foreach(var layer in layers) director.runtime.layers.Add(layer.Key,layer.Value);
            director.controllerHud.alpha=hudAlpha;
            RenderTexture.active=previous;
            if(image!=null) UnityEngine.Object.DestroyImmediate(image);
        }
    }
    public static void VerifyPostAndStoryResolution(EffectDirector director)
    {
        Directory.CreateDirectory(Folder);
        var original=director.runtime.draws.ToArray();
        var layers=director.runtime.layers.ToArray();
        var previous=RenderTexture.active;
        float hudAlpha=director.controllerHud.alpha;
        var story=director.runtime.storyText;
        RenderTexture glow=null;
        Texture2D image=null;
        GmlDraw Rectangle(float left,float right) => new GmlDraw {
            kind="rectangle",owner="probe-story-background",depth=400,color=Color.white,
            points=new[] {new Vector2(left,0),new Vector2(right,0),
                new Vector2(right,180),new Vector2(left,180)}};
        try {
            director.runtime.layers.Clear();
            var data=new GmlRuntime.SurfaceData {id="probe-post-order",width=320,height=180,revision=1};
            data.commands.Add(new GmlDraw {kind="clear",color=Color.black});
            data.commands.Add(Rectangle(115.3f,207.7f));
            typeof(EffectDirector).GetMethod("RenderSurface",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(director,new object[] {data,true});
            var surfaces=(System.Collections.Generic.Dictionary<string,RenderTexture>)typeof(EffectDirector)
                .GetField("surfaceTextures",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(director);
            var raster=surfaces[data.id];
            glow=new RenderTexture(raster.width,raster.height,0,RenderTextureFormat.ARGB32);
            glow.Create();
            typeof(EffectDirector).GetMethod("ApplyRoomGlow",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(director,new object[] {raster,glow,16f,1f});
            Save(raster,Path.Combine(Folder,"pre-filter-pixels.png"));
            Save(glow,Path.Combine(Folder,"post-filter-resolution.png"));
            bool HasSubpixelDetail(RenderTexture texture) {
                RenderTexture.active=texture;
                if(image!=null) UnityEngine.Object.DestroyImmediate(image);
                image=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0); image.Apply();
                var pixels=image.GetPixels32();
                int scale=texture.width/320,y=texture.height/2;
                for(int x=0;x<texture.width;x++)
                    if(!pixels[y*texture.width+x].Equals(pixels[y*texture.width+x/scale*scale])) return true;
                return false;
            }
            if(HasSubpixelDetail(raster) || !HasSubpixelDetail(glow))
                throw new InvalidOperationException("Filters must run after point upscaling the pixelated input.");
            director.runtime.draws.Clear();
            director.runtime.draws.Add(Rectangle(115.25f,115.75f));
            director.runtime.storyText="probe";
            director.controllerHud.alpha=0;
            // Synthetic commands replace an already-rendered frame without
            // advancing Time.frameCount, so invalidate that frame's surfaces.
            ((System.Collections.Generic.Dictionary<string,int>)typeof(EffectDirector)
                .GetField("surfaceRevisions",BindingFlags.Instance|BindingFlags.NonPublic)
                .GetValue(director)).Clear();
            foreach(string method in new[] {"SourceCommands","RenderPixelatedOrthogonalSource"})
                typeof(EffectDirector).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(director,method=="SourceCommands"?null:new object[] {false});
            Save(director.sourceTexture,Path.Combine(Folder,"gameplay-story-resolution.png"));
            if(!HasSubpixelDetail(director.sourceTexture))
                throw new InvalidOperationException("Gameplay story background was pixelated.");
            director.BeginRoom(director.runtime);
            typeof(EffectDirector).GetMethod("SourceCommands",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(director,null);
            Canvas.ForceUpdateCanvases();
            director.sourceCamera.Render();
            Save(director.sourceTexture,Path.Combine(Folder,"story-room-resolution.png"));
            if(director.sourceTexture.width<1280 || !HasSubpixelDetail(director.sourceTexture))
                throw new InvalidOperationException("Story room background was pixelated.");
            File.WriteAllText(Path.Combine(Folder,"post-and-story-resolution.txt"),
                "PASS: low-resolution input precedes full-resolution glow; gameplay and room story backgrounds retain subpixel detail.");
        }
        finally {
            director.runtime.draws.Clear(); director.runtime.draws.AddRange(original);
            director.runtime.layers.Clear();
            foreach(var layer in layers) director.runtime.layers.Add(layer.Key,layer.Value);
            director.runtime.storyText=story;
            director.controllerHud.alpha=hudAlpha;
            RenderTexture.active=previous;
            if(image!=null) UnityEngine.Object.DestroyImmediate(image);
            if(glow!=null) {glow.Release(); UnityEngine.Object.DestroyImmediate(glow);}
        }
    }
    static void RestoreTilt()
    {
        if(SessionState.GetBool("PlauditeVisualProbe.HadTilt",false))
            PlayerPrefs.SetFloat("original.option.lane_mode",SessionState.GetFloat("PlauditeVisualProbe.PreviousTilt",0));
        else PlayerPrefs.DeleteKey("original.option.lane_mode");
    }
    static void Save(RenderTexture source, string path)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = source;
        var image = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
        RenderTexture.active = previous;
    }
}
