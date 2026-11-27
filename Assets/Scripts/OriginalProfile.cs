using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalProfile : MonoBehaviour
    {
        public GameObject view,overview,achievementsView,titlesView;
        public RectTransform window;
        public RawImage backing,selectedTitle,rateBacking,rateStar,playerClass;
        public RawImage[] storyIndicators,achievementIcons,titleIcons;
        public BitmapText nameLabel,titleLabel,rateLabel,money,battery,completion,completionParts,titleName,titleDescription;
        public GameObject keyView;
        public BitmapText keyLabel;
        public BitmapText[] statistics,achievementNames,achievementDescriptions,titleNames;
        public Image[] tabs,achievementDim;
        public Button[] tabButtons,titleButtons;
        public RectTransform[] achievementRows,titleRows;
        public Button back,previous,next,up,down;
        public AudioSource effects;
        public Texture2D[] backgrounds;
        public BitmapFont[] ratingFonts;
        public Action Back,Closing;
        public Func<ProfileSnapshot> Snapshot;
        ProfileDefinition definition;
        ProfileTitle[] titles;
        ProfileSnapshot snapshot;
        int page,cursor,achievementOffset,openedFrame,titleIndex;
        double began,moved;
        bool closing,moving;
        bool rowsMoving;
        Vector2 from;
        Vector2[] rowFrom;
        public bool Interactive { get; private set; }
        public void Initialize()
        {
            OriginalUiBindings.Restore(this, "Profile", view);
            definition=JsonUtility.FromJson<ProfileDefinition>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Profile/profile.json")));
            titles=JsonUtility.FromJson<ProfileTitles>(File.ReadAllText(Path.Combine(ContentFiles.Root,"Rating/titles.json"))).titles;
            rowFrom=new Vector2[Math.Max(achievementRows.Length,titleRows.Length)];
            foreach (var label in titleNames.Concat(new[] {titleLabel})) {
                var outline=label.gameObject.AddComponent<Outline>();
                outline.effectColor=Color.black; outline.effectDistance=Vector2.one;
            }
            for (int i=0;i<tabButtons.Length;i++) {
                int choice=i;
                tabButtons[i].onClick.AddListener(() => { if (Interactive) { cursor=choice; Activate(); } });
            }
            for (int i=0;i<titleButtons.Length;i++) {
                int choice=i;
                titleButtons[i].onClick.AddListener(() => {
                    if (!Interactive) return;
                    if (titleIndex == choice) Activate(); else MoveTitle(choice);
                });
            }
            back.onClick.AddListener(Cancel);
            previous.onClick.AddListener(() => MoveHorizontal(-1,false));
            next.onClick.AddListener(() => MoveHorizontal(1,false));
            up.onClick.AddListener(() => ScrollAchievements(-1));
            down.onClick.AddListener(() => ScrollAchievements(1));
        }
        public void Show()
        {
            snapshot=Snapshot();
            view.SetActive(true); page=cursor=achievementOffset=0;
            titleIndex=Math.Max(0,Array.FindIndex(titles,item => item.key == PlayerPrefs.GetString("profile.selected_title","default")));
            Interactive=true; closing=false; moving=true; rowsMoving=false; openedFrame=Time.frameCount;
            began=Time.realtimeSinceStartupAsDouble; from=new Vector2(-280,-44);
            window.anchoredPosition=from;
            PaintOverview(); PaintPage();
            for (int i=0;i<tabButtons.Length;i++)
                tabButtons[i].GetComponentInChildren<BitmapText>().text=LanguageService.Translate(i == 0 ? "Achievements" : "Titles");
        }
        void PaintPage()
        {
            backing.texture=backgrounds[page];
            overview.SetActive(page == 0); achievementsView.SetActive(page == 1); titlesView.SetActive(page == 2);
            previous.gameObject.SetActive(page != 1); next.gameObject.SetActive(page != 1);
            up.gameObject.SetActive(page == 1); down.gameObject.SetActive(page == 1);
            if (page == 0) {
                for (int i=0;i<2;i++) tabs[i].color=i == cursor ? Color.white : Color.clear;
                tabButtons[0].GetComponentInChildren<BitmapText>().color=cursor == 0 ? Color.black : Color.white;
                tabButtons[1].GetComponentInChildren<BitmapText>().color=cursor == 1 ? Color.black : Color.white;
            }
        }
        void PaintOverview()
        {
            nameLabel.text=PlayerPrefs.GetString("profile.name","A");
            var title=titles[titleIndex];
            selectedTitle.texture=ProfileAssets.Title(title.sprite);
            selectedTitle.rectTransform.sizeDelta=new Vector2(selectedTitle.texture.width,selectedTitle.texture.height);
            titleLabel.text=title.drawName ? title.Name(PlayerPrefs.GetInt("profile.soundscan_medals",0)) : "";
            var info=OriginalMenuData.Load().ratingClasses.Last(item => RatingProfile.Display >= item.threshold);
            rateLabel.font=ratingFonts[info.font]; rateLabel.text=RatingProfile.Display.ToString("0.000",CultureInfo.InvariantCulture);
            rateBacking.texture=ProfileAssets.Texture("sp_rate1225_star",info.font*6+5);
            rateStar.texture=ProfileAssets.Texture("sp_rate1225_star",info.font*6+info.plus);
            playerClass.texture=ProfileAssets.Texture("sp_classes",PlayerPrefs.GetInt("profile.highest_class",0));
            for (int i=0;i<4;i++) {
                statistics[i*4].text=snapshot.fullCombos[i].ToString();
                statistics[i*4+1].text=snapshot.charts[i].ToString();
                statistics[i*4+2].text=snapshot.allCriticals[i].ToString();
                statistics[i*4+3].text=snapshot.charts[i].ToString();
            }
            money.text=Read("profile.money").ToString("0",CultureInfo.InvariantCulture)+" / "+snapshot.moneyCap.ToString("0",CultureInfo.InvariantCulture);
            battery.text=Read("profile.battery").ToString("0",CultureInfo.InvariantCulture)+" / "+snapshot.batteryCap.ToString("0",CultureInfo.InvariantCulture);
            completion.text=LanguageService.Translate("Completion")+": "+(snapshot.mainCompletion+snapshot.extraCompletion).ToString("0.00",CultureInfo.InvariantCulture)+"%";
            completionParts.text=snapshot.mainCompletion.ToString("0.00",CultureInfo.InvariantCulture)+"+"+
                snapshot.extraCompletion.ToString("0.00",CultureInfo.InvariantCulture)+"%";
            completion.color=snapshot.mainCompletion>=100 ? Color.yellow : Color.white;
            completionParts.color=snapshot.extraCompletion>=18 ? Color.yellow : Color.white;
            var progress=OriginalMenuProgress.Load();
            int[] main={2,9,13,16,23,27,34,35};
            for (int i=0;i<storyIndicators.Length;i++)
                storyIndicators[i].gameObject.SetActive(i < 8 ? progress.story >= main[i] : progress.alpha >= (i == 8 ? 5 : 17));
            keyView.SetActive(Read("profile.mirikey")>0);
            keyLabel.text=Read("profile.mirikey").ToString("0",CultureInfo.InvariantCulture);
        }
        public static double Read(string key)
        {
            if (double.TryParse(PlayerPrefs.GetString(key,""),NumberStyles.Float,CultureInfo.InvariantCulture,out double value)) return value;
            return PlayerPrefs.GetInt(key,0);
        }
        void Activate()
        {
            if (!Interactive) return;
            if (page == 0) {
                page=cursor == 0 ? 1 : 2;
                if (page == 1) {
                    achievementOffset=0;
                    for (int i=0;i<achievementRows.Length;i++) {
                        var item=definition.achievements[i];
                        bool unlocked=Read("achievements."+item.key)>0;
                        bool hidden=item.hidden && !unlocked;
                        achievementIcons[i].texture=ProfileAssets.Achievement(i,item.overlay,hidden);
                        achievementNames[i].text=hidden ? "?????" : LanguageService.Translate(item.name);
                        achievementDescriptions[i].text=hidden ? "?????????????????????????" : LanguageService.Translate(item.description);
                        achievementDim[i].gameObject.SetActive(!unlocked);
                        achievementRows[i].anchoredPosition=new Vector2(23,-25*i);
                    }
                }
                else {
                    for (int i=0;i<titleRows.Length;i++) {
                        var item=titles[i]; titleIcons[i].texture=ProfileAssets.Title(item.sprite);
                        titleIcons[i].rectTransform.sizeDelta=new Vector2(titleIcons[i].texture.width,titleIcons[i].texture.height);
                        titleNames[i].text=item.drawName ? item.Name(PlayerPrefs.GetInt("profile.soundscan_medals",0)) : "";
                        titleRows[i].anchoredPosition=new Vector2(62+160*(i-titleIndex),-13);
                    }
                    PaintTitle();
                }
                moved=double.NegativeInfinity; rowsMoving=false; PaintPage();
            }
            else if (page == 1) { page=cursor=0; PaintPage(); }
            else {
                PlayerPrefs.SetString("profile.selected_title",titles[titleIndex].key); PlayerPrefs.Save();
                page=0; cursor=1; PaintOverview(); PaintPage();
                FmodAudio.For(effects).PlayOriginal("select",OriginalOptions.Get(7)/100);
            }
        }
        void PaintTitle()
        {
            int medals=PlayerPrefs.GetInt("profile.soundscan_medals",0);
            titleName.text=titles[titleIndex].Name(medals);
            titleDescription.text=Wrap(LanguageService.Translate(titles[titleIndex].Description(medals)),titleDescription,150);
            titleDescription.lineAdvance=12;
        }
        static string Wrap(string value,BitmapText label,float width)
        {
            string result="",line="";
            foreach (string word in value.Split(' ')) {
                string next=line.Length == 0 ? word : line+" "+word;
                if (line.Length>0 && label.Width(next)>width) { result+=line+"\n"; line=word; }
                else line=next;
            }
            return result+line;
        }
        void MoveTitle(int index)
        {
            if (!Interactive || page != 2 || index == titleIndex) return;
            for (int i=0;i<titleRows.Length;i++) rowFrom[i]=titleRows[i].anchoredPosition;
            titleIndex=index; moved=Time.realtimeSinceStartupAsDouble; rowsMoving=true; PaintTitle(); CursorSound();
        }
        void MoveHorizontal(int direction,bool wrap)
        {
            if (!Interactive) return;
            if (page == 0) { cursor=1-cursor; PaintPage(); CursorSound(); }
            else if (page == 2) MoveTitle(wrap ? (titleIndex+direction+titles.Length)%titles.Length :
                Mathf.Clamp(titleIndex+direction,0,titles.Length-1));
        }
        void ScrollAchievements(int direction)
        {
            if (!Interactive || page != 1) return;
            int nextOffset=Mathf.Clamp(achievementOffset+direction,0,Math.Max(0,achievementRows.Length-5));
            if (nextOffset == achievementOffset) return;
            for (int i=0;i<achievementRows.Length;i++) rowFrom[i]=achievementRows[i].anchoredPosition;
            achievementOffset=nextOffset; moved=Time.realtimeSinceStartupAsDouble; rowsMoving=true;
        }
        void CursorSound() => FmodAudio.For(effects).PlayOriginal("sfx_songsel_cursor",OriginalOptions.Get(7)/100);
        void Cancel()
        {
            if (!Interactive) return;
            if (page != 0) {
                cursor=page == 2 ? 1 : 0; page=0;
                titleIndex=Math.Max(0,Array.FindIndex(titles,item => item.key == PlayerPrefs.GetString("profile.selected_title","default")));
                PaintOverview(); PaintPage(); return;
            }
            Interactive=false; closing=true; moving=true; began=Time.realtimeSinceStartupAsDouble;
            from=window.anchoredPosition; Closing?.Invoke();
        }
        void Update()
        {
            if (!view.activeInHierarchy) return;
            double now=Time.realtimeSinceStartupAsDouble;
            if (moving) {
                float t=Mathf.Clamp01((float)(now-began));
                window.anchoredPosition=Vector2.Lerp(from,new Vector2(closing ? -280 : 20,-44),OriginalSongTransition.OutExpo(t));
                if (t >= 1) { moving=false; if (closing) { view.SetActive(false); Back?.Invoke(); return; } }
            }
            if (page == 1 && rowsMoving) {
                for (int i=0;i<achievementRows.Length;i++)
                    achievementRows[i].anchoredPosition=Vector2.Lerp(rowFrom[i],new Vector2(23,-25*(i-achievementOffset)),
                        OriginalSongTransition.OutExpo(Mathf.Clamp01((float)(now-moved)*60/25)));
                if (now-moved>=25d/60) rowsMoving=false;
            }
            if (page == 2 && rowsMoving) {
                for (int i=0;i<titleRows.Length;i++) {
                    float t=Mathf.Clamp01((float)(now-moved)*2);
                    titleRows[i].anchoredPosition=Vector2.Lerp(rowFrom[i],new Vector2(62+160*(i-titleIndex),-13),1-(1-t)*(1-t));
                }
                if (now-moved>=.5) rowsMoving=false;
            }
            if (!Interactive || Time.frameCount <= openedFrame) return;
            if (MobileInput.GetKeyDown(KeyCode.LeftArrow)) MoveHorizontal(-1,true);
            else if (MobileInput.GetKeyDown(KeyCode.RightArrow)) MoveHorizontal(1,true);
            if (Input.mouseScrollDelta.y != 0) {
                int direction=Input.mouseScrollDelta.y>0 ? -1 : 1;
                if (page == 1) ScrollAchievements(direction); else MoveHorizontal(direction,false);
            }
            if (page == 1) {
                if (MobileInput.GetKeyDown(KeyCode.UpArrow)) ScrollAchievements(-1);
                else if (MobileInput.GetKeyDown(KeyCode.DownArrow)) ScrollAchievements(1);
            }
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Activate();
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Cancel();
        }
    }
    public static class ProfileAssets
    {
        static readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
        public static Texture2D Texture(string name,int frame=0,string folder="Profile")
        {
            string key=folder+"/"+name+"_"+frame;
            if (!textures.TryGetValue(key,out var image)) {
                image=new Texture2D(2,2,TextureFormat.RGBA32,false) { name=key,filterMode=FilterMode.Point };
                image.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root,key+".png")));
                textures.Add(key,image);
            }
            return image;
        }
        public static Texture2D Title(string name) => Texture(name,0,"Rating");
        public static Texture2D Achievement(int index,int overlay,bool hidden)
        {
            string key="achievement-composite-"+(hidden ? -1 : index);
            if (textures.TryGetValue(key,out var image)) return image;
            var icon=Texture(hidden ? "sp_achievement_hidden" : "sp_achievements",hidden ? 0 : index);
            var tint=Texture("sp_achievements_overlay",hidden ? 0 : overlay);
            var pixels=icon.GetPixels(); var colors=tint.GetPixels();
            for (int i=0;i<pixels.Length;i++) {
                Color pixel=pixels[i]; pixel.r*=colors[i].r; pixel.g*=colors[i].g; pixel.b*=colors[i].b; pixels[i]=pixel;
            }
            image=new Texture2D(icon.width,icon.height,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
            image.SetPixels(pixels); image.Apply(); textures.Add(key,image); return image;
        }
    }
}
