using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    [Serializable] public sealed class MenuPortrait
    {
        public string name, subtype, description, sprite, key;
        public int border;
    }
    [Serializable] public sealed class MenuPortraitLibrary
    {
        public MenuPortrait[] portraits;
        static MenuPortraitLibrary cached;
        public static MenuPortraitLibrary Load()
        {
            if (cached == null) cached = JsonUtility.FromJson<MenuPortraitLibrary>(File.ReadAllText(
                Path.Combine(ContentFiles.Root,"Characters/characters.json")));
            return cached;
        }
        public int Equipped => Mathf.Clamp(PlayerPrefs.GetInt("profile.selected_menu_portrait",0),0,portraits.Length-1);
    }
    public sealed class OriginalCharacters : MonoBehaviour
    {
        public GameObject view;
        public RectTransform[] rows;
        public RawImage[] borders, equipped;
        public BitmapText[] names, subtypes;
        public Button[] buttons;
        public Button back;
        public AudioSource effects;
        public Action Back, Closing, PortraitChanged;
        public bool Interactive;
        MenuPortraitLibrary data;
        Vector2[] from, targets;
        int index, openedFrame;
        double began, moved, closed;
        bool entering, closing;
        public void Initialize()
        {
            OriginalUiBindings.Restore(this, "Characters", view);
            data = MenuPortraitLibrary.Load();
            if (rows.Length != data.portraits.Length) throw new InvalidDataException("Character scene row count mismatch.");
            from = new Vector2[rows.Length]; targets = new Vector2[rows.Length];
            for (int i = 0; i < buttons.Length; i++) {
                int choice = i;
                buttons[i].onClick.AddListener(() => {
                    if (!Interactive) return;
                    if (index == choice) Equip();
                    else MoveTo(choice);
                });
            }
            back.onClick.AddListener(Close);
        }
        public void Show()
        {
            view.SetActive(true); Interactive = true; closing = false; entering = true;
            openedFrame = Time.frameCount;
            began = moved = Time.realtimeSinceStartupAsDouble;
            index = 0;
            for (int i = 0; i < rows.Length; i++) {
                var portrait = data.portraits[i];
                borders[i].texture = ShopAssets.Texture("sp_cs_borders",portrait.border);
                names[i].text = portrait.name;
                subtypes[i].text = LanguageService.Translate(portrait.subtype);
                rows[i].anchoredPosition = new Vector2(-100,-(77+30*i));
            }
            RefreshEquipped();
        }
        void RefreshEquipped()
        {
            for (int i = 0; i < equipped.Length; i++) equipped[i].gameObject.SetActive(i == data.Equipped);
        }
        void MoveTo(int next)
        {
            if (!Interactive || index == next) return;
            entering = false; index = next; moved = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < rows.Length; i++) {
                from[i] = rows[i].anchoredPosition;
                targets[i] = new Vector2(i == index ? 24 : 14,-(77+30*(i-index)));
            }
            FmodAudio.For(effects).PlayOriginal("sfx_songsel_cursor",OriginalOptions.Get(7)/100);
        }
        void Equip()
        {
            if (!Interactive) return;
            PlayerPrefs.SetInt("profile.selected_menu_portrait",index);
            PlayerPrefs.SetString("profile.selected_menu_portrait_key",data.portraits[index].key);
            PlayerPrefs.Save();
            FmodAudio.For(effects).PlayOriginal("select",OriginalOptions.Get(7)/100);
            RefreshEquipped(); PortraitChanged?.Invoke();
        }
        void Close()
        {
            if (!Interactive) return;
            Interactive = false; closing = true; entering = false; closed = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < rows.Length; i++) from[i] = rows[i].anchoredPosition;
            Closing?.Invoke();
        }
        void Update()
        {
            if (data == null || !view.activeInHierarchy) return;
            double now = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < rows.Length; i++) {
                if (closing) {
                    float exit = Mathf.Clamp01((float)(now-closed)-(3+i-index)*3f/60);
                    rows[i].anchoredPosition = new Vector2(Mathf.Lerp(from[i].x,-200,OriginalSongTransition.OutExpo(exit)),from[i].y);
                }
                else if (entering) {
                    float x = OriginalSongTransition.OutExpo(Mathf.Clamp01((float)(now-began)-i*3f/60));
                    rows[i].anchoredPosition = new Vector2(i == index ?
                        Mathf.Lerp(-100,24,1-Mathf.Pow(1-Mathf.Clamp01((float)(now-began)*2),5)) :
                        Mathf.Lerp(-100,14,x),-(77+30*i));
                }
                else {
                    float t = 1-Mathf.Pow(1-Mathf.Clamp01((float)(now-moved)*2),5);
                    rows[i].anchoredPosition = Vector2.Lerp(from[i],targets[i],t);
                }
            }
            if (closing && now-closed >= 20d/60) {
                closing = false; view.SetActive(false); Back?.Invoke(); return;
            }
            if (!Interactive || Time.frameCount <= openedFrame) return;
            int direction = MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            bool wheel = Input.mouseScrollDelta.y != 0;
            if (wheel) direction = Input.mouseScrollDelta.y > 0 ? -1 : 1;
            if (direction != 0) MoveTo(wheel ? Mathf.Clamp(index+direction,0,rows.Length-1) :
                (index+direction+rows.Length)%rows.Length);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Equip();
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Close();
        }
    }
    public static class CharacterAssets
    {
        static readonly Dictionary<string,Texture2D> portraits = new Dictionary<string,Texture2D>();
        public static Texture2D Portrait(string sprite)
        {
            if (!portraits.TryGetValue(sprite,out var image)) {
                image = new Texture2D(2,2) { name="sp_cs_"+sprite,filterMode=FilterMode.Bilinear };
                image.LoadImage(File.ReadAllBytes(Path.Combine(ContentFiles.Root,"Shop","sp_cs_"+sprite+"_0.png")));
                portraits.Add(sprite,image);
            }
            return image;
        }
    }
}
