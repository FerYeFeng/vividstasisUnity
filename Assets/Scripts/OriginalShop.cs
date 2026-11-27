using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalShop : MonoBehaviour
    {
        public GameObject view, songsView, outfitsView, dailyView, dailyOffer, clickerView;
        public RectTransform[] cards;
        public CanvasGroup[] cardOpacity;
        public Button[] cardButtons, tabs, upgradeButtons;
        public BitmapText[] cardTitles, cardDetails, levels, upgradeLabels;
        public RawImage jacket, outfit, dailyJacket, tori, clickerPanel, clickerCursor, progress;
        public RawImage checker, gradient, alreadyOwn;
        public RawImage[] jacketFrames, particles;
        public BitmapText title, nextTab, money, dailyPrice, dailyDiscount;
        public BitmapText power, multiplier, clickerScore, upgradeLevel, upgradeProgress, donateLabel;
        public Button back, pet, offer, donateLess, donateMore, upgradeConfirm, upgradeBack;
        public GameObject options;
        public CanvasGroup optionOpacity;
        public RectTransform optionContent;
        public RawImage optionCursor, difficultyFrame, songStrip;
        public BitmapText[] optionLabels, optionValues, songLabels, songDetails, difficultyLabels, difficultyLevels, difficultyScores, difficultyGrades;
        public Button[] optionButtons, decrease, increase, difficultyButtons;
        public Button confirm, cancel;
        public BitmapText beginLabel;
        public Action<int,int> ChangeOption;
        public Action<int> ChooseDifficulty;
        public Action Begin, Cancel;
        public AudioSource music, preview, effects;
        public Func<string, Song> SongFor;
        public Func<string, Texture2D> JacketFor;
        public Func<string,bool> IsBackstage;
        public Action<string> PlaySong;
        public Action Back;
        public bool Interactive;
        ShopLibrary library;
        ToriClicker clicker;
        int tab, songIndex, outfitIndex, selectedUpgrade, upgradePage, openedFrame, dailyIndex, discount;
        bool clickerActive;
        double changedAt, selectionAt, feedbackAt = double.NegativeInfinity, petAt = double.NegativeInfinity, heldAt;
        double donation, particleClock, heldRemainder;
        float songsOffset, outfitsOffset, songFrom, outfitFrom, tabOffset, jacketOffset, petRotation, donateTicks;
        Color colorFrom, colorTarget;
        readonly Color[] colors = { new Color(0,123/255f,1), new Color(1,0,106/255f), new Color(0,1,153/255f) };
        readonly float[] particleAlpha = new float[96];
        readonly Vector2[] particleVelocity = new Vector2[96];
        int particleNext;
        bool pointerHeld;
        double confirmationAt;
        int optionIndex;
        float optionScroll;
        bool optionsClosing;
        Action confirmationClosed;
        Texture2D stripArt, stripTexture;
        static string Local(string text) => LanguageService.Translate(text);
        static string Number(double number) => number.ToString("0", CultureInfo.InvariantCulture);
        static double Read(string key, double fallback) => double.TryParse(PlayerPrefs.GetString(key, ""),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : fallback;
        static void Write(string key, double value) => PlayerPrefs.SetString(key, value.ToString("R", CultureInfo.InvariantCulture));
        double Points => Read("profile.money", 0);
        double Battery => Read("profile.battery", 0);
        public void Initialize()
        {
            OriginalUiBindings.Restore(this, "Shop", view);
            library = JsonUtility.FromJson<ShopLibrary>(File.ReadAllText(
                Path.Combine(ContentFiles.Root, "Shop/shop.json")));
            string savedClicker = PlayerPrefs.GetString("shop.clicker", "");
            clicker = string.IsNullOrEmpty(savedClicker) ? new ToriClicker() : JsonUtility.FromJson<ToriClicker>(savedClicker);
            if (clicker.powerLevel < 1) clicker.powerLevel = 1;
            if (clicker.multiLevel < 1) clicker.multiLevel = 1;
            if (clicker.ascension < 1) clicker.ascension = 1;
            for (int i = 0; i < cardButtons.Length; i++) {
                int index = i;
                cardButtons[i].onClick.AddListener(() => ClickCard(index));
            }
            for (int i = 0; i < tabs.Length; i++) {
                int direction = i == 0 ? -1 : 1; tabs[i].onClick.AddListener(() => SetTab((tab+direction+3)%3));
            }
            for (int i = 0; i < upgradeButtons.Length; i++) {
                int index = i;
                upgradeButtons[i].onClick.AddListener(() => OpenUpgrade(index));
            }
            back.onClick.AddListener(GoBack);
            var trigger = pet.gameObject.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => {
                if (Interactive) { pointerHeld = true; heldAt = Time.realtimeSinceStartupAsDouble; Pet(); }
            });
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => pointerHeld = false);
            trigger.triggers.Add(down); trigger.triggers.Add(up);
            offer.onClick.AddListener(OwnedFeedback);
            donateLess.onClick.AddListener(() => AdjustDonation(-1));
            donateMore.onClick.AddListener(() => AdjustDonation(1));
            upgradeConfirm.onClick.AddListener(ConfirmUpgrade);
            upgradeBack.onClick.AddListener(() => { upgradePage = 0; Refresh(); });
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
            checker.texture.wrapMode = TextureWrapMode.Repeat;
            colorFrom = colorTarget = colors[0];
        }
        public void Show()
        {
            Interactive = true;
            openedFrame = Time.frameCount;
            pointerHeld = false;
            view.SetActive(true);
            upgradePage = 0;
            options.SetActive(false);
            optionsClosing = false;
            // Preserve unlocked content without inventing a purchase or spending profile money.
            for (int i = 0; i < library.songs.Length; i++) cardTitles[i].text = Local("Already unlocked!");
            for (int i = 0; i < library.outfits.Length; i++) {
                cardTitles[library.songs.Length+i].text = LocalOutfit(library.outfits[i].title);
                cardDetails[library.songs.Length+i].text = Local("Unlocked!");
            }
            PickDaily();
            RefreshSelection(false);
            var source = FmodAudio.For(music);
            source.clip = FmodAudio.Original("bgm_store_350");
            source.loop = true; source.Play();
            UpdateVolumes(1);
            Refresh();
            SetGradient(money,new Color(1,223/255f,81/255f),new Color(1,161/255f,0));
            Color[] tops = { Color.cyan,new Color(0,148/255f,1),new Color(1,106/255f,0),new Color(1,0,178/255f) };
            Color[] bottoms = { new Color(0,1,33/255f),new Color(0,38/255f,1),Color.red,new Color(1,0,72/255f) };
            for (int i = 0; i < levels.Length; i++) {
                SetGradient(levels[i],tops[i],bottoms[i]);
                SetGradient(levels[i].transform.parent.GetChild(1).GetComponent<BitmapText>(),tops[i],bottoms[i]);
            }
            songsOffset = songFrom = -60*songIndex;
            outfitsOffset = outfitFrom = -60*outfitIndex;
            Sample(1);
        }
        public void Stop()
        {
            Interactive = false;
            pointerHeld = false;
            FmodAudio.For(music).StopAll();
            FmodAudio.For(preview).StopAll();
            Save();
        }
        void Save()
        {
            PlayerPrefs.SetString("shop.clicker", JsonUtility.ToJson(clicker));
            Write("profile.tori_clicks", clicker.clicks);
            PlayerPrefs.Save();
        }
        void PickDaily()
        {
            string date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (PlayerPrefs.GetString("shop.daily.date") == date) {
                dailyIndex = Mathf.Clamp(PlayerPrefs.GetInt("shop.daily.index"), 0, library.songs.Length-1);
                discount = PlayerPrefs.GetInt("shop.daily.discount", 10);
            }
            else {
                // Persist the roll for a local date, matching the source's once-per-day offer.
                var random = new System.Random(DateTime.Now.Year * DateTime.Now.Month * DateTime.Now.Day);
                bool saturday = DateTime.Now.DayOfWeek == DayOfWeek.Saturday;
                discount = random.Next(saturday ? 25 : 10, saturday ? 51 : 31);
                dailyIndex = random.Next(library.songs.Length);
                PlayerPrefs.SetString("shop.daily.date", date);
                PlayerPrefs.SetInt("shop.daily.index", dailyIndex);
                PlayerPrefs.SetInt("shop.daily.discount", discount);
                PlayerPrefs.Save();
            }
            dailyJacket.texture = JacketFor(library.songs[dailyIndex].id);
            int cost = library.songs[dailyIndex].cost;
            dailyPrice.text = cost + " P -> " + Number(ToriClicker.Round(cost * (1-discount/100d))) + " P";
            dailyDiscount.text = "(" + discount + "% " + Local("Off!") + ")";
        }
        static string LocalOutfit(string text)
        {
            foreach (string word in new[] { "Saturday", "Allison", "Kotomi", "Eri", "Chiyo", "Dawn", "Tsuki",
                "Storyteller", "Kanshi", "Aoi", "Akina Choraku", "Portrait", "Fullbody", "Future", "Dualized",
                "Guardian", "Witch", "Summer", "Card" })
                text = text.Replace(word, Local(word));
            return text;
        }
        void Sound(string name, float scale = 1, float pitch = 1) =>
            FmodAudio.For(effects).PlayOriginal(name, scale * OriginalOptions.Get(7) / 100, pitch);
        void SetTab(int index)
        {
            if (!Interactive || upgradePage != 0 || index == tab) return;
            colorFrom = gradient.color; colorTarget = colors[index];
            tabOffset = index > tab ? 10 : -10;
            tab = index; changedAt = Time.realtimeSinceStartupAsDouble;
            Sound("sfx_songsel_sweep");
            RefreshSelection(false);
            Refresh();
        }
        void ClickCard(int index)
        {
            if (!Interactive) return;
            if (index < library.songs.Length) {
                if (tab != 0) return;
                if (songIndex == index) Activate();
                else { songIndex = index; RefreshSelection(); }
            }
            else if (tab == 1) {
                outfitIndex = index - library.songs.Length; RefreshSelection();
            }
        }
        void Move(int direction, bool wrap = true)
        {
            if (tab == 2) {
                if (clickerActive && upgradePage == 0) selectedUpgrade = (selectedUpgrade + direction + 3) % 3;
                Refresh(); return;
            }
            int length = tab == 0 ? library.songs.Length : library.outfits.Length;
            int current = tab == 0 ? songIndex : outfitIndex;
            int next = wrap ? (current + direction + length) % length : Mathf.Clamp(current + direction, 0, length-1);
            if (current == next) return;
            if (tab == 0) songIndex = next; else outfitIndex = next;
            RefreshSelection();
        }
        void RefreshSelection(bool sound = true)
        {
            jacketOffset = 10; selectionAt = Time.realtimeSinceStartupAsDouble;
            songFrom = songsOffset; outfitFrom = outfitsOffset;
            if (sound) Sound("sfx_songsel_cursor");
            if (tab == 0) {
                var song = SongFor(library.songs[songIndex].id);
                jacket.texture = JacketFor(song.id);
                for (int i = 0; i < levels.Length; i++) {
                    var chart = Array.Find(song.charts, item => RhythmApp.DiffIndex(item.difficulty) == i);
                    levels[i].transform.parent.gameObject.SetActive(chart != null);
                    if (chart != null) levels[i].text = chart.level;
                }
                var source = FmodAudio.For(preview);
                source.clip = FmodAudio.Core.Load(Path.Combine(ContentFiles.Root, "Library", song.preview), true);
                source.loop = true; source.Play();
            }
            if (tab == 1) {
                var texture = ShopAssets.Texture("sp_cs_"+library.outfits[outfitIndex].key);
                outfit.texture = texture;
                outfit.rectTransform.sizeDelta = new Vector2(texture.width/6f, texture.height/6f);
            }
        }
        void Activate()
        {
            if (!Interactive) return;
            if (tab == 0) {
                Interactive = false; Sound("sfx_songsel_select");
                PlaySong?.Invoke(library.songs[songIndex].id);
            }
            else if (tab == 2) {
                if (clickerActive) { if (upgradePage == 0) OpenUpgrade(selectedUpgrade); else ConfirmUpgrade(); }
                else OwnedFeedback();
            }
        }
        void OwnedFeedback()
        {
            if (!Interactive) return;
            feedbackAt = Time.realtimeSinceStartupAsDouble; Sound("buzzer");
        }
        void Pet()
        {
            if (!Interactive || tab != 2) return;
            clickerActive = true; clicker.Pet();
            PetAnimation(false); Save(); Refresh();
        }
        void PetAnimation(bool held)
        {
            petAt = Time.realtimeSinceStartupAsDouble;
            petRotation = UnityEngine.Random.Range(-7f, 7);
            Sound("weh" + UnityEngine.Random.Range(1,5), held ? .6f : .85f,
                held ? UnityEngine.Random.Range(2f,2.4f) : UnityEngine.Random.Range(1.2f,1.4f));
        }
        static void SetGradient(BitmapText text,Color top,Color bottom)
        {
            text.gradient = true; text.gradientTop = top; text.gradientBottom = bottom;
            text.SetVerticesDirty();
        }
        void OpenUpgrade(int index)
        {
            if (!Interactive || !clickerActive) return;
            selectedUpgrade = index; upgradePage = index + 1; donation = 0;
            openedFrame = Time.frameCount;
            Sound("sfx_view_log"); Refresh();
        }
        void AdjustDonation(int direction)
        {
            if (!Interactive || upgradePage < 1 || upgradePage > 2) return;
            bool battery = upgradePage == 2;
            double maximum = Math.Max(0, Math.Min(battery ? Battery : Points,
                battery ? clicker.MultiRequired-clicker.multiExp : clicker.PowerRequired-clicker.powerExp));
            donation = Math.Max(0, Math.Min(donation + direction * (battery ? 5 : 50), maximum));
            Refresh();
        }
        void ConfirmUpgrade()
        {
            if (!Interactive) return;
            bool success = false;
            if (upgradePage == 1 || upgradePage == 2) {
                bool battery = upgradePage == 2;
                double available = battery ? Battery : Points;
                double spent = clicker.Donate(battery, donation, available);
                if (spent > 0) { Write(battery ? "profile.battery" : "profile.money", available-spent); success = true; }
            }
            else if (upgradePage == 3) success = clicker.Ascend();
            if (success) { upgradePage = 0; Sound("Powerup24"); Save(); }
            Refresh();
        }
        void GoBack()
        {
            if (!Interactive) return;
            if (upgradePage != 0) { upgradePage = 0; Refresh(); return; }
            Stop(); Back?.Invoke();
        }
        void Refresh()
        {
            songsView.SetActive(tab == 0); outfitsView.SetActive(tab == 1); dailyView.SetActive(tab == 2);
            dailyOffer.SetActive(!clickerActive); clickerView.SetActive(clickerActive);
            string[] labels = { "Songs", "Outfits", "Daily", "Songs" };
            title.text = clickerActive && tab == 2 ? "" : Local(labels[tab]);
            nextTab.text = clickerActive && tab == 2 ? "" : Local(labels[tab+1]);
            money.text = clickerActive && tab == 2 ? "" : Number(Points) + "P";
            clickerScore.gameObject.SetActive(clickerActive && tab == 2);
            clickerScore.text = clicker.score < 1000000 ? Number(clicker.score) : clicker.score.ToString("0.##E+0", CultureInfo.InvariantCulture);
            power.text = Number(clicker.Power); multiplier.text = Number(clicker.Multiplier);
            clickerPanel.texture = ShopAssets.Texture("sp_tc_ui", upgradePage);
            clickerCursor.gameObject.SetActive(upgradePage == 0);
            clickerCursor.rectTransform.anchoredPosition = new Vector2(159, -(107 + 22 * selectedUpgrade));
            for (int i = 0; i < upgradeButtons.Length; i++) {
                upgradeButtons[i].gameObject.SetActive(upgradePage == 0);
                upgradeLabels[i].text = i < 2 ? Local("Level")+" "+(i == 0 ? clicker.powerLevel : clicker.multiLevel)+" [A"+clicker.ascension+"]" : "";
            }
            bool donating = upgradePage == 1 || upgradePage == 2;
            donateLess.gameObject.SetActive(donating); donateMore.gameObject.SetActive(donating);
            upgradeConfirm.gameObject.SetActive(upgradePage > 0); upgradeBack.gameObject.SetActive(upgradePage > 0);
            upgradeLevel.gameObject.SetActive(upgradePage > 0);
            upgradeProgress.gameObject.SetActive(upgradePage > 0);
            donateLabel.gameObject.SetActive(upgradePage > 0); progress.gameObject.SetActive(donating);
            if (donating) {
                bool battery = upgradePage == 2;
                double exp = battery ? clicker.multiExp : clicker.powerExp;
                double required = battery ? clicker.MultiRequired : clicker.PowerRequired;
                double maximum = Math.Max(0,Math.Min(battery ? Battery : Points,required-exp));
                upgradeLevel.text = Local("Level")+" "+(battery ? clicker.multiLevel : clicker.powerLevel)+" [A"+clicker.ascension+"]";
                upgradeProgress.text = Number(exp)+"/"+Number(required);
                donateLabel.text = Number(donation)+"/"+Number(maximum);
                progress.rectTransform.localScale = new Vector3((float)(exp/required),1,1);
            }
            else if (upgradePage == 3) {
                upgradeLevel.text = Local("Current Ascension:")+" "+clicker.ascension;
                upgradeProgress.text = Local("Overall Mult:")+" x"+Number(clicker.AscensionMultiplier);
                donateLabel.text = Local("Upgrade Cost")+"\n"+Number(clicker.AscensionCost)+" "+Local("Score");
            }
        }
        void UpdateVolumes(float blend)
        {
            float level = OriginalOptions.Get(6) / 100;
            var bgm = FmodAudio.For(music); var audioPreview = FmodAudio.For(preview);
            bgm.volume = Mathf.Lerp(bgm.volume, tab == 0 ? 0 : level, blend);
            audioPreview.volume = Mathf.Lerp(audioPreview.volume, tab == 0 ? level : 0, blend);
        }
        void Sample(float blend)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            float selectionEase = 1-Mathf.Pow(1-Mathf.Clamp01((float)(now-selectionAt)/(40f/60)),5);
            songsOffset = Mathf.Lerp(songFrom, -60*songIndex, selectionEase);
            outfitsOffset = Mathf.Lerp(outfitFrom, -60*outfitIndex, selectionEase);
            float t = Mathf.Clamp01((float)(now-changedAt)/.7f);
            gradient.color = Color.Lerp(colorFrom,colorTarget,t);
            float ease = Mathf.Pow(1-Mathf.Clamp01((float)(now-changedAt)/.75f),5);
            ((RectTransform)dailyOffer.transform).anchoredPosition = new Vector2(tabOffset*ease,0);
            outfit.rectTransform.anchoredPosition = new Vector2(-170,-jacketOffset*(1-selectionEase));
            for (int i = 0; i < cards.Length; i++) {
                bool song = i < library.songs.Length;
                int index = song ? i : i-library.songs.Length;
                cards[i].anchoredPosition = new Vector2(148-tabOffset*ease,
                    -(62 + 60*index + (song ? songsOffset : outfitsOffset)));
                cardOpacity[i].alpha = index == (song ? songIndex : outfitIndex) ? 1 : .5f;
            }
            jacket.rectTransform.localEulerAngles = new Vector3(0,0,-jacketOffset*(1-selectionEase));
            for (int i = 0; i < jacketFrames.Length; i++) jacketFrames[i].rectTransform.localEulerAngles =
                new Vector3(0,0,-(jacketOffset*(1-selectionEase) + Mathf.Sin((float)(now*1000+i*500)/250)*10));
            checker.uvRect = new Rect(0,1-180f/checker.texture.height-(float)(now*60/checker.texture.height),
                320f/checker.texture.width,180f/checker.texture.height);
            float petProgress = Mathf.Clamp01((float)(now-petAt));
            float petEase = petProgress >= 1 ? 0 : Mathf.Pow(2,-10*petProgress);
            tori.texture = ShopAssets.Texture(petEase > .4f ? "sp_tori_angy" : "sp_tori");
            tori.rectTransform.anchoredPosition = new Vector2(85,-(145+Mathf.Sin((float)now*4)+7*petEase));
            tori.rectTransform.localScale = new Vector3(1,1-.05f*petEase,1);
            tori.rectTransform.localEulerAngles = new Vector3(0,0,-petRotation*petEase);
            alreadyOwn.color = new Color(1,1,1,Mathf.Clamp01(4-(float)(now-feedbackAt)));
            float delta = Time.unscaledDeltaTime;
            particleClock += delta;
            while (particleClock >= .05) {
                particleClock -= .05;
                int intensity = (int)OriginalOptions.Get(8);
                for (int spawn = 0; spawn < (intensity == 0 ? 0 : intensity == 1 ? 2 : 1); spawn++) {
                    int i = particleNext++ % particles.Length;
                    particleAlpha[i] = 1;
                    particles[i].texture = ShopAssets.Texture("pt_dollar",UnityEngine.Random.Range(0,6));
                    particleVelocity[i] = new Vector2(UnityEngine.Random.Range(-.5f,.5f),UnityEngine.Random.Range(-.5f,.5f));
                    particles[i].rectTransform.anchoredPosition = new Vector2(UnityEngine.Random.Range(0,321),-UnityEngine.Random.Range(0,181));
                }
            }
            for (int i = 0; i < particles.Length; i++) {
                particleAlpha[i] = Mathf.Max(0,particleAlpha[i]-delta*.5f);
                particles[i].rectTransform.anchoredPosition += particleVelocity[i]*delta*60;
                particles[i].color = new Color(1,1,1,particleAlpha[i]);
            }
            UpdateVolumes(Mathf.Clamp01(delta/.25f));
        }
        void Update()
        {
            if (library == null || !view.activeInHierarchy) return;
            Sample(1-Mathf.Pow(.875f,Time.unscaledDeltaTime*60));
            if (options.activeSelf) {
                float elapsed = (float)(Time.realtimeSinceStartupAsDouble-confirmationAt);
                float fade = 1-Mathf.Pow(1-Mathf.Clamp01(elapsed),5);
                optionOpacity.alpha = optionsClosing ? 1-fade : fade;
                optionScroll = Mathf.Lerp(optionScroll,Mathf.Clamp(22*(optionIndex-3),0,2),
                    1-Mathf.Pow(.8f,Time.unscaledDeltaTime*60));
                optionContent.anchoredPosition = new Vector2(0,optionScroll);
                if (optionsClosing && elapsed >= 1.5f) {
                    options.SetActive(false); optionsClosing = false;
                    Interactive = true; openedFrame = Time.frameCount;
                    var callback = confirmationClosed; confirmationClosed = null; callback?.Invoke();
                }
            }
            if (!Interactive || Time.frameCount <= openedFrame) return;
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) { GoBack(); return; }
            int direction = MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            if (Input.mouseScrollDelta.y != 0) direction = Input.mouseScrollDelta.y > 0 ? -1 : 1;
            if (direction != 0 && upgradePage == 0) Move(direction, Input.mouseScrollDelta.y == 0);
            if (upgradePage == 0) {
                if (MobileInput.GetKeyDown(KeyCode.LeftArrow)) SetTab((tab+2)%3);
                if (MobileInput.GetKeyDown(KeyCode.RightArrow)) SetTab((tab+1)%3);
            }
            else {
                int held = MobileInput.GetKey(KeyCode.LeftArrow) ? -1 : MobileInput.GetKey(KeyCode.RightArrow) ? 1 : 0;
                donateTicks = held == 0 ? 0 : donateTicks+Time.unscaledDeltaTime*60;
                while (donateTicks >= 1) { AdjustDonation(held); donateTicks--; }
            }
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Activate();
            if (pointerHeld && Input.GetMouseButton(0) && Time.realtimeSinceStartupAsDouble-heldAt >= 1 && tab == 2) {
                heldRemainder += Time.unscaledDeltaTime*60;
                while (heldRemainder >= 1) { clicker.Pet(true); heldRemainder--; }
                if (Time.realtimeSinceStartupAsDouble-petAt >= 1d/60) PetAnimation(true);
                Refresh();
            }
            if (Input.GetMouseButtonUp(0)) { pointerHeld = false; heldRemainder = 0; }
        }
        void OnDisable() { if (library != null) Save(); pointerHeld = false; }
        void OnApplicationQuit() { if (library != null) Save(); }
        public void OpenConfirmation()
        {
            Interactive = false;
            pointerHeld = false;
            confirmationAt = Time.realtimeSinceStartupAsDouble;
            optionsClosing = false;
            optionOpacity.alpha = 0;
            optionOpacity.blocksRaycasts = true;
            options.SetActive(true);
            string[] names = { "Note Sounds", "Top Display", "Scroll Speed", "Mirror Mode", "Boost Type", "Gauge Type" };
            for (int i = 0; i < names.Length; i++) optionLabels[i].text = Local(names[i]);
            string[] details = { "Song", "Artist", "Chart Designer" };
            for (int i = 0; i < details.Length; i++) songLabels[i].text = Local(details[i]);
            beginLabel.text = Local("BEGIN SONG");
        }
        public void CloseConfirmation(Action closed)
        {
            if (optionsClosing) return;
            optionsClosing = true; confirmationAt = Time.realtimeSinceStartupAsDouble;
            confirmationClosed = closed;
            optionOpacity.blocksRaycasts = false;
        }
        public void SetConfirmation(Song song, ChartInfo chart, Texture2D art, string[] values, int cursor)
        {
            songDetails[0].text = song.title; songDetails[1].text = song.artist; songDetails[2].text = chart.designer;
            if (stripArt != art) {
                stripArt = art;
                if (stripTexture != null) Destroy(stripTexture);
                stripTexture = new Texture2D(205,65,TextureFormat.RGBA32,false) { filterMode = FilterMode.Bilinear };
                var pixels = new Color[205*65];
                for (int y = 0; y < 65; y++) for (int x = 0; x < 205; x++) {
                    Color pixel = art.GetPixelBilinear(x/204f,.34f+y/64f*.32f);
                    pixel.r *= x/204f*.8f; pixel.g *= x/204f*.8f; pixel.b *= x/204f*.8f;
                    pixels[y*205+x] = pixel;
                }
                stripTexture.SetPixels(pixels); stripTexture.Apply();
            }
            songStrip.texture = stripTexture; songStrip.color = Color.white;
            for (int i = 0; i < optionValues.Length; i++) optionValues[i].text = values[i];
            optionIndex = cursor;
            optionCursor.rectTransform.anchoredPosition = new Vector2(2,-(cursor == 7 ? 133 : 12+22*(cursor-1)));
            for (int i = 0; i < difficultyLevels.Length; i++) {
                var info = Array.Find(song.charts, item => RhythmApp.DiffIndex(item.difficulty) == i);
                difficultyButtons[i].gameObject.SetActive(info != null);
                difficultyLabels[i].gameObject.SetActive(info != null);
                difficultyScores[i].gameObject.SetActive(info != null);
                difficultyGrades[i].gameObject.SetActive(info != null);
                difficultyLevels[i].text = info == null ? "" : Local("Level")+" "+info.level;
                int score = info == null ? 0 : PlayerPrefs.GetInt("score."+song.id+"."+info.difficulty,0);
                difficultyScores[i].text = score.ToString("#,0",CultureInfo.InvariantCulture);
                difficultyGrades[i].text = score == 0 ? "" : RhythmApp.Grade(score);
                difficultyGrades[i].rectTransform.anchoredPosition = new Vector2(205-difficultyScores[i].Width(difficultyScores[i].text)-6-28,-(99+18*i));
            }
            bool backstage = IsBackstage?.Invoke(song.id) ?? false;
            difficultyLabels[3].text = backstage ? "BACKSTAGE" : "ENCORE";
            int selected = RhythmApp.DiffIndex(chart.difficulty);
            difficultyFrame.texture = ShopAssets.SharedTexture("sp_songselect_newconfirm_difficulties",selected == 3 && backstage ? 4 : selected);
        }
        void OnDestroy() { if (stripTexture != null) Destroy(stripTexture); }
    }
    public static class ShopAssets
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        public static Texture2D Texture(string name, int frame = 0)
            => Load("Shop",name,frame);
        public static Texture2D SharedTexture(string name, int frame = 0)
            => Load("Worldcross",name,frame);
        static Texture2D Load(string folder, string name, int frame)
        {
            string key = folder+"/"+name+"_"+frame;
            if (!textures.TryGetValue(key, out var texture)) {
                texture = new Texture2D(2,2) { name = key, filterMode = FilterMode.Point };
                texture.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root,key+".png")));
                textures.Add(key,texture);
            }
            return texture;
        }
    }
}
