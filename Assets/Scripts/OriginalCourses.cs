using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalCourses : MonoBehaviour
    {
        public GameObject view, options, hud, failed, resultControls, summary;
        public RectTransform[] cards;
        public CanvasGroup[] cardOpacity;
        public Button[] cardButtons;
        public RawImage[] cardImages, jackets, backgrounds;
        public BitmapText[] cardNames, cardScores, cardGrades, trackNames, trackDifficulties;
        public BitmapText title, high, life, regen;
        public BitmapText[] lifeLabels, lossLabels, losses;
        public Button back, regularTab, horizonTab, confirm, cancel;
        public RectTransform optionPanel, optionContent;
        public RawImage optionCursor;
        public Button[] optionButtons, decrease, increase;
        public BitmapText[] optionLabels, optionValues;
        public BitmapText beginLabel, health;
        public RawImage gaugeInner;
        public RectTransform failedLabel;
        public Button previousResult, nextResult;
        public BitmapText resultPage;
        public BitmapText[] summaryTitles, summaryScores;
        public AudioSource music;
        public Action<CourseDefinition> SelectedCourse;
        public Action Back, Begin, Cancel;
        public Action<int, int> ChangeOption;
        public Action<int> ResultPageChanged;
        public Func<CourseTrack, Song> SongFor;
        public Func<CourseTrack, ChartInfo> ChartFor;
        public Func<CourseTrack, Texture> JacketFor;
        public Func<CourseTrack, bool> IsBackstage;
        CourseLibrary library;
        CourseDefinition[] regular, horizon, all;
        int index, optionIndex, openedFrame;
        bool horizonOn, confirming, closing;
        double confirmAt, failedAt;
        double resultCueAt = double.PositiveInfinity;
        float panelScroll;
        public CourseDefinition Current => (horizonOn ? horizon : regular)[index];
        public bool IsConfirming => confirming;
        public bool Interactive { get; set; }
        readonly Color[] difficultyTop = { GmlRuntime.PackedColor(16776960), GmlRuntime.PackedColor(16749568),
            GmlRuntime.PackedColor(27391), GmlRuntime.PackedColor(16711858), GmlRuntime.PackedColor(14418175) };
        readonly Color[] difficultyBottom = { GmlRuntime.PackedColor(2227968), GmlRuntime.PackedColor(16721408),
            GmlRuntime.PackedColor(255), GmlRuntime.PackedColor(16711752), GmlRuntime.PackedColor(7209215) };
        public void Initialize()
        {
            if (library != null) return;
            OriginalUiBindings.Restore(this, "Courses", view);
            library = JsonUtility.FromJson<CourseLibrary>(File.ReadAllText(
                Path.Combine(ContentFiles.Root, "Courses/courses.json")));
            for (int i = 0; i < cardButtons.Length; i++) {
                int row = i;
                cardButtons[i].onClick.AddListener(() => ClickCard(row));
            }
            back.onClick.AddListener(() => { if (Interactive) Back?.Invoke(); });
            regularTab.onClick.AddListener(() => SetColumn(false));
            horizonTab.onClick.AddListener(() => SetColumn(true));
            confirm.onClick.AddListener(() => { if (Interactive && confirming) Begin?.Invoke(); });
            cancel.onClick.AddListener(() => { if (Interactive && confirming) Cancel?.Invoke(); });
            for (int i = 0; i < optionButtons.Length; i++) {
                int row = i;
                optionButtons[i].onClick.AddListener(() => Change(row, 1));
                decrease[i].onClick.AddListener(() => Change(row, -1));
                increase[i].onClick.AddListener(() => Change(row, 1));
            }
            previousResult.onClick.AddListener(() => ResultPageChanged?.Invoke(-1));
            nextResult.onClick.AddListener(() => ResultPageChanged?.Invoke(1));
        }
        public void Show()
        {
            Initialize();
            StopResultsMusic();
            double rating = RatingProfile.Stored;
            int deaths = PlayerPrefs.GetInt("profile.scarlet_deaths", 0);
            all = library.courses.Select(course => course.ForProfile(rating, deaths)).ToArray();
            regular = library.regular.Select(id => all.First(course => course.id == id)).ToArray();
            horizon = library.horizon.Select(id => all.First(course => course.id == id)).ToArray();
            index = Mathf.Clamp(index, 0, (horizonOn ? horizon : regular).Length - 1);
            confirming = closing = false; options.SetActive(false);
            failed.SetActive(false); Interactive = true; openedFrame = Time.frameCount;
            back.gameObject.SetActive(true);
            for (int i = 0; i < all.Length; i++) {
                cardNames[i].text = LocalName(all[i].name);
                cardScores[i].text = PlayerPrefs.GetInt("course.score." + all[i].id, 0).ToString();
                cardGrades[i].text = RhythmApp.Grade(PlayerPrefs.GetInt("course.score." + all[i].id, 0) / all[i].songs.Length);
                for (int j = 0; j < 4; j++) {
                    jackets[i * 4 + j].gameObject.SetActive(j < all[i].songs.Length);
                    if (j < all[i].songs.Length) jackets[i * 4 + j].texture = JacketFor(all[i].songs[j]);
                }
            }
            Refresh();
            SampleCards(1);
        }
        static string LocalName(string name)
        {
            if (name.StartsWith("Class ", StringComparison.Ordinal))
                return LanguageService.Translate("Class") + " " + name.Substring(6);
            if (name.StartsWith("Horizon Class ", StringComparison.Ordinal))
                return "Horizon " + LanguageService.Translate("Class") + " " + name.Substring(14);
            return LanguageService.Translate(name);
        }
        void ClickCard(int row)
        {
            if (!Interactive || confirming || row < 0 || row >= all.Length) return;
            var course = all[row];
            var column = course.horizon ? horizon : regular;
            int target = Array.IndexOf(column, course);
            if (horizonOn == course.horizon && index == target) OpenConfirmation();
            else { horizonOn = course.horizon; index = target; Refresh(); CursorSound(); }
        }
        void SetColumn(bool value)
        {
            if (!Interactive || confirming || horizonOn == value) return;
            horizonOn = value;
            index = Math.Min(index, (horizonOn ? horizon : regular).Length - 1);
            Refresh(); CursorSound();
        }
        void Move(int delta, bool wrap)
        {
            var column = horizonOn ? horizon : regular;
            int target = wrap ? (index + delta + column.Length) % column.Length : Mathf.Clamp(index + delta, 0, column.Length - 1);
            if (index == target) return;
            index = target; Refresh(); CursorSound();
        }
        void CursorSound() => FmodAudio.For(music).PlayOriginal("sfx_songsel_cursor", OriginalOptions.Get(7) / 100);
        public void OpenConfirmation()
        {
            if (!Interactive || confirming) return;
            confirming = true; closing = false;
            confirmAt = Time.realtimeSinceStartupAsDouble; openedFrame = Time.frameCount; optionIndex = 0;
            options.SetActive(true);
            back.gameObject.SetActive(false);
            string[] labels = { "Note Sounds", "Top Display", "Scroll Speed", "Mirror Mode", "Boost Type" };
            for (int i = 0; i < labels.Length; i++) optionLabels[i].text = LanguageService.Translate(labels[i]);
            beginLabel.text = LanguageService.Translate("BEGIN SONG");
            FmodAudio.For(music).PlayOriginal("sfx_songsel_select", OriginalOptions.Get(7) / 100);
            SelectedCourse?.Invoke(Current);
        }
        public void CloseConfirmation()
        {
            if (!confirming) return;
            closing = true; confirmAt = Time.realtimeSinceStartupAsDouble;
            openedFrame = Time.frameCount;
        }
        public void SetValues(string[] values)
        {
            for (int i = 0; i < optionValues.Length; i++) { optionValues[i].text = values[i]; FitLanguage(optionValues[i]); }
        }
        void Change(int row, int delta)
        {
            if (!Interactive || !confirming || closing) return;
            optionIndex = row; ChangeOption?.Invoke(row + 1, delta);
        }
        void Refresh()
        {
            title.text = LocalName(Current.name);
            high.text = LanguageService.Translate("HIGH") + ": " + PlayerPrefs.GetInt("course.score." + Current.id, 0);
            for (int i = 0; i < all.Length; i++) {
                bool selected = all[i] == Current;
                cardImages[i].texture = CourseAssets.Texture("sp_courseselect_course", selected ? 1 : 0);
                cardNames[i].color = selected ? Color.black : Color.white;
            }
            for (int i = 0; i < 4; i++) {
                bool visible = i < Current.songs.Length;
                trackNames[i].gameObject.SetActive(visible);
                trackDifficulties[i].gameObject.SetActive(visible && !horizonOn);
                if (!visible) continue;
                var track = Current.songs[i];
                var song = SongFor(track);
                var chart = ChartFor(track);
                string name = song.ForChart(chart).title;
                int diff = track.difficulty;
                bool backstage = IsBackstage(track);
                int color = backstage ? 4 : diff;
                trackNames[i].text = name;
                trackNames[i].gradient = horizonOn;
                trackNames[i].gradientTop = difficultyTop[color]; trackNames[i].gradientBottom = difficultyBottom[color];
                trackNames[i].rectTransform.sizeDelta = new Vector2(horizonOn ? 125 : 200, 10);
                trackDifficulties[i].text = (backstage ? "BACKSTAGE" : chart.difficulty) + " " +
                    LanguageService.Translate("Level") + " " + chart.level;
                trackDifficulties[i].gradient = true;
                trackDifficulties[i].gradientTop = difficultyTop[color];
                trackDifficulties[i].gradientBottom = difficultyBottom[color];
            }
            foreach (var label in lifeLabels) label.gameObject.SetActive(horizonOn);
            lifeLabels[0].text = LanguageService.Translate("Course Life");
            lifeLabels[1].text = LanguageService.Translate(Current.id == "scarlettrial2" ? "Deaths" : "Regen/Song");
            life.text = Current.life.ToString("0.##", CultureInfo.InvariantCulture);
            regen.text = Current.id == "scarlettrial2" ? PlayerPrefs.GetInt("profile.scarlet_deaths", 0).ToString() :
                Current.regen.ToString("0.##", CultureInfo.InvariantCulture);
            life.gameObject.SetActive(horizonOn); regen.gameObject.SetActive(horizonOn);
            for (int i = 0; i < 4; i++) {
                lossLabels[i].gameObject.SetActive(horizonOn); losses[i].gameObject.SetActive(horizonOn);
                losses[i].text = (-Current.losses[i]).ToString("0.##", CultureInfo.InvariantCulture);
            }
            foreach (var label in view.GetComponentsInChildren<BitmapText>(true)) FitLanguage(label);
        }
        static void FitLanguage(BitmapText label) => label.fitHeight = label.text.Any(ch => ch > 127 && !label.font.TryGet(ch, out _));
        void SampleCards(float blend)
        {
            float offset = confirming ? 56 * Mathf.Pow(Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - confirmAt) * 2), 2) : 0;
            if (confirming && !closing) offset = 56 * (1 - Mathf.Pow(1 - Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - confirmAt) * 2), 2));
            if (closing) offset = 56 * (1 - Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - confirmAt) * 2));
            for (int i = 0; i < all.Length; i++) {
                var course = all[i];
                int position = Array.IndexOf(course.horizon ? horizon : regular, course);
                var target = new Vector2(58 + 210 * ((course.horizon ? 1 : 0) - (horizonOn ? 1 : 0)) -
                    (course == Current ? offset : 0), -(51 + 50 * (position - index)));
                cards[i].anchoredPosition = Vector2.Lerp(cards[i].anchoredPosition, target, blend);
                cardOpacity[i].alpha = Mathf.Lerp(cardOpacity[i].alpha, course.horizon == horizonOn ? 1 : .5f, blend);
            }
        }
        void Update()
        {
            if (library == null || all == null) return;
            if (view.activeSelf) {
                float blend = 1 - Mathf.Pow(.9f, Time.unscaledDeltaTime * 60);
                SampleCards(blend);
                double time = Time.realtimeSinceStartupAsDouble;
                for (int i = 0; i < backgrounds.Length; i++) {
                    var texture = backgrounds[i].texture;
                    texture.wrapMode = TextureWrapMode.Repeat;
                    backgrounds[i].uvRect = new Rect((float)(time * 60 / texture.width), 1 - 180f / texture.height -
                        (i == 1 ? (float)(time * 60 / texture.height) : 0), 320f / texture.width, 180f / texture.height);
                }
                if (confirming) {
                    float progress = Mathf.Clamp01((float)(time - confirmAt) * 2);
                    float x = closing ? Mathf.Lerp(204, 320, progress * progress) :
                        Mathf.Lerp(320, 204, 1 - (1 - progress) * (1 - progress));
                    optionPanel.anchoredPosition = new Vector2(x, -27);
                    panelScroll = Mathf.Lerp(panelScroll, Mathf.Clamp(22 * (optionIndex - 2), 0, 2), blend);
                    optionContent.anchoredPosition = new Vector2(0, panelScroll);
                    optionCursor.rectTransform.anchoredPosition = new Vector2(2, -(optionIndex * 22 + (optionIndex == 5 ? 1 : 12)));
                    if (closing && progress >= 1) {
                        closing = confirming = false; options.SetActive(false); back.gameObject.SetActive(true);
                    }
                }
                if (!Interactive || closing || Time.frameCount <= openedFrame) return;
                if (confirming) {
                    int step = MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
                    if (Input.mouseScrollDelta.y != 0) step = Input.mouseScrollDelta.y > 0 ? -1 : 1;
                    if (step != 0) { optionIndex = (optionIndex + step + 6) % 6; CursorSound(); }
                    int delta = MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
                    if (delta != 0 && optionIndex < 5) Change(optionIndex, delta);
                    if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Begin?.Invoke();
                    if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Cancel?.Invoke();
                }
                else {
                    if (MobileInput.GetKeyDown(KeyCode.LeftArrow) || MobileInput.GetKeyDown(KeyCode.RightArrow)) SetColumn(!horizonOn);
                    if (MobileInput.GetKeyDown(KeyCode.UpArrow)) Move(-1, true);
                    else if (MobileInput.GetKeyDown(KeyCode.DownArrow)) Move(1, true);
                    if (Input.mouseScrollDelta.y != 0) Move(Input.mouseScrollDelta.y > 0 ? -1 : 1, false);
                    if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) OpenConfirmation();
                    if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Back?.Invoke();
                }
            }
            if (failed.activeSelf) {
                float scale = Mathf.Lerp(.8f, 1, OriginalSongTransition.OutExpo(
                    Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble - failedAt) * 2)));
                failedLabel.localScale = Vector3.one * scale;
            }
            if (resultControls.activeInHierarchy && Time.realtimeSinceStartupAsDouble >= resultCueAt) {
                resultCueAt = double.PositiveInfinity;
                FmodAudio.For(music).PlayOriginal("sfx_songsel_beginsong", OriginalOptions.Get(6) / 100);
            }
        }
        public void SetHealth(CourseRun run)
        {
            health.text = Math.Ceiling(run.Health).ToString(CultureInfo.InvariantCulture);
            gaugeInner.rectTransform.localScale = new Vector3(1, (float)(run.Health / run.Maximum), 1);
        }
        public void Fail()
        {
            failedAt = Time.realtimeSinceStartupAsDouble;
            failed.SetActive(true);
            FmodAudio.For(music).PlayOriginal("sfx_failsong", OriginalOptions.Get(7) / 100);
        }
        public void ShowResultPage(CourseRun run, int page)
        {
            resultPage.text = page == run.results.Count ? LanguageService.Translate("Overall") :
                (page + 1) + "/" + run.course.songs.Length;
            previousResult.interactable = page > 0;
            nextResult.interactable = page < run.results.Count;
            summary.SetActive(page == run.results.Count);
            for (int i = 0; i < summaryTitles.Length; i++) {
                summaryTitles[i].gameObject.SetActive(i < run.results.Count);
                summaryScores[i].gameObject.SetActive(i < run.results.Count);
                if (i >= run.results.Count) continue;
                summaryTitles[i].text = run.results[i].title;
                summaryScores[i].text = run.results[i].score.ToString();
            }
        }
        public void PlayResultsMusic()
        {
            var leadIn = FmodAudio.Original("_2024resultsleadin");
            var source = FmodAudio.For(music);
            source.volume = OriginalOptions.Get(6) / 100;
            source.PlayOriginal("_2024resultsleadin");
            source.clip = FmodAudio.Original("_2024results");
            source.loop = true; source.volume = OriginalOptions.Get(6) / 100;
            source.PlayScheduled(FmodAudio.DspTime + leadIn.length);
            resultCueAt = Time.realtimeSinceStartupAsDouble + leadIn.length;
        }
        public void StopResultsMusic()
        {
            FmodAudio.For(music).StopAll();
            resultCueAt = double.PositiveInfinity;
            FmodAudio.For(music).volume = 1;
        }
    }
    public static class CourseAssets
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        public static Texture2D Texture(string name, int frame = 0)
        {
            string key = name + "_" + frame;
            if (!textures.TryGetValue(key, out var texture)) {
                texture = new Texture2D(2, 2) { name = key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                texture.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root, "Courses", key + ".png")));
                textures.Add(key, texture);
            }
            return texture;
        }
    }
}
