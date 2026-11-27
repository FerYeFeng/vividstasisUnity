using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalSoundscan : MonoBehaviour
    {
        public GameObject view, mapsView, routesView, exchangeView, medalsView;
        public RectTransform mapContent, routeContent;
        public CanvasGroup mapOpacity;
        public RectTransform[] mapRows;
        public RawImage[] mapImages, rewardIcons, routeHeaders, routeJackets;
        public Image[] routeBackings, upgradeBars;
        public BitmapText[] mapNames, mapProgress, rewardNames, rewardCounts, routeTitles, routeLevels, routeDescriptions, routeMultipliers;
        public BitmapText infoTitle, infoDescription, currency, routeProgress, medals, respec, tickets;
        public BitmapText[] upgradeLabels;
        public RawImage infoPanel, difficulty, shopCursor;
        public Button[] mapButtons, routeButtons, exchangeButtons, upgradeButtons;
        public Button back, reroll, previousDifficulty, nextDifficulty, routeBack;
        public AudioSource music, effects;
        public Func<int,Song> SongFor;
        public Func<Song,Texture2D> JacketFor;
        public Func<IEnumerable<SoundscanChart>> ChartPool;
        public Action Back;
        public Action<SoundscanChart,int,double,SoundscanGate> Play;
        public Action<int> Special;
        public bool Interactive;
        public SoundscanLibrary Library { get; private set; }
        public SoundscanProgress Progress { get; private set; }
        public SoundscanChart SelectedChart => Progress.AtGate ?
            new SoundscanChart {song=Progress.Map.gates[Progress.GateIndex].song,
                difficulty=Progress.Map.gates[Progress.GateIndex].difficulty >= 0 ?
                    Progress.Map.gates[Progress.GateIndex].difficulty : tier} : paths.At(tier,path);
        SoundscanPaths paths;
        int selected, tier, path, page, openedFrame, exchangeCursor, upgradeCursor;
        double changedAt;
        float scroll;
        static readonly int[] costs = {500,1200,2000,3200,100,250,400,444};
        static readonly int[] quantities = {1,3,5,10,1,3,5,1};
        static readonly string[] upgradeKeys = {"progression_points","currency_points","ticket_points"};
        static readonly int[] maximums = {20,20,3};
        static readonly string[] rewardLabels = {"Batteries","Boost Tickets","Medals","Titles","Songs","Max Points+",
            "Max Battery+","Apocalypse Key","Reroll Tickets","Arcade Tickets","Encores","Gates","?????"};
        static string Local(string value) => LanguageService.Translate(value);
        static int Read(string key, int fallback=0) => PlayerPrefs.HasKey("ssv2."+key) ?
            (int)OriginalProfile.Read("ssv2."+key) : fallback;
        static void Write(string key, int value) => PlayerPrefs.SetInt("ssv2."+key,value);
        static Texture2D Texture(string name,int frame=0) => ProfileAssets.Texture(name,frame,"Soundscan");
        public void Initialize()
        {
            OriginalUiBindings.Restore(this,"Soundscan",view);
            Library=JsonUtility.FromJson<SoundscanLibrary>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Soundscan/soundscan.json")));
            for (int i=0;i<mapButtons.Length;i++) { int index=i; mapButtons[i].onClick.AddListener(() => {
                if (!Interactive || page != 0) return;
                if (selected == index) OpenSelected(); else Select(index);
            }); }
            for (int i=0;i<routeButtons.Length;i++) { int index=i; routeButtons[i].onClick.AddListener(() => {
                if (!Interactive || page != 1) return;
                if (path == index || Progress.AtGate) BeginRoute(); else { path=index; RefreshRoutes(); }
            }); }
            for (int i=0;i<exchangeButtons.Length;i++) { int index=i; exchangeButtons[i].onClick.AddListener(() => Buy(index)); }
            for (int i=0;i<upgradeButtons.Length;i++) { int index=i; upgradeButtons[i].onClick.AddListener(() => Upgrade(index)); }
            back.onClick.AddListener(GoBack); routeBack.onClick.AddListener(GoBack);
            reroll.onClick.AddListener(Reroll);
            previousDifficulty.onClick.AddListener(() => ChangeTier(-1));
            nextDifficulty.onClick.AddListener(() => ChangeTier(1));
        }
        public void Show()
        {
            view.SetActive(true); Interactive=true; openedFrame=Time.frameCount;
            tier=Mathf.Clamp(PlayerPrefs.GetInt("profile.last_soundscan_difficulty",0),0,3);
            path=Mathf.Clamp(PlayerPrefs.GetInt("profile.last_soundscan_path",0),0,2);
            SetPage(0); RefreshMaps();
            var source=FmodAudio.For(music); source.clip=FmodAudio.Original("sysmusic_cyberpunks_login");
            source.loop=true; source.volume=OriginalOptions.Get(6)/100; source.Play();
        }
        public void Stop() { Interactive=false; FmodAudio.Stop(music); }
        void Sound(string name) => FmodAudio.For(effects).PlayOriginal(name,OriginalOptions.Get(7)/100);
        void SetPage(int value)
        {
            page=value; changedAt=Time.realtimeSinceStartupAsDouble; openedFrame=Time.frameCount;
            mapsView.SetActive(value==0); routesView.SetActive(value==1);
            exchangeView.SetActive(value==2); medalsView.SetActive(value==3);
            mapOpacity.alpha=value==0 ? 1 : 0;
        }
        void Select(int index)
        {
            selected=(index+mapRows.Length)%mapRows.Length;
            Sound("sfx_songsel_cursor"); RefreshInfo();
        }
        void RefreshMaps()
        {
            for (int i=0;i<Library.order.Length;i++) {
                var map=Library.maps[Library.order[i]];
                mapNames[i].text=Local(map.name);
                mapProgress[i].text=Math.Max(0,Read("map"+map.id+"progress"))+" / "+map.maximum+" EP";
            }
            int first=Library.order.Length;
            mapProgress[first].text=Local("Points")+": "+Points.ToString("0",CultureInfo.InvariantCulture);
            mapProgress[first+1].text=Local("Unallocated Medals")+": "+FreeMedals;
            mapProgress[first+2].text=Local("Clears")+": "+Read("map9clears")+"   EP: "+Read("map9progress");
            mapProgress[first+3].text=Local("Arcade Tickets")+": "+Read("arcadetickets");
            RefreshInfo();
        }
        int FreeMedals => Read("medals")-upgradeKeys.Sum(key=>Read(key));
        double Points => PlayerPrefs.HasKey("profile.money") ? PlayerPrefs.GetFloat("profile.money",0) : 0;
        void RefreshInfo()
        {
            bool regular=selected<Library.order.Length;
            infoPanel.texture=Texture("sp_soundscan_infopanel",regular ? 0 : 1);
            for (int i=0;i<rewardNames.Length;i++) {
                rewardNames[i].gameObject.SetActive(false); rewardCounts[i].gameObject.SetActive(false);
                rewardIcons[i].gameObject.SetActive(false);
            }
            infoDescription.text="";
            if (regular) {
                var map=Library.maps[Library.order[selected]];
                infoTitle.text=Local(map.name);
                int progress=Read("map"+map.id+"progress");
                int row=0;
                foreach (int type in new[] {0,1,2,3,4,10,5,6,7,12}) {
                    var rewards=map.rewards.Where(item=>item.type==type).ToArray();
                    if (rewards.Length==0) continue;
                    rewardNames[row].gameObject.SetActive(true); rewardCounts[row].gameObject.SetActive(true);
                    rewardIcons[row].gameObject.SetActive(true); rewardIcons[row].texture=Texture("sp_soundscan_type_icons",type);
                    rewardNames[row].text=Local(rewardLabels[type]);
                    rewardCounts[row].text=rewards.Count(item=>item.requirement<=progress)+"/"+rewards.Length;
                    row++;
                }
            }
            else {
                int special=selected-Library.order.Length;
                infoTitle.text=Local(new[] {"Ticket Exchange","Medal Boosts","Void","Arcade Mode"}[special]);
                infoDescription.text=Local(new[] {
                    "Exchange Points for various tickets.","Use your earned medals to boost progress!",
                    "Pick any song and challenge you want in a repeating map",
                    "Challenge a repeatable gauntlet of songs for great rewards!"}[special]);
            }
            for (int i=0;i<mapImages.Length;i++) mapImages[i].color=new Color(40/255f,220/255f,167/255f,i==selected ? 1 : .5f);
        }
        void OpenSelected()
        {
            if (!Interactive) return;
            Sound("sfx_songsel_select");
            if (selected>=Library.order.Length) {
                int special=selected-Library.order.Length;
                if (special<2) { SetPage(special+2); RefreshEconomy(); }
                else Special?.Invoke(special==2 ? 101 : 102);
                return;
            }
            var map=Library.maps[Library.order[selected]];
            int progress=Read("map"+map.id+"progress",-1);
            if (progress>=map.maximum) return;
            if (progress<0) { progress=0; Write("map"+map.id+"progress",0); Write("rerolltickets",Read("rerolltickets")+1); }
            Progress=new SoundscanProgress(map,progress,Read("map"+map.id+"gate"),Read("map"+map.id+"reserve"));
            LoadPaths(); SetPage(1); RefreshRoutes();
        }
        void LoadPaths(bool regenerate=false)
        {
            string key="ssv2.map"+Progress.Map.id+"unity_paths";
            string saved=PlayerPrefs.GetString(key,"");
            paths=string.IsNullOrEmpty(saved) ? null : JsonUtility.FromJson<SoundscanPaths>(saved);
            if (regenerate || paths==null || paths.progress!=Progress.Progress || paths.charts?.Length!=12 ||
                paths.challenges?.Length!=4) {
                paths=SoundscanPaths.Generate(ChartPool(),Progress.Progress/(double)Progress.Map.maximum,Library.challenges.Length,
                    ()=>UnityEngine.Random.value);
                paths.progress=Progress.Progress;
                PlayerPrefs.SetString(key,JsonUtility.ToJson(paths));
            }
            PlayerPrefs.Save();
        }
        public void RefreshRoutes()
        {
            if (Progress==null) return;
            difficulty.texture=Texture("sp_pyro_difficultysel",tier);
            bool gate=Progress.AtGate;
            if (gate && Progress.Map.gates[Progress.GateIndex].difficulty>=0) tier=Progress.Map.gates[Progress.GateIndex].difficulty;
            for (int i=0;i<3;i++) {
                routeButtons[i].gameObject.SetActive(!gate || i==0);
                routeButtons[i].GetComponent<RectTransform>().anchoredPosition=new Vector2(gate ? 23 : 23+i*92,-29);
                routeButtons[i].GetComponent<RectTransform>().sizeDelta=new Vector2(gate ? 274 : 90,120);
                if (gate && i>0) continue;
                var chart=gate ? SelectedChart : paths.At(tier,i);
                var song=SongFor(chart.song); var entry=song.charts.First(item=>RhythmApp.DiffIndex(item.difficulty)==chart.difficulty);
                routeTitles[i].text=song.ForChart(entry).title;
                routeLevels[i].text=entry.difficulty+" "+entry.level;
                routeJackets[i].texture=JacketFor(song.ForChart(entry)); routeJackets[i].color=new Color(1,1,1,.2f);
                routeHeaders[i].texture=Texture(gate ? "sp_soundscan_gatepath" : "sp_soundscan_paths",gate ? 0 : i);
                routeBackings[i].color=(gate || path==i) ? Color.white : Color.black;
                routeTitles[i].color=(gate || path==i) ? Color.black : Color.white;
                routeDescriptions[i].text=gate ? Local("Clear the challenge to proceed!") :
                    i==2 ? Local(Library.challenges[paths.challenges[tier]].description) : "";
                routeMultipliers[i].text=gate ? "" : Math.Floor(SoundscanRules.Multiplier(Library,i,tier,paths.challenges[tier])*100)+"%";
            }
            routeProgress.text=Local(Progress.Map.name)+"  "+Progress.Progress+"/"+Progress.Map.maximum+" EP";
            reroll.interactable=gate ? Progress.Map.gates[Progress.GateIndex].bypassable && Points>=Progress.Map.gates[Progress.GateIndex].cost :
                Read("rerolltickets")>0;
            tickets.text=gate ? Local("Bypass")+" ("+Progress.Map.gates[Progress.GateIndex].cost+"P)" :
                Local("Reroll")+" ("+Read("rerolltickets")+" "+Local("tickets")+")";
            previousDifficulty.interactable=nextDifficulty.interactable=!gate || Progress.Map.gates[Progress.GateIndex].difficulty<0;
        }
        void ChangeTier(int delta)
        {
            if (!Interactive || page!=1 || Progress.AtGate && Progress.Map.gates[Progress.GateIndex].difficulty>=0) return;
            tier=(tier+delta+4)%4; Sound("sfx_songsel_cursor"); RefreshRoutes();
        }
        void BeginRoute()
        {
            if (!Interactive) return;
            PlayerPrefs.SetInt("profile.last_soundscan_difficulty",tier); PlayerPrefs.SetInt("profile.last_soundscan_path",path);
            PlayerPrefs.Save(); Interactive=false;
            int challenge=Progress.AtGate || path!=2 ? 0 : paths.challenges[tier];
            Play?.Invoke(SelectedChart,challenge,SoundscanRules.Multiplier(Library,path,tier,challenge),
                Progress.AtGate ? Progress.Map.gates[Progress.GateIndex] : null);
        }
        void Reroll()
        {
            if (!Interactive || page!=1 || !reroll.interactable) return;
            if (Progress.AtGate) {
                double points=Points;
                if (Progress.Bypass(ref points,out var rewards)) {
                    PlayerPrefs.SetFloat("profile.money",(float)points); SaveProgress(); ApplyRewards(rewards); LoadPaths(true);
                }
            }
            else { Write("rerolltickets",Read("rerolltickets")-1); LoadPaths(true); }
            Sound("sfx_songsel_select"); RefreshRoutes();
        }
        void SaveProgress()
        {
            Write("map"+Progress.Map.id+"progress",Progress.Progress); Write("map"+Progress.Map.id+"gate",Progress.GateIndex);
            Write("map"+Progress.Map.id+"reserve",Progress.Reserve); PlayerPrefs.Save();
        }
        public void ApplyResult(int score,int[] counts,bool failed,int boost)
        {
            bool gate=Progress.AtGate;
            int challenge=gate || path!=2 ? 0 : paths.challenges[tier];
            int earned=SoundscanRules.EarnedEp(Library,score,counts[4],counts[2]+counts[3],counts[1],
                SoundscanRules.Multiplier(Library,path,tier,challenge),boost,Read("progression_points"),false,failed,gate);
            var rewards=gate ? Progress.ClearGate(earned,failed,ResultsState.Grade(score)) : Progress.AddEp(earned);
            ApplyRewards(rewards); SaveProgress();
            if (earned>0 || Progress.AtGate) LoadPaths(true);
        }
        void ApplyRewards(SoundscanReward[] rewards)
        {
            foreach (var reward in rewards) {
                if (reward.type==0) PlayerPrefs.SetFloat("profile.battery",PlayerPrefs.GetFloat("profile.battery")+ (float)(reward.amount*(1+Read("currency_points")*.05)));
                if (reward.type==1) Write("boosttickets",Read("boosttickets")+(int)reward.amount+Read("ticket_points"));
                if (reward.type==2) { Write("medals",Read("medals")+(int)reward.amount); PlayerPrefs.SetInt("profile.soundscan_medals",Read("medals")); }
                if (reward.type==3) PlayerPrefs.SetInt("titles."+reward.key,1);
                if (reward.type==4) PlayerPrefs.SetInt("shop.ul"+(int)reward.amount,1);
                if (reward.type==7) PlayerPrefs.SetInt("profile.apocalypse_unlock",1);
                if (reward.type==8) Write("rerolltickets",Read("rerolltickets")+(int)reward.amount);
                if (reward.type==9) Write("arcadetickets",Read("arcadetickets")+(int)reward.amount);
                if (reward.type==10) PlayerPrefs.SetInt("profile.encore."+ (int)reward.amount,1);
                if (reward.type==12) PlayerPrefs.SetInt("profile.scarlet_quest",1);
            }
            PlayerPrefs.Save();
        }
        void Buy(int index)
        {
            if (!Interactive || page!=2 || Points<costs[index]) return;
            exchangeCursor=index;
            string key=index<4 ? "boosttickets" : index<7 ? "rerolltickets" : "arcadetickets";
            Write(key,Read(key)+quantities[index]); PlayerPrefs.SetFloat("profile.money",(float)(Points-costs[index]));
            PlayerPrefs.Save(); Sound("sfx_songsel_select"); RefreshEconomy();
        }
        int RespecCost => Read("respec_count")==0 ? 1500 : 1500+Math.Min(Read("respec_count")*500,8000)+
            (int)Math.Round(Math.Pow(Read("respec_count")-1,1.1),MidpointRounding.AwayFromZero)*10;
        void Upgrade(int index)
        {
            if (!Interactive || page!=3) return;
            upgradeCursor=index;
            if (index<3 && FreeMedals>0 && Read(upgradeKeys[index])<maximums[index]) Write(upgradeKeys[index],Read(upgradeKeys[index])+1);
            else if (index==3 && FreeMedals<Read("medals") && Points>=RespecCost) {
                PlayerPrefs.SetFloat("profile.money",(float)(Points-RespecCost));
                foreach (var key in upgradeKeys) Write(key,0);
                Write("respec_count",Read("respec_count")+1);
            }
            PlayerPrefs.Save(); Sound("sfx_songsel_select"); RefreshEconomy();
        }
        void RefreshEconomy()
        {
            currency.text=Points.ToString("0",CultureInfo.InvariantCulture);
            medals.text=Local("Medals")+": "+FreeMedals+"/"+Read("medals");
            respec.text=Local("Respec")+": "+RespecCost+" / "+currency.text;
            for (int i=0;i<3;i++) {
                upgradeLabels[i].text=Local(new[] {"Progress","Points/Battery","Extra Tickets"}[i])+": "+
                    (i==2 ? "+"+Read(upgradeKeys[i]) : (1+Read(upgradeKeys[i])*.05).ToString("0.##",CultureInfo.InvariantCulture)+"x");
                upgradeBars[i].rectTransform.sizeDelta=new Vector2(219*Read(upgradeKeys[i])/(float)maximums[i],7);
            }
        }
        void GoBack()
        {
            if (!Interactive) return;
            if (page==0) { Stop(); Back?.Invoke(); }
            else { SetPage(0); RefreshMaps(); }
        }
        void Update()
        {
            if (Library==null || !view.activeInHierarchy || FmodAudio.IsShuttingDown) return;
            float dt=Time.unscaledDeltaTime;
            scroll=Mathf.Lerp(scroll,selected*30,1-Mathf.Pow(.9f,dt*60));
            mapContent.anchoredPosition=new Vector2(0,scroll);
            routeContent.anchoredPosition=new Vector2(0,-180*Mathf.Pow(1-Mathf.Clamp01((float)(Time.realtimeSinceStartupAsDouble-changedAt)*60/45),2));
            FmodAudio.For(music).volume=OriginalOptions.Get(6)/100;
            if (!Interactive || Time.frameCount<=openedFrame) return;
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) { GoBack(); return; }
            int vertical=MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            if (Input.mouseScrollDelta.y!=0) vertical=Input.mouseScrollDelta.y>0 ? -1 : 1;
            int horizontal=MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
            if (page==0 && vertical!=0) Select(selected+vertical);
            if (page==1) {
                if (vertical!=0) ChangeTier(vertical);
                if (horizontal!=0 && !Progress.AtGate) { path=(path+horizontal+3)%3; RefreshRoutes(); }
                if (MobileInput.GetKeyDown(KeyCode.LeftShift) || MobileInput.GetKeyDown(KeyCode.RightShift)) Reroll();
            }
            if (page==2 && vertical!=0) exchangeCursor=(exchangeCursor+vertical+8)%8;
            if (page==3 && vertical!=0) upgradeCursor=(upgradeCursor+vertical+4)%4;
            if (page==2) shopCursor.rectTransform.anchoredPosition=new Vector2(109,-new[] {45,55,65,75,97,107,117,139}[exchangeCursor]);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) {
                if (page==0) OpenSelected(); else if (page==1) BeginRoute();
                else if (page==2) Buy(exchangeCursor); else Upgrade(upgradeCursor);
            }
        }
    }
}
