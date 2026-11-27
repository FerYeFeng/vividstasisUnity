using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalFlowchart : MonoBehaviour
    {
        public GameObject view, warningView, options, travelView;
        public RectTransform world, info, optionContent;
        public RectTransform[] nodeRects, edgeRects;
        public RawImage[] nodeSprites, backdrops;
        public Image[] edgeImages;
        public int[] edgeFrom, edgeTo;
        public Button[] nodeButtons, travelButtons;
        public RawImage background, hud, cursor, infoBacking, warningSprite;
        public CanvasGroup infoOpacity, warningOpacity, optionOpacity;
        public BitmapText[] infoLines;
        public BitmapText battery;
        public Button back, chapterButton, warningContinue, warningBack;
        public AudioSource music, effects;
        public Shader tileShader, heatShader;
        public RawImage optionCursor, songStrip, difficultyFrame;
        public BitmapText[] optionLabels, optionValues, songLabels, songDetails;
        public BitmapText[] difficultyLabels, difficultyLevels, difficultyScores, difficultyGrades;
        public Button[] optionButtons, decrease, increase, difficultyButtons;
        public BitmapText beginLabel;
        public Button confirm, cancel;
        public Action Back, Begin, Cancel;
        public Action<FlowchartNode> Activate;
        public Action<int,int> ChangeOption;
        public Action<int> ChooseDifficulty;
        public Func<string,Song> SongFor;
        public Func<string,bool> IsBackstage;
        public bool Interactive;
        public int Current => current;
        FlowchartDefinition definition;
        FlowchartState state;
        readonly Dictionary<string,Texture2D> textures = new Dictionary<string,Texture2D>();
        readonly HashSet<int> seenWarnings = new HashSet<int>();
        Texture2D[] nodeFrames;
        Vector2 camera, cameraFrom, cameraTarget;
        double started, moved, warned, confirmationAt;
        int current, openedFrame, pointerNode = -1, pressedNode = -1, optionIndex;
        bool keyboardPress, warningClosing, optionsClosing;
        Action confirmationClosed;
        float optionScroll;
        Material tile, heat;
        RenderTexture surface, filtered;
        Texture2D stripTexture, stripArt;

        public void Initialize()
        {
            OriginalUiBindings.Restore(this, "Flowchart", view);
            definition = JsonUtility.FromJson<FlowchartDefinition>(File.ReadAllText(
                Path.Combine(ContentFiles.Root,"Flowchart/nodes.json")));
            var progress = OriginalMenuProgress.Load();
            state = new FlowchartState(definition,progress.story,progress.alpha);
            if (nodeRects.Length != state.Nodes.Length) throw new InvalidDataException("Flowchart scene node count mismatch.");
            for (int i = 0; i < nodeButtons.Length; i++) {
                int choice = i;
                nodeButtons[i].onClick.AddListener(() => {
                    if (!Interactive) return;
                    if (current == choice) ActivateCurrent();
                    else MoveTo(choice);
                });
                var trigger = nodeButtons[i].gameObject.AddComponent<EventTrigger>();
                var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                down.callback.AddListener(_ => { if (Interactive && current == choice) pointerNode = choice; });
                var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                up.callback.AddListener(_ => pointerNode = -1);
                trigger.triggers.Add(down); trigger.triggers.Add(up);
            }
            for (int i = 0; i < travelButtons.Length; i++) {
                int chapter = i+1; travelButtons[i].onClick.AddListener(() => Travel(chapter));
            }
            back.onClick.AddListener(GoBack);
            chapterButton.onClick.AddListener(() => { if (Interactive) travelView.SetActive(!travelView.activeSelf); });
            warningContinue.onClick.AddListener(DismissWarning);
            warningBack.onClick.AddListener(DismissWarning);
            for (int i = 0; i < optionButtons.Length; i++) {
                int index = i+1;
                optionButtons[i].onClick.AddListener(() => ChangeOption?.Invoke(index,1));
                decrease[i].onClick.AddListener(() => ChangeOption?.Invoke(index,-1));
                increase[i].onClick.AddListener(() => ChangeOption?.Invoke(index,1));
            }
            for (int i = 0; i < difficultyButtons.Length; i++) {
                int index = i; difficultyButtons[i].onClick.AddListener(() => ChooseDifficulty?.Invoke(index));
            }
            confirm.onClick.AddListener(() => Begin?.Invoke());
            cancel.onClick.AddListener(() => Cancel?.Invoke());
            tile = new Material(tileShader); heat = new Material(heatShader);
            surface = Surface(); filtered = Surface(); background.texture = filtered;
            ConfigureGraph();
        }
        static RenderTexture Surface()
        {
            var image = new RenderTexture(320,180,0,RenderTextureFormat.ARGB32) {
                filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
            };
            image.Create(); return image;
        }
        Texture2D Texture(string name, int frame = 0)
        {
            string key = name+"_"+frame;
            if (!textures.TryGetValue(key,out var image)) {
                image = new Texture2D(2,2) { name=key,filterMode=FilterMode.Point };
                image.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root,"Flowchart",key+".png")));
                textures.Add(key,image);
            }
            return image;
        }
        void ConfigureGraph()
        {
            nodeFrames=Enumerable.Range(0,28).Select(i => Texture("sp_eventnode",i)).ToArray();
            foreach (var node in state.Nodes) {
                nodeRects[node.id].anchoredPosition = new Vector2(node.x-12,-(node.y-11));
                nodeButtons[node.id].gameObject.SetActive(state.Available(node.id));
                nodeSprites[node.id].texture = nodeFrames[node.type*3+1];
            }
            for (int i = 0; i < edgeRects.Length; i++) {
                var from = state.Nodes[edgeFrom[i]]; var to = state.Nodes[edgeTo[i]];
                bool visible = state.Available(to.id) && to.prerequisites.Contains(from.id);
                edgeImages[i].gameObject.SetActive(visible);
                Vector2 delta = new Vector2(to.x-from.x,from.y-to.y);
                edgeRects[i].pivot = new Vector2(0,.5f);
                edgeRects[i].anchoredPosition = new Vector2(from.x-1,-from.y);
                edgeRects[i].sizeDelta = new Vector2(delta.magnitude,2);
                edgeRects[i].localEulerAngles = new Vector3(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                edgeImages[i].color = from.type == 3 || to.type == 3 ? new Color(1,0,0,.5f) : new Color(0,0,0,.5f);
                edgeImages[i].raycastTarget = false;
            }
            float[] thresholds = {0,4,9,16,24,25,1};
            for (int i = 0; i < backdrops.Length; i++)
                backdrops[i].gameObject.SetActive((i == 6 ? state.Alpha : state.Story) >= thresholds[i]);
            background.color = GmlRuntime.PackedColor(4282908637);
        }
        public void Show()
        {
            view.SetActive(true); Interactive = true;
            pointerNode = -1; keyboardPress = false;
            warningView.SetActive(false); options.SetActive(false); travelView.SetActive(false);
            current = state.Restore(PlayerPrefs.GetInt("profile.last_eventline_node",0));
            openedFrame = Time.frameCount; started = Time.realtimeSinceStartupAsDouble;
            camera = cameraFrom = cameraTarget = CameraFor(state.Nodes[current]);
            moved = started-1;
            RefreshInfo();
            var source = FmodAudio.For(music);
            source.clip = FmodAudio.Original(FlowchartState.Music(state.Story));
            source.loop = true; source.volume = 0; source.Play();
        }
        Vector2 CameraFor(FlowchartNode node) => new Vector2(node.x-160+node.cameraX,node.y-80+node.cameraY);
        void Sound(string name) => FmodAudio.For(effects).PlayOriginal(name,OriginalOptions.Get(7)/100);
        void MoveTo(int next)
        {
            if (!Interactive || current == next || !state.Available(next)) return;
            current = next; pointerNode = -1; keyboardPress = false;
            moved = Time.realtimeSinceStartupAsDouble;
            cameraFrom = camera; cameraTarget = CameraFor(state.Nodes[current]);
            PlayerPrefs.SetInt("profile.last_eventline_node",current);
            Sound("sfx_songsel_cursor"); RefreshInfo();
        }
        void Travel(int chapter)
        {
            int next = state.FastTravel(chapter);
            if (next >= 0) MoveTo(next);
            travelView.SetActive(false);
        }
        void RefreshInfo()
        {
            var node = state.Nodes[current];
            hud.texture = Texture("sp_eventline_hud",node.HudFrame);
            info.gameObject.SetActive(node.type != 0);
            int frame = node.type == 2 ? 5 : node.type == 1 || node.type == 4 || node.type == 5 || node.type == 7 ? 3 : 0;
            infoBacking.texture = Texture("sp_nodeinfo",frame);
            infoBacking.uvRect = node.infoAbove ? new Rect(1,1,-1,-1) : new Rect(0,0,1,1);
            foreach (var line in infoLines) {
                line.text=""; line.color=Color.white; line.alignment=TextAnchor.UpperCenter;
                line.rectTransform.sizeDelta=new Vector2(300,10);
            }
            float[] lines = {8,17,29,42,52};
            if (node.infoAbove) {
                (lines[0],lines[1])=(lines[1],lines[0]);
                (lines[3],lines[4])=(lines[4],lines[3]);
                for (int i=0;i<lines.Length;i++) lines[i]=64-lines[i]-7;
            }
            for (int i=0;i<lines.Length;i++) infoLines[i].rectTransform.anchoredPosition = new Vector2(0,-lines[i]);
            if (node.type == 6) {
                infoLines[node.infoAbove ? 1 : 0].text=LanguageService.Translate("Prologue");
                infoLines[node.infoAbove ? 1 : 0].color=new Color(146/255f,146/255f,146/255f);
            }
            else if (node.type == 2) {
                infoLines[0].text=LanguageService.Translate("SONG");
                infoLines[0].rectTransform.anchoredPosition=new Vector2(0,-(lines[0]+lines[1])*.5f);
                infoLines[2].text=SongFor?.Invoke(node.property)?.title ?? "";
                infoLines[2].color=Color.cyan;
            }
            else if (node.type == 1 || node.type == 4 || node.type == 5 || node.type == 7) {
                infoLines[0].text=LanguageService.Translate("STORY");
                var episode=Array.Find(definition.episodes,item => item.property == node.property);
                if (episode != null) {
                    infoLines[1].text=episode.episode; infoLines[1].color=Color.magenta;
                    infoLines[2].text=episode.title;
                    infoLines[3].text=episode.description1.Replace("{player_name}",PlayerPrefs.GetString("profile.name","A"));
                    infoLines[4].text=episode.description2.Replace("{player_name}",PlayerPrefs.GetString("profile.name","A"));
                    for (int i=3;i<5;i++) {
                        infoLines[i].alignment=TextAnchor.UpperLeft;
                        infoLines[i].rectTransform.anchoredPosition=new Vector2(47,-lines[i]);
                        infoLines[i].rectTransform.sizeDelta=new Vector2(253,10);
                    }
                }
            }
            for (int i=0;i<3;i++) infoLines[i].rectTransform.sizeDelta=new Vector2(300,10);
        }
        void ActivateCurrent()
        {
            if (!Interactive || state.Nodes[current].type == 0) return;
            var node = state.Nodes[current];
            if (node.RequiresWarning(state.Story) && !seenWarnings.Contains(node.id)) {
                Interactive=false; warned=Time.realtimeSinceStartupAsDouble; warningClosing=false;
                warningSprite.texture=Texture("sp_nodeflow_warning",node.warning);
                warningView.SetActive(true); warningOpacity.alpha=0; warningOpacity.blocksRaycasts=true;
                return;
            }
            Activate?.Invoke(node);
        }
        void DismissWarning()
        {
            if (!warningView.activeSelf || warningClosing || Time.realtimeSinceStartupAsDouble-warned < .5) return;
            seenWarnings.Add(current); warningClosing=true; warned=Time.realtimeSinceStartupAsDouble;
            Interactive=true; openedFrame=Time.frameCount; warningOpacity.blocksRaycasts=false;
        }
        void GoBack()
        {
            if (!Interactive) return;
            Interactive=false;
            PlayerPrefs.SetInt("profile.last_eventline_node",current); PlayerPrefs.Save();
            Back?.Invoke();
        }
        public void Stop()
        {
            Interactive=false; keyboardPress=false; pointerNode=-1;
            FmodAudio.Stop(music);
        }
        public void OpenConfirmation()
        {
            Interactive=false; pointerNode=-1; keyboardPress=false;
            confirmationAt=Time.realtimeSinceStartupAsDouble; optionsClosing=false;
            optionOpacity.alpha=0; optionOpacity.blocksRaycasts=true; options.SetActive(true);
            string[] labels={"Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost Type","Gauge Type"};
            for (int i=0;i<labels.Length;i++) optionLabels[i].text=LanguageService.Translate(labels[i]);
            for (int i=0;i<3;i++) songLabels[i].text=LanguageService.Translate(new[]{"Song","Artist","Chart Designer"}[i]);
            beginLabel.text=LanguageService.Translate("BEGIN SONG");
            Sound("sfx_songsel_select");
        }
        public void CloseConfirmation(Action closed)
        {
            if (optionsClosing) return;
            optionsClosing=true; confirmationAt=Time.realtimeSinceStartupAsDouble;
            confirmationClosed=closed; optionOpacity.blocksRaycasts=false;
        }
        public void SetConfirmation(Song song,ChartInfo chart,Texture2D art,string[] values,int selectedOption)
        {
            songDetails[0].text=song.title; songDetails[1].text=song.artist; songDetails[2].text=chart.designer;
            if (stripArt != art) {
                stripArt=art;
                if (stripTexture != null) Destroy(stripTexture);
                stripTexture=new Texture2D(205,65,TextureFormat.RGBA32,false) {filterMode=FilterMode.Bilinear};
                var pixels=new Color[205*65];
                for (int y=0;y<65;y++) for (int x=0;x<205;x++) {
                    Color pixel=art == null ? Color.black : art.GetPixelBilinear(x/204f,.34f+y/64f*.32f);
                    float shade=x/204f*.8f;
                    pixels[y*205+x]=new Color(pixel.r*shade,pixel.g*shade,pixel.b*shade,pixel.a);
                }
                stripTexture.SetPixels(pixels); stripTexture.Apply();
            }
            songStrip.texture=stripTexture;
            for (int i=0;i<optionValues.Length;i++) optionValues[i].text=values[i];
            optionIndex=selectedOption;
            optionCursor.rectTransform.anchoredPosition=new Vector2(2,-(selectedOption == 7 ? 133 : 12+22*(selectedOption-1)));
            for (int i=0;i<4;i++) {
                var entry=Array.Find(song.charts,item => RhythmApp.DiffIndex(item.difficulty) == i);
                difficultyButtons[i].gameObject.SetActive(entry != null);
                difficultyLabels[i].gameObject.SetActive(entry != null);
                difficultyScores[i].gameObject.SetActive(entry != null);
                difficultyGrades[i].gameObject.SetActive(entry != null);
                difficultyLevels[i].gameObject.SetActive(entry != null);
                difficultyLevels[i].text=entry == null ? "" : LanguageService.Translate("Level")+" "+entry.level;
                int score=entry == null ? 0 : PlayerPrefs.GetInt("score."+song.id+"."+entry.difficulty,0);
                difficultyScores[i].text=score.ToString("#,0",CultureInfo.InvariantCulture);
                difficultyGrades[i].text=score == 0 ? "" : RhythmApp.Grade(score);
                difficultyGrades[i].rectTransform.anchoredPosition=new Vector2(
                    205-difficultyScores[i].Width(difficultyScores[i].text)-6-28,-(99+18*i));
            }
            bool backstage=IsBackstage?.Invoke(song.id) ?? false;
            difficultyLabels[3].text=backstage ? "BACKSTAGE" : "ENCORE";
            int difficulty=RhythmApp.DiffIndex(chart.difficulty);
            difficultyFrame.texture=ShopAssets.SharedTexture("sp_songselect_newconfirm_difficulties",difficulty == 3 && backstage ? 4 : difficulty);
        }
        void SampleGraph(double now)
        {
            float t=Mathf.Clamp01((float)(now-moved)*6);
            camera=Vector2.Lerp(cameraFrom,cameraTarget,1-Mathf.Pow(1-t,3));
            world.anchoredPosition=new Vector2(-camera.x,camera.y);
            var node=state.Nodes[current];
            bool pressed=Interactive && (keyboardPress || pointerNode == current);
            int nextPressed=pressed ? current : -1;
            if (nextPressed != pressedNode) {
                if (pressedNode >= 0) nodeSprites[pressedNode].texture=nodeFrames[state.Nodes[pressedNode].type*3+1];
                if (nextPressed >= 0) nodeSprites[nextPressed].texture=nodeFrames[state.Nodes[nextPressed].type*3+2];
                pressedNode=nextPressed;
            }
            bool normal=node.type == 0;
            int cursorFrame=(int)((now-started)*3)%2;
            cursor.texture=Texture(normal ? "sp_n_nodecursor" : "sp_s_nodecursor",cursorFrame);
            cursor.rectTransform.sizeDelta=new Vector2(normal ? 24 : 32,normal ? 24 : 32);
            cursor.rectTransform.anchoredPosition=new Vector2(node.x-(normal ? 12 : 16),-(node.y+1-(normal ? 12 : 15)));
            infoOpacity.alpha=Mathf.Sin(t*Mathf.PI/2);
            float infoY=node.y+(node.infoAbove ? -79 : 15)+(node.infoAbove ? -5 : 5)*(1-t)*(1-t);
            info.anchoredPosition=new Vector2(node.x-150,-infoY);
            battery.text=OriginalProfile.Read("profile.battery").ToString("0",CultureInfo.InvariantCulture);
            FmodAudio.For(music).volume=3*OriginalOptions.Get(6)/100*Mathf.Clamp01((float)(now-started));
        }
        void Update()
        {
            if (state == null || !view.activeInHierarchy) return;
            double now=Time.realtimeSinceStartupAsDouble;
            if (warningView.activeSelf) {
                float fade=1-Mathf.Pow(1-Mathf.Clamp01((float)(now-warned)*2),5);
                warningOpacity.alpha=warningClosing ? 1-fade : fade;
                if (warningClosing && now-warned >= .5) {
                    warningView.SetActive(false);
                }
                if (!warningClosing) {
                    if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5)) || MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) ||
                        Input.GetMouseButtonDown(1)) DismissWarning();
                    return;
                }
            }
            if (options.activeSelf) {
                float elapsed=(float)(now-confirmationAt), fade=1-Mathf.Pow(1-Mathf.Clamp01(elapsed),5);
                optionOpacity.alpha=optionsClosing ? 1-fade : fade;
                optionScroll=Mathf.Lerp(optionScroll,Mathf.Clamp(22*(optionIndex-3),0,2),1-Mathf.Pow(.8f,Time.unscaledDeltaTime*60));
                optionContent.anchoredPosition=new Vector2(0,optionScroll);
                if (optionsClosing && elapsed >= 1) {
                    options.SetActive(false); optionsClosing=false; Interactive=true; openedFrame=Time.frameCount;
                    var callback=confirmationClosed; confirmationClosed=null; callback?.Invoke();
                }
            }
            if (!Interactive || Time.frameCount <= openedFrame) return;
            string direction=MobileInput.GetKeyDown(KeyCode.LeftArrow) ? "L" : MobileInput.GetKeyDown(KeyCode.RightArrow) ? "R" :
                MobileInput.GetKeyDown(KeyCode.UpArrow) ? "U" : MobileInput.GetKeyDown(KeyCode.DownArrow) ? "D" : null;
            if (Input.mouseScrollDelta.y != 0) direction=MobileInput.GetKey(KeyCode.LeftShift) || MobileInput.GetKey(KeyCode.RightShift) ?
                (Input.mouseScrollDelta.y > 0 ? "L" : "R") : (Input.mouseScrollDelta.y > 0 ? "U" : "D");
            if (direction != null) {
                MoveTo(state.Navigate(current,direction));
                if (direction == "D" && current == 119 && PlayerPrefs.GetInt("neutronhexima.g4r3",0) == 0) {
                    PlayerPrefs.SetInt("neutronhexima.g4r3",1); PlayerPrefs.Save(); Sound("sfx_solve_puzzle");
                }
            }
            for (int i=1;i<=8;i++) {
                var key=i == 8 ? KeyCode.A : (KeyCode)((int)KeyCode.Alpha1+i-1);
                if (key != RhythmApp.BindingKey(5) && key != RhythmApp.BindingKey(6) && MobileInput.GetKeyDown(key)) Travel(i);
            }
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) keyboardPress=true;
            if (keyboardPress && MobileInput.GetKeyUp(RhythmApp.BindingKey(5))) { keyboardPress=false; ActivateCurrent(); }
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) GoBack();
        }
        void LateUpdate()
        {
            if (state == null || !view.activeInHierarchy) return;
            double now=Time.realtimeSinceStartupAsDouble;
            SampleGraph(now);
            float time=(float)(now-started);
            var image=Texture("bg_eventline");
            image.wrapMode=TextureWrapMode.Repeat;
            tile.SetVector("_Window",new Vector4(320f/image.width,180f/image.height,
                (camera.x+120*time)/image.width,-(camera.y+120*time)/image.height));
            tile.SetFloat("_TileX",1); tile.SetFloat("_TileY",1);
            Graphics.Blit(image,surface,tile);
            var noise=Texture("_filter_heathaze_noise_sprite");
            OriginalFilterMetadata.ConfigureSampler("_filter_heathaze","g_DistortTexture",noise);
            heat.SetFloat("_BlitSource",1); heat.SetFloat("_GmlSrc",1); heat.SetFloat("_GmlDst",0);
            heat.SetTexture("g_DistortTexture",noise);
            heat.SetVector("gm_pSurfaceDimensions",new Vector4(320,180,0,0));
            heat.SetVector("gm_pSurfaceTexelSize",new Vector4(1f/320,1f/180,0,0));
            heat.SetVector("g_DistortTextureTexelSize",new Vector4(1f/noise.width,1f/noise.height,0,0));
            heat.SetVector("gm_pCamOffset",new Vector4(camera.x,camera.y,0,0));
            heat.SetVector("g_Distort1Scale",new Vector4(15,15,0,0));
            heat.SetVector("g_Distort2Scale",new Vector4(15,15,0,0));
            heat.SetFloat("g_Distort1Speed",OriginalFilterMetadata.Value("_filter_heathaze","g_Distort1Speed",.1f,time));
            heat.SetFloat("g_Distort2Speed",OriginalFilterMetadata.Value("_filter_heathaze","g_Distort2Speed",.1f,time));
            heat.SetFloat("g_Distort1Amount",9); heat.SetFloat("g_Distort2Amount",0);
            heat.SetFloat("g_ChromaSpreadAmount",1.25f); heat.SetFloat("g_CamOffsetScale",0); heat.SetFloat("gm_pTime",time);
            Graphics.Blit(surface,filtered,heat);
        }
        void OnDisable() { pointerNode=-1; keyboardPress=false; FmodAudio.Stop(music); }
        void OnDestroy()
        {
            if (surface != null) { surface.Release(); Destroy(surface); }
            if (filtered != null) { filtered.Release(); Destroy(filtered); }
            if (tile != null) Destroy(tile);
            if (heat != null) Destroy(heat);
            if (stripTexture != null) Destroy(stripTexture);
            foreach (var texture in textures.Values) Destroy(texture);
            textures.Clear();
        }
    }
}
