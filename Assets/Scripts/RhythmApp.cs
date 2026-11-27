using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace VividUnity
{
    public sealed class RhythmApp : MonoBehaviour
    {
        sealed class AutoplayProgressInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action<bool> Changed;
            public void OnPointerDown(PointerEventData eventData) => Changed?.Invoke(true);
            public void OnPointerUp(PointerEventData eventData) => Changed?.Invoke(false);
        }

        public SceneBindings ui;
        public bool startAtMainMenu = true;
        public bool startAtCredits;
        public bool startAtWorldcross;
        public bool startAtCourses;
        public bool startAtShop;
        public Action<OriginalMenuEntry> OriginalRoomRequested;
        enum Mode { Menu, Characters, Profile, Rating, Flowchart, Soundscan, OriginalRoom, Credits, Shop, Worldcross, WorldcrossWaiting, Courses, CourseConfirm, CourseFailed, Packs, Select, Confirm, Loading, Play, Paused, Results }
        Mode mode;
        Catalog catalog;
        Song selected;
        ChartInfo difficulty;
        Chart chart;
        PlaySession session;
        KeyCode[] keys = { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K };
        readonly Dictionary<string, Chart> charts = new Dictionary<string, Chart>();
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        Song[] filtered;
        int token, cursor, difficultyIndex, rebind = -1;
        Graphic[] difficultyGraphics;
        readonly BitmapText[] gameplayCredits = new BitmapText[3];
        readonly float[] gameplayCreditX = new float[3];
        RectTransform gameplayCreditsViewport;
        float gameplayCreditOverflow;
        float gameplayCreditsAge;
        bool autoplaySeeking;
        bool autoplayRebuilding, pauseAfterAutoplaySeek;
        double? pendingAutoplaySeek;
        readonly AutoplayWheelSeek wheelSeek = new AutoplayWheelSeek();
        readonly List<GameplayCheckpoint> autoplayCheckpoints = new List<GameplayCheckpoint>();
        bool wheelSeekRunning, smoothAutoplaySeek, autoplayTransitioning;
        GmlRuntime checkpointRuntime;
        bool autoplayPaused;
        double autoplayResumeRate = 1;
        int packIndex;
        int packCursor;
        readonly string[] chapterPackIds = {
            "mainstory", "ch1", "ch2", "ch3", "ch4", "ch5", "ch6", "ch7", "cha",
            "single", "collaboration", "srshowdown", "all", "favourites"
        };
        int confirmCursor;
        int confirmOpenedFrame;
        int confirmNoteSounds;
        int confirmTopDisplay;
        float confirmSpeed;
        int confirmMirror, confirmBoost, confirmGauge;
        readonly string[] gaugeNames = { "BASIC", "CHARGE", "HARMONY", "ULTIMATE" };
        float selectionY;
        double selectionRepeatAt;
        int selectionHeld;
        double pausedTime;
        float judgeUntil;
        bool testing;
        bool resuming;
        bool worldcrossSession, worldcrossReadyConfirmation;
        bool shopSession;
        bool flowchartSession;
        bool soundscanSession;
        bool narrativeSong;
        OriginalSongAttempt narrativeAttempt;
        Dictionary<string, object> narrativePlayOptions;
        Dictionary<string, object> narrativeGlobals;
        string narrativePendingRoom;
        bool worldcrossAutoplay;
        bool worldcrossAborted;
        double worldcrossScoreAt;
        CourseRun courseRun;
        bool courseAutoplay;
        int courseResultPage;
        double courseResultsAt;
        int resultsOpenedFrame;
        readonly Dictionary<CourseResult, ResultReward> resultRewards = new Dictionary<CourseResult, ResultReward>();
        readonly Dictionary<CourseResult, int> resultRecords = new Dictionary<CourseResult, int>();
        public CourseRun Course => courseRun;
        string library;
        Song playing;
        SelectionData selectionData;
        readonly AudioTimeline audioTimeline = new AudioTimeline();
        readonly SongTimeline songTimeline = new SongTimeline();
        FmodAudioSource Music => FmodAudio.For(ui.music);
        FmodAudioSource Preview => FmodAudio.For(ui.preview);
        FmodAudioSource Effects => FmodAudio.For(ui.effects);
        double TimelineDsp => audioTimeline.Read(FmodAudio.DspTime, Time.realtimeSinceStartupAsDouble);
        public PlaySession Session => session;
        public bool IsPlaying => mode == Mode.Play;
        public bool IsSelect => mode == Mode.Select;
        public bool IsResults => mode == Mode.Results;
        public bool IsMainMenu => mode == Mode.Menu;
        public bool IsCredits => mode == Mode.Credits;
        public double SongTime => mode == Mode.Paused ? pausedTime : songTimeline.Read(TimelineDsp);
        public string SelectedId => selected?.id;
        public static KeyCode DefaultBinding(int index) =>
            new[] { KeyCode.S, KeyCode.D, KeyCode.J, KeyCode.K, KeyCode.R, KeyCode.Return, KeyCode.Escape }[index];
        public static KeyCode BindingKey(int index) => (KeyCode)PlayerPrefs.GetInt(
            index < 4 ? "key" + index : "binding." + index, (int)(index < 4 ?
                new[] { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K }[index] : DefaultBinding(index)));
        public static void SaveBinding(int index, KeyCode key)
        {
            PlayerPrefs.SetInt(index < 4 ? "key" + index : "binding." + index, (int)key);
            PlayerPrefs.Save();
        }

        void Awake()
        {
            FrameRatePolicy.Apply(240, false);
            Application.runInBackground = true;
            EnsureOptionalBindings();
            ui.originalResults.Initialize();
            ConfigureScoreText(ui.score, 290, 1);
            ConfigureScoreText(ui.exScore, 295, 19);
            // Song navigation owns wheel scrolling and keeps the selected row in view.
            ui.scroll.scrollSensitivity = 0;
            ui.scroll.inertia = false;
            ui.selectionConfirmation.Initialize(ui);
            ui.selectionConfirmation.Change = ChangeConfirmOption;
            ui.selectionConfirmation.Focus = value => {
                confirmCursor = value;
                RefreshConfirmOptions();
            };
            library = Path.Combine(ContentFiles.Root, "Library");
            catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(library, "catalog.json")));
            selectionData = SelectionData.Load();
            if (ui.worldcross != null)
            {
                ui.worldcross.Initialize();
                ui.worldcross.Back = () => {
                    ui.worldcross.Exit(false);
                    worldcrossSession = false;
                    ui.autoplay.SetIsOnWithoutNotify(worldcrossAutoplay);
                    mode = Mode.Loading;
                    ui.roomTransition.Begin(false, MainMenuScreen);
                };
                ui.worldcross.ChooseSong = () => {
                    ui.worldcross.StopMusic();
                    mode = Mode.Loading;
                    ui.roomTransition.Begin(false, SelectScreen);
                };
                ui.worldcross.ReadyOptions = () => {
                    if (ui.worldcross.State.queue.Count == 0) return;
                    if (!ChooseWorldcrossSong(ui.worldcross.State.queue[0])) { ui.worldcross.Confirming = false; return; }
                    worldcrossReadyConfirmation = true;
                    mode = Mode.Select; Confirm();
                    confirmCursor = 1;
                    View(Mode.Confirm);
                    ui.worldcross.OpenReadyOptions(selected, difficulty, Art(selected.ForChart(difficulty)));
                    RefreshConfirmOptions();
                };
                ui.worldcross.ChangeReadyOption = ChangeConfirmOption;
                ui.worldcross.FocusReadyOption = value => { confirmCursor = value; RefreshConfirmOptions(); };
                ui.worldcross.ConfirmReady = ConfirmBeginPlay;
                ui.worldcross.CancelReady = CancelConfirmation;
                ui.worldcross.ConnectionLost = WorldcrossScreen;
                ui.worldcross.SongTitle = song => {
                    var metadata = selectionData.songs.FirstOrDefault(s => s.originalId == song.id);
                    var entry = metadata == null ? null : catalog.songs.FirstOrDefault(s => s.id == metadata.id);
                    var info = entry?.charts.FirstOrDefault(c => DiffIndex(c.difficulty) == song.difficulty);
                    return entry == null ? "" : (info == null ? entry.title : entry.ForChart(info).title);
                };
                ui.worldcross.Backstage = song => selectionData.songs.Any(s => s.originalId == song.id && s.backstage);
                ui.worldcross.StartSong = song => {
                    if (ChooseWorldcrossSong(song)) BeginPlay();
                    else {
                        ui.worldcross.Exit();
                        WorldcrossScreen();
                    }
                };
                ui.worldcross.ShowResults = () => {
                    if (mode == Mode.WorldcrossWaiting) {
                        mode = Mode.Loading;
                        ui.roomTransition.Begin(true, Results);
                    }
                };
            }
            packIndex = Array.IndexOf(chapterPackIds, "mainstory");
            if (packIndex < 0) packIndex = 0;
            ui.mainMenu.Activated = ActivateMainMenu;
            ui.credits.Finished = () => {
                mode = Mode.Loading;
                ui.roomTransition.Begin(false, MainMenuScreen);
            };
            ui.systemOptions.Changed = ApplyOption;
            ui.systemOptions.Activate = ActivateOption;
            ui.systemOptions.Closed = CloseSettings;
            ui.systemOptions.BindingsChanged = () =>
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i] = BindingKey(i);
                    ui.keyTexts[i].text = keys[i].ToString();
                }
            };
            ui.speed.SetValueWithoutNotify(OriginalOptions.Get(4));
            ui.offset.SetValueWithoutNotify(OriginalOptions.Get(11));
            ui.volume.SetValueWithoutNotify(OriginalOptions.Get(5) / 100);
            ui.mirror.SetIsOnWithoutNotify(OriginalOptions.Get(53) != 0);
            ui.autoplay.SetIsOnWithoutNotify(OriginalOptions.Get(31) != 0);
            for (int i = 0; i < keys.Length; i++)
            {
                int lane = i;
                keys[i] = (KeyCode)PlayerPrefs.GetInt("key" + i, (int)keys[i]);
                ui.keyTexts[i].text = keys[i].ToString();
                ui.keyButtons[i].onClick.AddListener(() => { rebind = lane; ui.keyTexts[lane].text = "..."; });
            }
            for (int i = 0; i < ui.packButtons.Length; i++)
            {
                int index = i;
                ui.packButtons[i].onClick.AddListener(() => SelectPack(index));
            }
            foreach (var row in ui.rows)
            {
                var song = catalog.songs.FirstOrDefault(s => s.id == row.songId);
                row.button.onClick.AddListener(() =>
                {
                    if (mode == Mode.Select) {
                        if (selected == song) Confirm();
                        else Choose(song, true);
                    }
                });
                if (row.favouriteButton != null) row.favouriteButton.onClick.AddListener(() =>
                {
                    string key = "favourite." + row.songId;
                    PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) == 0 ? 1 : 0);
                    RefreshRows();
                });
            }
            for (int i = 0; i < ui.difficultyButtons.Length; i++)
            {
                int d = i;
                ui.difficultyButtons[i].onClick.AddListener(() => SetDifficulty(d));
            }
            ui.search.onValueChanged.AddListener(_ => Filter());
            if (ui.songSearch != null) {
                ui.songSearch.Initialize();
                ui.songSearch.Changed = _ => { Filter(); UpdateCollectionLabel(); };
            }
            ui.play.onClick.AddListener(Confirm);
            ui.confirmPlay.onClick.AddListener(ConfirmBeginPlay);
            ui.confirmBack.onClick.AddListener(CancelConfirmation);
            ui.pauseButton.onClick.AddListener(Pause);
            ui.resume.onClick.AddListener(Resume);
            ui.pauseRetry.gameObject.SetActive(true);
            ui.pauseRetry.onClick.AddListener(RestartFromPause);
            ui.pauseBack.onClick.AddListener(LeavePlay);
            ui.resultRetry.onClick.AddListener(() => { if (!worldcrossSession && courseRun == null) BeginPlay(); });
            ui.resultBack.onClick.AddListener(ReturnToSelection);
            if (ui.collectionButton != null) ui.collectionButton.onClick.AddListener(CyclePack);
            if (ui.languageButton != null) ui.languageButton.onClick.AddListener(CycleLanguage);
            ui.openSettings.onClick.AddListener(() => OpenSettings());
            if (ui.selectionSettings != null) ui.selectionSettings.onClick.AddListener(OpenSettings);
            ui.closeSettings.onClick.AddListener(CloseSettings);
            ui.speed.onValueChanged.AddListener(v =>
            {
                autoplayCheckpoints.Clear();
                OriginalOptions.Set(4, v); ui.speedValue.text = v.ToString("0.0");
            });
            ui.offset.onValueChanged.AddListener(v =>
            {
                autoplayCheckpoints.Clear();
                PlayerPrefs.SetFloat("offset", v); ui.offsetValue.text = v.ToString("0") + "ms";
            });
            ui.volume.onValueChanged.AddListener(v =>
            {
                autoplayCheckpoints.Clear();
                PlayerPrefs.SetFloat("volume", v);
                ApplyAudioLevels();
            });
            if (ui.autoplayProgress != null)
            {
                ui.autoplayProgress.onValueChanged.AddListener(SeekAutoplay);
                var progressInput = ui.autoplayProgress.GetComponent<AutoplayProgressInput>() ??
                    ui.autoplayProgress.gameObject.AddComponent<AutoplayProgressInput>();
                progressInput.Changed = value => {
                    autoplaySeeking = value;
                    if(value) wheelSeek.Reset();
                    if(!value && pendingAutoplaySeek.HasValue && !autoplayRebuilding)
                        StartCoroutine(RebuildAutoplayScene());
                };
            }
            ui.mirror.onValueChanged.AddListener(v => {
                autoplayCheckpoints.Clear();
                PlayerPrefs.SetInt("mirror",v?1:0);
            });
            ui.speedValue.text = ui.speed.value.ToString("0.0");
            ui.offsetValue.text = ui.offset.value.ToString("0") + "ms";
            ApplyAudioLevels();
            ApplyFrameRate();
            filtered = SongsInPack(packIndex);
            selected = catalog.songs.FirstOrDefault(s => s.id == PlayerPrefs.GetString("lastSong", "acolyte")) ?? catalog.songs[0];
            if (!filtered.Contains(selected) && filtered.Length > 0) selected = filtered[0];
            InitializeCourses();
            InitializeShop();
            InitializeFlowchart();
            InitializeSoundscan();
            InitializeNarrative();
            RatingProfile.Refresh(catalog,selectionData);
            if (ui.profile != null) {
                ui.profile.Initialize();
                var definition=JsonUtility.FromJson<ProfileDefinition>(File.ReadAllText(
                    Path.Combine(ContentFiles.Root,"Profile/profile.json")));
                ui.profile.Snapshot=() => ProfileState.Calculate(definition,
                    RatingProfile.Read(catalog,selectionData,key => PlayerPrefs.GetInt(key,0),key => PlayerPrefs.GetFloat(key,0)),
                    OriginalProfile.Read,key => PlayerPrefs.GetString(key,
                        PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key,0).ToString() : ""),true);
                ui.profile.Closing=() => { ui.mainMenu.Show(false); ui.mainMenu.interactive=false; };
                ui.profile.Back=() => { mode=Mode.Menu; ui.mainMenu.interactive=true; };
            }
            if (ui.ratingWindow != null) {
                ui.ratingWindow.Initialize();
                ui.ratingWindow.Refresh = () => RatingProfile.Refresh(catalog,selectionData);
                ui.ratingWindow.Steam = () => ui.worldcross?.Steam;
                ui.ratingWindow.Export = (background,includeTitle,includeConstants) => {
                    using (var image = new RatingImage(ui.ratingWindow.ratingFonts)) {
                        string path=image.Save(RatingProfile.Refresh(catalog,selectionData),catalog,background,includeTitle,includeConstants);
                        ui.worldcross?.Steam?.AddRatingScreenshot(path);
                        Debug.Log("Rating image saved: "+path);
                    }
                };
                ui.ratingWindow.Closing = () => ui.mainMenu.CloseRatingSubview();
                ui.ratingWindow.Back = () => { mode = Mode.Menu; ui.mainMenu.interactive = true; };
            }
            if (ui.characters != null) {
                ui.characters.Initialize();
                ui.characters.PortraitChanged = ui.mainMenu.RefreshPortrait;
                ui.characters.Closing = () => {
                    ui.mainMenu.Show(false); ui.mainMenu.interactive = false;
                };
                ui.characters.Back = () => {
                    mode = Mode.Menu; ui.mainMenu.interactive = true;
                };
            }
            difficultyIndex = PlayerPrefs.GetInt("lastDifficulty", 0);
            UpdateCollectionLabel();
            testing = Environment.GetCommandLineArgs().Contains("-verifyRuntime");
            if (startAtShop && !testing) {
                Choose(selected, false); ShopScreen();
            }
            else if (startAtCourses && !testing) {
                Choose(selected, false); CourseScreen();
            }
            else if (startAtWorldcross && !testing) {
                worldcrossAutoplay = ui.autoplay.isOn;
                worldcrossSession = true;
                ui.autoplay.SetIsOnWithoutNotify(false);
                Choose(selected, false); WorldcrossScreen();
            }
            else if (startAtCredits && !testing) CreditsScreen();
            else if (startAtMainMenu && !testing)
            {
                Choose(selected, false);
                MainMenuScreen();
            }
            else SelectScreen();
            if (testing) gameObject.AddComponent<RuntimeVerification>();
        }

        void EnsureOptionalBindings()
        {
            if (ui == null) ui = GetComponent<SceneBindings>();
            if (ui == null) throw new InvalidOperationException("RhythmApp requires a SceneBindings component.");
            if (ui.narrative == null) ui.narrative = ui.GetComponentInChildren<OriginalNarrative>(true);
            if (ui.narrative != null && ui.narrative.director == null) ui.narrative.director = ui.director;
            if (ui.originalResults == null) ui.originalResults = ui.GetComponent<OriginalResults>();
            if (ui.originalResults == null)
                throw new InvalidOperationException("The authored results controller is missing from this scene.");
            if (ui.autoplayProgress == null)
                ui.autoplayProgress = CreateAutoplayProgress();
            if (ui.autoplayProgress != null && ui.director?.controllerHud != null &&
                ui.autoplayProgress.transform.parent != ui.director.controllerHud.transform)
            {
                ui.autoplayProgress.transform.SetParent(ui.director.controllerHud.transform, false);
                ui.autoplayProgress.transform.SetAsLastSibling();
            }
            if (ui.director?.controllerHud != null) {
                ui.director.autoplayProgress=ui.autoplayProgress;
                ui.director.AutoplayFrameReady=CacheAutoplayFrame;
                foreach(var graphic in ui.director.controllerHud.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = ui.autoplayProgress != null &&
                        graphic.transform.IsChildOf(ui.autoplayProgress.transform);
                ui.director.controllerHud.blocksRaycasts = true;
                ConfigureAutoplayControls();
            }
            if (ui.difficultyButtons == null || ui.difficultyButtons.Length != 4 ||
                ui.difficultyTexts == null || ui.difficultyTexts.Length != 4)
                throw new InvalidOperationException("Song selection requires four difficulty buttons and labels.");
            difficultyGraphics = new Graphic[4];
            for (int i = 0; i < difficultyGraphics.Length; i++) {
                var button = ui.difficultyButtons[i];
                if (button == null || ui.difficultyTexts[i] == null)
                    throw new InvalidOperationException("Song selection difficulty binding is missing at index " + i + ".");
                var background = button.targetGraphic;
                if (background == null) {
                    background = button.GetComponent<Image>();
                    if (background == null) background = button.GetComponent<RawImage>();
                    button.targetGraphic = background;
                }
                if (background == null)
                    throw new InvalidOperationException("Song selection difficulty button has no background graphic: " + button.name);
                difficultyGraphics[i] = background;
            }
            if (ui.collectionButton == null && ui.collectionLabel != null)
                ui.collectionButton = MakeHitArea(ui.collectionLabel, "CollectionButton");
            if (ui.languageButton == null && ui.languageLabel != null)
                ui.languageButton = MakeHitArea(ui.languageLabel, "LanguageButton");
            if (ui.packSelect == null || ui.selectionConfirmation == null)
                throw new InvalidOperationException("Scene bindings are outdated. Rebuild the original scenes.");
        }

        void ConfigureAutoplayControls()
        {
            var hud=(RectTransform)ui.director.controllerHud.transform;
            var root=hud.parent.Find("Autoplay Controls") as RectTransform;
            if(root==null) {
                root=(RectTransform)new GameObject("Autoplay Controls",typeof(RectTransform),
                    typeof(Canvas),typeof(GraphicRaycaster)).transform;
                root.gameObject.layer=hud.gameObject.layer;
                root.SetParent(hud.parent,false);
                root.anchorMin=hud.anchorMin;root.anchorMax=hud.anchorMax;
                root.pivot=hud.pivot;root.sizeDelta=hud.sizeDelta;
                root.localScale=hud.localScale;root.localRotation=hud.localRotation;
                root.anchoredPosition3D=hud.anchoredPosition3D;
            }
            var canvas=root.GetComponent<Canvas>();
            var hudCanvas=hud.GetComponent<Canvas>();
            canvas.overrideSorting=true;
            if(hudCanvas!=null) {
                canvas.sortingLayerID=hudCanvas.sortingLayerID;
                canvas.sortingOrder=hudCanvas.sortingOrder+1;
            }
            ui.autoplayProgress.transform.SetParent(root,false);
            var progress=(RectTransform)ui.autoplayProgress.transform;
            progress.anchorMin=Vector2.zero;progress.anchorMax=new Vector2(1,0);
            progress.pivot=new Vector2(.5f,.5f);
            progress.sizeDelta=new Vector2(-8,2);
            progress.anchoredPosition=new Vector2(0,2);
            if(ui.autoplayProgress.handleRect!=null)
                ui.autoplayProgress.handleRect.sizeDelta=new Vector2(3,4);
        }

        Slider CreateAutoplayProgress()
        {
            if (ui.time == null || ui.time.transform.parent == null) return null;
            var root = new GameObject("AutoplayProgress", typeof(RectTransform), typeof(Slider), typeof(Image));
            root.transform.SetParent(ui.time.transform.parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, 2);
            rect.sizeDelta = new Vector2(-8, 2);
            var background = root.GetComponent<Image>();
            background.color = new Color(.08f, .08f, .08f, .85f);
            background.raycastTarget = true;
            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            var fillRect = (RectTransform)fillArea.transform;
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero; fillRect.offsetMax = Vector2.zero;
            var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObject.transform.SetParent(fillArea.transform, false);
            var fill = fillObject.GetComponent<Image>();
            fill.color = new Color(.2f, .85f, 1f, .95f);
            fill.raycastTarget = false;
            var fillTransform = (RectTransform)fillObject.transform;
            fillTransform.anchorMin = Vector2.zero; fillTransform.anchorMax = Vector2.one;
            fillTransform.offsetMin = Vector2.zero; fillTransform.offsetMax = Vector2.zero;
            var handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(root.transform, false);
            var handle = handleObject.GetComponent<Image>();
            handle.color = Color.white; handle.raycastTarget = true;
            var handleRect = (RectTransform)handleObject.transform;
            handleRect.sizeDelta = new Vector2(3, 4);
            var slider = root.GetComponent<Slider>();
            slider.minValue = 0; slider.maxValue = 1; slider.value = 0;
            slider.fillRect = fillTransform; slider.handleRect = handleRect;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            root.SetActive(false);
            return slider;
        }

        static UnityEngine.UI.Button MakeHitArea(BitmapText label, string name)
        {
            var root = label.transform.parent as RectTransform ?? label.rectTransform;
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.Button));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = label.rectTransform.anchoredPosition;
            rect.sizeDelta = label.rectTransform.sizeDelta;
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(1, 1, 1, 0);
            image.raycastTarget = true;
            go.transform.SetAsLastSibling();
            return go.GetComponent<UnityEngine.UI.Button>();
        }
        static void ConfigureScoreText(BitmapText label, float x, float y)
        {
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x - 32, -y);
            rect.sizeDelta = new Vector2(64, 17);
            label.alignment = TextAnchor.UpperCenter;
            label.scale = 1;
            label.fit = false;
            label.pixelSnap = true;
            label.font.atlas.filterMode = FilterMode.Point;
        }
        void ConfigureGameplayCredits(Song song)
        {
            ui.songLabel.text = song.title;
            ui.songArtistLabel.text = song.artist;
            ui.songSlashLabel.text = ui.songLabel.text.Length > 0 && ui.songArtistLabel.text.Length > 0 ? "/" : "";
            gameplayCreditsAge = 0;
            if (gameplayCreditsViewport == null)
            {
                var viewport = new GameObject("SongCreditsViewport", typeof(RectTransform), typeof(RectMask2D));
                viewport.layer = ui.songLabel.gameObject.layer;
                gameplayCreditsViewport = (RectTransform)viewport.transform;
                gameplayCreditsViewport.SetParent(ui.songLabel.transform.parent, false);
                gameplayCreditsViewport.SetSiblingIndex(ui.songLabel.transform.GetSiblingIndex());
                gameplayCreditsViewport.anchorMin = gameplayCreditsViewport.anchorMax =
                    gameplayCreditsViewport.pivot = new Vector2(0, 1);
                // Leave three units before the track's original left edge at x=113.
                gameplayCreditsViewport.anchoredPosition = new Vector2(3, -168);
                gameplayCreditsViewport.sizeDelta = new Vector2(107, 11);
            }
            float x = 0;
            for (int i = 0; i < gameplayCredits.Length; i++)
            {
                var label = i == 0 ? ui.songLabel : i == 1 ? ui.songSlashLabel : ui.songArtistLabel;
                label.transform.SetParent(gameplayCreditsViewport, false);
                gameplayCredits[i] = label;
                gameplayCreditX[i] = x;
                float width = label.Width(label.text);
                label.fit = false;
                label.fitHeight = false;
                label.pixelSnap = true;
                if (label.mainTexture != null) label.mainTexture.filterMode = FilterMode.Point;
                label.clipToParentRect = true;
                label.maskable = false;
                label.scale = 1;
                label.alignment = TextAnchor.UpperLeft;
                label.raycastTarget = false;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(x, 0);
                rect.sizeDelta = new Vector2(width, 17);
                rect.localScale = Vector3.one;
                label.SetVerticesDirty();
                x += width + (i < 2 && ui.songSlashLabel.text.Length > 0 ? 1 : 0);
            }
            gameplayCreditOverflow = Mathf.Max(0, x - 107);
        }

        void UpdateGameplayCredits()
        {
            if (mode != Mode.Play) return;
            gameplayCreditsAge += Time.unscaledDeltaTime;
            float overflow = gameplayCreditOverflow;
            if (overflow <= 0) return;
            float travel = overflow / 12;
            float phase = gameplayCreditsAge % (travel * 2 + 3.5f);
            float offset;
            if (phase < 2) offset = 0;
            else if (phase < 2 + travel) offset = (phase - 2) * 12;
            else if (phase < 3.5f + travel) offset = overflow;
            else offset = overflow - (phase - 3.5f - travel) * 12;
            offset = Mathf.Round(offset);
            for (int i = 0; i < gameplayCredits.Length; i++)
            {
                var label = gameplayCredits[i];
                if (label != null)
                    label.rectTransform.anchoredPosition = new Vector2(gameplayCreditX[i] - offset, 0);
            }
        }

        void View(Mode value)
        {
            mode = value;
            ui.mainMenu.gameObject.SetActive(value == Mode.Menu || value == Mode.Characters || value == Mode.Profile || value == Mode.Rating);
            if (ui.profile != null && value != Mode.Profile) ui.profile.view.SetActive(false);
            if (ui.characters != null && value != Mode.Characters) ui.characters.view.SetActive(false);
            if (ui.ratingWindow != null && value != Mode.Rating) ui.ratingWindow.view.SetActive(false);
            if (ui.flowchart != null) {
                ui.flowchart.view.SetActive(value == Mode.Flowchart || value == Mode.Confirm && flowchartSession);
                if (value != Mode.Confirm) ui.flowchart.options.SetActive(false);
            }
            if (ui.soundscan != null) ui.soundscan.view.SetActive(value == Mode.Soundscan);
            ui.credits.gameObject.SetActive(value == Mode.Credits);
            if (ui.shop != null) {
                ui.shop.view.SetActive(value == Mode.Shop || value == Mode.Confirm && shopSession);
                if (value != Mode.Confirm) ui.shop.options.SetActive(false);
            }
            if (ui.courses != null) {
                ui.courses.view.SetActive(value == Mode.Courses || value == Mode.CourseConfirm);
                ui.courses.hud.SetActive(courseRun != null && (value == Mode.Play || value == Mode.Paused || value == Mode.CourseFailed));
                ui.courses.resultControls.SetActive(courseRun != null && value == Mode.Results);
                if (value != Mode.CourseFailed) ui.courses.failed.SetActive(false);
            }
            if (ui.worldcross != null) ui.worldcross.view.SetActive(value == Mode.Worldcross || value == Mode.WorldcrossWaiting ||
                value == Mode.Confirm && worldcrossReadyConfirmation);
            if (ui.worldcross != null) ui.worldcross.scoreHud.SetActive(worldcrossSession && (value == Mode.Play || value == Mode.Paused));
            ui.packSelect.SetActive(value == Mode.Packs);
            ui.songSelect.SetActive(value == Mode.Select || value == Mode.Confirm && !worldcrossReadyConfirmation && !shopSession && !flowchartSession);
            ui.confirmation.SetActive(value == Mode.Confirm && !worldcrossReadyConfirmation && !shopSession && !flowchartSession);
            ui.gameplay.SetActive(value == Mode.Play || value == Mode.Paused || value == Mode.CourseFailed || value == Mode.OriginalRoom);
            ui.gameplaySource.SetActive(value == Mode.Play || value == Mode.Paused || value == Mode.CourseFailed || value == Mode.OriginalRoom);
            if (value == Mode.Play || value == Mode.Paused || value == Mode.CourseFailed)
                RestoreGameplayHudObjects();
            if (value != Mode.Play) {
                autoplaySeeking = false;
                autoplayPaused = false;
            }
            ui.director.frozen = value == Mode.Paused || value == Mode.CourseFailed;
            ui.pause.SetActive(value == Mode.Paused);
            if (value == Mode.Paused)
                BringPauseToFront();
            if (value != Mode.Results && ui.results.activeSelf && ui.originalResults != null) ui.originalResults.Stop();
            ui.results.SetActive(value == Mode.Results);
            ui.loading.SetActive(value == Mode.Loading);
            ui.settings.SetActive(false);
            Cursor.visible = value != Mode.Play || ui.autoplay != null && ui.autoplay.isOn ||
                OriginalOptions.Get(56) == 0;
            ui.chapterShortcut.SetActive(value == Mode.Select);
            if (ui.selectionSettingsLabel != null)
                ui.selectionSettingsLabel.text = "P  " + LanguageService.Translate("System Options");
            UpdateCollectionLabel();
        }
        void RestoreGameplayHudObjects()
        {
            if (ui.director?.controllerHud != null)
                ui.director.controllerHud.gameObject.SetActive(true);
            ActivateGameplayHud(ui.score);
            ActivateGameplayHud(ui.exScore);
            ActivateGameplayHud(ui.songLabel);
            ActivateGameplayHud(ui.songArtistLabel);
            ActivateGameplayHud(ui.songSlashLabel);
            ActivateGameplayHud(ui.time);
            ActivateGameplayHud(ui.gameDifficulty);
            ActivateGameplayHud(ui.gameLevel);
            // Combo is rendered by the chart's native o_combodisplay.
            ActivateGameplayHud(ui.combo);
            if (ui.combo != null) ui.combo.gameObject.SetActive(false);
        }
        static void ActivateGameplayHud(Component component)
        {
            if (component != null) component.gameObject.SetActive(true);
        }
        void BringPauseToFront()
        {
            if (ui.pause == null) return;
            ui.pause.transform.SetAsLastSibling();
            var canvas = ui.pause.GetComponent<Canvas>();
            if (canvas == null) canvas = ui.pause.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 2000;
            if (ui.pause.GetComponent<GraphicRaycaster>() == null)
                ui.pause.AddComponent<GraphicRaycaster>();
            foreach (var button in new[] { ui.resume, ui.pauseRetry, ui.pauseBack }) {
                var graphic = button.GetComponent<Graphic>();
                button.targetGraphic = graphic;
                graphic.raycastTarget = true;
                graphic.canvasRenderer.cullTransparentMesh = false;
            }
        }
        public void SelectScreen()
        {
            if (flowchartSession) { FlowchartScreen(); return; }
            if (worldcrossReadyConfirmation) { worldcrossReadyConfirmation = false; WorldcrossScreen(); return; }
            ui.selectionConfirmation.Restore();
            token++;
            ui.songTransition.Cancel();
            Music.Stop();
            View(Mode.Select);
            if (!filtered.Contains(selected) && filtered.Length > 0) selected = filtered[0];
            Choose(selected, !testing);
        }
        void PackScreen()
        {
            if (ui.songSearch != null) ui.songSearch.SetOpen(false);
            packCursor = packIndex;
            token++;
            ui.songTransition.Cancel();
            Preview.Stop();
            View(Mode.Packs);
            RefreshPacks();
        }
        public void MainMenuScreen()
        {
            if (ui.narrative != null) ui.narrative.Stop();
            narrativeSong = false;
            if (soundscanSession) ui.soundscan.Stop();
            soundscanSession = false;
            if (flowchartSession) ui.flowchart.Stop();
            flowchartSession = false;
            token++;
            shopSession = false;
            Preview.Stop(); Music.Stop();
            View(Mode.Menu);
            ApplyAudioLevels();
            ui.mainMenu.Show();
        }
        void ActivateMainMenu(OriginalMenuEntry entry)
        {
            if (mode != Mode.Menu || ui.menuTransition.IsRunning || ui.roomTransition.IsRunning) return;
            if (entry.action == "betweenspace") {
                InitializeNarrative();
                string room = PlayerPrefs.GetString("betweenspace.last_room", "rpg_hub_1");
                if (!room.StartsWith("rpg_", StringComparison.Ordinal) || !ui.narrative.Supports(room))
                    room = "rpg_hub_1";
                ui.narrative.Session.ResetExplorationEntry();
                entry = new OriginalMenuEntry {
                    destination=room, action="betweenspace", graphic=6, menuTransition=true
                };
            }
            if (entry.action == "profile") {
                if (ui.profile == null) { ui.error.text="Profile scene bindings are missing."; return; }
                View(Mode.Profile); ui.mainMenu.OpenProfileSubview(); ui.profile.Show();
                return;
            }
            if (entry.action == "rating") {
                if (ui.ratingWindow == null) { ui.error.text = "Rating scene bindings are missing."; return; }
                View(Mode.Rating);
                ui.mainMenu.OpenRatingSubview();
                ui.ratingWindow.Show();
                return;
            }
            if (entry.action == "characters") {
                if (ui.characters == null) { ui.error.text = "Character scene bindings are missing."; return; }
                View(Mode.Characters);
                ui.mainMenu.OpenSubview();
                ui.characters.Show();
                return;
            }
            Action enter;
            switch (entry.destination)
            {
                case "scene_songselect_old":
                case "scene_songselect_1": enter = SelectScreen; break;
                case "scene_credits": enter = CreditsScreen; break;
                case "scene_eventline":
                    if (ui.flowchart == null) { ui.error.text = "Flowchart scene bindings are missing."; return; }
                    enter = FlowchartScreen;
                    break;
                case "scene_newstore":
                    if (ui.shop == null) { ui.error.text = "Shop scene bindings are missing."; return; }
                    enter = ShopScreen;
                    break;
                case "scene_courseselect":
                    if (ui.courses == null) { ui.error.text = "Course scene bindings are missing."; return; }
                    enter = CourseScreen;
                    break;
                case "scene_multiplayer_lobby":
                    if (ui.worldcross == null) { ui.error.text = "Worldcross scene bindings are missing."; return; }
                    enter = () => {
                        worldcrossAutoplay = ui.autoplay.isOn;
                        worldcrossSession = true;
                        ui.autoplay.SetIsOnWithoutNotify(false);
                        WorldcrossScreen();
                    };
                    break;
                case "scene_options":
                    enter = OpenSettings;
                    break;
                case "scene_soundscan":
                case "scene_neutronhexima":
                case "scene_tamasatchi":
                    InitializeNarrative();
                    if (ui.narrative == null) { ui.error.text = "Narrative scene bindings are missing."; return; }
                    enter = () => OriginalRoomScreen(entry);
                    break;
                default:
                    InitializeNarrative();
                    if (ui.narrative != null && ui.narrative.Supports(entry.destination)) {
                        var destinationEntry = entry;
                        enter = () => OriginalRoomScreen(destinationEntry);
                        break;
                    }
                    OriginalRoomRequested?.Invoke(entry);
                    Debug.LogWarning("Original room/action requires migration: " + entry.destination + " " + entry.action);
                    return;
            }
            ui.mainMenu.interactive = false;
            FmodAudio.For(ui.mainMenu.music).Stop();
            if (entry.menuTransition)
            {
                FmodAudio.For(ui.menuTransition.sound).volume = OriginalOptions.Get(7) / 100;
                ui.menuTransition.Begin(entry.graphic, enter);
            }
            else ui.roomTransition.Begin(false, enter);
        }
        void InitializeShop()
        {
            if (ui.shop == null) return;
            ui.shop.Initialize();
            ui.shop.SongFor = id => catalog.songs.First(song => song.id == id);
            ui.shop.JacketFor = id => Art(catalog.songs.First(song => song.id == id));
            ui.shop.IsBackstage = id => selectionData.songs.First(song => song.id == id).backstage;
            ui.shop.Back = () => {
                if (mode != Mode.Shop) return;
                shopSession = false; mode = Mode.Loading;
                ui.roomTransition.Begin(false, MainMenuScreen);
            };
            ui.shop.PlaySong = id => {
                if (mode != Mode.Shop) return;
                var song = catalog.songs.First(item => item.id == id);
                if (!filtered.Contains(song)) {
                    packIndex = Array.FindIndex(ChapterPacks(), pack => pack.id == "all");
                    filtered = SongsInPack(packIndex);
                }
                Choose(song, false);
                if (chart == null || chart.total == 0) { ui.shop.Interactive = true; return; }
                ReadConfirmOptions(); confirmCursor = 1; confirmOpenedFrame = Time.frameCount;
                View(Mode.Confirm); ui.shop.OpenConfirmation(); RefreshConfirmOptions();
            };
            ui.shop.ChangeOption = ChangeConfirmOption;
            ui.shop.ChooseDifficulty = value => {
                if (mode != Mode.Confirm || !shopSession) return;
                SetDifficulty(value); RefreshConfirmOptions();
            };
            ui.shop.Begin = ConfirmBeginPlay;
            ui.shop.Cancel = CancelConfirmation;
        }
        void InitializeSoundscan()
        {
            if (ui.soundscan == null) return;
            ui.soundscan.Initialize();
            ui.soundscan.SongFor = id => {
                string songId = selectionData.songs.First(item => item.originalId == id).id;
                return catalog.songs.First(item => item.id == songId);
            };
            ui.soundscan.JacketFor = Art;
            ui.soundscan.ChartPool = () => catalog.songs.Where(song => song.id != "plaudite" && song.id != "n7")
                .SelectMany(song => song.charts.Select(info => new SoundscanChart {
                    song=selectionData.songs.First(item => item.id == song.id).originalId,
                    difficulty=DiffIndex(info.difficulty),
                    constant=(int)Math.Round(info.constant*10,MidpointRounding.AwayFromZero)
                }));
            ui.soundscan.Back = () => {
                soundscanSession=false; mode=Mode.Loading;
                ui.roomTransition.Begin(false,MainMenuScreen);
            };
            ui.soundscan.Special = id => {
                ui.error.text = "Soundscan " + (id == 101 ? "Void" : "Arcade") + " migration is not complete.";
            };
            ui.soundscan.Play = (choice,challenge,multiplier,gate) => {
                // Gameplay challenge integration is completed before allowing a route to start.
                ui.soundscan.Interactive = true;
                ui.error.text = "Soundscan gameplay challenge migration is not complete.";
            };
        }
        void SoundscanScreen()
        {
            token++; Music.Stop(); Preview.Stop(); ui.songTransition.Cancel();
            soundscanSession=true; shopSession=false; flowchartSession=false;
            View(Mode.Soundscan); ui.soundscan.Show();
        }
        void InitializeNarrative()
        {
            if (ui.narrative == null) ui.narrative = ui.GetComponentInChildren<OriginalNarrative>(true);
            if (ui.narrative == null) return;
            if (ui.narrative.director == null) ui.narrative.director = ui.director;
            ui.narrative.Initialize();
            ui.narrative.SteamUserId = () => ui.worldcross?.State?.localId ?? 0UL;
            ui.narrative.Jacket = id => {
                var metadata = selectionData.songs.FirstOrDefault(song => song.originalId == id);
                var song = catalog.songs.FirstOrDefault(item => item.id == metadata?.id);
                return song == null ? null : Art(song);
            };
            ui.narrative.ChartJacket = (id, index) => {
                var metadata = selectionData.songs.FirstOrDefault(song => song.originalId == id);
                var song = catalog.songs.FirstOrDefault(item => item.id == metadata?.id);
                return song == null ? null : Art(song.ForChart(ChartFor(song, index)));
            };
            ui.narrative.RoomRequested = room => {
                ui.narrative.Stop();
                if (ui.narrative.Supports(room)) {
                    OriginalRoomScreen(new OriginalMenuEntry { destination=room });
                }
                else if (room == "scene_eventline") FlowchartScreen();
                else if (room == "scene_mainmenu" || room == "scene_mainmenu_finale") MainMenuScreen();
                else if (room == "scene_credits" || room == "scene_credits_neutron") CreditsScreen();
                else { ui.error.text = "Room is unavailable: "+room; FlowchartScreen(); }
            };
            ui.narrative.Failure = message => {
                FlowchartScreen(); ui.error.text = message;
            };
            ui.narrative.SongRequested = StartNarrativeSong;
        }
        void OriginalRoomScreen(OriginalMenuEntry entry)
        {
            InitializeNarrative();
            if (ui.narrative == null || !ui.narrative.Supports(entry.destination)) {
                ui.error.text = "Room scene bindings are missing: "+entry.destination; return;
            }
            token++; Music.Stop(); Preview.Stop(); ui.songTransition.Cancel();
            if (ui.flowchart != null) ui.flowchart.Stop();
            if (ui.soundscan != null) ui.soundscan.Stop();
            narrativeSong = false; narrativePendingRoom = null;
            shopSession = soundscanSession = false;
            View(Mode.OriginalRoom);
            ui.field.session = null;
            ui.narrative.Show(entry.destination, entry.episode, entry.title, entry.action=="betweenspace");
        }
        void StartNarrativeSong(int id, int requestedDifficulty, object options)
        {
            narrativePlayOptions = options as Dictionary<string, object> ?? new Dictionary<string, object>();
            var original = ui.narrative.Session.Runtime;
            original.global["op_autoplay"] = false;
            var liveSongs=GmlRuntime.Member(original.global,"song_list") as List<object>;
            object liveSong=GmlRuntime.Member(options,"__original_song") ??
                (liveSongs!=null && id>=0 && id<liveSongs.Count?liveSongs[id]:null);
            bool shatter=GmlRuntime.Truth(GmlRuntime.Member(options,"boundary_shatter"));
            var metadata = selectionData.songs.FirstOrDefault(song => song.originalId == id);
            string chartId=GmlRuntime.String(GmlRuntime.Member(liveSong,"chart_id"));
            var song = catalog.songs.FirstOrDefault(item => item.id == (shatter?chartId:metadata?.id));
            song=OriginalChartVariants.NarrativeSong(song,liveSong,shatter);
            var info = song.charts.FirstOrDefault(item => DiffIndex(item.difficulty) == requestedDifficulty);
            var content=JsonUtility.FromJson<OriginalContent>(File.ReadAllText(
                Path.Combine(library,"original-content.json")));
            var originalChart=OriginalChartVariants.Resolve(song,info,liveSong,requestedDifficulty,options,content);
            narrativeGlobals = original.global.Where(pair => pair.Value is string || pair.Value is double ||
                pair.Value is bool).ToDictionary(pair => pair.Key, pair => pair.Value);
            narrativeGlobals["load_scene"] = original.ScriptName(GmlRuntime.Member(original.global,"load_scene"));
            narrativeGlobals["hexima_gauge_specs"] = GmlRuntime.Member(original.global,"hexima_gauge_specs");
            narrativeGlobals["song_list"] = GmlRuntime.Member(original.global,"song_list");
            narrativeGlobals["shatter_list"] = GmlRuntime.Member(original.global,"shatter_list");
            OriginalSongLaunch.ApplyMetadata(narrativeGlobals,song,originalChart,id,requestedDifficulty);
            OriginalSongLaunch.Apply(narrativeGlobals, narrativePlayOptions);
            ui.narrative.Stop();
            shopSession = flowchartSession = soundscanSession = false;
            packIndex = Array.FindIndex(ChapterPacks(), pack => pack.id == "all");
            filtered = SongsInPack(packIndex);
            selected=song;
            difficultyIndex=Mathf.Clamp(requestedDifficulty,0,3);
            difficulty=originalChart;
            chart=Chart.Load(Path.Combine(library,difficulty.file),
                double.TryParse(song.ForChart(originalChart).bpm,NumberStyles.Float,CultureInfo.InvariantCulture,out var initialBpm)?initialBpm*2:240);
            ReadConfirmOptions();
            ui.speed.value = (float)GmlRuntime.Number(GmlRuntime.Member(original.global,"op_note_speed"));
            ui.mirror.SetIsOnWithoutNotify(GmlRuntime.Truth(GmlRuntime.Member(original.global,"op_mirror")));
            ui.autoplay.SetIsOnWithoutNotify(false);
            narrativeSong = true;
            BeginPlay();
        }
        void ShopScreen()
        {
            token++; Music.Stop(); Preview.Stop(); ui.songTransition.Cancel();
            ui.selectionConfirmation.Restore();
            shopSession = true;
            View(Mode.Shop);
            ui.shop.Show();
        }
        void InitializeFlowchart()
        {
            if (ui.flowchart == null) return;
            ui.flowchart.Initialize();
            ui.flowchart.SongFor = id => catalog.songs.FirstOrDefault(song => song.id == id);
            ui.flowchart.IsBackstage = id => selectionData.songs.FirstOrDefault(song => song.id == id)?.backstage ?? false;
            ui.flowchart.Back = () => {
                if (mode != Mode.Flowchart) return;
                ui.flowchart.Stop(); mode = Mode.Loading;
                ui.roomTransition.Begin(true, MainMenuScreen);
            };
            ui.flowchart.Activate = node => {
                if (mode != Mode.Flowchart) return;
                if (node.type == 2) {
                    var song = ui.flowchart.SongFor(node.property);
                    if (song == null) {
                        ui.error.text = "Flowchart song is unavailable: " + node.property;
                        Debug.LogWarning(ui.error.text); return;
                    }
                    if (!filtered.Contains(song)) {
                        packIndex = Array.FindIndex(ChapterPacks(), pack => pack.id == "all");
                        if (packIndex < 0) packIndex = 0;
                        filtered = SongsInPack(packIndex);
                    }
                    Choose(song, false);
                    if (chart == null || chart.total == 0) return;
                    ReadConfirmOptions(); confirmCursor = 1; confirmOpenedFrame = Time.frameCount;
                    View(Mode.Confirm); ui.flowchart.OpenConfirmation(); RefreshConfirmOptions();
                    return;
                }
                float progress = OriginalMenuProgress.Load().story;
                var entry = node.RoomEntry(progress);
                string room = entry.destination;
                InitializeNarrative();
                if (room == "scene_story" || room == "scene_opening_story") {
                    if (ui.narrative == null || !ui.narrative.Supports(room)) {
                        ui.error.text = ui.narrative == null ? "Narrative scene bindings are missing." :
                            "Original narrative room data is missing: " + room;
                        Debug.LogError(ui.error.text);
                        return;
                    }
                    ui.flowchart.Stop(); mode = Mode.Loading;
                    ui.roomTransition.Begin(true, () => OriginalRoomScreen(entry),
                        node.type == 3 || node.type == 6 ? new Color(24/255f,24/255f,24/255f) : Color.white);
                    return;
                }
                if (ui.narrative != null && ui.narrative.Supports(room)) {
                    ui.flowchart.Stop(); mode = Mode.Loading;
                    ui.roomTransition.Begin(true, () => OriginalRoomScreen(entry),
                        node.type == 3 || node.type == 6 ? new Color(24/255f,24/255f,24/255f) : Color.white);
                    return;
                }
                if (OriginalRoomRequested == null) {
                    ui.error.text = "Original flowchart destination requires migration: " + room + " " + entry.episode;
                    Debug.LogWarning(ui.error.text); return;
                }
                ui.flowchart.Stop(); mode = Mode.Loading;
                ui.roomTransition.Begin(true, () => OriginalRoomRequested(entry),
                    node.type == 3 || node.type == 6 ? new Color(24/255f,24/255f,24/255f) : Color.white);
            };
            ui.flowchart.ChangeOption = ChangeConfirmOption;
            ui.flowchart.ChooseDifficulty = value => {
                if (mode != Mode.Confirm || !flowchartSession) return;
                SetDifficulty(value); RefreshConfirmOptions();
            };
            ui.flowchart.Begin = ConfirmBeginPlay;
            ui.flowchart.Cancel = CancelConfirmation;
        }
        void FlowchartScreen()
        {
            token++; Music.Stop(); Preview.Stop(); ui.songTransition.Cancel();
            ui.selectionConfirmation.Restore();
            flowchartSession = true; shopSession = false;
            View(Mode.Flowchart); ui.flowchart.Show();
        }
        void InitializeCourses()
        {
            if (ui.courses == null) return;
            ui.courses.Initialize();
            ui.courses.SongFor = CourseSong;
            ui.courses.ChartFor = track => CourseSong(track).charts.First(info => DiffIndex(info.difficulty) == track.difficulty);
            ui.courses.IsBackstage = track => track.difficulty == 3 && selectionData.songs.First(song => song.originalId == track.id).backstage;
            ui.courses.JacketFor = track => {
                var song = CourseSong(track);
                return Art(song.ForChart(ui.courses.ChartFor(track)));
            };
            ui.courses.Back = () => {
                if (mode != Mode.Courses) return;
                ui.courses.Interactive = false; mode = Mode.Loading;
                ui.roomTransition.Begin(false, MainMenuScreen);
            };
            ui.courses.SelectedCourse = course => {
                if (!ChooseCourseTrack(course.songs[0])) { ui.courses.CloseConfirmation(); return; }
                ReadConfirmOptions(); View(Mode.CourseConfirm); RefreshConfirmOptions();
            };
            ui.courses.Cancel = () => {
                if (mode != Mode.CourseConfirm) return;
                ui.courses.CloseConfirmation(); mode = Mode.Courses;
            };
            ui.courses.ChangeOption = ChangeConfirmOption;
            ui.courses.Begin = BeginCourse;
            ui.courses.ResultPageChanged = delta => {
                if (mode == Mode.Results && courseRun != null) ShowCourseResult(Mathf.Clamp(courseResultPage + delta, 0, courseRun.results.Count));
            };
        }
        Song CourseSong(CourseTrack track)
        {
            var original = selectionData.songs.First(song => song.originalId == track.id);
            return catalog.songs.First(song => song.id == original.id);
        }
        void CourseScreen()
        {
            token++; Music.Stop(); Preview.Stop(); ui.songTransition.Cancel();
            if (courseRun != null) {
                ui.autoplay.SetIsOnWithoutNotify(courseAutoplay);
                courseRun = null;
            }
            View(Mode.Courses);
            ui.courses.Show();
        }
        bool ChooseCourseTrack(CourseTrack track)
        {
            var song = CourseSong(track);
            if (!song.charts.Any(info => DiffIndex(info.difficulty) == track.difficulty)) {
                ui.error.text = "Course chart missing: " + song.title; return false;
            }
            if (!filtered.Contains(song)) {
                packIndex = Array.FindIndex(ChapterPacks(), pack => pack.id == "all");
                filtered = SongsInPack(packIndex);
            }
            difficultyIndex = track.difficulty;
            Choose(song, false); Preview.Stop();
            return chart != null && chart.total > 0;
        }
        void BeginCourse()
        {
            if (mode != Mode.CourseConfirm || ui.songTransition.IsRunning || ui.roomTransition.IsRunning) return;
            SaveConfirmOptions(); PlayerPrefs.Save();
            courseAutoplay = ui.autoplay.isOn;
            ui.autoplay.SetIsOnWithoutNotify(false);
            courseRun = new CourseRun(ui.courses.Current);
            ui.courses.Interactive = false;
            ui.courses.StopResultsMusic();
            BeginPlay();
        }
        Dictionary<string, object> CourseGlobals()
        {
            if (courseRun == null) return null;
            var course = courseRun.course;
            return new Dictionary<string, object> {
                { "course_mode", true }, { "is_horizon_course", course.horizon }, { "is_apocalypse_course", false },
                { "op_autoplay", false }, { "current_course_index", (double)courseRun.Index },
                { "current_course_health", courseRun.Health }, { "current_course_state", 0d },
                { "failed", false }, { "gauge_hp", courseRun.Health },
                { "current_course", new Dictionary<string, object> {
                    { "name", course.name }, { "course_id", course.id }, { "class", (double)course.rank },
                    { "life", course.life }, { "regen", course.regen },
                    { "gauge_amts", course.losses.Select(value => (object)value).ToList() },
                    { "songs", course.songs.Select(track => (object)new List<object> { (double)track.id, (double)track.difficulty }).ToList() }
                } },
                { "decrypt_mode", new Dictionary<string, object> {
                    { "name", "COURSE" }, { "index", 5d }, { "gauge", true }, { "gain", .4d }, { "loss", 20d },
                    { "p_mult", 1d }, { "b_mult", 1d }, { "bossfx", true }, { "ticket", -1d }
                } }
            };
        }
        bool ChooseWorldcrossSong(WorldcrossSong song)
        {
            var metadata = selectionData.songs.FirstOrDefault(s => s.originalId == song.id);
            var entry = metadata == null ? null : catalog.songs.FirstOrDefault(s => s.id == metadata.id);
            if (entry == null || !entry.charts.Any(c => DiffIndex(c.difficulty) == song.difficulty))
            { ui.error.text = "The selected multiplayer chart is unavailable."; return false; }
            if (!filtered.Contains(entry)) {
                packIndex = Array.FindIndex(ChapterPacks(), pack => pack.id == "all");
                if (packIndex < 0) packIndex = 0;
                filtered = SongsInPack(packIndex);
            }
            difficultyIndex = song.difficulty;
            Choose(entry, false);
            return chart != null && chart.total > 0;
        }
        void WorldcrossScreen()
        {
            token++; Music.Stop(); Preview.Stop();
            ui.songTransition.Cancel();
            ui.selectionConfirmation.Restore();
            worldcrossReadyConfirmation = false;
            View(Mode.Worldcross); ui.worldcross.Show();
        }
        void CancelConfirmation()
        {
            if (mode != Mode.Confirm) return;
            if (worldcrossReadyConfirmation) { worldcrossReadyConfirmation = false; ui.worldcross.CloseReadyOptions(); WorldcrossScreen(); }
            else if (shopSession) {
                mode = Mode.Loading;
                ui.shop.CloseConfirmation(() => View(Mode.Shop));
            }
            else if (flowchartSession) {
                mode = Mode.Loading;
                ui.flowchart.CloseConfirmation(() => View(Mode.Flowchart));
            }
            else SelectScreen();
        }
        void LeavePlay()
        {
            if (narrativeSong) { EndNarrativeSong("quit"); return; }
            if (courseRun != null) {
                courseRun.Abandon();
                mode = Mode.Loading; Music.Stop(); ui.director.frozen = true;
                ui.roomTransition.Begin(false, CourseScreen); return;
            }
            if (worldcrossSession) {
                worldcrossAborted = true;
                Music.Stop();
                View(Mode.WorldcrossWaiting);
                ui.worldcross.WaitForScores(session.Score, 5);
            }
            else if (shopSession) {
                Music.Stop(); mode = Mode.Loading;
                ui.roomTransition.Begin(false, ShopScreen);
            }
            else if (flowchartSession) {
                Music.Stop(); mode = Mode.Loading;
                ui.roomTransition.Begin(true, FlowchartScreen);
            }
            else SelectScreen();
        }
        void CreditsScreen()
        {
            token++;
            Music.Stop(); Preview.Stop();
            View(Mode.Credits);
            FmodAudio.For(ui.credits.music).volume = OriginalOptions.Get(6) / 100;
            ui.credits.Show();
        }
        void Filter()
        {
            bool all = ui.songSearch != null && ui.songSearch.IsOpen;
            filtered = OriginalSongSearch.Find(all ? catalog.songs : SongsInPack(packIndex), all ? ui.search.text : "");
            RefreshRows();
            if (ui.songSearch != null) ui.songSearch.Refresh(filtered.Length);
            if (!filtered.Contains(selected) && filtered.Length > 0) Choose(filtered[0], true);
        }
        Song[] SongsInPack(int index)
        {
            var packs = ChapterPacks();
            if (packs.Length == 0)
                return catalog.songs;
            var pack = packs[Mathf.Clamp(index, 0, packs.Length - 1)];
            var ids = pack.id == "favourites" ? ChapterPacks().First(p => p.id == "all").songs.Where(
                id => PlayerPrefs.GetInt("favourite." + id, 0) != 0) : pack.songs;
            var songs = catalog.songs.ToDictionary(song => song.id);
            return ids.Where(songs.ContainsKey).Select(id => songs[id]).ToArray();
        }
        void CyclePack()
        {
            if (mode != Mode.Select) return;
            PackScreen();
        }
        void SelectPack(int index)
        {
            if (ui.songSearch != null) ui.songSearch.SetOpen(false);
            var packs = ChapterPacks();
            if (packs.Length == 0) return;
            if (SongsInPack(index).Length == 0) return;
            packIndex = Mathf.Clamp(index, 0, packs.Length - 1);
            filtered = SongsInPack(packIndex);
            ui.selectionConfirmation.Restore();
            View(Mode.Select);
            if (filtered.Length > 0)
            {
                if (!filtered.Contains(selected)) selected = filtered[0];
                Choose(selected, true);
            }
            UpdateCollectionLabel();
        }
        SongPack[] ChapterPacks()
        {
            if (selectionData?.packs == null) return Array.Empty<SongPack>();
            var result = new List<SongPack>();
            foreach (string id in chapterPackIds)
            {
                var pack = selectionData.packs.FirstOrDefault(p => p.id == id);
                if (pack != null) result.Add(pack);
            }
            return result.ToArray();
        }
        void RefreshPacks(bool animate = false)
        {
            var packs = ChapterPacks();
            for (int i = 0; i < ui.packButtons.Length; i++)
            {
                bool visible = i < packs.Length;
                ui.packButtons[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var card = (RectTransform)ui.packButtons[i].transform;
                card.sizeDelta = new Vector2(260, 60);
                ui.packLabels[i].text = LanguageService.Translate(packs[i].name);
                ui.packDescriptions[i].text = LanguageService.Translate(packs[i].description ?? "");
                ui.packLabels[i].color = Color.white;
                ui.packButtons[i].GetComponent<CanvasGroup>().alpha = i == packCursor ? 1 : .6f;
                var gradient = ui.packGradients[i];
                var pixels = new[] { GmlRuntime.PackedColor(packs[i].color1), GmlRuntime.PackedColor(packs[i].color2) };
                var texture = gradient.texture as Texture2D;
                if (texture == null || texture.height != 2) {
                    texture = new Texture2D(1, 2) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    gradient.texture = texture;
                }
                texture.SetPixels(new[] { pixels[1], pixels[0] }); texture.Apply();
                int fc = 0, ac = 0, score = 0;
                foreach (var song in SongsInPack(i)) {
                    var info = ChartFor(song, difficultyIndex);
                    string key = "score." + song.id + "." + info.difficulty;
                    int lamp = PlayerPrefs.GetInt(key + ".lamp", 0);
                    if (lamp >= 1) fc++;
                    if (lamp >= 2) ac++;
                    score += PlayerPrefs.GetInt(key, 0);
                }
                ui.packStatistics[i * 3].text = fc + "/" + SongsInPack(i).Length;
                ui.packStatistics[i * 3 + 1].text = ac + "/" + SongsInPack(i).Length;
                ui.packStatistics[i * 3 + 2].text = score.ToString();
            }
            ui.packAnimation.SetCursor(packCursor, animate);
        }
        void UpdateCollectionLabel()
        {
            if (ui.collectionLabel == null || selectionData?.packs == null || selectionData.packs.Length == 0) return;
            var pack = ChapterPacks().ElementAtOrDefault(Mathf.Clamp(packIndex, 0, Math.Max(0, ChapterPacks().Length - 1)));
            if (pack != null) ui.collectionLabel.text = LanguageService.Translate(
                ui.songSearch != null && ui.songSearch.IsOpen ? "All Songs" : pack.name);
        }
        void CycleLanguage()
        {
            LanguageService.Cycle();
            if (ui.languageLabel != null) ui.languageLabel.text = LanguageService.Name;
            ui.mainMenu.Configure(OriginalMenuProgress.Load());
            RefreshPacks();
            UpdateCollectionLabel();
            RefreshLocalizedSettings();
        }
        void Choose(Song song, bool audition)
        {
            if (song == null) return;
            selected = song;
            cursor = Array.IndexOf(filtered, song);
            difficulty = ChartFor(song, difficultyIndex);
            if (worldcrossSession && ui.worldcross.Selecting && ui.worldcross.State.IsHost) {
                var metadata = selectionData.songs.FirstOrDefault(s => s.id == song.id);
                if (metadata != null) ui.worldcross.State.ShadowSong(new WorldcrossSong(metadata.originalId, DiffIndex(difficulty.difficulty)));
            }
            if (!testing) PlayerPrefs.SetString("lastSong", song.id);
            UpdateDetails();
            RefreshRows();
            selectionY = cursor * 26 - 55;
            if (audition && mode == Mode.Select)
            {
                int requestToken = ++token;
                Preview.Stop();
                StartCoroutine(LoadAudio(song.preview, clip =>
                {
                    if (requestToken != token || mode != Mode.Select) { clip.Dispose(); return; }
                    Preview.clip = clip;
                    Preview.volume = ui.volume.value;
                    Preview.loop = true;
                    Preview.Play();
                }));
            }
        }
        void SetDifficulty(int value)
        {
            int direction = value < difficultyIndex ? -1 : 1;
            difficultyIndex = (value % 4 + 4) % 4;
            for (int attempt = 0; attempt < 4 &&
                !selected.charts.Any(chart => DiffIndex(chart.difficulty) == difficultyIndex); attempt++)
                difficultyIndex = (difficultyIndex + direction + 4) % 4;
            PlayerPrefs.SetInt("lastDifficulty", difficultyIndex);
            Choose(selected, false);
        }
        void RefreshRows()
        {
            foreach (var row in ui.rows)
            {
                int index = Array.FindIndex(filtered, s => s.id == row.songId);
                row.gameObject.SetActive(index >= 0);
                if (index < 0) continue;
                row.GetComponent<RectTransform>().anchoredPosition = new Vector2(4, -index * 26);
                bool active = row.songId == selected.id;
                row.background.texture = active ? row.selected : row.normal;
                row.title.color = active ? Color.black : Color.white;
                row.crop.color = new Color(1, 1, 1, .3f);
                var song = filtered[index];
                var diff = ChartFor(song, difficultyIndex);
                var effective = song.ForChart(diff);
                row.title.text = effective.title;
                row.crop.texture = Art(effective);
                row.difficultyIcon.texture = ui.difficultySprites[DiffIndex(diff.difficulty) * 28 +
                    Mathf.Clamp(LevelIndex(diff.level), 0, 27)];
                int best = PlayerPrefs.GetInt("score." + song.id + "." + diff.difficulty, 0);
                row.grade.text = best == 0 ? "" : Grade(best);
                if (row.favourite != null)
                    row.favourite.color = new Color(1, 1, 1, PlayerPrefs.GetInt("favourite." + row.songId, 0) != 0 ? 1 : 0);
                if (row.lamp != null && row.lampFrames != null)
                    row.lamp.texture = row.lampFrames[Mathf.Clamp(PlayerPrefs.GetInt("score." + song.id + "." + diff.difficulty + ".lamp", 0), 0, 2)];
            }
            ui.content.sizeDelta = new Vector2(207, Math.Max(131, filtered.Length * 26));
        }
        void UpdateDetails()
        {
            var effective = selected.ForChart(difficulty);
            ui.selectedTitle.text = effective.title;
            ui.originalBadge.gameObject.SetActive(selectionData.songs.FirstOrDefault(song => song.id == selected.id)?.original == true);
            ui.selectedArtist.text = effective.artist;
            float artistWidth = Mathf.Min(200, ui.selectedArtist.Width(effective.artist));
            ui.selectedArtist.rectTransform.sizeDelta = new Vector2(artistWidth, 10);
            ui.selectedArtist.rectTransform.anchoredPosition = new Vector2(318 - artistWidth, -2);
            ui.selectedTitle.rectTransform.sizeDelta = new Vector2(314 - artistWidth, 10);
            ui.selectedTitle.rectTransform.anchoredPosition = new Vector2(2, -2);
            ui.jacket.texture = Art(effective);
            ui.bpm.text = effective.bpm;
            ui.length.text = FormatTime(effective.duration);
            ui.record.text = PlayerPrefs.GetInt(BestKey(), 0).ToString();
            ui.designer.text = difficulty.designer;
            for (int d = 0; d < 4; d++)
            {
                int index = d;
                var info = selected.charts.FirstOrDefault(c => DiffIndex(c.difficulty) == index);
                ui.difficultyTexts[d].text = info?.level ?? "?";
                ui.difficultyTexts[d].color = d == difficultyIndex ? Color.black : Color.white;
                difficultyGraphics[d].color = d == difficultyIndex ?
                    GmlRuntime.PackedColor(new double[] { 2227968, 16746496, 255, 16711858 }[d]) : Color.clear;
                ui.difficultyButtons[d].interactable = info != null;
            }
            try
            {
                if (!charts.TryGetValue(difficulty.file, out chart))
                {
                    double.TryParse(effective.bpm, NumberStyles.Float, CultureInfo.InvariantCulture, out double bpm);
                    chart = Chart.Load(Path.Combine(library, difficulty.file), bpm * 2);
                    charts[difficulty.file] = chart;
                }
                ui.notes.text = chart.total.ToString();
                ui.play.interactable = chart.total > 0;
            }
            catch (Exception e)
            {
                chart = null; ui.play.interactable = false; ui.notes.text = "ERROR";
                ui.error.text = e.Message; Debug.LogException(e);
            }
        }
        Texture2D Art(Song song)
        {
            if (art.TryGetValue(song.art, out var texture)) return texture;
            string path = Path.Combine(library, song.art);
            if (!File.Exists(path)) path = Path.Combine(library, "Art/generic.png");
            if (!File.Exists(path)) return null;
            texture = new Texture2D(2, 2) { filterMode = FilterMode.Bilinear };
            texture.LoadImage(File.ReadAllBytes(path));
            art[song.art] = texture;
            return texture;
        }
        void Confirm()
        {
            if (mode != Mode.Select) return;
            if (filtered.Length == 0 || !filtered.Contains(selected)) return;
            if (chart == null || chart.total == 0) return;
            confirmOpenedFrame = Time.frameCount;
            ui.confirmTitle.text = selected.title;
            ui.confirmArtist.text = selected.artist;
            ui.confirmDifficulty.text = difficulty.difficulty + "  " + difficulty.level;
            ui.confirmDesigner.text = difficulty.designer;
            var pack = ChapterPacks().ElementAtOrDefault(packIndex);
            ui.confirmChapter.text = pack == null ? "" : LanguageService.Translate(
                ui.songSearch != null && ui.songSearch.IsOpen ? "All Songs" : pack.name);
            ReadConfirmOptions();
            RefreshConfirmOptions();
            View(Mode.Confirm);
            ui.selectionConfirmation.Open(selected.id);
        }
        void ReadConfirmOptions()
        {
            confirmCursor = 0;
            confirmNoteSounds = (int)OriginalOptions.Get(18);
            confirmTopDisplay = (int)OriginalOptions.Get(21);
            confirmSpeed = ui.speed.value;
            confirmMirror = ui.mirror.isOn ? 1 : 0;
            confirmBoost = PlayerPrefs.GetInt("boostType", 0);
            confirmGauge = PlayerPrefs.GetInt("gaugeType", 0);
        }
        void RefreshConfirmOptions()
        {
            if (ui.confirmNoteSounds != null)
                ui.confirmNoteSounds.text = new[] { "OFF", "TYPE 1", "TYPE 2", "TYPE 3", "TYPE 4" }[Mathf.Clamp(confirmNoteSounds, 0, 4)];
            if (ui.confirmTopDisplay != null)
                ui.confirmTopDisplay.text = new[] { "OFF", "COMBO", "EX SCORE", "ACC. SCORE", "MAX SCORE", "ACCURACY", "X-ACCURACY" }[Mathf.Clamp(confirmTopDisplay, 0, 6)];
            if (ui.confirmSpeed != null) ui.confirmSpeed.text = confirmSpeed.ToString("0.#", CultureInfo.InvariantCulture);
            if (ui.confirmDifficulty != null) ui.confirmDifficulty.text = difficulty.difficulty;
            ui.confirmDesigner.text = "Chart: " + difficulty.designer;
            var values = ui.selectionConfirmation.values;
            values[4].text = confirmMirror == 0 ? "OFF" : "ON";
            values[5].text = new[] { "OFF", "POINTS", "BATTERY" }[confirmBoost];
            values[6].text = gaugeNames[Mathf.Clamp(confirmGauge, 0, gaugeNames.Length - 1)];
            foreach (var value in values) value.text = LanguageService.Translate(value.text);
            ui.selectionConfirmation.SetCursor(confirmCursor);
            if (worldcrossReadyConfirmation)
                ui.worldcross.SetReadyValues(new[] { ui.confirmNoteSounds.text, ui.confirmTopDisplay.text, ui.confirmSpeed.text,
                    values[4].text, values[5].text, values[6].text }, confirmCursor - 1);
            if (mode == Mode.CourseConfirm)
                ui.courses.SetValues(new[] { ui.confirmNoteSounds.text, ui.confirmTopDisplay.text, ui.confirmSpeed.text, values[4].text, values[5].text });
            if (mode == Mode.Confirm && shopSession)
                ui.shop.SetConfirmation(selected.ForChart(difficulty),difficulty,Art(selected.ForChart(difficulty)),
                    new[] { ui.confirmNoteSounds.text,ui.confirmTopDisplay.text,ui.confirmSpeed.text,values[4].text,values[5].text,values[6].text },
                    confirmCursor);
            if (mode == Mode.Confirm && flowchartSession)
                ui.flowchart.SetConfirmation(selected.ForChart(difficulty),difficulty,Art(selected.ForChart(difficulty)),
                    new[] { ui.confirmNoteSounds.text,ui.confirmTopDisplay.text,ui.confirmSpeed.text,values[4].text,values[5].text,values[6].text },
                    confirmCursor);
        }
        void ChangeConfirmOption(int index, int delta)
        {
            if (mode != Mode.Confirm && mode != Mode.CourseConfirm) return;
            confirmCursor = index;
            if (index == 0 && !worldcrossReadyConfirmation) SetDifficulty(difficultyIndex + delta);
            if (index == 1) {
                confirmNoteSounds = (confirmNoteSounds + delta + 5) % 5;
                PlayNoteSound(confirmNoteSounds);
            }
            if (index == 2) confirmTopDisplay = (confirmTopDisplay + delta + 7) % 7;
            if (index == 3) confirmSpeed = Mathf.Clamp(confirmSpeed + delta *
                (MobileInput.GetKey(KeyCode.LeftShift) ? .1f : 1), 1, 20);
            if (index == 4) confirmMirror = 1 - confirmMirror;
            if (index == 5) confirmBoost = (confirmBoost + delta + 3) % 3;
            if (index == 6) confirmGauge = (confirmGauge + delta + gaugeNames.Length) % gaugeNames.Length;
            SaveConfirmOptions();
            RefreshConfirmOptions();
        }
        void SaveConfirmOptions()
        {
            PlayerPrefs.SetInt("noteSounds", confirmNoteSounds);
            PlayerPrefs.SetInt("topDisplay", confirmTopDisplay);
            PlayerPrefs.SetInt("boostType", confirmBoost);
            PlayerPrefs.SetInt("gaugeType", confirmGauge);
            ui.speed.value = confirmSpeed;
            ui.mirror.isOn = confirmMirror != 0;
        }
        void ConfirmBeginPlay()
        {
            if (mode != Mode.Confirm) return;
            SaveConfirmOptions(); PlayerPrefs.Save();
            if (worldcrossSession) {
                if (worldcrossReadyConfirmation) { ui.worldcross.FinishReady(); ui.worldcross.CloseReadyOptions(); worldcrossReadyConfirmation = false; WorldcrossScreen(); }
                else {
                    var metadata = selectionData.songs.First(s => s.id == selected.id);
                    ui.worldcross.State.SelectSong(new WorldcrossSong(metadata.originalId, difficultyIndex));
                    mode = Mode.Loading; Preview.Stop();
                    ui.roomTransition.Begin(false, WorldcrossScreen);
                }
            }
            else BeginPlay();
        }
        IEnumerator LoadAudio(string file, Action<FmodClip> done)
        {
            FmodClip clip = null;
            string error = null;
            try { clip = FmodAudio.Core.Load(Path.Combine(library, file), true, true); }
            catch (Exception exception) { error = exception.Message; }
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (error == null)
            {
                bool ready = false;
                try { ready = clip.Ready; }
                catch (Exception exception) { error = exception.Message; }
                if (ready || error != null) break;
                if (Time.realtimeSinceStartupAsDouble >= deadline) error = "FMOD audio loading timed out.";
                yield return null;
            }
            if (error != null)
            {
                clip?.Dispose();
                ui.error.text = "Audio: " + error;
                Debug.LogError(file + " " + error);
                if (mode == Mode.Loading) {
                    if (worldcrossSession && ui.worldcross.State.playing) { ui.worldcross.Exit(); WorldcrossScreen(); }
                    else if (courseRun != null) CourseScreen();
                    else if (shopSession) ShopScreen();
                    else if (flowchartSession) FlowchartScreen();
                    else SelectScreen();
                }
                yield break;
            }
            done(clip);
        }
        public void BeginPlay()
        {
            if (chart == null || chart.total == 0) return;
            if (ui.songTransition.IsRunning || ui.roomTransition.IsRunning || ui.menuTransition.IsRunning) return;
            int requestToken = ++token;
            Music.Stop(); Preview.Stop();
            if (shopSession) ui.shop.Stop();
            if (flowchartSession) ui.flowchart.Stop();
            playing = selected.ForChart(difficulty);
            var metadata = selectionData.songs.FirstOrDefault(song => song.id == selected.id);
            bool skipIntro=narrativeSong && GmlRuntime.Truth(GmlRuntime.Member(narrativePlayOptions,"skip_intro"));
            FmodAudio.For(ui.songTransition.sound).volume = OriginalOptions.Get(7) / 100;
            ui.songTransition.CourseProgress = courseRun == null ? "" : (courseRun.Index + 1) + "/" + courseRun.course.songs.Length;
            if(!skipIntro)
                ui.songTransition.Begin(playing, difficulty, Art(playing), metadata?.jacketDesigner ?? "",
                    difficulty.difficulty == "ENCORE" && metadata != null && metadata.backstage);
            // Keep the source room visible beneath the entering curtains.
            mode = Mode.Loading;
            ui.settings.SetActive(false);
            StartCoroutine(LoadAudio(playing.audio, clip =>
            {
                if (requestToken != token) { clip.Dispose(); return; }
                Music.clip = clip;
                if(skipIntro) StartPreparedPlay();
                else ui.songTransition.Ready(() => StartPreparedPlay());
            }));
        }
        void StartPreparedPlay()
        {
                worldcrossAborted = false;
                autoplaySeeking = false;
                autoplayPaused = false;
                autoplayResumeRate = 1;
                narrativeAttempt = narrativeSong ? new OriginalSongAttempt(ui.narrative.Session.Runtime, narrativePlayOptions) : null;
                session = new PlaySession(chart);
                session.onJudge = OnJudge;
                ui.director.Multiplayer = worldcrossSession;
                ui.director.AdditionalLibrary = narrativeSong ? GmlRuntime.LoadLibrary("Story/scripts.json") : null;
                ui.director.InitialGlobals = narrativeSong ? narrativeGlobals : CourseGlobals();
                ui.director.Begin(session, playing, difficulty, ui.speed.value, ui.mirror.isOn);
                ui.director.runtime.SeekAudio = value => {
                    double dsp = TimelineDsp;
                    bool reschedule = songTimeline.Read(dsp) < 0 || value < 0;
                    songTimeline.Seek(dsp, value);
                    Music.time = (float)Math.Max(0,Math.Min(value,Music.clip.length));
                    if (reschedule && songTimeline.Rate > 0)
                        Music.PlayScheduled(songTimeline.ScheduledStart(dsp));
                };
                ui.director.runtime.SpeedAudio = SetPlaybackRate;
                ui.director.runtime.VolumeAudio = (value,duration) => StartCoroutine(FadeMusic((float)value,(float)duration));
                if (narrativeSong) {
                    ui.director.runtime.BindNative("room_goto", args => { narrativePendingRoom=GmlRuntime.String(args[0]); return null; });
                    ui.director.runtime.global["room_after_song"] = new Dictionary<string,object> {
                        {"fail",NarrativeReturnRoom("fail")}, {"clear",NarrativeReturnRoom("clear")}, {"quit",NarrativeReturnRoom("quit")}
                    };
                }
                OriginalOptions.ApplyGlobals(ui.director.runtime);
                ui.director.runtime.global["multiplayerLobby"] = worldcrossSession ? 1d : 0d;
                if (worldcrossSession) ui.director.runtime.global["op_autoplay"] = 0d;
                ui.exScore.font = ui.director.art.Font(GmlRuntime.String(ui.director.runtime.global["default_font"]));
                ui.exScore.font.atlas.filterMode = FilterMode.Point;
                if (worldcrossSession)
                    foreach (var text in ui.worldcross.liveNames.Concat(ui.worldcross.liveScores)) text.font = ui.exScore.font;
                ui.director.runtime.global["op_music_volume"] = (double)ui.volume.value;
                ui.director.runtime.global["op_minusscore"] = (double)OriginalOptions.Get(21);
                ui.director.runtime.global["op_note_hitsounds"] = (double)OriginalOptions.Get(18);
                ui.director.runtime.global["op_mirror"] = ui.mirror.isOn ? 1d : 0d;
                ui.director.runtime.global["boost_mode"] = (double)PlayerPrefs.GetInt("boostType", 0);
                int gauge = Mathf.Clamp(PlayerPrefs.GetInt("gaugeType", 0), 0, 3);
                ui.director.runtime.global["decrypt_mode"] = new Dictionary<string, object> {
                    { "name", gaugeNames[gauge] }, { "index", (double)new[] { 0, 2, 3, 4 }[gauge] },
                    { "gauge", gauge != 0 }, { "gain", gauge == 2 ? .4d : gauge == 1 ? .5d : 0d },
                    { "loss", gauge == 3 ? 10000d : gauge == 2 ? 25d : gauge == 1 ? 18d : 0d },
                    { "p_mult", gauge == 1 ? .5d : 1d }, { "b_mult", gauge == 1 ? 2d : 1d },
                    { "bossfx", false }
                };
                if (courseRun != null)
                    foreach (var entry in CourseGlobals()) ui.director.runtime.global[entry.Key] = entry.Value;
                if (narrativeSong)
                    foreach (var entry in narrativeGlobals) ui.director.runtime.global[entry.Key] = entry.Value;
                if (narrativeSong) {
                    SoundscanGameplay.Initialize(ui.director.runtime, session,
                        selected.id == "sekaisen" || selected.id == "eachother" ? 4 : 1.5);
                    object style = GmlRuntime.Member(ui.director.runtime.global, "decrypt_mode");
                    if (GmlRuntime.Truth(GmlRuntime.Member(style, "gauge"))) {
                        var gaugeObject = ui.director.runtime.Create("o_challengegauge",209,58,-200);
                        gaugeObject["image_index"] = GmlRuntime.Number(GmlRuntime.Member(style,"index")) == 19 ? 5d : 1d;
                    }
                }
                ui.field.effects = ui.director;
                ui.field.session = session;
                ui.field.scrollSpeed = ui.speed.value;
                ui.field.mirror = ui.mirror.isOn;
                ConfigureGameplayCredits(playing);
                ui.difficultyLabel.text = difficulty.difficulty;
                int indicator=OriginalChartVariants.IndicatorFrame(difficulty.difficulty,
                    selectionData.songs.FirstOrDefault(item=>item.id==playing.id)?.backstage==true);
                ui.gameDifficulty.texture = ui.director.art.Texture("sp_newdifficultyindicator",indicator) ??
                    ui.levelSprites[Mathf.Clamp(indicator,0,ui.levelSprites.Length-1)];
                ui.gameLevel.texture = ui.difficultySprites[112 + Mathf.Clamp(LevelIndex(difficulty.level), 0, 27)];
                ui.judgement.text = "";
                View(Mode.Play);
                ui.pauseButton.interactable = courseRun == null || courseRun.CanPause;
                if (courseRun != null) ui.courses.SetHealth(courseRun);
                audioTimeline.Reset();
                double firstNote = chart.notes.Length > 0 ? chart.notes.Min(note => note.time) : 1.5;
                double countIn = selected.id == "sekaisen" || selected.id == "eachother" ? 4 : 1.5;
                double rate = GmlRuntime.Number(GmlRuntime.Member(ui.director.runtime.cc,"song_speed"));
                if (rate <= 0) rate = 1;
                double dsp = TimelineDsp;
                songTimeline.Reset(dsp, Math.Min(firstNote - 1.5, 0) - countIn * rate, rate);
                Music.volume = ui.volume.value;
                Music.pitch = (float)rate;
                Music.PlayScheduled(songTimeline.ScheduledStart(dsp));
        }
        void SetPlaybackRate(double rate)
        {
            if (rate == songTimeline.Rate) return;
            double dsp = TimelineDsp;
            songTimeline.SetRate(dsp, rate);
            if (rate == 0) { Music.Pause(); return; }
            Music.pitch = (float)rate;
            if (songTimeline.Read(dsp) < 0) {
                Music.Stop(); Music.PlayScheduled(songTimeline.ScheduledStart(dsp));
            }
            else Music.UnPause();
        }
        IEnumerator FadeMusic(float target,float duration)
        {
            float from=Music.volume, elapsed=0;
            while(elapsed<duration) { elapsed+=Time.unscaledDeltaTime; Music.volume=Mathf.Lerp(from,target,elapsed/duration); yield return null; }
            Music.volume=target;
        }
        void PlayNoteSound(int type)
        {
            if (type <= 0 || type >= ui.noteSounds.Length) return;
            float volume = OriginalOptions.Get(19) / 100;
            if (!OsuSkins.PlayHit(Effects, volume) && ui.noteSounds[type] != null)
                Effects.PlayOneShot(ui.noteSounds[type], volume);
        }
        void OnJudge(Note note, Judge judge, double timing, bool sound)
        {
            courseRun?.Judge(judge, note.kind == 2);
            ui.field.Hit(note, judge);
            if (sound && judge != Judge.Failed) PlayNoteSound((int)OriginalOptions.Get(18));
        }
        void Update()
        {
            if (FmodAudio.IsShuttingDown) return;
            UpdateGameplayCredits();
            if (rebind >= 0)
            {
                foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                {
                    if ((int)key >= (int)KeyCode.Mouse0 || !MobileInput.GetKeyDown(key)) continue;
                    if (key != KeyCode.Escape && key != KeyCode.Return && key != KeyCode.R &&
                        !keys.Where((_, i) => i != rebind).Contains(key))
                    {
                        keys[rebind] = key; PlayerPrefs.SetInt("key" + rebind, (int)key);
                    }
                    ui.keyTexts[rebind].text = keys[rebind].ToString();
                    rebind = -1; return;
                }
                return;
            }
            if (ui.settings.activeSelf)
            {
                return;
            }
            if (mode == Mode.CourseFailed) {
                if (Time.realtimeSinceStartupAsDouble >= courseResultsAt && !ui.roomTransition.IsRunning) {
                    mode = Mode.Loading;
                    ui.roomTransition.Begin(true, Results, Color.red);
                }
                return;
            }
            if (mode == Mode.Results && courseRun != null) {
                if (Time.frameCount <= resultsOpenedFrame) return;
                int direction = MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
                if (Input.mouseScrollDelta.y != 0) direction = Input.mouseScrollDelta.y > 0 ? -1 : 1;
                if (direction != 0) ShowCourseResult(Mathf.Clamp(courseResultPage + direction, 0, courseRun.results.Count));
            }
            if (mode == Mode.Select && ui.songSearch != null) {
                if (!string.IsNullOrEmpty(Input.compositionString)) return;
                if (ui.songSearch.IsOpen && MobileInput.GetKeyDown(KeyCode.Escape)) {
                    ui.songSearch.SetOpen(false); return;
                }
                if (!ui.search.isFocused && (MobileInput.GetKeyDown(KeyCode.Slash) ||
                    (MobileInput.GetKey(KeyCode.LeftControl) || MobileInput.GetKey(KeyCode.RightControl)) && MobileInput.GetKeyDown(KeyCode.F))) {
                    ui.songSearch.SetOpen(true); return;
                }
                ui.content.anchoredPosition = new Vector2(0, Mathf.Lerp(ui.content.anchoredPosition.y,
                    selectionY, 1 - Mathf.Pow(.7f, Time.unscaledDeltaTime * 60)));
                if (ui.search.isFocused && (MobileInput.GetKeyDown(KeyCode.Return) || MobileInput.GetKeyDown(KeyCode.KeypadEnter))) {
                    ui.search.DeactivateInputField(); return;
                }
                ui.songSearch.Refresh();
            }
            if (mode == Mode.Select && !ui.search.isFocused)
            {
                if (MobileInput.GetKeyDown(KeyCode.P)) { OpenSettings(); return; }
                if (ui.songSearch == null)
                    ui.content.anchoredPosition = new Vector2(0, Mathf.Lerp(ui.content.anchoredPosition.y,
                        selectionY, 1 - Mathf.Pow(.7f, Time.unscaledDeltaTime * 60)));
                int step = MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
                int heldDirection = MobileInput.GetKey(KeyCode.DownArrow) ? 1 : MobileInput.GetKey(KeyCode.UpArrow) ? -1 : 0;
                double realtime = Time.realtimeSinceStartupAsDouble;
                if (heldDirection != selectionHeld)
                {
                    selectionHeld = heldDirection;
                    selectionRepeatAt = realtime + .5;
                }
                else if (heldDirection != 0 && realtime >= selectionRepeatAt)
                {
                    step = heldDirection;
                    selectionRepeatAt = realtime + 4d / 60;
                }
                bool wheel = Input.mouseScrollDelta.y != 0;
                if (wheel)
                    step = Input.mouseScrollDelta.y > 0 ? -1 : 1;
                if (step != 0 && filtered.Length > 0)
                    Choose(filtered[wheel ? Mathf.Clamp(cursor + step, 0, filtered.Length - 1) :
                        (cursor + step + filtered.Length) % filtered.Length], true);
                if (MobileInput.GetKeyDown(KeyCode.Home) && filtered.Length > 0) Choose(filtered[0], true);
                if (MobileInput.GetKeyDown(KeyCode.End) && filtered.Length > 0) Choose(filtered[filtered.Length - 1], true);
                if (MobileInput.GetKeyDown(KeyCode.PageUp) && filtered.Length > 0) Choose(filtered[Math.Max(0, cursor - 5)], true);
                if (MobileInput.GetKeyDown(KeyCode.PageDown) && filtered.Length > 0) Choose(filtered[Math.Min(filtered.Length - 1, cursor + 5)], true);
                if (MobileInput.GetKeyDown(KeyCode.R) && filtered.Length > 0) Choose(filtered[UnityEngine.Random.Range(0, filtered.Length)], true);
                int diff = MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
                if (diff != 0) SetDifficulty(difficultyIndex + diff);
                if (MobileInput.GetKeyDown(BindingKey(5))) Confirm();
                if (MobileInput.GetKeyDown(KeyCode.W)) PackScreen();
                if ((MobileInput.GetKeyDown(BindingKey(6)) || Input.GetMouseButtonDown(1)) && !ui.menuTransition.IsRunning)
                {
                    mode = Mode.Loading; Preview.Stop();
                    ui.roomTransition.Begin(false, worldcrossSession ? (Action)WorldcrossScreen : MainMenuScreen);
                }
            }
            if (mode == Mode.Confirm)
            {
                if (Time.frameCount <= confirmOpenedFrame) return;
                int first = worldcrossReadyConfirmation || shopSession || flowchartSession ? 1 : 0;
                if (MobileInput.GetKeyDown(KeyCode.UpArrow))
                {
                    confirmCursor = first + (confirmCursor - first + 8 - first - 1) % (8 - first);
                    RefreshConfirmOptions();
                }
                if (MobileInput.GetKeyDown(KeyCode.DownArrow))
                {
                    confirmCursor = first + (confirmCursor - first + 1) % (8 - first);
                    RefreshConfirmOptions();
                }
                if (Input.mouseScrollDelta.y != 0)
                {
                    confirmCursor = Mathf.Clamp(confirmCursor + (Input.mouseScrollDelta.y > 0 ? -1 : 1), first, 7);
                    RefreshConfirmOptions();
                }
                int confirmStep = MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
                if (confirmStep != 0)
                {
                    ChangeConfirmOption(confirmCursor, confirmStep);
                }
                if (MobileInput.GetKeyDown(BindingKey(5)))
                {
                    ConfirmBeginPlay();
                }
                if (MobileInput.GetKeyDown(BindingKey(6)) || Input.GetMouseButtonDown(1)) CancelConfirmation();
            }
            if (mode == Mode.Packs)
            {
                if (MobileInput.GetKeyDown(KeyCode.DownArrow)) MovePack(1);
                if (MobileInput.GetKeyDown(KeyCode.UpArrow)) MovePack(-1);
                if (Input.mouseScrollDelta.y != 0)
                    MovePack(Input.mouseScrollDelta.y > 0 ? -1 : 1, false);
                if (MobileInput.GetKeyDown(BindingKey(5))) SelectPack(packCursor);
                if (MobileInput.GetKeyDown(BindingKey(6)) || Input.GetMouseButtonDown(1)) SelectScreen();
                return;
            }
            if (mode == Mode.Paused)
            {
                if (resuming) return;
                if (MobileInput.GetKeyDown(KeyCode.LeftArrow) || MobileInput.GetKeyDown(KeyCode.UpArrow)) ui.pauseAnimator?.Move(-1);
                if (MobileInput.GetKeyDown(KeyCode.RightArrow) || MobileInput.GetKeyDown(KeyCode.DownArrow)) ui.pauseAnimator?.Move(1);
                if (Input.mouseScrollDelta.y != 0)
                    ui.pauseAnimator?.Move(Input.mouseScrollDelta.y > 0 ? -1 : 1, false);
                if (MobileInput.GetKeyDown(BindingKey(6)) || Input.GetMouseButtonDown(1)) { Resume(); return; }
                if (MobileInput.GetKeyDown(BindingKey(5)))
                {
                    if (ui.pauseAnimator == null || ui.pauseAnimator.Selection == 0) Resume();
                    else if (ui.pauseAnimator.Selection == 1) RestartFromPause();
                    else LeavePlay();
                }
                return;
            }
            if (mode == Mode.Results && Time.frameCount > resultsOpenedFrame && MobileInput.GetKeyDown(BindingKey(5))) ReturnToSelection();
            if (mode != Mode.Play) return;
            bool autoplay = !worldcrossSession && courseRun == null && ui.autoplay.isOn;
            if (autoplay && Mathf.Abs(Input.mouseScrollDelta.y) > .01f && Music.clip != null)
                SeekAutoplayWheel(Input.mouseScrollDelta.y);
            if(autoplayRebuilding && !autoplayTransitioning) {
                if(MobileInput.GetKeyDown(BindingKey(6))) pauseAfterAutoplaySeek=true;
                return;
            }
            if (ui.director.runtime != null)
                ui.director.runtime.global["op_autoplay"] = autoplay;
            if (autoplay && Input.GetKeyDown(KeyCode.Space)) {
                autoplayPaused = !autoplayPaused;
                if (autoplayPaused) {
                    autoplayResumeRate = Math.Max(.001, songTimeline.Rate);
                    songTimeline.SetRate(TimelineDsp, 0);
                    Music.Pause();
                }
                else {
                    songTimeline.SetRate(TimelineDsp, autoplayResumeRate);
                    Music.UnPause();
                }
                return;
            }
            if (MobileInput.GetKeyDown(BindingKey(6))) { Pause(); return; }
            if (!worldcrossSession && (courseRun == null || courseRun.CanPause) && OriginalOptions.Get(14) != 0 &&
                MobileInput.GetKeyDown(BindingKey(4))) { RestartCurrentPlay(); return; }
            int held = 0, down = 0;
            for (int lane = 0; lane < 4; lane++)
            {
                int bit = 1 << SoundscanGameplay.InputLane(ui.director.runtime, lane, ui.mirror.isOn);
                if (MobileInput.GetKey(keys[lane])) held |= bit;
                if (MobileInput.GetKeyDown(keys[lane])) down |= bit;
            }
            double now = SongTime - ui.offset.value / 1000 * songTimeline.Rate;
            ui.director.runtime?.SyncInput(held | session.AutoplayHeldMask, ui.mirror.isOn);
            ui.director.Tick(SongTime);
            if (narrativeSong && !GmlRuntime.Truth(GmlRuntime.Member(ui.director.runtime.global,"paused")) &&
                GmlRuntime.Truth(GmlRuntime.Member(ui.director.runtime.global,"in_soundscan")))
                SetPlaybackRate(SoundscanGameplay.Step(ui.director.runtime, session, SongTime, Music.clip.length));
            if (narrativeSong && narrativePendingRoom != null) {
                string destination=narrativePendingRoom; narrativePendingRoom=null;
                if (destination == "scene_results_2023" || destination == "scene_results_2023_arcade") {
                    FinishNarrativeAttempt("fail");
                    Music.Stop(); ui.director.frozen = true; mode = Mode.Loading;
                    ui.roomTransition.Begin(true, Results);
                }
                else EndNarrativeSong("fail",destination);
                return;
            }
            if (narrativeSong && GmlRuntime.Truth(GmlRuntime.Member(ui.director.runtime.global,"paused"))) return;
            session.Update(now, held, down, !worldcrossSession && courseRun == null && ui.autoplay.isOn);
            ui.director.SyncLaneInput(held | session.AutoplayHeldMask);
            if (courseRun != null) {
                ui.courses.SetHealth(courseRun);
                ui.director.runtime.global["gauge_hp"] = courseRun.Health;
                ui.director.runtime.global["current_course_health"] = courseRun.Health;
                if (courseRun.Status == CourseStatus.Failed) {
                    pausedTime = SongTime; Music.Pause(); View(Mode.CourseFailed);
                    ui.courses.Fail(); courseResultsAt = Time.realtimeSinceStartupAsDouble + 2.5;
                    return;
                }
            }
            if (worldcrossSession && Time.realtimeSinceStartupAsDouble >= worldcrossScoreAt) {
                worldcrossScoreAt = Time.realtimeSinceStartupAsDouble + 1;
                ui.worldcross.State.Score(session.Score, MultiplayerFlag(), false);
            }
            ui.field.songTime = now; ui.field.held = held;
            RefreshGameplayHud();
            bool scriptFinished = !narrativeSong && songTimeline.Rate == 0 &&
                ui.director.runtime.room == "scene_gameplay_plaudite" &&
                GmlRuntime.Truth(GmlRuntime.Member(ui.director.runtime.global, "paused"));
            if (session.Complete && (scriptFinished ||
                SongTime >= Math.Max(Music.clip.length, chart.end + ui.offset.value / 1000 + 1)))
            {
                ui.director.frozen = true;
                if (worldcrossSession) {
                    Music.Stop(); View(Mode.WorldcrossWaiting);
                    ui.worldcross.WaitForScores(session.Score, MultiplayerFlag());
                }
                else {
                    if (narrativeSong && GmlRuntime.Truth(GmlRuntime.Member(narrativePlayOptions,"actually_skip_results"))) {
                        EndNarrativeSong("clear"); return;
                    }
                    mode = Mode.Loading;
                    FmodAudio.For(ui.roomTransition.sound).volume = OriginalOptions.Get(7) / 100;
                    ui.roomTransition.Begin(true, Results);
                }
            }
        }
        void RefreshGameplayHud()
        {
            bool autoplay = !worldcrossSession && courseRun == null && ui.autoplay.isOn;
            ui.score.text = session.Score.ToString();
            ui.exScore.text = session.ExScore.ToString();
            int display = (int)OriginalOptions.Get(21);
            ui.combo.text = display == 0 ? "" : display == 1 ? session.combo.ToString() :
                display == 2 ? session.ExScore.ToString() : display == 3 ? session.Score.ToString() :
                display == 4 ? (1010000 - Mathf.RoundToInt((session.resolved * 1.01f - (float)session.weight) /
                    Math.Max(1, chart.total) * 1000000)).ToString() :
                (display == 5 ? session.Accuracy : session.XAccuracy).ToString("0.00") + "%";
            for (int i = 0; i < 5; i++)
            {
                ui.counters[i].text = session.counts[i].ToString();
                if (ui.counterRows != null && i < ui.counterRows.Length)
                    ui.counterRows[i].SetActive(OriginalOptions.Get(22) != 0 && session.counts[i] != 0);
            }
            ui.time.text = FormatTime(Math.Max(0, SongTime)) + "/" + FormatTime(Music.clip.length);
            if (ui.autoplayProgress != null)
            {
                ui.autoplayProgress.gameObject.SetActive(autoplay);
                if (autoplay && Music.clip != null && !autoplaySeeking && !wheelSeek.Active)
                    ui.autoplayProgress.SetValueWithoutNotify(
                        Mathf.Clamp01((float)(SongTime / Math.Max(.001, Music.clip.length))));
            }
        }
        void MovePack(int delta, bool wrap = true)
        {
            var packs = ChapterPacks();
            if (packs.Length == 0) return;
            int next = wrap ? (packCursor + delta + packs.Length) % packs.Length :
                Mathf.Clamp(packCursor + delta, 0, packs.Length - 1);
            if (next == packCursor) return;
            packCursor = next;
            RefreshPacks(true);
        }
        void OpenSettings()
        {
            ui.mainMenu.interactive = false;
            FmodAudio.For(ui.mainMenu.music).Stop(); Preview.Stop();
            ui.settings.SetActive(true);
            ui.systemOptions.Open();
            RefreshLocalizedSettings();
        }
        void CloseSettings()
        {
            ui.settings.SetActive(false); rebind = -1; PlayerPrefs.Save();
            if (mode == Mode.Menu) MainMenuScreen();
            else if (mode == Mode.Select) Choose(selected, !testing);
        }

        void SeekAutoplay(float normalized)
        {
            if (mode != Mode.Play || !ui.autoplay.isOn || worldcrossSession || courseRun != null ||
                Music.clip == null || session == null) return;
            double target = Mathf.Clamp01(normalized) * Music.clip.length;
            pendingAutoplaySeek = target;
            if(!autoplaySeeking && !autoplayRebuilding)
                StartCoroutine(RebuildAutoplayScene());
        }
        void SeekAutoplayWheel(float delta)
        {
            if(mode!=Mode.Play || !ui.autoplay.isOn || worldcrossSession || courseRun!=null ||
                Music.clip==null || session==null) return;
            wheelSeek.Add(delta,SongTime,Music.clip.length,Time.realtimeSinceStartupAsDouble);
            if(!wheelSeekRunning) StartCoroutine(CommitAutoplayWheel());
        }
        void PreviewAutoplayWheel()
        {
            if(ui.autoplayProgress!=null && Music.clip!=null)
                ui.autoplayProgress.SetValueWithoutNotify((float)
                    (wheelSeek.Preview(Time.realtimeSinceStartupAsDouble)/Math.Max(.001,Music.clip.length)));
        }
        IEnumerator CommitAutoplayWheel()
        {
            wheelSeekRunning=true;
            try {
                while(mode==Mode.Play && wheelSeek.Pending) {
                    while(mode==Mode.Play && wheelSeek.Pending &&
                        !wheelSeek.Ready(Time.realtimeSinceStartupAsDouble)) {
                        PreviewAutoplayWheel();
                        yield return null;
                    }
                    if(mode!=Mode.Play || !wheelSeek.Pending) yield break;
                    smoothAutoplaySeek=true;
                    pendingAutoplaySeek=wheelSeek.Take();
                    if(!autoplayRebuilding) StartCoroutine(RebuildAutoplayScene());
                    while(mode==Mode.Play && autoplayRebuilding) {
                        PreviewAutoplayWheel();
                        yield return null;
                    }
                }
            }
            finally {wheelSeekRunning=false;wheelSeek.Reset();}
        }
        void CacheAutoplayFrame()
        {
            if(mode!=Mode.Play || autoplayRebuilding || !ui.autoplay.isOn || session==null ||
                worldcrossSession || courseRun!=null) return;
            CacheAutoplayCheckpoint(songTimeline.Rate,Music.volume);
        }
        void CacheAutoplayCheckpoint(double rate,float volume,bool sparse=false)
        {
            var runtime=ui.director.runtime;
            if(runtime==null || runtime.TimeSeconds<0) return;
            if(!ui.director.CanCheckpoint) {autoplayCheckpoints.Clear();return;}
            if(checkpointRuntime!=runtime) {
                autoplayCheckpoints.Clear();
                checkpointRuntime=runtime;
            }
            double now=runtime.TimeSeconds;
            var previous=autoplayCheckpoints.FindLast(point=>point.Time<=now+.000001);
            if(previous!=null && now-previous.Time<(sparse?15:1)) return;
            autoplayCheckpoints.Add(new GameplayCheckpoint(ui.director,session,rate,volume));
            autoplayCheckpoints.Sort((a,b)=>a.Time.CompareTo(b.Time));
            // Retain a coarse history in both directions and detailed recent frames.
            var buckets=new HashSet<int>();
            autoplayCheckpoints.RemoveAll(point=>
                Math.Abs(point.Time-now)>12 && !buckets.Add((int)(point.Time/15)));
            while(autoplayCheckpoints.Count>128) {
                int farthest=0;
                for(int i=1;i<autoplayCheckpoints.Count;i++)
                    if(Math.Abs(autoplayCheckpoints[i].Time-now)>
                        Math.Abs(autoplayCheckpoints[farthest].Time-now)) farthest=i;
                autoplayCheckpoints.RemoveAt(farthest);
            }
        }
        RawImage BeginAutoplayTransition()
        {
            var display=ui.director.display;
            if(display==null || display.texture==null) return null;
            var frame=new RenderTexture(display.texture.width,display.texture.height,0) {
                filterMode=display.texture.filterMode
            };
            Graphics.Blit(display.texture,frame);
            var overlay=Instantiate(display,display.transform.parent);
            overlay.name="AutoplaySeekTransition";
            overlay.texture=frame;
            overlay.raycastTarget=false;
            overlay.transform.SetSiblingIndex(display.transform.GetSiblingIndex()+1);
            return overlay;
        }
        IEnumerator RebuildAutoplayScene()
        {
            autoplayRebuilding = true;
            // Slider dispatches its value change before the pointer-down handler.
            yield return null;
            if(mode!=Mode.Play) {
                autoplayRebuilding=false;
                pendingAutoplaySeek=null;
                yield break;
            }
            var director=ui.director;
            var original=director.runtime;
            var seekAudio=original.SeekAudio;
            var speedAudio=original.SpeedAudio;
            var volumeAudio=original.VolumeAudio;
            var playSound=original.PlaySound;
            bool directorEnabled=director.enabled;
            float visibleHudAlpha=director.controllerHud.alpha;
            bool remainPaused=autoplayPaused;
            double resumeRate=autoplayPaused?autoplayResumeRate:songTimeline.Rate;
            double rate=resumeRate;
            float volume=Music.volume;
            RawImage transition=smoothAutoplaySeek?BeginAutoplayTransition():null;
            smoothAutoplaySeek=false;
            object decryptMode=GmlRuntime.Member(original.global,"decrypt_mode");
            object boostMode=GmlRuntime.Member(original.global,"boost_mode");
            songTimeline.SetRate(TimelineDsp,0);
            Music.Pause();
            director.enabled=false;
            try {
                while(pendingAutoplaySeek.HasValue && mode==Mode.Play) {
                    while(autoplaySeeking && mode==Mode.Play) yield return null;
                    if(mode!=Mode.Play) yield break;
                    double target=pendingAutoplaySeek.Value;
                    pendingAutoplaySeek=null;
                    GameplayCheckpoint checkpoint=null;
                    if(checkpointRuntime==director.runtime)
                        checkpoint=autoplayCheckpoints.FindLast(point=>point.Time<=target);
                    double startTime=-1;
                    PlaySession rebuilt;
                    if(target>=director.runtime.TimeSeconds && director.runtime.TimeSeconds>=0 &&
                        (checkpoint==null || director.runtime.TimeSeconds>=checkpoint.Time)) {
                        rebuilt=session;
                        startTime=director.runtime.TimeSeconds;
                    }
                    else if(checkpoint!=null) {
                        director.RestoreAutoplayCheckpoint(checkpoint);
                        rebuilt=checkpoint.Session;
                        startTime=checkpoint.Time;
                        rate=checkpoint.Rate;volume=checkpoint.Volume;
                    }
                    else {
                        rebuilt=new PlaySession(chart);
                        director.Begin(rebuilt,playing,difficulty,ui.speed.value,ui.mirror.isOn);
                        autoplayCheckpoints.Clear();
                        checkpointRuntime=director.runtime;
                        rate=GmlRuntime.Number(GmlRuntime.Member(director.runtime.cc,"song_speed"));
                        volume=ui.volume.value;
                    }
                    director.controllerHud.alpha=visibleHudAlpha;
                    session=rebuilt;
                    rebuilt.onJudge=null;
                    var runtime=director.runtime;
                    runtime.global["op_autoplay"]=true;
                    if(decryptMode!=null) runtime.global["decrypt_mode"]=decryptMode;
                    if(boostMode!=null) runtime.global["boost_mode"]=boostMode;
                    runtime.global["op_music_volume"]=(double)ui.volume.value;
                    if(narrativeSong) {
                        runtime.BindNative("room_goto",args=>null);
                        runtime.global["room_after_song"]=GmlRuntime.Member(original.global,"room_after_song");
                        if(startTime<0) SoundscanGameplay.Initialize(runtime,rebuilt,
                            selected.id=="sekaisen" || selected.id=="eachother"?4:1.5);
                    }
                    runtime.PlaySound=null;
                    runtime.SeekAudio=null;
                    runtime.SpeedAudio=value=>rate=value;
                    runtime.VolumeAudio=(value,duration)=>volume=(float)value;
                    var replay=new GameplayAutoplayReplay(director,rebuilt,target,ui.offset.value/1000d,startTime);
                    var budget=System.Diagnostics.Stopwatch.StartNew();
                    while(!replay.Complete && !pendingAutoplaySeek.HasValue && mode==Mode.Play) {
                        replay.Advance();
                        CacheAutoplayCheckpoint(rate,volume,target-replay.Time>12);
                        if(budget.Elapsed.TotalMilliseconds<6) continue;
                        yield return null;
                        budget.Restart();
                    }
                    if(mode!=Mode.Play) yield break;
                    if(pendingAutoplaySeek.HasValue) continue;
#if UNITY_EDITOR
                    Debug.Log("Autoplay replay "+startTime+" -> "+target+": simulation "+
                        replay.SimulationMilliseconds.ToString("F1")+" ms, Draw "+
                        replay.DrawingMilliseconds.ToString("F1")+" ms");
#endif
                    rebuilt.onJudge=OnJudge;
                    runtime.SeekAudio=seekAudio;
                    runtime.SpeedAudio=speedAudio;
                    runtime.VolumeAudio=volumeAudio;
                    runtime.PlaySound=playSound;
                    if(narrativeSong)
                        runtime.BindNative("room_goto",args=> {
                            narrativePendingRoom=GmlRuntime.String(args[0]); return null;
                        });
                    audioTimeline.Reset();
                    songTimeline.Seek(TimelineDsp,target);
                    Music.time=(float)target;
                    Music.volume=volume;
                    if(rate>0) Music.pitch=(float)rate;
                    autoplayResumeRate=rate>0?rate:Math.Max(.001,resumeRate);
                    songTimeline.SetRate(TimelineDsp,remainPaused?0:rate);
                    ui.field.session=rebuilt;
                    ui.field.songTime=target;
                    RefreshGameplayHud();
                    director.RefreshControllerHud();
                    visibleHudAlpha=director.controllerHud.alpha;
                    if(!remainPaused && rate>0) Music.UnPause();
                }
                director.enabled=directorEnabled;
                if(transition!=null) {
                    autoplayTransitioning=true;
                    yield return null;
                    for(double began=Time.realtimeSinceStartupAsDouble;
                        mode==Mode.Play && Time.realtimeSinceStartupAsDouble-began<AutoplayWheelSeek.SmoothSeconds;) {
                        float t=(float)((Time.realtimeSinceStartupAsDouble-began)/AutoplayWheelSeek.SmoothSeconds);
                        transition.color=new Color(1,1,1,1-t*t*(3-2*t));
                        yield return null;
                    }
                }
            }
            finally {
                if(transition!=null) {
                    var texture=transition.texture as RenderTexture;
                    if(texture!=null) {texture.Release();Destroy(texture);}
                    Destroy(transition.gameObject);
                }
                director.enabled=directorEnabled;
                autoplayTransitioning=false;
                autoplayRebuilding=false;
                if(mode!=Mode.Play) pendingAutoplaySeek=null;
            }
            if(pendingAutoplaySeek.HasValue && mode==Mode.Play)
                StartCoroutine(RebuildAutoplayScene());
            if(pauseAfterAutoplaySeek && mode==Mode.Play) {
                pauseAfterAutoplaySeek=false;
                Pause();
            }
        }
        void RefreshLocalizedSettings()
        {
            if (ui.songSearch != null) ui.songSearch.Refresh();
            ui.systemOptions.Refresh();
            if (ui.selectionSettingsLabel != null)
                ui.selectionSettingsLabel.text = "P  " + LanguageService.Translate("System Options");
            if (ui.languageLabel != null) ui.languageLabel.text = LanguageService.Name;
        }
        void ApplyFrameRate()
        {
            var option = OriginalOptions.Library.options[2];
            FrameRatePolicy.Apply(int.Parse(option.values[Mathf.Clamp((int)OriginalOptions.Get(2), 0,
                option.values.Length - 1)]), OriginalOptions.Get(52) != 0);
        }
        void ApplyAudioLevels()
        {
            Music.volume = Preview.volume = ui.volume.value;
            Effects.volume = 1;
            float bgm = OriginalOptions.Get(6) / 100, se = OriginalOptions.Get(7) / 100;
            FmodAudio.For(ui.mainMenu.music).volume = FmodAudio.For(ui.credits.music).volume = FmodAudio.For(ui.systemOptions.music).volume = bgm;
            FmodAudio.For(ui.mainMenu.effects).volume = FmodAudio.For(ui.systemOptions.sounds).volume = se;
            FmodAudio.For(ui.roomTransition.sound).volume = FmodAudio.For(ui.menuTransition.sound).volume = FmodAudio.For(ui.songTransition.sound).volume = se;
        }
        void ApplyOption(int id)
        {
            autoplayCheckpoints.Clear();
            if (id >= OriginalOptions.SkinChoice) OsuSkins.Configure();
            if (id == 4 || id == OriginalOptions.LaneMode || id == OriginalOptions.NormalSpeed || id == OriginalOptions.TiltedSpeed) {
                ui.speed.SetValueWithoutNotify(OriginalOptions.Get(4));
                ui.speedValue.text = ui.speed.value.ToString("0.0");
            }
            if (id == 11) ui.offset.value = OriginalOptions.Get(11);
            if (id == 5) ui.volume.value = OriginalOptions.Get(5) / 100;
            if (id == 31) ui.autoplay.isOn = OriginalOptions.Get(31) != 0;
            if (id == 53) ui.mirror.isOn = OriginalOptions.Get(53) != 0;
            if (id == 2 || id == 52) ApplyFrameRate();
            if (id == 0 || id == 1)
            {
                var size = OriginalOptions.Library.options[0].values[(int)OriginalOptions.Get(0)].Split('x');
                Screen.SetResolution(int.Parse(size[0]), int.Parse(size[1]),
                    OriginalOptions.Get(1) != 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
            if (id == 5 || id == 6 || id == 7) ApplyAudioLevels();
            if (id == 18 || id == 19 || id == OriginalOptions.SkinSoundBank || id == OriginalOptions.SkinSounds)
            {
                PlayNoteSound((int)OriginalOptions.Get(18));
            }
            if (ui.director.runtime != null) OriginalOptions.ApplyGlobals(ui.director.runtime);
        }
        void ActivateOption(int id)
        {
            if (id == OriginalOptions.SkinDelete) {
                try {
                    OsuSkins.DeleteSelected();
                    OriginalOptions.RefreshSkins();
                    ui.systemOptions.Refresh();
                }
                catch (Exception error) {
                    ui.error.text = LanguageService.Translate("Skin deletion failed") + ": " + error.Message;
                }
                return;
            }
            if (id == OriginalOptions.SkinImport) {
                if(OsuSkinPicker.ChooseAndroid(gameObject.name)) return;
                string path = OsuSkinPicker.Choose();
                if (path != null) {
                    try { OsuSkins.Import(path); OriginalOptions.RefreshSkins(); }
                    catch (Exception error) { ui.error.text = LanguageService.Translate("Skin import failed") + ": " + error.Message; }
                    ui.systemOptions.Refresh();
                }
                return;
            }
            if (id == OriginalOptions.LaneSettings) { ui.systemOptions.OpenLaneSettings(); return; }
            if (id == 29) { ui.systemOptions.OpenBindings(); return; }
            var option = OriginalOptions.Library.options[id];
            if (option.type < 2) return;
            var entry = new OriginalMenuEntry { title = option.name, destination = option.scene, action = "room" };
            if (OriginalRoomRequested != null) OriginalRoomRequested(entry);
            else
            {
                ui.error.text = "Original room pending: " + option.scene;
                Debug.LogWarning("Original options destination requires migration: " + option.scene);
            }
        }
        [UnityEngine.Scripting.Preserve]
        public void SkinPicked(string path)
        {
            if(path=="CANCEL") return;
            if(!File.Exists(path)) { ui.error.text=path; return; }
            try { OsuSkins.Import(path); OriginalOptions.RefreshSkins(); }
            catch(Exception error) { ui.error.text=LanguageService.Translate("Skin import failed")+": "+error.Message; }
            finally { File.Delete(path); }
            ui.systemOptions.Refresh();
        }
        public void Pause()
        {
            if(autoplayRebuilding) {pauseAfterAutoplaySeek=true;return;}
            if (mode != Mode.Play || courseRun != null && !courseRun.CanPause) return;
            pausedTime = SongTime; Music.Pause(); View(Mode.Paused);
            ui.pauseAnimator?.Open(worldcrossSession);
            ui.pauseRetry.interactable = !worldcrossSession;
        }
        void RestartFromPause()
        {
            if (mode != Mode.Paused || resuming || worldcrossSession || courseRun != null && !courseRun.CanPause) return;
            StartCoroutine(RestartAfterPause());
        }
        IEnumerator RestartAfterPause()
        {
            resuming = true;
            ui.pauseAnimator?.Close();
            yield return new WaitForSecondsRealtime(.25f);
            resuming = false;
            RestartCurrentPlay();
        }
        void RestartCurrentPlay()
        {
            if (session == null || Music.clip == null) return;
            if (courseRun != null) courseRun.RestartSong();
            Music.Stop();
            StartPreparedPlay();
        }
        public void Resume()
        {
            if (mode != Mode.Paused || resuming) return;
            StartCoroutine(ResumeAfterPause());
        }
        IEnumerator ResumeAfterPause()
        {
            resuming = true;
            ui.pauseAnimator?.Close();
            yield return new WaitForSecondsRealtime(.25f);
            audioTimeline.Reset();
            songTimeline.Seek(TimelineDsp, pausedTime);
            if (pausedTime < 0 && songTimeline.Rate > 0) { Music.Stop(); Music.PlayScheduled(songTimeline.ScheduledStart(TimelineDsp)); }
            else if (songTimeline.Rate > 0) Music.UnPause();
            View(Mode.Play);
            resuming = false;
        }
        void Results()
        {
            if (narrativeSong) FinishNarrativeAttempt("clear");
            bool failed = narrativeSong && narrativeAttempt.Outcome == "fail";
            int previousRecord = PlayerPrefs.GetInt(BestKey(), 0);
            Music.Stop();
            resultsOpenedFrame = Time.frameCount;
            if (courseRun != null)
                courseRun.Finish(CourseResult.Capture(session, playing.title, difficulty.difficulty, courseRun.Health));
            if (!worldcrossAborted && !ui.autoplay.isOn && !testing && (courseRun == null ||
                session.Complete && courseRun.Status != CourseStatus.Failed && courseRun.Status != CourseStatus.Abandoned))
            {
                PlayerPrefs.SetInt(BestKey(), Math.Max(PlayerPrefs.GetInt(BestKey(),0),session.Score));
                PlayerPrefs.SetInt(BestKey() + ".combo", Math.Max(PlayerPrefs.GetInt(BestKey()+".combo",0),session.maxCombo));
                PlayerPrefs.SetInt(BestKey() + ".ex", Math.Max(PlayerPrefs.GetInt(BestKey()+".ex",0),session.ExScore));
                PlayerPrefs.SetFloat(BestKey() + ".exPercent", Math.Max(PlayerPrefs.GetFloat(BestKey()+".exPercent",0),
                    chart.total > 0 ? session.ExScore / (float)(chart.total * 3) : 0));
                PlayerPrefs.SetInt(BestKey() + ".lamp", Math.Max(PlayerPrefs.GetInt(BestKey()+".lamp",0),
                    !failed && session.counts[4] == 0 ? session.counts[2] == 0 && session.counts[3] == 0 ? 2 : 1 : 0));
                RatingProfile.Refresh(catalog,selectionData);
                foreach (string key in ProfileState.GameplayAchievements(session.Score,difficulty.constant,
                    ui.speed.value,session.Complete,session.counts)) PlayerPrefs.SetInt("achievements."+key,1);
                PlayerPrefs.Save();
            }
            ui.resultScore.text = session.Score.ToString();
            ui.resultTitle.text = playing.title;
            ui.resultStatus.text = (ui.autoplay.isOn ? "AUTOPLAY / " : "") + (failed ? "FAILED" : worldcrossAborted ? "RIP" :
                (session.counts[0] == chart.total ? "ALL A-CRITICAL" : session.counts[4] == 0 ? "FULL COMBO" : "COMPLETE"));
            int[] judges = { session.counts[0] + session.counts[1], session.counts[2],
                session.counts[3], session.counts[4], session.early, session.late };
            for (int i = 0; i < judges.Length; i++) ui.resultJudgements[i].text = judges[i].ToString();
            string[] metrics = { session.maxCombo.ToString(), session.ExScore + "/" + chart.total * 3,
                session.Accuracy.ToString("0.00") + "%", session.AverageDelay.ToString("0.0")+" ms",
                session.XAccuracy.ToString("0.00") + "%", session.TimingDeviation.ToString("0.0")+" ms",
                PlayerPrefs.GetInt(BestKey(), 0).ToString() };
            for (int i = 0; i < metrics.Length; i++) ui.resultMetrics[i].text = metrics[i];
            View(Mode.Results);
            ui.resultRetry.gameObject.SetActive(false);
            var result = courseRun == null ? CourseResult.Capture(session, playing.title, difficulty.difficulty, 100) :
                courseRun.results[courseRun.results.Count - 1];
            int clearLamp = !failed && session.counts[4] == 0 ? session.counts[2]+session.counts[3] == 0 ? 2 : 1 : 0;
            result.resultRating = RatingState.Normal(result.score,difficulty.constant,clearLamp)*1000;
            result.resultExRating = Math.Max(0,RatingState.Ex(
                result.noteCount == 0 ? 0 : result.exScore/(result.noteCount*3d),difficulty.constant)*1000);
            if (courseRun == null || courseRun.results.Count == 1) { resultRewards.Clear(); resultRecords.Clear(); }
            int gainOption = Array.FindIndex(OriginalOptions.Library.options, option => option.key == "access_currencymultiplier");
            var snapshot = ui.profile?.Snapshot?.Invoke();
            float pointCap = (float)(snapshot?.moneyCap ?? 10000);
            float batteryCap = (float)(snapshot?.batteryCap ?? 1000);
            bool soundscan = narrativeSong && narrativeAttempt.IsSoundscan;
            var reward = soundscan ? default : ResultsState.Reward(session.Score, difficulty.constant, playing.duration,
                session.counts, confirmBoost, ui.autoplay.isOn, PlayerPrefs.GetFloat("ssv2.currency_points", 0)*.05,
                gainOption < 0 ? 0 : Mathf.RoundToInt(OriginalOptions.Get(gainOption)), pointCap, batteryCap);
            if (!soundscan && !testing && !worldcrossAborted) {
                PlayerPrefs.SetFloat("profile.money", Math.Min(pointCap, PlayerPrefs.GetFloat("profile.money",0)+reward.points));
                PlayerPrefs.SetFloat("profile.battery", Math.Min(batteryCap, PlayerPrefs.GetFloat("profile.battery",0)+reward.battery));
                PlayerPrefs.Save();
            }
            resultRewards[result] = reward;
            resultRecords[result] = previousRecord;
            if (courseRun != null) {
                ShowCourseResult(courseRun.results.Count - 1, true);
            }
            else {
                object style = narrativeSong ? GmlRuntime.Member(ui.director.runtime.global,"decrypt_mode") : null;
                bool hasGauge = narrativeSong && GmlRuntime.Truth(GmlRuntime.Member(style,"gauge"));
                ui.originalResults.Show(result, playing, difficulty, Art(playing), ui.autoplay.isOn, previousRecord,
                narrativeSong ? GmlRuntime.String(GmlRuntime.Member(style,"name")) : gaugeNames[Mathf.Clamp(confirmGauge,0,gaugeNames.Length-1)], reward,
                selectionData.songs.FirstOrDefault(song => song.id == playing.id)?.backstage == true && difficulty.difficulty == "ENCORE",
                gaugeHealth: hasGauge ? GmlRuntime.Number(GmlRuntime.Member(ui.director.runtime.global,"gauge_hp")) : (double?)null,
                arcadeResults: narrativeSong && GmlRuntime.String(GmlRuntime.Member(style,"name")) == "ARCADE");
                if (soundscan) ui.originalResults.ShowSoundscan(narrativeAttempt.SoundscanResult, ui.narrative.Session.Runtime);
                ui.originalResults.SetMultiplayer(worldcrossSession ? ui.worldcross.State : null);
            }
        }
        void ShowCourseResult(int page, bool animate = false)
        {
            courseResultPage = page;
            var row = page == courseRun.results.Count ? courseRun.Overall() : courseRun.results[page];
            ui.resultTitle.text = (page == courseRun.results.Count ? LanguageService.Translate("Overall") : row.title) + " / " +
                (page == courseRun.results.Count ? courseRun.course.name : row.difficulty);
            ui.resultScore.text = row.score.ToString();
            ui.resultStatus.text = courseRun.Status == CourseStatus.Failed ? LanguageService.Translate("FAILED") :
                courseRun.Status == CourseStatus.Abandoned ? LanguageService.Translate("QUIT") :
                courseRun.Status == CourseStatus.Cleared ? LanguageService.Translate("COURSE CLEAR") : (courseRun.Index + 1) + "/" + courseRun.course.songs.Length;
            int[] judges = { row.counts[0] + row.counts[1], row.counts[2], row.counts[3], row.counts[4], row.early, row.late };
            for (int i = 0; i < judges.Length; i++) ui.resultJudgements[i].text = judges[i].ToString();
            int best = page == courseRun.results.Count ? PlayerPrefs.GetInt("course.score." + courseRun.course.id, 0) :
                PlayerPrefs.GetInt("score." + CourseSong(courseRun.course.songs[page]).id + "." + row.difficulty, 0);
            string[] metrics = { row.maxCombo.ToString(), row.exScore + "/" + row.noteCount * 3,
                row.accuracy.ToString("0.00") + "%", row.delay.ToString("0.0") + " ms",
                row.xAccuracy.ToString("0.00") + "%", row.deviation.ToString("0.0") + " ms", best.ToString() };
            for (int i = 0; i < metrics.Length; i++) ui.resultMetrics[i].text = metrics[i];
            bool overall = page == courseRun.results.Count;
            Song song = overall ? null : CourseSong(courseRun.course.songs[page]);
            ChartInfo info = song?.charts.FirstOrDefault(item => item.difficulty == row.difficulty);
            resultRewards.TryGetValue(row, out var reward);
            if (overall) {
                foreach (var entry in courseRun.results) {
                    if (!resultRewards.TryGetValue(entry, out var earned)) continue;
                    reward.pointsBase += earned.pointsBase; reward.batteryBase += earned.batteryBase;
                    reward.points += earned.points; reward.battery += earned.battery;
                }
            }
            Song resultSong = song == null || info == null ? song : song.ForChart(info);
            ui.originalResults.Show(row, resultSong, info, resultSong == null ? null : Art(resultSong), ui.autoplay.isOn,
                overall ? best : resultRecords.TryGetValue(row,out int oldRecord) ? oldRecord : best,
                "???", reward, song != null && row.difficulty == "ENCORE" &&
                selectionData.songs.FirstOrDefault(item => item.id == song.id)?.backstage == true,
                animate, overall ? row.score / Math.Max(1,courseRun.course.songs.Length) : row.score,
                row.health,courseRun.Maximum);
            ui.resultTitle.text = overall ? LanguageService.Translate("Overall") : resultSong?.title ?? row.title;
            ui.courses.ShowResultPage(courseRun, page);
        }
        byte MultiplayerFlag() => session.counts[4] != 0 ? (byte)1 :
            session.counts[2] != 0 || session.counts[3] != 0 ? (byte)2 :
            session.counts[1] != 0 ? (byte)3 : (byte)4;
        void ReturnToSelection()
        {
            if (mode != Mode.Results || ui.roomTransition.IsRunning) return;
            if (narrativeSong) { EndNarrativeSong(narrativeAttempt.Outcome ?? "clear"); return; }
            ui.originalResults.Stop();
            if (courseRun != null) {
                ui.courses.StopResultsMusic();
                if (courseRun.Advance()) {
                    if (ChooseCourseTrack(courseRun.Track)) BeginPlay();
                    else CourseScreen();
                    return;
                }
                if (courseRun.Status == CourseStatus.Cleared && !testing) {
                    string key = "course.score." + courseRun.course.id;
                    if (courseRun.TotalScore > PlayerPrefs.GetInt(key, 0)) PlayerPrefs.SetInt(key, courseRun.TotalScore);
                    if (courseRun.course.rank > PlayerPrefs.GetInt("profile.highest_class", 0))
                        PlayerPrefs.SetInt("profile.highest_class", courseRun.course.rank);
                    PlayerPrefs.Save();
                }
                if (courseRun.Status == CourseStatus.Failed && courseRun.course.id == "scarlettrial2")
                    PlayerPrefs.SetInt("profile.scarlet_deaths", PlayerPrefs.GetInt("profile.scarlet_deaths", 0) + 1);
                mode = Mode.Loading;
                ui.roomTransition.Begin(false, CourseScreen); return;
            }
            mode = Mode.Loading;
            FmodAudio.For(ui.roomTransition.sound).volume = OriginalOptions.Get(7) / 100;
            ui.roomTransition.Begin(flowchartSession, worldcrossSession ? (Action)WorldcrossScreen :
                shopSession ? ShopScreen : flowchartSession ? FlowchartScreen : SelectScreen);
        }
        string NarrativeReturnRoom(string outcome) => OriginalSongLaunch.ReturnRoom(narrativePlayOptions, outcome);
        void FinishNarrativeAttempt(string outcome)
        {
            narrativeAttempt.Finish(outcome, session, (int)GmlRuntime.Number(narrativeGlobals["song_id_last"]),
                difficulty.difficulty, GmlRuntime.Number(GmlRuntime.Member(ui.director.runtime.global,"gauge_hp")));
        }
        void EndNarrativeSong(string outcome, string destination = null)
        {
            FinishNarrativeAttempt(outcome);
            outcome = narrativeAttempt.Outcome;
            ui.originalResults.Stop();
            Music.Stop(); ui.director.frozen=true; narrativeSong=false; mode=Mode.Loading;
            string room=destination ?? NarrativeReturnRoom(outcome);
            var previous=ui.narrative.Session.Runtime;
            previous.global["song_id_last"]=narrativeGlobals["song_id_last"];
            previous.global["difficulty_for_pyro"]=(double)difficultyIndex;
            if (room == "scene_nh_postclear") {
                room="scene_story";
                PlayerPrefs.SetInt("neutronhexima.nhboss"+(1+(int)GmlRuntime.Number(
                    GmlRuntime.Member(narrativeGlobals,"current_nh_gate"))),difficultyIndex+1);
                PlayerPrefs.Save();
            }
            ui.roomTransition.Begin(true, () => {
                if (ui.narrative.Supports(room)) OriginalRoomScreen(new OriginalMenuEntry {destination=room});
                else if (room == "scene_songselect_old" || room == "scene_songselect") SelectScreen();
                else if (room == "scene_mainmenu") MainMenuScreen();
                else FlowchartScreen();
            });
        }
        void OnApplicationFocus(bool focus) {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (focus && ui != null && OriginalOptions.Library != null) ApplyFrameRate();
#endif
            if (!focus && !testing && mode == Mode.Play && OriginalOptions.Get(15) != 0) Pause();
        }
        string BestKey() => "score." + selected.id + "." + difficulty.difficulty;
        static ChartInfo ChartFor(Song song, int requested) => song.charts
            .Where(chart => DiffIndex(chart.difficulty) <= requested)
            .OrderByDescending(chart => DiffIndex(chart.difficulty)).FirstOrDefault() ?? song.charts[0];
        public static int DiffIndex(string name) => Array.IndexOf(new[] { "OPENING", "MIDDLE", "FINALE", "ENCORE" }, name);
        public static int LevelIndex(string level) => level.EndsWith("+") && int.TryParse(level.TrimEnd('+'), out int plus) ?
            19 + plus - 9 : int.TryParse(level, out int value) ? value : 0;
        static string FormatTime(double seconds) => ((int)seconds / 60) + ":" + ((int)seconds % 60).ToString("00");
        internal static string Grade(int score) => score == 0 ? "" : score >= 1010000 ? "VS" : score >= 1009000 ? "V+" :
            score >= 1008000 ? "V" : score >= 1004000 ? "SS+" : score >= 1000000 ? "SS" : score >= 990000 ? "S+" :
            score >= 980000 ? "S" : score >= 950000 ? "AA" : score >= 900000 ? "A" : score >= 850000 ? "B" :
            score >= 800000 ? "C" : score >= 600000 ? "D" : "E";
        public void TestStart(string id, string diff)
        {
            ui.songTransition.Cancel();
            testing = true; difficultyIndex = DiffIndex(diff);
            Choose(catalog.songs.First(s => s.id == id), false);
            ui.autoplay.SetIsOnWithoutNotify(true); BeginPlay();
        }
        public void TestAdvance(double time) { if (IsPlaying) songTimeline.Seek(TimelineDsp, time); }
    }
}
