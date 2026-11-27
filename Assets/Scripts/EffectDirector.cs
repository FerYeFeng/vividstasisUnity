using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    [Serializable] public sealed class EffectSlot { public EffectGraphic graphic; public BitmapText text; }
    public sealed class EffectSlotPool
    {
        readonly List<EffectSlot> slots;
        readonly Func<int,EffectSlot> create;
        public int InitialCount { get; }
        public int Count => slots.Count;
        public int ActiveCount { get; private set; }
        public EffectSlotPool(EffectSlot[] initial,Func<int,EffectSlot> create)
        {
            slots=new List<EffectSlot>(initial);
            InitialCount=ActiveCount=initial.Length;
            this.create=create;
        }
        public EffectSlot Get(int index)
        {
            while (slots.Count<=index) slots.Add(create(slots.Count));
            return slots[index];
        }
        public void HideUnused(int used,Action<EffectSlot> hide)
        {
            for (int i=used;i<ActiveCount;i++) hide(slots[i]);
            ActiveCount=used;
        }
    }
    [DefaultExecutionOrder(1000)]
    public sealed class EffectDirector : MonoBehaviour
    {
        public OriginalArt art;
        public EffectSlot[] background, foreground, composition, post;
        public EffectSlot[] dialogue, trackBase;
        public RectTransform backgroundLayer, trackLayer, dialogueLayer, hudLayer, trackBaseLayer;
        [Header("Gameplay Z Layers (smaller is nearer)")]
        public float backgroundZ = 30, trackBaseZ = 20, trackZ = 10, dialogueZ = -20, hudZ = -10;
        public EffectSlot[] surfaceSlots;
        public Camera surfaceCamera;
        public RectTransform surfaceRoot;
        public Camera sourceCamera, compositionCamera, postCamera;
        public Camera tiltedCamera;
        public RenderTexture sourceTexture, compositionTexture, postTexture;
        public RawImage display, judgeSprite;
        public Texture2D[] judgeFrames;
        public BitmapText textJudge, earlyLate, combo;
        public CanvasGroup controllerHud;
        public Slider autoplayProgress;
        public Action AutoplayFrameReady;
        public Shader tiltedShader;
        bool tilted;
        bool roomPresentation;
        bool FullscreenApplicationEffects => runtime != null &&
            (runtime.room == "scene_gameplay_extendnova" || runtime.room == "scene_gameplay_supernova");
        public Func<string, double, Texture> RoomTexture;
        public bool Tilted => tilted;
        public float TiltAngle => (float)TiltedLaneProjection.TiltAngle;
        public bool RenderedWithPerspective { get; private set; }
        public float RenderedTiltAngle { get; private set; }
        public GmlRuntime runtime;
        GmlRuntime renderedRuntime;
        public bool Multiplayer { get; set; }
        public Dictionary<string, object> InitialGlobals { get; set; }
        OriginalVideoPlayer video;
        public bool CanCheckpoint => video==null || !video.UsedByRuntime;
        public void RestoreAutoplayCheckpoint(GameplayCheckpoint checkpoint)
        {
            checkpoint.Restore();
            surfaceRevisions.Clear();
            foreach(var texture in spriteTextures.Values) {texture.Release();Destroy(texture);}
            spriteTextures.Clear();
        }
        public void BindVideo(GmlRuntime target)
        {
            if(video==null) video=gameObject.GetComponent<OriginalVideoPlayer>() ??
                gameObject.AddComponent<OriginalVideoPlayer>();
            video.Bind(target);
        }
        public bool frozen, mirror;
        public double visualOffset;
        readonly Dictionary<EffectGraphic, Material> materials = new Dictionary<EffectGraphic, Material>();
        readonly Dictionary<(Shader, int, int, int, int), Material> sharedMaterials =
            new Dictionary<(Shader, int, int, int, int), Material>();
        readonly Dictionary<EffectSlot[], EffectSlotPool> drawingPools = new Dictionary<EffectSlot[], EffectSlotPool>();
        readonly Dictionary<string, RenderTexture> surfaceTextures = new Dictionary<string, RenderTexture>();
        readonly Dictionary<string, int> surfaceRevisions = new Dictionary<string, int>();
        readonly Dictionary<string, RenderTexture> spriteTextures = new Dictionary<string, RenderTexture>();
        GmlLibrary scripts;
        NarrativeLocalization gameplayLocalization;
        public GmlLibrary AdditionalLibrary;
        double previousTime;
        float judgeAlpha, earlyAlpha, comboAge = 10, judgeAge = 10;
        sealed class SkinHit { public float x; public int lane; public Note note; public double age; }
        readonly List<SkinHit> skinHits = new List<SkinHit>();
        readonly OsuSkinPress[] skinPress = Enumerable.Range(0,4).Select(_=>new OsuSkinPress()).ToArray();
        readonly Note[] skinPressLanes = Enumerable.Range(0,4).Select(lane=>new Note {lane=lane}).ToArray();
        string lastJudge;
        Color judgeColor;
        PlaySession session;
        Texture2D currentJacket;
        Material roomGlow;
        readonly Dictionary<string, Material> roomFilters = new Dictionary<string, Material>();
        RenderTexture roomBackground;
        RenderTexture tiltedPlaneTexture;
        RenderTexture orthogonalPlaneTexture;
        GmlDraw[] gameplayBackground = Array.Empty<GmlDraw>();
        bool backgroundComposition;
        int renderScale=1;
        RenderTexture[] authoredTargets;
        [ContextMenu("Apply Gameplay Z Layers")]
        public void ConfigureGameplayLayers()
        {
            void Place(RectTransform root, string label, float z)
            {
                root.name=label;
                var position=root.localPosition; position.z=z; root.localPosition=position;
            }
            backgroundLayer=(RectTransform)background[0].graphic.transform.parent;
            trackLayer=(RectTransform)foreground[0].graphic.transform.parent;
            hudLayer=(RectTransform)controllerHud.transform;
            // cc.Draw is part of the application surface. Render the fixed HUD
            // in the final source pass, before Draw GUI CG and dialogue.
            var overlayParent = display == null ? null : display.transform.parent as RectTransform;
            if (hudLayer.parent != trackLayer.parent)
                hudLayer.SetParent(trackLayer.parent, false);
            // Reparenting does not change layers; the source camera only sees
            // its own layer, including every HUD graphic and text descendant.
            foreach(var item in hudLayer.GetComponentsInChildren<Transform>(true))
                item.gameObject.layer=trackLayer.gameObject.layer;
            Place(backgroundLayer,"01 Background Effects",backgroundZ);
            Place(trackLayer,"02 Track Notes And Hits",trackZ);
            Place(hudLayer,"03 Gameplay HUD",hudZ);
            var controls=autoplayProgress==null?null:autoplayProgress.transform.parent as RectTransform;
            if(controls!=null && controls.name=="Autoplay Controls") {
                controls.SetParent(overlayParent ?? hudLayer.parent,false);
                controls.anchorMin=hudLayer.anchorMin;controls.anchorMax=hudLayer.anchorMax;
                controls.pivot=hudLayer.pivot;controls.sizeDelta=hudLayer.sizeDelta;
                controls.localScale=hudLayer.localScale;controls.localRotation=hudLayer.localRotation;
                controls.anchoredPosition3D=hudLayer.anchoredPosition3D;
                Place(controls,"Autoplay Controls",hudZ-.01f);
            } else controls=null;
            if(trackBaseLayer==null) {
                var template=trackLayer;
                var root=new GameObject("02a Track Base And Judgement Line",typeof(RectTransform));
                root.layer=template.gameObject.layer;
                trackBaseLayer=(RectTransform)root.transform;
                trackBaseLayer.SetParent(template.parent,false);
                trackBaseLayer.anchorMin=template.anchorMin;trackBaseLayer.anchorMax=template.anchorMax;
                trackBaseLayer.pivot=template.pivot;trackBaseLayer.sizeDelta=template.sizeDelta;
                trackBaseLayer.anchoredPosition=template.anchoredPosition;
                trackBase=Enumerable.Range(0,16).Select(index=>new EffectSlot {
                    graphic=Instantiate(foreground[0].graphic,trackBaseLayer),
                    text=Instantiate(foreground[0].text,trackBaseLayer)
                }).ToArray();
                for(int i=0;i<trackBase.Length;i++) {
                    trackBase[i].graphic.name="TrackBaseGraphic"+i.ToString("0000");
                    trackBase[i].text.name="TrackBaseText"+i.ToString("0000");
                    trackBase[i].graphic.gameObject.SetActive(false);trackBase[i].text.gameObject.SetActive(false);
                }
            }
            Place(trackBaseLayer,"02a Track Base And Judgement Line",trackBaseZ);
            if(dialogueLayer==null) {
                var template=(RectTransform)composition[0].graphic.transform.parent;
                var root=new GameObject("04 Story Dialogue",typeof(RectTransform));
                root.layer=template.gameObject.layer;
                dialogueLayer=(RectTransform)root.transform;
                dialogueLayer.SetParent(template.parent,false);
                dialogueLayer.anchorMin=template.anchorMin; dialogueLayer.anchorMax=template.anchorMax;
                dialogueLayer.pivot=template.pivot; dialogueLayer.sizeDelta=template.sizeDelta;
                dialogueLayer.anchoredPosition=template.anchoredPosition;
                dialogue=Enumerable.Range(0,32).Select(index=>new EffectSlot {
                    graphic=Instantiate(composition[0].graphic,dialogueLayer),
                    text=Instantiate(composition[0].text,dialogueLayer)
                }).ToArray();
                for(int i=0;i<dialogue.Length;i++) {
                    var slot=dialogue[i];
                    slot.graphic.name="DialogueGraphic"+i.ToString("0000");
                    slot.text.name="DialogueText"+i.ToString("0000");
                    slot.graphic.gameObject.SetActive(false); slot.text.gameObject.SetActive(false);
                }
            }
            Place(dialogueLayer,"04 Gameplay Story And Dialogue",dialogueZ);
            var backing=(RectTransform)composition[0].graphic.transform.parent;
            Place(backing,"Composited Background And Track",50);
            var sortedLayers=new[] {backgroundLayer,trackBaseLayer,trackLayer,hudLayer,backing,dialogueLayer}
                .Concat(controls==null?Array.Empty<RectTransform>():new[] {controls}).ToArray();
            foreach(var root in sortedLayers)
                if(root.GetComponent<Canvas>()==null) root.gameObject.AddComponent<Canvas>();
            if(hudLayer.GetComponent<GraphicRaycaster>()==null)
                hudLayer.gameObject.AddComponent<GraphicRaycaster>();
            // Register the new nested Canvases before assigning their sorting overrides.
            Canvas.ForceUpdateCanvases();
            void SortLayer(RectTransform root)
            {
                var layerCanvas=root.GetComponent<Canvas>();
                var parentCanvas=root.parent.GetComponentsInParent<Canvas>(true).Last();
                // Transparent UI shaders do not write depth; Z alone cannot order Canvas draws.
                parentCanvas.sortingOrder=-32000;
                layerCanvas.overrideSorting=true;
                layerCanvas.sortingLayerID=parentCanvas.sortingLayerID;
                layerCanvas.sortingOrder=Mathf.Clamp(Mathf.RoundToInt(-root.localPosition.z*100),-30000,30000);
#if UNITY_EDITOR
                if(!Application.isPlaying && !layerCanvas.isActiveAndEnabled) {
                    // Inactive Canvases report themselves as roots; preserve the nested flag in the scene.
                    var serialized=new UnityEditor.SerializedObject(layerCanvas);
                    serialized.FindProperty("m_OverrideSorting").boolValue=true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
#endif
            }
            foreach(var camera in new[] {sourceCamera,compositionCamera,postCamera,surfaceCamera}) {
                var canvas=FindObjectsByType<Canvas>(FindObjectsInactive.Include,
                    FindObjectsSortMode.None).FirstOrDefault(item=>item.isRootCanvas && item.worldCamera==camera);
                if(canvas!=null) canvas.planeDistance=100;
            }
            foreach(var root in sortedLayers) SortLayer(root);
        }
        void SetRenderScale(int scale)
        {
            if(renderScale==scale) return;
            if(authoredTargets==null) authoredTargets=new[] {sourceTexture,compositionTexture,postTexture};
            if(renderScale!=1)
                foreach(var texture in new[] {sourceTexture,compositionTexture,postTexture}) {
                    texture.Release(); Destroy(texture);
                }
            renderScale=scale;
            var targets=scale==1?authoredTargets:authoredTargets.Select(original => {
                var texture=new RenderTexture(original.width*scale,original.height*scale,original.depth,
                    original.format) {filterMode=FilterMode.Point,antiAliasing=1};
                texture.Create();
                return texture;
            }).ToArray();
            sourceTexture=targets[0]; compositionTexture=targets[1]; postTexture=targets[2];
            if(scale>1) postTexture.filterMode=FilterMode.Bilinear;
            if(sourceCamera!=null) sourceCamera.targetTexture=sourceTexture;
            if(compositionCamera!=null) compositionCamera.targetTexture=compositionTexture;
            if(postCamera!=null) postCamera.targetTexture=postTexture;
            if(roomBackground!=null) {roomBackground.Release();Destroy(roomBackground);roomBackground=null;}
        }
        public void Begin(PlaySession play, Song song, ChartInfo difficulty, double speed, bool mirrored)
        {
            ConfigureGameplayLayers();
            roomPresentation = false;
            // A room presentation deliberately hides the HUD. Always restore it
            // before starting a normal play session, including after a story room.
            if (controllerHud != null) controllerHud.alpha = 1;
            OsuSkins.Configure();
            OsuSkins.Prepare(art.Font("fnt_combo"));
            skinHits.Clear();
            foreach(var press in skinPress) press.Reset();
            tilted = OriginalOptions.Tilted;
            int detailScale=Mathf.Clamp(Mathf.CeilToInt(Screen.height/180f),4,8);
            SetRenderScale(detailScale);
            RenderedWithPerspective = false;
            display.material = null;
            foreach (var texture in surfaceTextures.Values.Concat(spriteTextures.Values)) {
                texture.Release(); Destroy(texture); }
            surfaceTextures.Clear(); surfaceRevisions.Clear(); spriteTextures.Clear();
            scripts = scripts ?? GmlRuntime.LoadLibrary();
            gameplayLocalization = gameplayLocalization ?? NarrativeLocalization.Load();
            if(currentJacket!=null) Destroy(currentJacket);
            currentJacket=new Texture2D(2,2) { filterMode=FilterMode.Bilinear };
            string jacketPath = Path.Combine(ContentFiles.Root,"Library",song.art);
            if (!File.Exists(jacketPath)) jacketPath = Path.Combine(ContentFiles.Root,"Library/Art/generic.png");
            currentJacket.LoadImage(File.ReadAllBytes(jacketPath));
            runtime = new GmlRuntime(AdditionalLibrary == null ? scripts : GmlRuntime.Merge(scripts, AdditionalLibrary),
                AdditionalLibrary != null) {
                Multiplayer = this.Multiplayer,
                InitialGlobals = this.InitialGlobals,
                SpriteSize = name=>name=="selected_jacket" ? new Vector2(currentJacket.width,currentJacket.height) : art.Size(name),
                SpriteOrigin = art.Origin, MeasureText = art.Measure, MeasureTextHeight=art.MeasureHeight,
                SpritePlayback=art.Playback };
            runtime.LocalizeString = gameplayLocalization.Translate;
            runtime.global["loadjacket"]="selected_jacket";
            BindVideo(runtime);
            runtime.Start(play.chart, song, difficulty, speed);
            PrepareGameplayStoryArt();
            runtime.ReplaceHitParticles = OsuSkins.HasHitEffect;
            if (OriginalOptions.Get(9) == 0 && runtime.layers.TryGetValue("glow", out var glow))
                glow["visible"] = false;
            session = play; mirror = mirrored;
            previousTime = double.NaN; judgeAlpha = 0; earlyAlpha = 0;
            judgeAge = comboAge = 10;
            runtime.cc["mod_visual_offset"] = 0d;
            play.onEffect = OnHit;
        }
        void PrepareGameplayStoryArt()
        {
            string cg=runtime.room=="scene_gameplay_extendnova" ? "sp_extnova_cg" :
                runtime.room=="scene_gameplay_supernova" ? "sp_supernova_cg" :
                runtime.room=="scene_gameplay_plaudite" ? "sp_plaudite_cg" : null;
            if(cg==null) return;
            foreach(string name in new[] {cg,"sp_dialogue","sp_dialogue_grads","sp_namebox_new"})
                art.Sprite(name);
            if(LanguageService.Current!=0) PixelLanguageFont.Get();
        }
        public void BeginRoom(GmlRuntime roomRuntime)
        {
            ConfigureGameplayLayers();
            Hide(dialogue,0);
            Hide(trackBase,0);
            roomPresentation = true;
            SetRenderScale(Mathf.Clamp(Mathf.CeilToInt(Screen.height/180f),4,8));
            tilted = false;
            RenderedWithPerspective = false;
            display.material = null;
            foreach (var texture in surfaceTextures.Values.Concat(spriteTextures.Values)) {
                texture.Release(); Destroy(texture);
            }
            surfaceTextures.Clear(); surfaceRevisions.Clear(); spriteTextures.Clear();
            runtime = roomRuntime;
            session = null;
            controllerHud.alpha = 0;
        }
        public void EndRoom()
        {
            if (!roomPresentation) return;
            if(video!=null) video.Close();
            runtime = null;
            roomPresentation = false;
            if (controllerHud != null) controllerHud.alpha = 1;
        }
        public void Tick(double songTime)
        {
            if (runtime == null) return;
            double elapsed = double.IsNaN(previousTime) ? 0 : Math.Max(0, songTime - previousTime);
            previousTime = songTime;
            runtime.Step(songTime, elapsed);
            runtime.global["currentcombo"] = (double)session.combo;
            runtime.global["currentscore"] = (double)session.Score;
            runtime.global["gamescore"] = (double)session.ExScore;
            judgeAlpha -= (float)elapsed * 6; earlyAlpha -= (float)elapsed;
            comboAge += (float)elapsed; judgeAge += (float)elapsed;
            foreach (var hit in skinHits) hit.age += elapsed;
            skinHits.RemoveAll(hit => hit.age >= OsuSkins.HitDuration);
        }
        public void SyncLaneInput(int heldMask)
        {
            if (runtime == null) return;
            runtime.SyncInput(heldMask,mirror);
            for(int lane=0;lane<skinPress.Length;lane++)
                skinPress[lane].Set(runtime.LanePressed(lane),runtime.TimeSeconds);
        }
        void OnHit(Note note, Judge judge, double timing, bool sound, HitVisual visual)
        {
            bool skinFlash = OsuSkins.HasHitEffect && judge != Judge.Failed && (visual & HitVisual.Indicator) != 0;
            if (runtime != null) runtime.ReplaceHitParticles = skinFlash ||
                OsuSkins.HasHoldEffect && note.kind == 2 && judge != Judge.Failed && !sound;
            runtime?.Hit(note, judge, visual, mirror);
            runtime?.NotifyJudgement(session,note,judge,timing);
            if (skinFlash) {
                float x = OsuSkinLayout.HitX(note, mirror);
                skinHits.RemoveAll(hit => hit.x == x);
                skinHits.Add(new SkinHit { x = x, lane = OsuSkinLayout.HitLane(note,mirror), note = note });
            }
            lastJudge = new[] { "A.CRITICAL", "CRITICAL", "GREAT", "GOOD", "FAILED" }[(int)judge];
            judgeColor = GmlRuntime.PackedColor(new[] { 41471d, 4841727, 2227968, 16776960, 255 }[(int)judge]);
            judgeAlpha = 13;
            judgeSprite.texture = judgeFrames[(int)judge + 1];
            judgeAge = 0;
            if (judge < Judge.Failed) comboAge = 0;
            if ((note.kind == 0 || note.kind == 8) && Math.Abs(timing) > .035)
            {
                earlyLate.text = (timing < 0 ? "-" : "+") + Math.Floor(Math.Abs(timing) * 1000) + " ms";
                earlyLate.color = GmlRuntime.PackedColor(timing < 0 ? 7209215 : 36095);
                earlyAlpha = 3;
            }
        }
        Material ApplyShader(EffectGraphic graphic, GmlDraw command, bool preserveAlpha = false)
        {
            if (command.shader == "shader_00_sine")
            {
                command.uniforms = command.uniforms ?? new Dictionary<string, double[]>();
                foreach (string period in new[] { "xperiod", "yperiod" })
                    if (!command.uniforms.TryGetValue(period, out var value) || value.Length == 0 || value[0] == 0)
                        command.uniforms[period] = new[] { 10d };
            }
            var template = art.Shader(command.shader ?? "UIBlend");
            if (template == null) { graphic.material = null; return null; }
            int mask = command.colorMask & (preserveAlpha ? 14 : 15);
            if ((command.uniforms?.Count ?? 0) == 0 && (command.samplers?.Count ?? 0) == 0)
            {
                var key = (template.shader, command.blendSource, command.blendDestination, command.blendOperation, mask);
                if (!sharedMaterials.TryGetValue(key, out var shared))
                {
                    shared = new Material(template);
                    shared.SetFloat("_GmlSrc", command.blendSource);
                    shared.SetFloat("_GmlDst", command.blendDestination);
                    shared.SetFloat("_GmlOp", command.blendOperation);
                    shared.SetFloat("_ColorMask", mask);
                    sharedMaterials.Add(key, shared);
                }
                return shared;
            }
            if (!materials.TryGetValue(graphic, out var material) || material.shader != template.shader)
            {
                if (material != null) Destroy(material);
                material = new Material(template); materials[graphic] = material;
            }
            material.CopyPropertiesFromMaterial(template);
            if (command.uniforms != null)
                foreach (var pair in command.uniforms)
                {
                    var values = pair.Value;
                    if(values.Length>4) {
                        material.SetFloatArray(pair.Key,values.Select(value=>(float)value).ToArray());
                        continue;
                    }
                    if (!material.HasProperty(pair.Key)) continue;
                    if (values.Length == 1) material.SetFloat(pair.Key, (float)values[0]);
                    else material.SetVector(pair.Key, new Vector4((float)values[0], values.Length > 1 ? (float)values[1] : 0,
                        values.Length > 2 ? (float)values[2] : 0, values.Length > 3 ? (float)values[3] : 0));
                }
            if (command.samplers != null)
                foreach (var pair in command.samplers) {
                    var texture = art.Texture(pair.Value);
                    if (texture != null && runtime.samplerRepeat.TryGetValue(pair.Key, out bool repeat))
                        texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    material.SetTexture(pair.Key, texture);
                }
            material.SetFloat("_GmlSrc",command.blendSource);
            material.SetFloat("_GmlDst",command.blendDestination);
            material.SetFloat("_GmlOp",command.blendOperation);
            material.SetFloat("_ColorMask", mask);
            return material;
        }
        void Apply(EffectSlot slot, GmlDraw command, Texture surface = null, bool preserveAlpha = false)
        {
            bool isText = command.kind == "text";
            slot.text.gameObject.SetActive(isText);
            slot.graphic.gameObject.SetActive(!isText);
            if (isText)
            {
                var previousFont = slot.text.font;
                slot.text.font = roomPresentation ? art.NarrativeFont(command.font) : art.Font(command.font);
                var originalFont = slot.text.font;
                if (!roomPresentation && command.font == "fnt_combo") slot.text.font = OsuSkins.ComboFont(originalFont);
                if (slot.text.font != previousFont) slot.text.SetAllDirty();
                slot.text.text = command.text;
                slot.text.lineAdvance=(float)Math.Max(0,command.lineAdvance);
                var textColor = command.color;
                if (slot.text.font != originalFont) textColor = new Color(1, 1, 1, textColor.a);
                if (tilted && TiltedHud(command.owner)) textColor.a *= .4f;
                slot.text.color = textColor;
                slot.text.material = null;
                bool comboDigits = command.owner == "o_combodisplay" && command.font == "fnt_combo";
                slot.text.alignVisibleBounds = comboDigits;
                var rt = slot.text.rectTransform;
                float x = comboDigits ? 160 : command.points[0].x;
                double height=command.lineAdvance > 0 ?
                    ((command.text ?? "").Count(ch=>ch=='\n')+1)*command.lineAdvance :
                    roomPresentation ? art.MeasureNarrativeHeight(command.font,command.text) :
                        art.MeasureHeight(command.font,command.text);
                float verticalOffset=command.verticalAlignment==1 ? (float)height/2 :
                    command.verticalAlignment==2 ? (float)height : 0;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
                bool planeFeedback = tilted && TiltedHud(command.owner);
                float alignOffset = command.alignment == 1 ? 160 : command.alignment == 2 ? 320 : 0;
                rt.anchoredPosition = new Vector2(x - alignOffset * (planeFeedback ? command.scale.x : 1),
                    -command.points[0].y + (verticalOffset + (comboDigits ? 4 : 0)) *
                    (planeFeedback ? command.scale.y : 1));
                rt.sizeDelta = new Vector2(320, 18);
                rt.localScale = new Vector3(command.scale.x, command.scale.y, 1);
                slot.text.alignment = command.alignment == 1 ? TextAnchor.UpperCenter :
                    command.alignment == 2 ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            }
            else
            {
                Texture texture = surface ?? ResolveTexture(command.texture, command.frame, command.skinLane, command.skinPart);
                if (texture == null && (command.kind=="sprite" || command.kind=="surface")) {
                    slot.graphic.gameObject.SetActive(false);
                    return;
                }
                slot.graphic.Set(WithHudOpacity(command), texture, ApplyShader(slot.graphic, command, preserveAlpha));
            }
        }
        static bool TiltedHud(string owner) => owner == "o_combodisplay" ||
            owner == "o_judgement_ingame" || owner == "obj_judgement_display" || owner == "o_earlylate_display";
        bool GameplayStory(GmlDraw command)
        {
            string type=command.owner;
            for(int depth=0; !string.IsNullOrEmpty(type) && depth<64; depth++) {
                if(type=="gameplay-story" || type=="o_textbox" || type=="o_fullscreen_textbox" ||
                    type=="obj_textboxHandler" || type=="obj_storyportrait" || type=="o_story_tint" ||
                    type=="o_bg" || type=="o_cg" || type.StartsWith("o_cg_",StringComparison.Ordinal) ||
                    type=="o_plaudite_cg" || type=="o_extnova_cg" || type=="o_supernova_cg")
                    return true;
                if(runtime==null || !runtime.definitions.TryGetValue(type,out var definition)) break;
                type=definition.parent;
            }
            return false;
        }
        bool GameplayGui(GmlDraw command) => TiltedHud(command.owner) ||
            command.owner == "cc" || GameplayStory(command);
        static bool TrackBackdrop(GmlDraw command) => command.owner == "room-layer:whiteoverlay_bg";
        static bool TrackCommand(GmlDraw command) => command.owner == "obj_laneoverlay" ||
            TrackBackdrop(command) ||
            command.owner == "osu-judgement-line" ||
            TiltedHud(command.owner) ||
            command.owner == "obj_note_rendering" || command.owner == "obj_pressed_holds" ||
            command.owner == "o_pressindicator" || command.owner == "osu-column-light" || command.owner == "o_holdnote_overlay" ||
            command.owner == "o_noteoverlay" || command.owner == "lane-hit-particles" ||
            (command.texture?.StartsWith("sp_laneOverlay", StringComparison.Ordinal) ?? false) ||
            (command.texture?.StartsWith("sp_holdnote_overlay", StringComparison.Ordinal) ?? false) ||
            command.texture == "sp_noteoverlay";
        static bool TrackBaseCommand(GmlDraw command) => command.owner=="obj_laneoverlay" ||
            command.owner=="osu-judgement-line" || command.texture=="osu-track" || TrackBackdrop(command);
        void ApplyTrackCommands(IEnumerable<GmlDraw> commands,bool preserveAlpha=false)
        {
            var draws=commands.ToArray();
            ApplyCommands(trackBase,draws.Where(TrackBaseCommand),preserveAlpha:preserveAlpha);
            ApplyCommands(foreground,draws.Where(c=>!TrackBaseCommand(c)),preserveAlpha:preserveAlpha);
        }
        void HideTrack()
        {
            Hide(trackBase,0);Hide(foreground,0);
        }
        GmlDraw WithHudOpacity(GmlDraw command)
        {
            if (!tilted || !TiltedHud(command.owner)) return command;
            var color = command.color; color.a *= .4f;
            var colors = command.colors?.Select(c => new Color(c.r,c.g,c.b,c.a*.4f)).ToArray();
            return new GmlDraw { kind=command.kind, texture=command.texture, text=command.text, font=command.font,
                shader=command.shader, target=command.target, owner=command.owner, frame=command.frame, depth=command.depth,
                skinLane=command.skinLane, skinPart=command.skinPart,
                skinHoldIndex=command.skinHoldIndex, skinHoldStitched=command.skinHoldStitched,
                points=command.points, scale=command.scale, uv=command.uv, color=color, colors=colors,
                alignment=command.alignment, verticalAlignment=command.verticalAlignment,
                lineAdvance=command.lineAdvance, phase=command.phase, blendSource=command.blendSource,
                blendDestination=command.blendDestination, blendOperation=command.blendOperation, colorMask=command.colorMask,
                uniforms=command.uniforms, samplers=command.samplers };
        }
        GmlDraw[] PlaceTiltedFeedback(GmlDraw[] commands)
        {
            return commands.Select(command => {
                if (!TiltedHud(command.owner)) return command;
                bool comboDisplay = command.owner == "o_combodisplay";
                bool timingDisplay = command.owner == "o_earlylate_display";
                float originalY = comboDisplay ? 12 : timingDisplay ? 156 : 29;
                float targetY = (float)runtime.TargetY - (comboDisplay ? 18 : timingDisplay ? 1 : 8);
                const float size = .6f;
                var placed = command.Copy();
                placed.points = command.points.Select(point => new Vector2(
                    160 + (point.x - 160) * size, targetY + (point.y - originalY) * size)).ToArray();
                if (command.kind == "text") placed.scale *= size;
                return placed;
            }).ToArray();
        }
        static bool SameShader(GmlDraw a,GmlDraw b)
        {
            if(a.shader!=b.shader || a.blendSource!=b.blendSource || a.blendDestination!=b.blendDestination ||
                a.blendOperation!=b.blendOperation || a.colorMask!=b.colorMask) return false;
            if((a.uniforms?.Count??0)!=(b.uniforms?.Count??0) || (a.samplers?.Count??0)!=(b.samplers?.Count??0)) return false;
            if(a.uniforms!=null) foreach(var pair in a.uniforms)
                if(!b.uniforms.TryGetValue(pair.Key,out var values) || !pair.Value.SequenceEqual(values)) return false;
            if(a.samplers!=null) foreach(var pair in a.samplers)
                if(!b.samplers.TryGetValue(pair.Key,out var value) || pair.Value!=value) return false;
            return true;
        }
        int ApplyCommands(EffectSlot[] slots,IEnumerable<GmlDraw> commands,Texture application=null, bool preserveAlpha = false)
        {
            int used=0;
            var pool=DrawingPool(slots);
            var batch=new List<GmlDraw>();
            Texture batchTexture=null;
            void Flush()
            {
                if(batch.Count==0) return;
                var slot=pool.Get(used++);
                slot.text.gameObject.SetActive(false); slot.graphic.gameObject.SetActive(true);
                slot.graphic.SetBatch(batch,batchTexture,ApplyShader(slot.graphic,batch[0], preserveAlpha));
                batch.Clear();
            }
            foreach(var command in commands)
            {
                if (command.shader == null && command.blendSource == 5 &&
                    command.blendDestination == 10 && command.blendOperation == 0 &&
                    command.color.a == 0 &&
                    (command.colors == null || command.colors.All(color => color.a == 0))) continue;
                if(command.kind=="text")
                {
                    Flush();
                    Apply(pool.Get(used++),command, preserveAlpha: preserveAlpha); continue;
                }
                var texture=command.texture=="application_surface" && application!=null ? application :
                    ResolveTexture(command.texture,command.frame, command.skinLane, command.skinPart);
                if (texture==null && (command.kind=="sprite" || command.kind=="surface")) {
                    runtime.missing.Add("texture:"+command.texture);
                    continue;
                }
                if(batch.Count>0 && (batchTexture!=texture || !SameShader(batch[0],command) || batch.Count>=2000)) Flush();
                batchTexture=texture; batch.Add(WithHudOpacity(command));
            }
            Flush(); Hide(slots,used); return used;
        }
        Texture ResolveTexture(string name, double frame = 0, int skinLane = -1, string skinPart = null)
        {
            var dynamicTexture=runtime?.DynamicTexture?.Invoke(name);
            if(dynamicTexture!=null) return dynamicTexture;
            if (!roomPresentation) {
                int lane = skinLane < 0 || !mirror ? skinLane : skinLane < 4 ? 3 - skinLane : 10 - skinLane;
                var skin = OsuSkins.Override(name, frame, lane, skinPart);
                if (skin != null) return skin;
            }
            if (roomPresentation && RoomTexture != null) {
                var external = RoomTexture(name, frame);
                if (external != null) return external;
            }
            if (name == "room-background-glow") return roomBackground;
            if (name == "tilted-pixel-plane") return tiltedPlaneTexture;
            if (name == "orthogonal-pixel-plane") return orthogonalPlaneTexture;
            if (name == "application_surface") return sourceTexture;
            if (name == "selected_jacket") return currentJacket;
            if (name != null && surfaceTextures.TryGetValue(name, out var surface)) return surface;
            if (name != null && spriteTextures.TryGetValue(name, out var sprite)) return sprite;
            return art.Texture(name, frame);
        }
        RenderTexture EnsureSurfaceTexture(GmlRuntime.SurfaceData data)
        {
            // Keep the pixelated playfield native-sized through its filter chain.
            // Story scenes retain the presentation resolution.
            bool gameplayPixels = !roomPresentation && string.IsNullOrEmpty(runtime.storyText) &&
                (data.id.StartsWith("gameplay-background:", StringComparison.Ordinal) ||
                data.id.StartsWith("room-filter:", StringComparison.Ordinal));
            int scale = gameplayPixels ? 1 : renderScale;
            if(surfaceTextures.TryGetValue(data.id,out var existing) &&
                (existing.width!=data.width*scale || existing.height!=data.height*scale)) {
                existing.Release(); Destroy(existing); surfaceTextures.Remove(data.id); surfaceRevisions.Remove(data.id);
            }
            if (!surfaceTextures.TryGetValue(data.id, out var texture))
            {
                texture = new RenderTexture(data.width*scale, data.height*scale, 24, RenderTextureFormat.ARGB32) {
                    filterMode = FilterMode.Point, antiAliasing = 1 };
                texture.Create(); surfaceTextures[data.id] = texture;
                var active = RenderTexture.active; RenderTexture.active = texture;
                GL.Clear(true, true, Color.clear); RenderTexture.active = active;
            }
            return texture;
        }
        void RenderSurface(GmlRuntime.SurfaceData data, bool pixelate = false)
        {
            var texture=EnsureSurfaceTexture(data);
            if (surfaceRevisions.TryGetValue(data.id, out int revision) && revision == data.revision) return;
            surfaceCamera.targetTexture = texture;
            surfaceCamera.orthographicSize = data.height / 2f;
            surfaceCamera.clearFlags = CameraClearFlags.Nothing;
            surfaceRoot.sizeDelta = new Vector2(data.width, data.height);
            var scaler = surfaceRoot.GetComponentInParent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(data.width, data.height);
            var rendered = new List<GmlDraw>();
            foreach (var command in data.commands)
            {
                if (command.kind == "clear")
                {
                    surfaceCamera.clearFlags = CameraClearFlags.SolidColor;
                    surfaceCamera.backgroundColor = command.color;
                    continue;
                }
                rendered.Add(command);
            }
            bool opaque = data.commands.Any(c => c.kind == "clear" && c.color.a == 1);
            ApplyCommands(surfaceSlots,rendered, preserveAlpha: opaque);
            Canvas.ForceUpdateCanvases();
            if (pixelate && (texture.width != data.width || texture.height != data.height)) {
                var pixels=RenderTexture.GetTemporary(data.width,data.height,24,RenderTextureFormat.ARGB32);
                pixels.filterMode=FilterMode.Point;
                try {
                    surfaceCamera.targetTexture=pixels;
                    surfaceCamera.Render();
                    Graphics.Blit(pixels,texture);
                }
                finally {
                    surfaceCamera.targetTexture=texture;
                    RenderTexture.ReleaseTemporary(pixels);
                }
            }
            else surfaceCamera.Render();
            surfaceRevisions[data.id] = data.revision;
        }
        void CaptureSprites(bool previous)
        {
            foreach (var sprite in runtime.generatedSprites.Values)
            {
                if (spriteTextures.ContainsKey(sprite.id)) continue;
                if (!surfaceTextures.TryGetValue(sprite.surface, out var source)) continue;
                bool application = runtime.surfaceData.TryGetValue(sprite.surface, out var data) &&
                    data.commands.Any(c => c.texture == "application_surface" || c.phase == 64);
                if (previous != application) continue;
                var crop = sprite.crop;
                var texture = new RenderTexture(Math.Max(1, (int)crop.width)*renderScale,
                    Math.Max(1, (int)crop.height)*renderScale, 0,
                    RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
                texture.Create();
                float width=source.width/(float)renderScale,height=source.height/(float)renderScale;
                Graphics.Blit(source, texture, new Vector2(crop.width / width, crop.height / height),
                    new Vector2(crop.x / width, 1 - (crop.y + crop.height) / height));
                spriteTextures[sprite.id] = texture;
            }
            foreach (var name in spriteTextures.Keys.Where(n => !runtime.generatedSprites.ContainsKey(n)).ToArray()) {
                spriteTextures[name].Release(); Destroy(spriteTextures[name]); spriteTextures.Remove(name); }
        }
        EffectSlotPool DrawingPool(EffectSlot[] slots)
        {
            if (!drawingPools.TryGetValue(slots,out var pool)) {
                pool=new EffectSlotPool(slots,index => {
                    var template=slots[0];
                    var graphic=Instantiate(template.graphic,template.graphic.transform.parent,false);
                    var text=Instantiate(template.text,template.text.transform.parent,false);
                    graphic.name="ExpandedGraphic"+index;
                    text.name="ExpandedText"+index;
                    graphic.gameObject.SetActive(false); text.gameObject.SetActive(false);
                    return new EffectSlot {graphic=graphic,text=text};
                });
                drawingPools.Add(slots,pool);
            }
            return pool;
        }
        void Hide(EffectSlot[] slots, int first)
        {
            DrawingPool(slots).HideUnused(first,slot => {
                slot.graphic.gameObject.SetActive(false); slot.text.gameObject.SetActive(false);
            });
        }
        void SourceCommands()
        {
            double skinTime=runtime.TimeSeconds;
            if(!roomPresentation && OsuSkins.HasPressLight) {
                float opacity=(float)(GmlRuntime.Number(GmlRuntime.Member(runtime.global,"op_lanebeamopacity"))*
                    runtime.Mod("bgalph",1) * runtime.Mod("noteoverlayalp",1));
                double depth=Math.Max(GmlRuntime.Number(GmlRuntime.Member(runtime.noteRenderer,"depth")),
                    GmlRuntime.Number(GmlRuntime.Member(runtime.heldRenderer,"depth")))+.5;
                for(int lane=0;lane<skinPress.Length;lane++) {
                    int logical=mirror?3-lane:lane;
                    var command=OsuSkins.LanePress(lane,runtime.LaneCenter(logical),
                        runtime.LaneWidth(skinPressLanes[logical]),runtime.TargetY,skinTime,
                        skinPress[lane].Sample(skinTime),skinPress[lane].Height(skinTime),opacity,depth);
                    if(command!=null) runtime.draws.Add(command);
                }
            }
            if (!roomPresentation && OsuSkins.HasHitEffect)
                foreach (var hit in skinHits) {
                    var size=OsuSkins.HitSize(false,hit.lane,runtime.LaneWidth(hit.note),hit.note.Wide);
                    runtime.draws.Add(new GmlDraw { kind="sprite", texture="osu-hit:lightingN", owner="lane-hit-particles",
                        frame=OsuSkins.HitFrame(hit.age), depth=-375,
                        blendDestination=(int)UnityEngine.Rendering.BlendMode.One,
                        points=Quad(hit.x-size.x/2, (float)runtime.TargetY-size.y/2, size.x, size.y),
                        color=new Color(1,1,1,OsuSkinLayout.FlashAlpha(hit.age,OsuSkins.HitDuration) *
                            (float)runtime.Mod("noteoverlayalp",1)) });
                }
            if (!roomPresentation && OsuSkins.HasHoldEffect)
                foreach (int index in session.ActiveHolds) {
                    if (!session.HoldHeld(index)) continue;
                    var note = session.chart.notes[index];
                    int lane = note.lane;
                    if (mirror) lane = 3 - lane;
                    var size=OsuSkins.HitSize(true,lane,runtime.LaneWidth(note));
                    runtime.draws.Add(new GmlDraw { kind="sprite", texture="osu-hit:lightingL", owner="lane-hit-particles",
                        frame=OsuSkins.HitFrame(skinTime,true), depth=-375,
                        blendDestination=(int)UnityEngine.Rendering.BlendMode.One,
                        points=Quad(126 + lane*23 - size.x/2, (float)runtime.TargetY-size.y/2, size.x, size.y),
                        color=new Color(1,1,1,OsuSkinLayout.HitOpacity *
                            (float)runtime.Mod("noteoverlayalp",1)) });
                }
            if (!roomPresentation && OsuSkins.HasTrack)
                foreach (var beam in runtime.instances.Where(instance => instance.type == "o_pressindicator" &&
                    !instance.destroyed && GmlRuntime.Truth(GmlRuntime.Member(instance, "pressed")))) {
                    float x = (float)GmlRuntime.Number(GmlRuntime.Member(beam, "x"));
                    int lane = Mathf.Clamp(Mathf.RoundToInt((x-126)/23), 0, 3);
                    if (!OsuSkins.HasPressedKey(lane)) continue;
                    runtime.draws.Add(new GmlDraw {kind="sprite", texture="osu-key:"+lane, owner="o_pressindicator",
                        depth=Math.Max(GmlRuntime.Number(GmlRuntime.Member(runtime.noteRenderer,"depth")),
                            GmlRuntime.Number(GmlRuntime.Member(runtime.heldRenderer,"depth")))+1,
                        points=OsuSkins.PressedKeyQuad(lane,x,runtime.LaneWidth(skinPressLanes[lane]),
                        runtime.TargetY), color=new Color(1,1,1,
                            (float)runtime.Mod("noteoverlayalp",1))});
                }
            var sourceFilters=OriginalFilterMetadata.SourceFilters(runtime)
                .Where(entry=>!InactiveRoomFilter(entry.Value)).ToArray();
            var commands=runtime.draws.Where(c=>c.phase==0 && c.target==null).OrderByDescending(c=>c.depth).ToArray();
            bool pixelateBackground = !roomPresentation && string.IsNullOrEmpty(runtime.storyText);
            if (!roomPresentation) {
                // The original depth-151 white layer covers the lane (200),
                // beneath its black notes (150). Retain its fullscreen backdrop too.
                var scenery=commands.Where(c=>(!TrackCommand(c) || TrackBackdrop(c)) && !GameplayGui(c)).Concat(runtime.draws.Where(c=>
                    c.target==null && c.phase==64 && !TrackCommand(c) && !GameplayGui(c))).ToArray();
                var bands=new List<GmlDraw>();
                var limits=sourceFilters.Select(entry=>
                    GmlRuntime.Number(GmlRuntime.Member(entry.Value,"depth"))).Distinct()
                    .Concat(new[] {double.NegativeInfinity}).ToArray();
                int index=0;
                foreach(double limit in limits) {
                    var band=scenery.Where(c=>c.depth>=limit).OrderByDescending(c=>c.depth).ToArray();
                    scenery=scenery.Where(c=>c.depth<limit).ToArray();
                    if(band.Length==0) continue;
                    string id="gameplay-background:"+(index++);
                    var data=new GmlRuntime.SurfaceData {id=id,width=320,height=180,revision=Time.frameCount+1};
                    data.commands.Add(new GmlDraw {kind="clear",color=Color.clear});
                    data.commands.AddRange(band);
                    RenderSurface(data,pixelateBackground);
                    var baked=Surface(Quad(0,0,320,180),new Rect(0,0,1,1));
                    baked.texture=id; baked.depth=band.Min(c=>c.depth);
                    baked.blendSource=(int)UnityEngine.Rendering.BlendMode.One;
                    baked.blendDestination=(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
                    bands.Add(baked);
                }
                commands=bands.Concat(commands.Where(TrackCommand)).OrderByDescending(c=>c.depth).ToArray();
                pixelateBackground=false;
            }
            foreach (var entry in sourceFilters) {
                    var layer=entry.Value;
                    double depth=GmlRuntime.Number(GmlRuntime.Member(layer,"depth"));
                    bool particleGlow = entry.Key == "glow";
                    string id="room-filter:"+entry.Key;
                    var data=new GmlRuntime.SurfaceData {id=id,width=320,height=180,revision=Time.frameCount+1};
                    data.commands.Add(new GmlDraw {kind="clear",color=Color.clear});
                    data.commands.AddRange(commands.Where(command=>command.depth>=depth &&
                        (roomPresentation || !TrackCommand(command))));
                    RenderSurface(data,pixelateBackground);
                    // Subsequent filters consume the previous filtered surface without rasterizing it again.
                    pixelateBackground=false;
                    if (particleGlow) {
                        var input = surfaceTextures[id];
                        if (roomBackground == null || roomBackground.width != input.width ||
                            roomBackground.height != input.height) {
                            if (roomBackground != null) { roomBackground.Release(); Destroy(roomBackground); }
                            roomBackground = new RenderTexture(input.width, input.height, 0,
                                RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
                        }
                        ApplyRoomGlow(surfaceTextures[id], roomBackground, 256, (float)runtime.Mod("fx_particleglow", .5));
                        Graphics.Blit(roomBackground, surfaceTextures[id]);
                    }
                    else ApplyRoomFilters(new[] {layer},surfaceTextures[id]);
                    var baked=Surface(Quad(0,0,320,180),new Rect(0,0,1,1));
                    baked.texture=id; baked.depth=depth;
                    commands=new[] {baked}.Concat(commands.Where(command=>command.depth<depth ||
                        !roomPresentation && TrackCommand(command)))
                        .OrderByDescending(command=>command.depth).ToArray();
                }
            gameplayBackground=roomPresentation ? Array.Empty<GmlDraw>() : commands.Where(c=>!TrackCommand(c)).ToArray();
            ApplyCommands(background,roomPresentation ? commands.Where(c=>c.depth>=300) : gameplayBackground,
                preserveAlpha: true);
            if(roomPresentation) {
                Hide(trackBase,0);
                ApplyCommands(foreground,commands.Where(c=>c.depth<300),preserveAlpha:true);
            }
            // Gameplay renders its track into the native pixel plane below.
            // Populating it here only dirties geometry that HideTrack discards.
        }
        void ApplyRoomGlow(RenderTexture source, RenderTexture destination, float radius, float intensity)
        {
            if (intensity <= 0) { Graphics.Blit(source, destination); return; }
            if (roomGlow == null) roomGlow = new Material(Shader.Find("Vivid/Original/RoomGlow"));
            var scratch = RenderTexture.GetTemporary(source.width, source.height, 0, destination.format);
            RenderTexture previous = source, accumulated = source, priorBlur = null;
            try {
                // Preserve all five original blur/merge passes; alternate their
                // accumulation targets instead of copying each merge back.
                for (int pass = 1; pass <= 5; pass++) {
                    var blur = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                    blur.filterMode = FilterMode.Bilinear;
                    try {
                        float size = Mathf.Pow(radius, pass / 5f) * (pass % 2 == 0 ? -1 : 1);
                        roomGlow.SetFloat("g_GlowRadius", 1+(size-1)*source.width/320f);
                        Graphics.Blit(previous, blur, roomGlow, 0);
                        var merged = pass % 2 == 1 ? destination : scratch;
                        roomGlow.SetTexture("_GlowTex", blur);
                        roomGlow.SetFloat("g_GlowIntensity", intensity);
                        Graphics.Blit(accumulated, merged, roomGlow, 1);
                        accumulated = merged;
                    }
                    catch {
                        RenderTexture.ReleaseTemporary(blur);
                        throw;
                    }
                    if (priorBlur != null) RenderTexture.ReleaseTemporary(priorBlur);
                    priorBlur = blur; previous = blur;
                }
            }
            finally {
                if (priorBlur != null) RenderTexture.ReleaseTemporary(priorBlur);
                RenderTexture.ReleaseTemporary(scratch);
            }
        }
        bool InactiveRoomFilter(GmlObject layer)
        {
            string effect=GmlRuntime.String(GmlRuntime.Member(layer,"effect"));
            return !roomPresentation && effect=="_filter_colourise" && runtime.Mod("fx_contrast",1)==1 ||
                effect=="_filter_underwater" && runtime.Mod("fx_chroma_distort")==0 &&
                GmlRuntime.Number(GmlRuntime.Member(layer,"g_Distort1Amount"))==0 &&
                GmlRuntime.Number(GmlRuntime.Member(layer,"g_Distort2Amount"))==0;
        }
        void ApplyRoomFilters(IEnumerable<GmlObject> selectedLayers = null, RenderTexture targetTexture = null)
        {
            var source=targetTexture ?? sourceTexture;
            foreach (var entry in runtime.layers.OrderByDescending(entry =>
                GmlRuntime.Number(GmlRuntime.Member(entry.Value, "depth"))))
            {
                var layer = entry.Value;
                if (selectedLayers != null && !selectedLayers.Contains(layer)) continue;
                double depth = GmlRuntime.Number(GmlRuntime.Member(layer, "depth"));
                if (selectedLayers == null && depth >= 300 || !GmlRuntime.Truth(GmlRuntime.Member(layer, "visible"))) continue;
                string effect = GmlRuntime.String(GmlRuntime.Member(layer, "effect"));
                if (effect == "") continue;
                if (InactiveRoomFilter(layer)) continue;
                if (!roomFilters.TryGetValue(effect, out var material))
                {
                    var original = art.Shader(effect + "_shader");
                    var shader = original != null ? original.shader : Shader.Find("Vivid/Original/" + effect + "_shader");
                    if (shader == null) throw new InvalidOperationException("Missing original room filter: " + effect);
                    material = new Material(shader);
                    material.SetFloat("_GmlSrc", 1); material.SetFloat("_GmlDst", 0);
                    if (material.HasProperty("_BlitSource")) material.SetFloat("_BlitSource", 1);
                    roomFilters.Add(effect, material);
                }
                material.SetVector("gm_pSurfaceDimensions", new Vector4(320, 180, 0, 0));
                material.SetVector("gm_pSurfaceTexelSize", new Vector4(1f / 320, 1f / 180, 0, 0));
                material.SetFloat("gm_pTime", (float)(runtime.time / 1000));
                foreach (var parameter in layer)
                {
                    if (!material.HasProperty(parameter.Key)) continue;
                    if (parameter.Value is double number) material.SetFloat(parameter.Key,
                        OriginalFilterMetadata.Value(effect, parameter.Key, (float)number, (float)(runtime.time / 1000)));
                    else if (parameter.Value is double[] vector)
                        material.SetVector(parameter.Key, new Vector4((float)vector[0], vector.Length > 1 ? (float)vector[1] : 0,
                            vector.Length > 2 ? (float)vector[2] : 0, vector.Length > 3 ? (float)vector[3] : 0));
                    else if (parameter.Value is List<object> values)
                        material.SetVector(parameter.Key,new Vector4(
                            values.Count>0 ? (float)GmlRuntime.Number(values[0]) : 0,
                            values.Count>1 ? (float)GmlRuntime.Number(values[1]) : 0,
                            values.Count>2 ? (float)GmlRuntime.Number(values[2]) : 0,
                            values.Count>3 ? (float)GmlRuntime.Number(values[3]) : 0));
                    else if (parameter.Value is string text)
                    {
                        if (text.StartsWith("#") && uint.TryParse(text.Substring(1), System.Globalization.NumberStyles.HexNumber,
                            System.Globalization.CultureInfo.InvariantCulture, out uint color))
                            material.SetColor(parameter.Key, new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, (byte)(color >> 24)));
                        else
                        {
                            var texture = art.Texture(text);
                            OriginalFilterMetadata.ConfigureSampler(effect, parameter.Key, texture);
                            material.SetTexture(parameter.Key, texture);
                            if (texture != null)
                            {
                                material.SetVector(parameter.Key + "TexelSize",
                                    new Vector4(1f / texture.width, 1f / texture.height, 0, 0));
                                if (material.HasProperty(parameter.Key + "Dimensions"))
                                    material.SetVector(parameter.Key + "Dimensions",
                                        new Vector4(texture.width, texture.height, 0, 0));
                            }
                        }
                    }
                }
                if (!roomPresentation && effect == "_filter_colourise") material.SetFloat("g_Intensity", 1 - (float)runtime.Mod("fx_contrast", 1));
                if (!roomPresentation && effect == "_filter_underwater")
                    material.SetFloat("g_Distort2Amount", OriginalFilterMetadata.UnderwaterAmount(runtime, entry.Key, layer));
                var output = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, output, material);
                Graphics.Blit(output, source);
                RenderTexture.ReleaseTemporary(output);
            }
            if (selectedLayers == null && runtime.layers.TryGetValue("FX_glow", out var glow) &&
                GmlRuntime.Truth(GmlRuntime.Member(glow, "visible")) && runtime.Mod("fx_glow") > 0)
            {
                var output = RenderTexture.GetTemporary(sourceTexture.width, sourceTexture.height, 0, RenderTextureFormat.ARGB32);
                ApplyRoomGlow(sourceTexture, output, 141, (float)runtime.Mod("fx_glow"));
                Graphics.Blit(output, sourceTexture);
                RenderTexture.ReleaseTemporary(output);
            }
        }
        static Vector2[] Quad(float x, float y, float w, float h) => new[] {
            new Vector2(x,y), new Vector2(x+w,y), new Vector2(x+w,y+h), new Vector2(x,y+h) };
        GmlDraw Surface(Vector2[] points, Rect uv, float alpha = 1) => new GmlDraw {
            kind = "surface", texture = "application_surface", points = points, uv = uv, color = new Color(1,1,1,alpha),
            blendSource = alpha == 1 ? 1 : 5, blendDestination = alpha == 1 ? 0 : 10 };
        void Compose()
        {
            var exact = runtime.draws.Where(c => (c.phase == 74 || c.phase == 64) && c.target == null &&
                (roomPresentation || c.owner != "background-particles") &&
                (!backgroundComposition || c.phase == 74) &&
                (!tilted || !TrackCommand(c) && c.owner != "background-particles")).ToArray();
            // A proxy count alone does not mean the original controller draws proxies.
            ApplyCommands(composition,
                new[] { Surface(Quad(0, 0, 320, 180), new Rect(0, 0, 1, 1)) }.Concat(exact),
                sourceTexture, true);
        }
        void Post()
        {
            int used = 0;
            var commands = runtime.draws.Where(c => c.phase == 75 && c.target == null).ToArray();
            if (commands.Length == 0)
                Apply(post[used++], Surface(Quad(0, 0, 320, 180), new Rect(0, 0, 1, 1)), compositionTexture, true);
            else { ApplyCommands(post,commands,compositionTexture, true); return; }
            Hide(post,used);
        }
        void RenderGameplayOutput()
        {
            float hudAlpha=controllerHud.alpha;
            bool fullscreenTrackEffects = FullscreenApplicationEffects;
            bool precompose = !fullscreenTrackEffects &&
                runtime.draws.Any(c => c.target == null && (c.phase == 74 || c.phase == 75));
            var target=sourceCamera.targetTexture;
            var clearFlags=sourceCamera.clearFlags;
            var compositionTarget=compositionCamera.targetTexture;
            try {
                // Finish every background shader before drawing the playable plane.
                controllerHud.alpha=0;
                HideTrack();
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
                if (!fullscreenTrackEffects) ApplyRoomFilters();
                foreach(var surface in runtime.surfaceData.Values.Where(s=>s.commands.Any(c=>
                    c.phase==64 || c.texture=="application_surface"))) RenderSurface(surface);
                backgroundComposition=true;
                Hide(dialogue,0);
                if (precompose) RenderCompositionAndPost();
                backgroundComposition=false;
                if (precompose)
                    ApplyCommands(background,new[] {Surface(Quad(0,0,320,180),new Rect(0,0,1,1))},postTexture,true);
                controllerHud.alpha=hudAlpha;
                if(tilted) RenderTiltedSource(!precompose);
                else RenderPixelatedOrthogonalSource(!precompose);
                if(!tilted) RenderOrthogonalTrackEffects();
                if (fullscreenTrackEffects) {
                    ApplyRoomFilters();
                    // Draw GUI Begin transforms the complete application surface,
                    // including notes. Story CG and dialogue are drawn afterwards.
                    backgroundComposition = true;
                    RenderCompositionAndPost();
                    backgroundComposition = false;
                    Graphics.Blit(postTexture, sourceTexture);
                }
                var gui=runtime.draws.Where(c=>c.target==null && (c.phase==0 || c.phase==64) &&
                    GameplayGui(c) && (!tilted || !TiltedHud(c.owner)) &&
                    !(fullscreenTrackEffects && c.phase==0 && TiltedHud(c.owner))).ToArray();
                ApplyCommands(composition,new[] {Surface(Quad(0,0,320,180),new Rect(0,0,1,1))},
                    sourceTexture,true);
                ApplyCommands(dialogue,gui.Where(c=>!GameplayStory(c)).Concat(
                    gui.Where(GameplayStory).OrderBy(c=>c.phase==64?1:0).ThenByDescending(c=>c.depth)),
                    sourceTexture,true);
                compositionCamera.targetTexture=postTexture;
                Canvas.ForceUpdateCanvases();compositionCamera.Render();
                display.texture=postTexture;
            }
            finally {
                backgroundComposition=false;
                controllerHud.alpha=hudAlpha;
                sourceCamera.targetTexture=target;
                sourceCamera.clearFlags=clearFlags;
                compositionCamera.targetTexture=compositionTarget;
            }
        }
        void RenderCompositionAndPost()
        {
            Compose();
            Canvas.ForceUpdateCanvases();
            compositionCamera.Render();
            if (!runtime.draws.Any(c => c.phase == 75 && c.target == null)) {
                Graphics.Blit(compositionTexture, postTexture);
                return;
            }
            Post();
            Canvas.ForceUpdateCanvases();
            postCamera.Render();
        }
        void RenderOrthogonalTrackEffects()
        {
            var effects=runtime.draws.Where(c=>c.target==null && c.phase==64 && TrackCommand(c))
                .OrderByDescending(c=>c.depth).ToArray();
            if(effects.Length==0) return;
            // Original gimmicks draw note flashes in Draw GUI/phase 64 after the
            // pixelated track pass. Keep them above the track but below story UI.
            var source=Surface(Quad(0,0,320,180),new Rect(0,0,1,1));
            ApplyCommands(composition,new[] {source}.Concat(effects),sourceTexture,true);
            Canvas.ForceUpdateCanvases();
            compositionCamera.Render();
            Graphics.Blit(compositionTexture,sourceTexture);
        }
        void RenderPixelatedOrthogonalSource(bool backgroundReady = false)
        {
            if (orthogonalPlaneTexture == null) {
                orthogonalPlaneTexture = new RenderTexture(320,180,24,RenderTextureFormat.ARGB32) {
                    filterMode=FilterMode.Point,antiAliasing=1 };
                orthogonalPlaneTexture.Create();
            }
            var target = sourceCamera.targetTexture;
            var clearFlags = sourceCamera.clearFlags;
            var clearColor = sourceCamera.backgroundColor;
            var backing = trackLayer.parent.GetComponent<Graphic>();
            bool backingEnabled = backing != null && backing.enabled;
            float hudAlpha = controllerHud.alpha;
            try {
                var commands=runtime.draws.Where(c=>c.target==null && c.phase==0)
                    .OrderByDescending(c=>c.depth).ToArray();
                controllerHud.alpha = 0;
                HideTrack();
                if (!backgroundReady) {
                    Canvas.ForceUpdateCanvases();
                    sourceCamera.Render();
                }
                Hide(background,0);
                if (backing != null) backing.enabled = false;
                // This transparent intermediate needs track coverage for premultiplied composition.
                ApplyTrackCommands(commands.Where(c=>TrackCommand(c) &&
                    (!TiltedHud(c.owner) || FullscreenApplicationEffects)));
                sourceCamera.targetTexture = orthogonalPlaneTexture;
                sourceCamera.clearFlags = CameraClearFlags.SolidColor;
                sourceCamera.backgroundColor = Color.clear;
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
                sourceCamera.targetTexture = sourceTexture;
                sourceCamera.clearFlags = CameraClearFlags.Nothing;
                var pixels=Surface(Quad(0,0,320,180),new Rect(0,0,1,1));
                pixels.texture="orthogonal-pixel-plane";
                pixels.blendSource=(int)UnityEngine.Rendering.BlendMode.One;
                pixels.blendDestination=(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
                Hide(trackBase,0);
                ApplyCommands(foreground,new[] {pixels},preserveAlpha:true);
                controllerHud.alpha = hudAlpha;
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
            }
            finally {
                sourceCamera.targetTexture = target;
                sourceCamera.clearFlags = clearFlags;
                sourceCamera.backgroundColor = clearColor;
                controllerHud.alpha = hudAlpha;
                if (backing != null) backing.enabled = backingEnabled;
            }
        }
        void RenderTiltedSource(bool backgroundReady = false)
        {
            var commands = runtime.draws.Where(c => c.target == null &&
                (c.phase == 0 || c.phase == 64 && (TrackCommand(c) || c.owner == "background-particles")))
                .OrderByDescending(c => c.depth).ToArray();
            var backing = trackLayer.parent.GetComponent<Graphic>();
            float hudAlpha = controllerHud.alpha;
            bool backingEnabled = backing != null && backing.enabled;
            var clearFlags = sourceCamera.clearFlags;
            var clearColor = sourceCamera.backgroundColor;
            try {
                // Background, tilted track and combo, then upright HUD, using the authored drawing pools.
                controllerHud.alpha = 0;
                HideTrack();
                if (!backgroundReady) {
                    Canvas.ForceUpdateCanvases();
                    sourceCamera.Render();
                }
                Hide(background, 0);
                if (backing != null) backing.enabled = false;
                RenderPerspectiveTrack(commands.Where(TrackCommand).ToArray());
                sourceCamera.targetTexture = sourceTexture;
                sourceCamera.clearFlags = CameraClearFlags.Nothing;
                HideTrack();
                controllerHud.alpha = hudAlpha;
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
            }
            finally {
                sourceCamera.targetTexture = sourceTexture;
                sourceCamera.clearFlags = clearFlags;
                sourceCamera.backgroundColor = clearColor;
                controllerHud.alpha = hudAlpha;
                if (backing != null) backing.enabled = backingEnabled;
            }
        }
        void RenderPerspectiveTrack(GmlDraw[] commands)
        {
            if (tiltedCamera == null) throw new InvalidOperationException("The authored tilted gameplay camera is missing.");
            commands = PlaceTiltedFeedback(commands);
            if(tiltedPlaneTexture==null) {
                tiltedPlaneTexture=new RenderTexture(320,180,24,RenderTextureFormat.ARGB32) {
                    filterMode=FilterMode.Point,antiAliasing=1};
                tiltedPlaneTexture.Create();
            }
            bool SharpFeedback(GmlDraw command) => TiltedHud(command.owner);
            var sourceTarget=sourceCamera.targetTexture;
            var sourceClear=sourceCamera.clearFlags;
            var sourceColor=sourceCamera.backgroundColor;
            try {
                // Rasterize the flat track once, then project those pixels at output resolution.
                ApplyTrackCommands(commands.Where(command=>!SharpFeedback(command)));
                sourceCamera.targetTexture=tiltedPlaneTexture;
                sourceCamera.clearFlags=CameraClearFlags.SolidColor;
                sourceCamera.backgroundColor=Color.clear;
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
            }
            finally {
                sourceCamera.targetTexture=sourceTarget;
                sourceCamera.clearFlags=sourceClear;
                sourceCamera.backgroundColor=sourceColor;
            }
            var pixels=Surface(Quad(0,0,320,180),new Rect(0,0,1,1));
            pixels.texture="tilted-pixel-plane";
            pixels.blendSource=(int)UnityEngine.Rendering.BlendMode.One;
            pixels.blendDestination=(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
            Hide(trackBase,0);
            ApplyCommands(foreground,new[] {pixels}.Concat(commands.Where(SharpFeedback)));
            Canvas.ForceUpdateCanvases();
            var canvas = foreground[0].graphic.GetComponentInParent<Canvas>().rootCanvas;
            var plane = (RectTransform)canvas.transform;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var mode = canvas.renderMode;
            var camera = canvas.worldCamera;
            var position = plane.position;
            var rotation = plane.rotation;
            var scale = plane.localScale;
            var size = plane.sizeDelta;
            var anchored = plane.anchoredPosition;
            bool scaling = scaler != null && scaler.enabled;
            bool pixelPerfect = canvas.pixelPerfect;
            float target = Mathf.Clamp((float)runtime.TargetY, 1, 179);
            float unit = plane.TransformVector(Vector3.up * plane.rect.height).magnitude / 180;
            var pivot = plane.TransformPoint(new Vector3(plane.rect.center.x,
                plane.rect.yMax - plane.rect.height * target / 180,
                plane.InverseTransformPoint(trackLayer.position).z));
            try {
                if (scaler != null) scaler.enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = tiltedCamera;
                canvas.pixelPerfect = false;
                tiltedCamera.orthographic = false;
                float fieldOfView=(float)TiltedLaneProjection.FieldOfView(TiltAngle,target);
                tiltedCamera.fieldOfView = fieldOfView;
                tiltedCamera.aspect = sourceTexture.width / (float)sourceTexture.height;
                tiltedCamera.nearClipPlane = Mathf.Max(.01f, unit * .1f);
                tiltedCamera.clearFlags = CameraClearFlags.Depth;
                tiltedCamera.cullingMask = sourceCamera.cullingMask;
                tiltedCamera.targetTexture = sourceTexture;
                float distance = (float)TiltedLaneProjection.Distance(fieldOfView);
                float stretch = (float)TiltedLaneProjection.Stretch(TiltAngle, fieldOfView, target);
                tiltedCamera.farClipPlane=unit*Mathf.Max(2000,distance+180*stretch+100);
                var cameraRotation=rotation*Quaternion.Euler((float)TiltedLaneProjection.CameraPitch(TiltAngle),0,0);
                tiltedCamera.transform.SetPositionAndRotation(pivot + cameraRotation *
                    new Vector3(0, (target - 90) * unit, -distance * unit), cameraRotation);
                var tilt = rotation * Quaternion.Euler(TiltAngle, 0, 0) * Quaternion.Inverse(rotation);
                plane.rotation = tilt * rotation;
                plane.localScale = new Vector3(scale.x * (float)TiltedLaneProjection.NearWidthScale,
                    scale.y * stretch, scale.z);
                // Anchor the widened road at its judgement line.
                var offset = Quaternion.Inverse(rotation) * (position - pivot);
                offset.x *= (float)TiltedLaneProjection.NearWidthScale;
                offset.y *= stretch;
                plane.position = pivot + tilt * (rotation * offset);
                Canvas.ForceUpdateCanvases();
                RenderedTiltAngle=Quaternion.Angle(rotation,plane.rotation);
                tiltedCamera.Render();
                RenderedWithPerspective = !tiltedCamera.orthographic;
            }
            finally {
                canvas.renderMode = mode;
                canvas.worldCamera = camera;
                canvas.pixelPerfect = pixelPerfect;
                plane.SetPositionAndRotation(position, rotation);
                plane.localScale = scale;
                plane.sizeDelta = size;
                plane.anchoredPosition = anchored;
                if (scaler != null) scaler.enabled = scaling;
                Canvas.ForceUpdateCanvases();
            }
        }
        public void RefreshControllerHud()
        {
            if(runtime==null || controllerHud==null) return;
            float alpha=(float)runtime.Mod("uialpha",1);
            if(float.IsNaN(alpha) || float.IsInfinity(alpha)) alpha=1;
            controllerHud.alpha=roomPresentation?0:Mathf.Clamp01(alpha);
            controllerHud.blocksRaycasts=controllerHud.alpha>0;
            if(autoplayProgress==null) return;
            var ink=runtime.Mod("en_whiteoverlay")!=0?Color.black:Color.white;
            if(autoplayProgress.fillRect!=null)
                autoplayProgress.fillRect.GetComponent<Graphic>().color=ink;
            if(autoplayProgress.handleRect!=null)
                autoplayProgress.handleRect.GetComponent<Graphic>().color=ink;
            var rail=autoplayProgress.GetComponent<Graphic>();
            if(rail!=null) rail.color=new Color(ink.r,ink.g,ink.b,.3f);
        }
        void LateUpdate()
        {
            if (runtime == null) return;
            if (frozen && renderedRuntime == runtime) return;
            renderedRuntime = runtime;
            if (!roomPresentation) runtime.SyncPlay(session, mirror);
            runtime.TextLayoutRevision = LanguageService.Current;
            runtime.Draw();
            AutoplayFrameReady?.Invoke();
            foreach(var data in runtime.surfaceData.Values) EnsureSurfaceTexture(data);
            foreach(var id in surfaceTextures.Keys.Where(id=>!runtime.surfaceData.ContainsKey(id) &&
                !id.StartsWith("gameplay-background:",StringComparison.Ordinal) &&
                !id.StartsWith("room-filter:",StringComparison.Ordinal)).ToArray()) {
                surfaceTextures[id].Release(); Destroy(surfaceTextures[id]);
                surfaceTextures.Remove(id); surfaceRevisions.Remove(id);
            }
            if (!roomPresentation) {
                OsuSkins.StyleCommands(runtime.draws,art,judgeAge,mirror,runtime.TargetY,runtime.TimeSeconds);
                foreach (var surface in runtime.surfaceData.Values)
                    if (OsuSkins.StyleCommands(surface.commands,art,judgeAge,mirror,runtime.TargetY,runtime.TimeSeconds)) surface.revision++;
            }
            // cc.Draw's uialpha controls score information; seeking stays accessible.
            RefreshControllerHud();
            textJudge.gameObject.SetActive(false); earlyLate.gameObject.SetActive(false);
            // The chart's native o_combodisplay is the single combo renderer.
            // Keep the legacy fixed binding hidden so the two never overlap.
            combo.gameObject.SetActive(false); judgeSprite.gameObject.SetActive(false);
            CaptureSprites(true);
            foreach (var surface in runtime.surfaceData.Values.Where(s => s.commands.All(c => c.phase != 64 && c.texture != "application_surface")))
                RenderSurface(surface);
            CaptureSprites(false);
            SourceCommands();
            textJudge.text = lastJudge == null || roomPresentation ? "" : lastJudge + " " + session.combo;
            var color = judgeColor; color.a = Mathf.Clamp01(judgeAlpha);
            textJudge.color = color;
            color = earlyLate.color; color.a = Mathf.Clamp01(earlyAlpha); earlyLate.color = color;
            combo.rectTransform.anchoredPosition = new Vector2(134, -(12 + (float)GmlRuntime.EaseByName("EaseOutQuint", comboAge, 3, -3, 1)));
            judgeSprite.rectTransform.anchoredPosition = new Vector2(130,
                -(float)GmlRuntime.EaseByName("EaseOutQuint", judgeAge, 27, -3, .5));
            float judgeUiAlpha = (float)runtime.Mod("uialpha", 1);
            if (float.IsNaN(judgeUiAlpha) || float.IsInfinity(judgeUiAlpha)) judgeUiAlpha = 1;
            judgeSprite.color = new Color(1, 1, 1, judgeUiAlpha);
            // Judgement text, graph/classic sprite, and Early/Late are already
            // drawn by the chart's native objects. Their visibility is
            // controlled by op_mod_judgement and op_mod_earlyplus.
            if(!roomPresentation) {RenderGameplayOutput();return;}
            if (tilted) RenderTiltedSource();
            else if (!roomPresentation && renderScale>1) RenderPixelatedOrthogonalSource();
            else {
                Canvas.ForceUpdateCanvases();
                sourceCamera.Render();
            }
            ApplyRoomFilters();
            foreach (var surface in runtime.surfaceData.Values.Where(s => s.commands.Any(c => c.phase == 64 || c.texture == "application_surface")))
                RenderSurface(surface);
            Compose();
            Canvas.ForceUpdateCanvases(); compositionCamera.Render();
            Post();
            Canvas.ForceUpdateCanvases(); postCamera.Render();
            display.texture = postTexture;
        }
        void OnDestroy()
        {
            SetRenderScale(1);
            foreach (var pool in drawingPools.Values)
                for (int i=pool.InitialCount;i<pool.Count;i++) {
                    var slot=pool.Get(i);
                    if (slot.graphic!=null) Destroy(slot.graphic.gameObject);
                    if (slot.text!=null) Destroy(slot.text.gameObject);
                }
            if (roomGlow != null) Destroy(roomGlow);
            foreach (var filter in roomFilters.Values) if (filter != null) Destroy(filter);
            if (roomBackground != null) { roomBackground.Release(); Destroy(roomBackground); }
            if (tiltedPlaneTexture != null) { tiltedPlaneTexture.Release(); Destroy(tiltedPlaneTexture); }
            if (orthogonalPlaneTexture != null) { orthogonalPlaneTexture.Release(); Destroy(orthogonalPlaneTexture); }
            foreach (var material in materials.Values) if (material != null) Destroy(material);
            foreach (var material in sharedMaterials.Values) if (material != null) Destroy(material);
            if(currentJacket!=null) Destroy(currentJacket);
            foreach (var texture in surfaceTextures.Values.Concat(spriteTextures.Values)) {
                texture.Release(); Destroy(texture); }
        }
    }
}
