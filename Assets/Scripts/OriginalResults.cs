using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalResults : MonoBehaviour
    {
        public GameObject view, simpleJudges, detailedJudges;
        public RawImage songWindow, judgeWindow, advancedWindow, jacket, playerClass, titleIcon, rateBacking, rateStar;
        public RawImage background, backgroundLines, pointsBoost, batteryBoost;
        public RawImage earningWindow;
        public Texture2D[] earningFrames;
        public Texture2D[] songFrames, judgeFrames, advancedFrames, boostFrames, classFrames, starFrames;
        public Texture2D lineTexture, noise;
        public Shader heatShader;
        public BitmapFont[] ratingFonts;
        public BitmapText playerName, playerTitle, title, artist, difficulty, level, rating, score, grade, record, recordLabel, gauge, extraKey;
        public BitmapText[] judges, details, statLabels, stats, earnings;
        public Button toggleJudges, toggleStats;
        public AudioSource music, sounds;
        public Image flash;
        public RawImage gaugeBar;
        public BitmapText gaugeValue;
        public RawImage[] particles;
        public Texture2D[] particleFrames;
        public GameObject multiplayerView;
        public RectTransform multiplayerRows;
        public BitmapText[] multiplayerNames, multiplayerScores;
        public BitmapText multiplayerWinner, multiplayerWins;
        public Button toggleSong;
        readonly double[] particleBirth = new double[128];
        readonly Vector2[] particleSpeeds = new Vector2[128];
        readonly System.Random particleRandom = new System.Random();
        double particleTimer, previousParticleTime;
        int nextParticle;
        WorldcrossState multiplayer;
        bool showMultiplayer;
        float multiplayerScroll;
        int songFrame;
        bool hasSong;
        CourseResult row;
        double constant, began, leadLength, flashAt = double.PositiveInfinity;
        double scoreBegan, scoreDuration, scoreFrom;
        bool autoplay, advanced, detailed, cuePlayed;
        int openedFrame;
        Texture2D loadedJacket;
        RenderTexture lineSource, lineOutput;
        Material heat;
        Material tile;
        BitmapText[] labels;
        Vector2[] earningPositions;
        Color[] earningColors;
        TextAnchor[] earningAlignments;
        Vector2 pointsBoostPosition;
        bool initialized;
        static string Number(double value, string format = "0") => value.ToString(format, CultureInfo.InvariantCulture);
        void Awake() => Initialize();
        public void Initialize()
        {
            if (initialized) return;
            OriginalUiBindings.Restore(this, "Results", view);
            foreach (var image in view.GetComponentsInChildren<RawImage>(true))
                if (image.uvRect.width == 0 || image.uvRect.height == 0)
                    image.uvRect = new Rect(0,0,1,1);
            if (gaugeBar == null) gaugeBar = view.transform.Find("ResultGaugeBar")?.GetComponent<RawImage>();
            if (gaugeValue == null) gaugeValue = view.transform.Find("ResultGaugeValue")?.GetComponent<BitmapText>();
            if (gaugeBar == null || gaugeValue == null)
                throw new InvalidDataException("The authored results gauge objects are missing.");
            toggleJudges.onClick.AddListener(() => { if (row == null) return; detailed = !detailed; PaintJudges(); });
            toggleStats.onClick.AddListener(() => { if (row == null) return; advanced = !advanced; PaintStats(); });
            toggleSong.onClick.AddListener(ToggleSong);
            labels = view.GetComponentsInChildren<BitmapText>(true);
            earningPositions = earnings.Select(label => label.rectTransform.anchoredPosition).ToArray();
            earningColors = earnings.Select(label => label.color).ToArray();
            earningAlignments = earnings.Select(label => label.alignment).ToArray();
            pointsBoostPosition = pointsBoost.rectTransform.anchoredPosition;
            foreach (var label in new[] {score, grade, record, recordLabel}) {
                if (label.GetComponent<OriginalResultOutline>() == null) {
                    var outline = label.gameObject.AddComponent<OriginalResultOutline>();
                    outline.width = label == score || label == grade ? 2 : 1;
                }
            }
            initialized = true;
        }
        public void Show(CourseResult result, Song song, ChartInfo chart, Texture2D songArt, bool isAuto,
            int previousRecord, string gaugeName, ResultReward reward, bool backstage = false, bool animate = true,
            int? gradeScore = null, double? gaugeHealth = null, double maximumHealth = 100, bool arcadeResults = false)
        {
            Initialize();
            if (result == null) throw new ArgumentNullException(nameof(result));
            double now = Time.realtimeSinceStartupAsDouble;
            bool opening = row == null || animate;
            double previousScore = row == null ? result.score : ResultsState.ScoreBetween(scoreFrom,row.score,now-scoreBegan,scoreDuration);
            row = result; constant = chart?.constant ?? 0; autoplay = isAuto;
            hasSong = song != null;
            openedFrame = Time.frameCount;
            scoreBegan = now; scoreFrom = animate ? row.score / 2d : previousScore;
            scoreDuration = opening ? 0 : 1;
            if (opening) {
                detailed = advanced = false;
                began = now;
                previousParticleTime = began; particleTimer = 0; nextParticle = 0;
                flashAt = double.PositiveInfinity; cuePlayed = true;
                multiplayer = null; showMultiplayer = false; multiplayerScroll = 0;
                for (int i=0;i<particles.Length;i++) { particles[i].gameObject.SetActive(false); particleBirth[i]=double.NegativeInfinity; }
            }
            score.text = autoplay ? "AUTO" : ResultsState.ScoreText(scoreFrom);
            int index = ResultsState.Grade(gradeScore ?? row.score);
            grade.text = ResultsState.GradeName(index);
            int[] inner = {16777215,7209215,11960319,14418175,15564799,16711858,16744406,
                16763263,9371519,8382975,8368895,8355839,8421504};
            int[] outer = {8421504,3604607,5980031,7209087,7749503,8323159,8339307,
                8348735,4685631,4158591,4151679,4145023,4802889};
            int[] shadow = {4210752,1769535,3022655,3604543,3874623,4128811,4136757,
                4141599,2309919,2046271,2042943,2039615,2171169};
            foreach (var label in new[] {score,grade,record,recordLabel}) {
                label.color = GmlRuntime.PackedColor(inner[index]);
                var outline = label.GetComponent<OriginalResultOutline>();
                outline.outlineColor = GmlRuntime.PackedColor(outer[index]);
                outline.shadowColor = GmlRuntime.PackedColor(shadow[index]);
                label.SetVerticesDirty();
            }
            record.text = previousRecord.ToString();
            recordLabel.text = LanguageService.Translate("Record");
            title.text = song?.title ?? LanguageService.Translate(row.title);
            artist.text = song?.artist ?? "";
            playerName.text = PlayerPrefs.GetString("profile.name", "A");
            difficulty.text = backstage ? "BACKSTAGE" : chart?.difficulty ?? "";
            level.text = chart?.level ?? "";
            string[] names = { "OPENING","MIDDLE","FINALE","ENCORE","BACKSTAGE","PRELUDE" };
            int frame = Array.IndexOf(names, difficulty.text);
            songFrame = frame < 0 ? 6 : frame;
            songWindow.texture = songFrames[songFrame];
            if (songArt != null) {
                if (loadedJacket != null) { Destroy(loadedJacket); loadedJacket = null; }
                jacket.texture = songArt;
            }
            else if (song != null) {
                if (loadedJacket != null) Destroy(loadedJacket);
                loadedJacket = new Texture2D(2, 2) { filterMode = FilterMode.Bilinear };
                string path = Path.Combine(ContentFiles.Root, "Library", song.art);
                if (!File.Exists(path)) path = Path.Combine(ContentFiles.Root, "Library/Art/generic.png");
                if (!loadedJacket.LoadImage(File.ReadAllBytes(path)))
                    throw new InvalidDataException("Unable to decode results jacket: " + path);
                jacket.texture = loadedJacket;
            }
            else jacket.texture = null;
            jacket.enabled = true;
            jacket.color = Color.white;
            jacket.uvRect = new Rect(0, 0, 1, 1);
            jacket.gameObject.SetActive(song != null);
            playerClass.texture = classFrames[Mathf.Clamp(PlayerPrefs.GetInt("profile.highest_class", 0),0,13)];
            var info = OriginalMenuData.Load().ratingClasses.Last(item => RatingProfile.Display >= item.threshold);
            rating.font = ratingFonts[info.font];
            rating.text = Number(RatingProfile.Display,"0.000");
            rateBacking.texture = starFrames[info.font * 6 + 5];
            rateStar.texture = starFrames[info.font * 6 + info.plus];
            var titles = JsonUtility.FromJson<ProfileTitles>(File.ReadAllText(
                Path.Combine(ContentFiles.Root,"Rating/titles.json"))).titles;
            var profileTitle = titles.FirstOrDefault(item => item.key == PlayerPrefs.GetString("profile.selected_title","default")) ?? titles[0];
            titleIcon.texture = ProfileAssets.Title(profileTitle.sprite);
            titleIcon.rectTransform.sizeDelta = new Vector2(titleIcon.texture.width,titleIcon.texture.height);
            playerTitle.text = profileTitle.drawName ? profileTitle.Name(PlayerPrefs.GetInt("profile.soundscan_medals",0)) : "";
            gauge.text = gaugeName;
            gaugeBar.gameObject.SetActive(gaugeHealth.HasValue);
            gaugeValue.gameObject.SetActive(gaugeHealth.HasValue);
            if (gaugeHealth.HasValue) {
                gaugeBar.rectTransform.sizeDelta = new Vector2((float)(65*gaugeHealth.Value/Math.Max(1,maximumHealth)),10);
                gaugeValue.text = Number(gaugeHealth.Value);
            }
            earnings[0].text = Number(reward.pointsBase);
            earnings[1].text = reward.points.ToString();
            earnings[2].text = Number(reward.batteryBase);
            earnings[3].text = reward.battery.ToString();
            earningWindow.texture = earningFrames[0];
            for (int i=0;i<earnings.Length;i++) {
                earnings[i].gameObject.SetActive(true);
                earnings[i].rectTransform.anchoredPosition = earningPositions[i];
                earnings[i].color = earningColors[i];
                earnings[i].alignment = earningAlignments[i];
            }
            pointsBoost.gameObject.SetActive(true); batteryBoost.gameObject.SetActive(true);
            pointsBoost.rectTransform.anchoredPosition = pointsBoostPosition;
            pointsBoost.texture = boostFrames[reward.pointsMultiplier > 1 ? 1 : 0];
            batteryBoost.texture = boostFrames[reward.batteryMultiplier > 1 ? 3 : 2];
            PaintJudges(); PaintStats(); PaintSong();
            FitLanguageLabels();
            if (animate) { StartMusic(arcadeResults); scoreDuration = leadLength; }
            else if (opening) score.text = autoplay ? "AUTO" : ResultsState.ScoreText(row.score);
        }
        public void ShowSoundscan(GmlObject result, GmlRuntime original)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            bool arcade = GmlRuntime.Number(GmlRuntime.Member(original.global,"last_soundscan_map")) == 102;
            earningWindow.texture = earningFrames[2];
            foreach (var label in earnings) label.gameObject.SetActive(false);
            void Put(int index, string value, float x, float y, TextAnchor align, Color color)
            {
                var label = earnings[index];
                float width = label.rectTransform.sizeDelta.x;
                float offset = align == TextAnchor.UpperRight ? width : align == TextAnchor.UpperCenter ? width/2 : 0;
                label.rectTransform.anchoredPosition = new Vector2(227+x-offset,-49-y);
                label.alignment = align; label.color = color; label.text = value;
                label.gameObject.SetActive(true);
            }
            string Value(string key) => Number(Math.Abs(GmlRuntime.Number(GmlRuntime.Member(result,key))));
            var green = new Color(0,1,33/255f,1);
            Put(1,Value(arcade ? "base_ep" : "final_ep"),86,19,TextAnchor.UpperRight,green);
            pointsBoost.gameObject.SetActive(!arcade); batteryBoost.gameObject.SetActive(false);
            if (!arcade) {
                Put(0,Value("base_ep"),23,14,TextAnchor.UpperCenter,new Color(0,127/255f,14/255f,1));
                Put(2,Number(GmlRuntime.Number(GmlRuntime.Member(original.global,"soundscan_multiplier"))*100)+"%",
                    43,24,TextAnchor.UpperRight,green);
                pointsBoost.texture = boostFrames[GmlRuntime.Number(GmlRuntime.Member(original.global,"soundscan_boosting")) > 0 ? 5 : 4];
                pointsBoost.rectTransform.anchoredPosition = new Vector2(231,-73);
            }
        }
        public void SetMultiplayer(WorldcrossState state)
        {
            Initialize();
            multiplayer = state; showMultiplayer = state != null; multiplayerScroll = 0;
            PaintSong();
        }
        void ToggleSong()
        {
            if (multiplayer == null) return;
            showMultiplayer = !showMultiplayer; PaintSong();
        }
        void PaintSong()
        {
            bool visible = multiplayer != null && showMultiplayer;
            multiplayerView.SetActive(visible);
            toggleSong.gameObject.SetActive(multiplayer != null);
            jacket.gameObject.SetActive(!visible && hasSong);
            difficulty.gameObject.SetActive(!visible);
            level.gameObject.SetActive(!visible);
            songWindow.texture = songFrames[visible ? 7 : songFrame];
            if (!visible) return;
            for (int i=0;i<multiplayerNames.Length;i++) {
                bool active = i < multiplayer.members.Count;
                multiplayerNames[i].transform.parent.gameObject.SetActive(active);
                if (!active) continue;
                var member = multiplayer.members[i];
                multiplayerNames[i].text = Truncate(multiplayerNames[i],member.name,96);
                multiplayerScores[i].text = ResultsState.GroupedScore(member.score);
            }
            multiplayerWinner.text = Truncate(multiplayerWinner,multiplayer.winner,96);
            multiplayerWins.text = LanguageService.Translate("wins!");
            FitLanguageLabels();
        }
        void FitLanguageLabels()
        {
            foreach (var label in labels)
                label.fitHeight = label.text.Any(ch => ch>127 && !label.font.TryGet(ch,out _));
        }
        static string Truncate(BitmapText label, string value, float width)
        {
            if (label.Width(value)<=width) return value;
            int length=value.Length;
            while (length>0 && label.Width(value.Substring(0,length)+"...")>width) length--;
            return value.Substring(0,length)+"...";
        }
        void PaintJudges()
        {
            simpleJudges.SetActive(!detailed); detailedJudges.SetActive(detailed);
            judgeWindow.texture = judgeFrames[detailed ? 1 : 0];
            int[] values = {row.counts[0]+row.counts[1],row.counts[2],row.counts[3],row.counts[4],row.early,row.late};
            for (int i=0;i<values.Length;i++) judges[i].text = values[i].ToString();
            for (int i=0;i<details.Length;i++) details[i].text = (row.detailedCounts?[i] ?? 0).ToString();
        }
        void PaintStats()
        {
            advancedWindow.texture = advancedFrames[advanced ? 1 : 0];
            int lamp = row.counts[4] == 0 ? row.counts[2]+row.counts[3] == 0 ? 2 : 1 : 0;
            string[] labels = advanced ? new[] {"Rating","EX Rating","Mean","Std Dev"} :
                new[] {"EX Score","EX Grade","Max Combo",""};
            string[] values = advanced ? new[] {
                Number(Math.Round(row.resultRating ?? RatingState.Normal(row.score,constant,lamp)*1000,MidpointRounding.AwayFromZero)),
                Number(Math.Round(row.resultExRating ?? Math.Max(0,RatingState.Ex(row.noteCount == 0 ? 0 : row.exScore/(row.noteCount*3d),constant)*1000),MidpointRounding.AwayFromZero)),
                Number(row.delay,"0.00")+"ms", Number(row.deviation,"0.00")+"ms" } :
                new[] {row.exScore.ToString(),SongSelection.ExGrade(row.noteCount == 0 ? 0 : row.exScore/(row.noteCount*3d)),
                    row.maxCombo.ToString(),LanguageService.Translate("Extra")};
            for (int i=0;i<4;i++) { statLabels[i].text=LanguageService.Translate(labels[i]); stats[i].text=values[i]; }
            extraKey.gameObject.SetActive(!advanced);
            FitLanguageLabels();
        }
        void StartMusic(bool arcade)
        {
            var lead = FmodAudio.Original("_2024resultsleadin");
            var loop = FmodAudio.Original(arcade ? "arcade_results_loop" : "_2024results");
            leadLength = lead.length;
            var player = FmodAudio.For(music);
            player.StopAll(); player.volume = OriginalOptions.Get(6)/100;
            double dsp = FmodAudio.DspTime;
            began = scoreBegan = Time.realtimeSinceStartupAsDouble;
            previousParticleTime = began;
            player.PlayOriginal("_2024resultsleadin");
            player.clip = loop;
            player.loop = true; player.PlayScheduled(dsp + leadLength);
            flashAt = began + leadLength;
            cuePlayed = false;
        }
        void Update()
        {
            if (view == null || !view.activeInHierarchy || row == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            UpdateParticles(now);
            if (!autoplay) score.text = ResultsState.ScoreText(ResultsState.ScoreBetween(scoreFrom,row.score,now-scoreBegan,scoreDuration));
            if (!cuePlayed && now >= flashAt) {
                cuePlayed = true;
                FmodAudio.For(sounds).PlayOriginal("sfx_songsel_beginsong",OriginalOptions.Get(6)/100);
            }
            flash.color = new Color(1,1,1,now < flashAt ? 0 : (float)Math.Max(0,1-(now-flashAt)*80/60));
            if (Time.frameCount <= openedFrame) return;
            if (MobileInput.GetKeyDown(KeyCode.LeftShift) || MobileInput.GetKeyDown(KeyCode.RightShift)) { detailed = !detailed; PaintJudges(); }
            if (MobileInput.GetKeyDown(KeyCode.Tab)) { advanced = !advanced; PaintStats(); }
            if (multiplayer != null) {
                if (MobileInput.GetKeyDown(KeyCode.LeftControl) || MobileInput.GetKeyDown(KeyCode.RightControl)) ToggleSong();
                if (showMultiplayer) {
                    float motion = (MobileInput.GetKey(KeyCode.DownArrow) ? 1 : 0) - (MobileInput.GetKey(KeyCode.UpArrow) ? 1 : 0);
                    float wheel = RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)toggleSong.transform,Input.mousePosition) ? Input.mouseScrollDelta.y : 0;
                    multiplayerScroll = Mathf.Clamp(multiplayerScroll + motion*84*Time.unscaledDeltaTime-wheel*21,
                        0,Mathf.Max(0,multiplayer.members.Count*21-100));
                    multiplayerRows.anchoredPosition = new Vector2(0,multiplayerScroll);
                }
            }
        }
        void UpdateParticles(double now)
        {
            double elapsed = Math.Max(0,now-previousParticleTime);
            previousParticleTime = now;
            for (int i=0;i<particles.Length;i++) {
                double age = now-particleBirth[i];
                if (age>=2) { particles[i].gameObject.SetActive(false); continue; }
                var rect = particles[i].rectTransform;
                rect.anchoredPosition += particleSpeeds[i]*(float)(elapsed*60);
                var position = rect.anchoredPosition;
                if (position.x < -50 || position.x > 370 || position.y > 50 || position.y < -230) {
                    particleBirth[i] = double.NegativeInfinity;
                    particles[i].gameObject.SetActive(false);
                    continue;
                }
                particles[i].color = new Color(1,1,1,(float)(1-age*.5));
            }
            int intensity = Mathf.RoundToInt(OriginalOptions.Get(8));
            if (intensity==0) return;
            particleTimer += elapsed*60;
            while (particleTimer>=2) {
                particleTimer-=2;
                Vector2 position = new Vector2(particleRandom.Next(321),-particleRandom.Next(181));
                int count = (int)Math.Ceiling(1d/intensity+1);
                for (int i=0;i<count;i++) {
                    int slot = nextParticle++%particles.Length;
                    var particle = particles[slot];
                    particleBirth[slot]=now;
                    particleSpeeds[slot]=new Vector2((float)(particleRandom.NextDouble()*2-1)*1.5f,
                        -(float)(particleRandom.NextDouble()*2-1)*1.5f);
                    particle.rectTransform.anchoredPosition=position;
                    particle.texture=particleFrames[particleRandom.Next(particleFrames.Length)];
                    particle.color=Color.white; particle.gameObject.SetActive(true);
                }
            }
        }
        void LateUpdate()
        {
            if (view == null || !view.activeInHierarchy || row == null) return;
            if (lineSource == null) {
                lineTexture.wrapMode = TextureWrapMode.Repeat;
                lineSource = new RenderTexture(320,180,0,RenderTextureFormat.ARGB32) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                lineOutput = new RenderTexture(320,180,0,RenderTextureFormat.ARGB32) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                lineSource.Create(); lineOutput.Create();
                heat = new Material(heatShader);
                tile = new Material(Shader.Find("Vivid/WorldcrossTile"));
                heat.SetFloat("_BlitSource",1); heat.SetFloat("_GmlSrc",1); heat.SetFloat("_GmlDst",0);
                heat.SetVector("gm_pSurfaceDimensions",new Vector4(320,180,0,0));
                heat.SetVector("gm_pSurfaceTexelSize",new Vector4(1f/320,1f/180,0,0));
                heat.SetTexture("g_DistortTexture",noise);
                OriginalFilterMetadata.ConfigureSampler("_filter_heathaze","g_DistortTexture",noise);
                heat.SetVector("g_DistortTextureTexelSize",new Vector4(1f/noise.width,1f/noise.height,0,0));
                heat.SetVector("g_Distort1Scale",new Vector4(100,100,0,0));
                heat.SetVector("g_Distort2Scale",new Vector4(15,15,0,0));
                heat.SetFloat("g_Distort1Amount",15); heat.SetFloat("g_Distort2Amount",0);
                heat.SetFloat("g_ChromaSpreadAmount",10); heat.SetFloat("g_CamOffsetScale",10);
                backgroundLines.texture=lineOutput;
            }
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble-began);
            tile.SetVector("_Window",new Vector4(320f/lineTexture.width,180f/lineTexture.height,
                elapsed*60/lineTexture.width,-elapsed*60/lineTexture.height));
            tile.SetFloat("_TileX",1); tile.SetFloat("_TileY",1);
            Graphics.Blit(lineTexture,lineSource,tile);
            heat.SetFloat("g_Distort1Speed",OriginalFilterMetadata.Value("_filter_heathaze","g_Distort1Speed",.036f,elapsed));
            Graphics.Blit(lineSource,lineOutput,heat);
        }
        public void Stop()
        {
            FmodAudio.StopAll(music); FmodAudio.StopAll(sounds);
            row = null; multiplayer = null; flashAt = double.PositiveInfinity; cuePlayed = true; flash.color = Color.clear;
        }
        void OnDestroy()
        {
            if (loadedJacket != null) Destroy(loadedJacket);
            if (heat != null) Destroy(heat);
            if (tile != null) Destroy(tile);
            foreach (var texture in new[] {lineSource,lineOutput})
                if (texture != null) { texture.Release(); Destroy(texture); }
        }
    }
}
