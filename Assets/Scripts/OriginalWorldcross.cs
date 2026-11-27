using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalWorldcross : MonoBehaviour
    {
        public GameObject view, landing, lobby, waiting;
        public Button[] landingButtons, menuButtons, stickerButtons;
        public Image[] landingFills;
        public BitmapText[] landingLabels, menuLabels;
        public BitmapText steamPrefix, steamStatus, error, codeInput, codeLabel, previousTitle, nextTitle, winner, countdown, waitingText, stickerHint;
        public GameObject codeBox;
        public RectTransform membersRoot, stickers;
        public RectTransform[] memberRows;
        public RawImage[] avatars, memberStickers;
        public BitmapText[] memberNames, memberClasses, memberRatings, memberScores, memberFlags;
        public RawImage stickerCursor;
        public Button back, emotes, codeSubmit;
        public AudioSource realMusic, mutedMusic, effects;
        public OriginalArt art;
        public GameObject readyOverlay;
        public CanvasGroup readyOpacity;
        public BitmapText readyTitle, readyArtist, readyDesigner, readyBegin;
        public BitmapText[] readyLabels, readyValues, readyDifficulties, readyLevels, readyScores, readyGrades;
        public RawImage readyJacket, readyDifficultyFrame, readyCursor;
        public RectTransform readyContent;
        public Button[] readyButtons, readyDecrease, readyIncrease;
        public Button readyConfirm, readyCancel;
        public Action<int, int> ChangeReadyOption;
        public Action<int> FocusReadyOption;
        public Action ConfirmReady, CancelReady;
        public Action Back, ChooseSong, ReadyOptions;
        public Func<WorldcrossSong, string> SongTitle;
        public Func<WorldcrossSong, bool> Backstage;
        public Action<WorldcrossSong> StartSong;
        public Action ShowResults;
        public Action ConnectionLost;
        public GameObject scoreHud;
        public BitmapText[] liveNames, liveScores;
        public readonly WorldcrossState State = new WorldcrossState();
        public bool interactive = true;
        WorldcrossSteam steam;
        public WorldcrossSteam Steam => steam;
        int cursor, sticker;
        int inputAfterFrame;
        bool entering, stickerOpen, initialized;
        string typed = "";
        float memberOffset, stickerY = 179, mix, targetMix;
        float stickerFrom = 179;
        double stickerStarted;
        BitmapText[] texts;
        bool readyClosing;
        double readyStarted;
        float readyScroll, readyTargetScroll;
        Texture2D jacketCrop;
        WorldcrossSong readySong;
        readonly Dictionary<ulong, Texture2D> avatarTextures = new Dictionary<ulong, Texture2D>();
        static readonly string[] Landing = { "Host Lobby", "Paste Code", "Join Lobby" };
        static readonly string[] Host = { "Copy Code", "Leave", "Choose Song", "Options", "Start Game" };
        static readonly string[] Guest = { "Ready", "Copy Code", "Leave" };
        double Now => Time.realtimeSinceStartupAsDouble;
        FmodAudioSource Real => FmodAudio.For(realMusic);
        FmodAudioSource Muted => FmodAudio.For(mutedMusic);
        FmodAudioSource Sounds => FmodAudio.For(effects);
        public bool Active => State.lobbyId != 0;
        public bool Selecting { get; set; }
        public bool Confirming { get; set; }

        public void Initialize()
        {
            if (initialized) return;
            OriginalUiBindings.Restore(this, "Worldcross", view);
            steam = new WorldcrossSteam(State);
            steam.SendPlayerInfo = () => State.PlayerInfo((ushort)Mathf.Clamp((float)Math.Round(RatingProfile.Stored,MidpointRounding.AwayFromZero), 0, 65535),
                (byte)Mathf.Clamp(PlayerPrefs.GetInt("profile.highest_class", 0), 0, 13));
            steam.Avatar = (id, width, height, bytes) => {
                if (avatarTextures.TryGetValue(id, out var old)) Destroy(old);
                avatarTextures.Remove(id);
                if (bytes == null) return;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                texture.LoadRawTextureData(WorldcrossPresentation.AvatarPixels(width,height,bytes)); texture.Apply();
                avatarTextures[id] = texture;
            };
            State.StartSong = song => { interactive = false; StopMusic(); StartSong?.Invoke(song); };
            State.ShowResults = () => ShowResults?.Invoke();
            State.CountdownSound = value => Sounds.PlayOriginal("sfx_count" + value, OriginalOptions.Get(7) / 100);
            for (int i = 0; i < landingButtons.Length; i++) { int index = i; landingButtons[i].onClick.AddListener(() => { cursor = index; LandingAction(index); }); }
            for (int i = 0; i < menuButtons.Length; i++) { int index = i; menuButtons[i].onClick.AddListener(() => { cursor = index; MenuAction(index); }); }
            for (int i = 0; i < stickerButtons.Length; i++) { int index = i; stickerButtons[i].onClick.AddListener(() => {
                if (!interactive || Confirming || Selecting || !Active) return;
                sticker = index; State.Sticker(index);
            }); }
            back.onClick.AddListener(ExitOrLeave);
            codeSubmit.onClick.AddListener(SubmitCode);
            emotes.onClick.AddListener(() => ToggleStickers());
            for (int i = 0; i < readyButtons.Length; i++) {
                int index = i;
                void Change(int direction) { FocusReadyOption?.Invoke(index+1); ChangeReadyOption?.Invoke(index+1,direction); }
                readyButtons[i].onClick.AddListener(() => Change(1));
                readyDecrease[i].onClick.AddListener(() => Change(-1));
                readyIncrease[i].onClick.AddListener(() => Change(1));
            }
            readyConfirm.onClick.AddListener(() => ConfirmReady?.Invoke());
            readyCancel.onClick.AddListener(() => CancelReady?.Invoke());
            texts = view.GetComponentsInChildren<BitmapText>(true);
            previousTitle.fit = nextTitle.fit = false;
            previousTitle.lineAdvance = nextTitle.lineAdvance = 9;
            initialized = true;
        }
        public void Show()
        {
            Initialize();
            view.SetActive(true); interactive = true; Confirming = Selecting = false;
            inputAfterFrame = Time.frameCount;
            entering = false; stickerOpen = false; cursor = 0;
            stickerY = stickerFrom = 179; stickerStarted = Now;
            memberOffset = 0;
            steam.Initialize();
            string[] headings = { "Previous Song", "Next Song", "Previous Winner" };
            foreach (var text in texts)
            {
                if (text.name.StartsWith("Heading", StringComparison.Ordinal) && int.TryParse(text.name.Substring(7), out int index))
                    text.text = LanguageService.Translate(headings[index]);
                if (text.name == "ReadyTitleHeading") text.text = LanguageService.Translate("Song");
                if (text.name == "ReadyArtistHeading") text.text = LanguageService.Translate("Artist");
                if (text.name == "ReadyDesignerHeading") text.text = LanguageService.Translate("Chart Designer");
            }
            landing.SetActive(!Active); lobby.SetActive(Active); waiting.SetActive(false);
            steamPrefix.gameObject.SetActive(true); steamStatus.gameObject.SetActive(true); error.gameObject.SetActive(true); back.gameObject.SetActive(true);
            view.GetComponent<WorldcrossBackground>().enabled = true;
            Real.clip = FmodAudio.Original("worldcrosshalfpipe_real");
            Muted.clip = FmodAudio.Original("worldcrosshalfpipe_muted");
            Real.loop = Muted.loop = true;
            mix = targetMix = Active ? 1 : 0;
            float volume = OriginalOptions.Get(6) / 100;
            Real.volume = volume * mix; Muted.volume = volume * (1 - mix);
            double start = FmodAudio.DspTime + .02;
            if (!Real.isPlaying && !Muted.isPlaying) { Real.PlayScheduled(start); Muted.PlayScheduled(start); }
            Refresh();
        }
        public void OpenReadyOptions(Song song, ChartInfo difficulty, Texture2D jacket)
        {
            Confirming = true; readyClosing = false; readyStarted = Now;
            readySong = State.queue[0];
            readyOverlay.SetActive(true);
            readyOpacity.blocksRaycasts = true; readyOpacity.alpha = 0;
            readyScroll = readyTargetScroll = 0;
            readyTitle.text = song.ForChart(difficulty).title; readyArtist.text = song.artist; readyDesigner.text = difficulty.designer;
            readyBegin.text = LanguageService.Translate("BEGIN SONG");
            string[] names = { "Note Sounds", "Top Display", "Scroll Speed", "Mirror Mode", "Boost Type", "Gauge Type" };
            for (int i = 0; i < readyLabels.Length; i++) readyLabels[i].text = LanguageService.Translate(names[i]);
            int chosen = RhythmApp.DiffIndex(difficulty.difficulty);
            bool backstage = Backstage?.Invoke(new WorldcrossSong(State.queue[0].id, 3)) ?? false;
            readyDifficultyFrame.texture = WorldcrossAssets.Texture("sp_songselect_newconfirm_difficulties", chosen == 3 && backstage ? 4 : chosen);
            double[] colors = { 6680357, 13074689, 4921598, backstage ? 5329407 : 16730805 };
            for (int i = 0; i < 4; i++) {
                var chart = Array.Find(song.charts, c => RhythmApp.DiffIndex(c.difficulty) == i);
                readyDifficulties[i].gameObject.SetActive(chart != null);
                readyLevels[i].gameObject.SetActive(chart != null); readyScores[i].gameObject.SetActive(chart != null);
                readyGrades[i].gameObject.SetActive(chart != null);
                readyDifficulties[i].text = i == 3 && backstage ? "BACKSTAGE" : new[] { "OPENING", "MIDDLE", "FINALE", "ENCORE" }[i];
                readyDifficulties[i].color = GmlRuntime.PackedColor(colors[i]);
                readyLevels[i].text = chart == null ? "" : LanguageService.Translate("Level") + " " + chart.level;
                readyScores[i].text = chart == null ? "" : PlayerPrefs.GetInt("score." + song.id + "." + chart.difficulty, 0).ToString("#,0", CultureInfo.InvariantCulture);
                readyGrades[i].text = chart == null ? "" : RhythmApp.Grade(PlayerPrefs.GetInt("score." + song.id + "." + chart.difficulty, 0));
                readyGrades[i].rectTransform.anchoredPosition = new Vector2(205 - readyScores[i].Width(readyScores[i].text) - 6 - 28, -(99 + i * 18));
            }
            if (jacketCrop != null) Destroy(jacketCrop);
            if (jacket != null) {
                jacketCrop = new Texture2D(205, 65, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var pixels = new Color[205 * 65];
                for (int y = 0; y < 65; y++) for (int x = 0; x < 205; x++) {
                    Color pixel = jacket.GetPixelBilinear(x / 204f, .34f + y / 64f * .32f);
                    pixel.r *= x / 204f * .8f; pixel.g *= x / 204f * .8f; pixel.b *= x / 204f * .8f;
                    pixels[y * 205 + x] = pixel;
                }
                jacketCrop.SetPixels(pixels); jacketCrop.Apply(); readyJacket.texture = jacketCrop;
            }
        }
        public void CloseReadyOptions()
        {
            Confirming = false; readyClosing = true; readyStarted = Now; readyOpacity.blocksRaycasts = false;
        }
        public void SetReadyValues(string[] values, int cursor)
        {
            for (int i = 0; i < readyValues.Length; i++) readyValues[i].text = values[i];
            readyCursor.rectTransform.anchoredPosition = new Vector2(2, -(cursor * 22 + (cursor == 6 ? 1 : 12)));
            readyTargetScroll = Mathf.Clamp(22 * (cursor - 2), 0, 6 * 22 + 13 - 145);
        }
        public void StopMusic() { FmodAudio.Stop(realMusic); FmodAudio.Stop(mutedMusic); }
        public void WaitForScores(float score, byte flag)
        {
            StopMusic();
            view.SetActive(true); landing.SetActive(false); lobby.SetActive(false); waiting.SetActive(true);
            readyOverlay.SetActive(false);
            steamPrefix.gameObject.SetActive(false); steamStatus.gameObject.SetActive(false); error.gameObject.SetActive(false); back.gameObject.SetActive(false);
            view.GetComponent<WorldcrossBackground>().enabled = false;
            interactive = false; waitingText.text = LanguageService.Translate("Waiting for results...");
            State.Score(score, flag, true);
        }
        public void FinishReady()
        {
            Confirming = false;
            Sounds.PlayOriginal("sfx_wc_ready", OriginalOptions.Get(7) / 100);
            State.SetReady(true);
        }
        public void Exit(bool hide = true)
        {
            steam?.Leave(); StopMusic();
            if (hide) view.SetActive(false);
            interactive = false; Selecting = Confirming = false;
        }
        void ExitOrLeave()
        {
            if (!interactive || Confirming || Selecting) return;
            if (steam.Busy) { steam.Leave(); entering = false; cursor = 0; return; }
            if (entering) { entering = false; return; }
            if (stickerOpen) { ToggleStickers(); return; }
            if (Active) { steam.Leave(); cursor = 0; return; }
            Back?.Invoke();
        }
        void LandingAction(int index)
        {
            if (!interactive || steam.Busy || Active) return;
            Sounds.PlayOriginal("sfx_songsel_select", OriginalOptions.Get(7) / 100);
            if (index == 0) steam.Host(Now);
            else if (index == 1) { typed = WorldcrossState.NormalizeCode(GUIUtility.systemCopyBuffer); steam.Join(typed, Now); }
            else { typed = ""; entering = true; }
        }
        void SubmitCode()
        {
            if (!interactive || !entering || steam.Busy || Active) return;
            entering = false; steam.Join(typed, Now);
        }
        void MenuAction(int index)
        {
            if (!interactive || Confirming || Selecting || !Active) return;
            string action = (State.IsHost ? Host : Guest)[Mathf.Clamp(index, 0, State.IsHost ? 4 : 2)];
            Sounds.PlayOriginal("sfx_songsel_select", OriginalOptions.Get(7) / 100);
            if (action == "Copy Code") GUIUtility.systemCopyBuffer = State.code;
            else if (action == "Leave") { steam.Leave(); cursor = 0; }
            else if (action == "Choose Song") { State.CancelCountdown(); Selecting = true; ChooseSong?.Invoke(); }
            else if (action == "Start Game") State.StartCountdown();
            else if (action == "Options" || action == "Ready")
            {
                if (action == "Ready" && State.Local?.ready == 1)
                {
                    if (State.countdown >= 0) return;
                    Sounds.PlayOriginal("sfx_wc_unready", OriginalOptions.Get(7) / 100);
                    State.SetReady(false);
                }
                else if (State.queue.Count > 0)
                {
                    State.CancelCountdown(); State.SetReady(false);
                    Confirming = true; ReadyOptions?.Invoke();
                }
            }
        }
        void ToggleStickers()
        {
            if (!Active || !interactive || Confirming || Selecting) return;
            stickerOpen = !stickerOpen;
            stickerFrom = stickerY; stickerStarted = Now;
            Sounds.PlayOriginal("sfx_songsel_diff", OriginalOptions.Get(7) / 100);
        }
        void Update()
        {
            if (!initialized || FmodAudio.IsShuttingDown) return;
            // Unity can invoke Update once after a domain reload while the
            // non-serialized Steam bridge has not been recreated yet.
            if (steam == null) return;
            steam.Update(Now);
            if (scoreHud.activeInHierarchy) RefreshScoreHud();
            if (waiting.activeInHierarchy && !Active) { ConnectionLost?.Invoke(); return; }
            if (Confirming && !State.playing && (State.queue.Count == 0 || State.queue[0].id != readySong.id ||
                State.queue[0].difficulty != readySong.difficulty)) CancelReady?.Invoke();
            if (!view.activeSelf || waiting.activeSelf) return;
            if (readyOverlay.activeSelf) {
                float elapsed = Mathf.Clamp01((float)(Now - readyStarted));
                float fade = 1 - Mathf.Pow(1 - elapsed, 5);
                readyOpacity.alpha = readyClosing ? 1 - fade : fade;
                if (readyClosing && elapsed >= 1) readyOverlay.SetActive(false);
                readyScroll = Mathf.Lerp(readyScroll, readyTargetScroll, 1 - Mathf.Pow(.8f, Time.unscaledDeltaTime * 60));
                readyContent.anchoredPosition = new Vector2(0, readyScroll);
            }
            targetMix = Active ? 1 : 0;
            mix = Mathf.MoveTowards(mix, targetMix, Time.unscaledDeltaTime * 2);
            Real.volume = OriginalOptions.Get(6) / 100 * mix;
            Muted.volume = OriginalOptions.Get(6) / 100 * (1 - mix);
            if (interactive && !Confirming && !Selecting && Time.frameCount > inputAfterFrame) InputFrame();
            Refresh();
            foreach (var text in texts)
            {
                bool needsHeight = false;
                foreach (char ch in text.text) if (ch > 127 && !text.font.TryGet(ch, out _)) { needsHeight = true; break; }
                if (text.fitHeight != needsHeight) { text.fitHeight = needsHeight; text.SetVerticesDirty(); }
            }
        }
        void InputFrame()
        {
            bool confirm = MobileInput.GetKeyDown(RhythmApp.BindingKey(5));
            bool cancel = MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1);
            if (cancel) { ExitOrLeave(); return; }
            if (!Active)
            {
                if (entering)
                {
                    if (MobileInput.GetKey(KeyCode.LeftControl) || MobileInput.GetKey(KeyCode.RightControl))
                    { if (MobileInput.GetKeyDown(KeyCode.V)) typed = WorldcrossState.NormalizeCode(GUIUtility.systemCopyBuffer); }
                    else foreach (char ch in Input.inputString)
                    {
                        if (ch == '\b') { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
                        else if (ch != '\r' && ch != '\n') typed = WorldcrossState.NormalizeCode(typed + ch);
                    }
                    if (confirm) SubmitCode();
                    return;
                }
                int delta = MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
                if (Input.mouseScrollDelta.y != 0) delta = Input.mouseScrollDelta.y > 0 ? -1 : 1;
                if (delta != 0) { cursor = (cursor + delta + 3) % 3; CursorSound(); }
                if (confirm) LandingAction(cursor);
                return;
            }
            if (MobileInput.GetKeyDown(KeyCode.LeftShift) || MobileInput.GetKeyDown(KeyCode.RightShift)) ToggleStickers();
            int horizontal = MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (stickerOpen)
            {
                int row = sticker / 6, column = sticker % 6;
                column = Mathf.Clamp(column + horizontal, 0, 5);
                if (MobileInput.GetKeyDown(KeyCode.DownArrow)) row = 1;
                if (MobileInput.GetKeyDown(KeyCode.UpArrow)) row = 0;
                if (Input.mouseScrollDelta.y != 0) sticker = Mathf.Clamp(sticker + (Input.mouseScrollDelta.y > 0 ? -1 : 1), 0, 11);
                else sticker = row * 6 + column;
                if (confirm) State.Sticker(sticker);
            }
            else
            {
                int count = State.IsHost ? 5 : 3;
                if (horizontal != 0) { cursor = (cursor + horizontal + count) % count; CursorSound(); }
                float vertical = (MobileInput.GetKey(KeyCode.DownArrow) ? 1 : 0) - (MobileInput.GetKey(KeyCode.UpArrow) ? 1 : 0);
                memberOffset = Mathf.Clamp(memberOffset + vertical * Mathf.Clamp(State.members.Count - 3, 1, 4) * Time.unscaledDeltaTime * 60 -
                    Input.mouseScrollDelta.y * 35, 0, Mathf.Max(0, (State.members.Count - 3) * 35));
                if (confirm) MenuAction(cursor);
            }
        }
        void CursorSound() => Sounds.PlayOriginal("sfx_songsel_cursor", OriginalOptions.Get(7) / 100);
        void RefreshScoreHud()
        {
            var ordered = State.members.OrderBy(member => member.score).ThenBy(member => State.members.IndexOf(member)).ToArray();
            float localScore = State.Local?.score ?? 0;
            for (int i = 0; i < liveNames.Length; i++) {
                bool visible = Active && i < ordered.Length;
                liveNames[i].gameObject.SetActive(visible); liveScores[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var member = ordered[i];
                string name = member.name;
                for (int chars = 1; liveNames[i].Width(name) > 50 && chars <= member.name.Length; chars++)
                    name = member.name.Substring(0, member.name.Length - chars) + "...";
                float difference = member.score - localScore;
                var color = member.id == State.localId ? Color.white : difference >= 0 ? Color.red : Color.green;
                liveNames[i].text = name;
                liveScores[i].text = member.id == State.localId ? LanguageService.Translate("You!") :
                    (difference >= 0 ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs(difference)).ToString("#,0", CultureInfo.InvariantCulture);
                liveNames[i].color = liveScores[i].color = color;
                liveNames[i].fitHeight = name.Any(ch => ch > 127);
                liveScores[i].fitHeight = liveScores[i].text.Any(ch => ch > 127);
            }
        }
        void Refresh()
        {
            foreach (var id in avatarTextures.Keys.Where(id => State.Member(id)==null).ToArray()) {
                Destroy(avatarTextures[id]); avatarTextures.Remove(id);
            }
            landing.SetActive(!Active); lobby.SetActive(Active);
            steamStatus.text = LanguageService.Translate(steam.Connected ? "Connected" : "Disconnected");
            steamStatus.rectTransform.anchoredPosition = new Vector2(2 + steamPrefix.Width("Steamworks: "), -170);
            steamStatus.color = steam.Connected ? Color.green : Color.red;
            error.text = LanguageService.Translate(steam.Error);
            codeBox.SetActive(entering); codeInput.text = typed;
            codeSubmit.interactable = entering && interactive && !steam.Busy;
            for (int i = 0; i < landingButtons.Length; i++)
            {
                landingButtons[i].interactable = !steam.Busy && !entering && interactive;
                landingFills[i].color = i == cursor ? Color.white : Color.black;
                landingLabels[i].text = LanguageService.Translate(Landing[i]);
                landingLabels[i].color = i == cursor ? Color.black : Color.white;
            }
            if (!Active) return;
            var actions = State.IsHost ? Host : Guest;
            cursor = Mathf.Clamp(cursor, 0, actions.Length - 1);
            for (int i = 0; i < menuButtons.Length; i++)
            {
                menuButtons[i].gameObject.SetActive(i < actions.Length);
                if (i >= actions.Length) continue;
                var rect = (RectTransform)menuButtons[i].transform;
                rect.anchoredPosition = new Vector2(54 + 70 * (i - cursor), -2);
                string text = actions[i];
                if (text == "Ready" && State.Local?.ready == 1) text = "Unready";
                menuLabels[i].text = LanguageService.Translate(text);
                menuLabels[i].color = i == cursor ? Color.yellow : Color.gray;
                menuButtons[i].interactable = interactive && !Confirming && !Selecting;
            }
            codeLabel.text = LanguageService.Translate("CODE") + ": " + State.code;
            previousTitle.text = WrapTitle(previousTitle, State.previous);
            var next = State.shadow ?? (State.queue.Count > 0 ? State.queue[0] : (WorldcrossSong?)null);
            nextTitle.text = WrapTitle(nextTitle, next);
            SetGradient(previousTitle, State.previous, false);
            SetGradient(nextTitle, next, State.shadow.HasValue);
            winner.text = State.winner;
            winner.color = Color.yellow;
            countdown.text = State.countdown >= 0 ? LanguageService.Translate("Starting in") + " " + State.countdown + "..." : "";
            membersRoot.anchoredPosition = new Vector2(0,(float)WorldcrossPresentation.MemberScrollY(memberOffset));
            for (int i = 0; i < memberRows.Length; i++)
            {
                bool visible = i < State.members.Count;
                memberRows[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var member = State.members[i];
                float elapsed = (float)(Now - member.stickerAt);
                float alpha = member.sticker < 0 ? 0 : (float)WorldcrossPresentation.StickerAlpha(elapsed);
                memberRows[i].anchoredPosition = new Vector2(15 + 12 * alpha, -(25 + 35 * i));
                string name = member.name;
                for (int chars = 1; memberNames[i].Width(name) > 112 && chars <= member.name.Length; chars++)
                    name = member.name.Substring(0, member.name.Length - chars) + "...";
                memberNames[i].text = name;
                memberNames[i].color = member.ready == 1 ? Color.green : member.ready == 2 ? new Color(1, .65f, 0) : Color.white;
                memberClasses[i].color = memberRatings[i].color = memberNames[i].color;
                memberClasses[i].text = LanguageService.Translate(member.playerClass == 0 ? "No Class" : "Class") +
                    (member.playerClass == 0 ? "" : " " + (member.playerClass == 13 ? "\u03a9" : member.playerClass.ToString()));
                memberRatings[i].text = member.rating.ToString();
                memberScores[i].text = member.score == 0 ? "" : ResultsState.GroupedScore(member.score);
                memberFlags[i].text = member.score == 0 ? "" : new[] { "", "", "FC", "AC", "VS", "RIP" }[Mathf.Clamp(member.flag, 0, 5)];
                avatars[i].texture = avatarTextures.TryGetValue(member.id, out var image) ? image : null;
                avatars[i].color = image == null ? Color.clear : Color.white;
                memberStickers[i].texture = WorldcrossAssets.Texture("sp_wc_stickers", Mathf.Max(0, member.sticker));
                memberStickers[i].color = new Color(1, 1, 1, alpha);
                float scale = (float)WorldcrossPresentation.StickerScale(elapsed);
                memberStickers[i].rectTransform.localScale = Vector3.one * scale;
                memberStickers[i].rectTransform.anchoredPosition = new Vector2(10 - 12 * alpha, -16);
            }
            stickerY = (float)WorldcrossPresentation.TrayY(stickerFrom,stickerOpen,Now-stickerStarted);
            stickers.anchoredPosition = new Vector2(177, -stickerY);
            stickerCursor.rectTransform.anchoredPosition = new Vector2(4 + sticker % 6 * 23, -(4 + sticker / 6 * 23));
            stickerCursor.color = new Color(1, 1, 1, Mathf.Clamp01(.7f + Mathf.Sin((float)Now * 20) / 2));
            stickerHint.text = LanguageService.Translate("SHIFT: Emotes / Stickers");
        }
        string WrapTitle(BitmapText text, WorldcrossSong? song)
        {
            if (!song.HasValue) return "";
            string title = SongTitle?.Invoke(song.Value) ?? "";
            return WorldcrossPresentation.WrapTitle(title, 125, value => text.Width(value));
        }
        void SetGradient(BitmapText text, WorldcrossSong? song, bool dim)
        {
            if (!song.HasValue) return;
            int difficulty = song.Value.difficulty;
            double[] top = { 2227968, 16776960, 27391, 16711858 };
            double[] bottom = { 16776960, 16721408, 255, 16721408 };
            int d = Mathf.Clamp(difficulty, 0, 3);
            bool backstage = d == 3 && (Backstage?.Invoke(song.Value) ?? false);
            var from = GmlRuntime.PackedColor(backstage ? 8355839 : top[d]);
            var to = GmlRuntime.PackedColor(backstage ? 7209215 : bottom[d]);
            from.a = to.a = dim ? .5f : 1;
            if (!text.gradient || text.gradientTop != from || text.gradientBottom != to) {
                text.gradient = true; text.gradientTop = from; text.gradientBottom = to; text.SetVerticesDirty();
            }
        }
        void OnDestroy()
        {
            steam?.Dispose();
            foreach (var texture in avatarTextures.Values) Destroy(texture);
            if (jacketCrop != null) Destroy(jacketCrop);
        }
    }

    public static class WorldcrossAssets
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        public static Texture2D Texture(string name, int frame = 0)
        {
            string key = name + "_" + frame;
            if (!textures.TryGetValue(key, out var texture))
            {
                texture = new Texture2D(2, 2) { name = key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                texture.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root, "Worldcross", key + ".png")));
                textures.Add(key, texture);
            }
            return texture;
        }
    }
}
