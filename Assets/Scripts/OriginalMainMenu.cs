using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalMainMenu : MonoBehaviour
    {
        public OriginalArt art;
        public OriginalMenuButton[] buttons;
        public RectTransform ratingRoot;
        public RawImage portrait;
        public RectTransform[] diamonds;
        public CanvasGroup portraitOpacity;
        public AudioSource music, effects;
        public AudioClip backgroundMusic, cursorSound, lockedSound;
        public OriginalMenuBackground background;
        public Action<OriginalMenuEntry> Activated;
        public Action Cancelled;
        public bool interactive = true;
        public int Selected { get; private set; }
        public int Hovered { get; private set; }
        public int Count { get; private set; }
        public OriginalMenuProgress progress;
        double started, moved;
        float movementDuration = .5f;
        bool initialized;
        bool subview;
        bool ratingSubview;
        bool profileSubview;
        double subviewAt;
        Vector2[] subviewPositions;
        void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                buttons[i].button.onClick.AddListener(() => Activate(index));
            }
        }
        public void Show(bool restartMusic = true)
        {
            gameObject.SetActive(true);
            progress = OriginalMenuProgress.Load();
            Configure(progress);
            initialized = true;
            started = moved = Time.realtimeSinceStartupAsDouble;
            interactive = true;
            subview = false;
            ratingSubview = false;
            profileSubview = false;
            ratingRoot.GetComponent<OriginalRatingDisplay>()?.Refresh(RatingProfile.Display,
                PlayerPrefs.GetInt("profile.highest_class",0));
            RefreshPortrait();
            if (restartMusic) {
                FmodAudio.For(music).SetClip(backgroundMusic);
                FmodAudio.For(music).loop = true; FmodAudio.For(music).Play();
            }
        }
        public void RefreshPortrait()
        {
            var portraits = MenuPortraitLibrary.Load();
            var texture = CharacterAssets.Portrait(portraits.portraits[portraits.Equipped].sprite);
            portrait.texture = texture;
            portrait.rectTransform.sizeDelta = new Vector2(texture.width*.166f,texture.height*.166f);
        }
        public void OpenSubview()
        {
            interactive = false; subview = true; subviewAt = Time.realtimeSinceStartupAsDouble;
            subviewPositions = buttons.Take(Count).Select(row => ((RectTransform)row.transform).anchoredPosition).ToArray();
            FmodAudio.For(effects).PlayOriginal("select",OriginalOptions.Get(7)/100);
        }
        public void OpenRatingSubview()
        {
            interactive = false; ratingSubview = true;
            FmodAudio.For(effects).PlayOriginal("select",OriginalOptions.Get(7)/100);
        }
        public void OpenProfileSubview()
        {
            OpenSubview(); profileSubview=true;
        }
        public void CloseRatingSubview()
        {
            ratingSubview = false;
        }
        public void Configure(OriginalMenuProgress state)
        {
            progress = state;
            var entries = OriginalMenuData.Load().buttons.Where(entry => entry.Visible(state) &&
                entry.destination != "scene_story" && entry.destination != "scene_nh_opening_story").ToArray();
            if (entries.Length > buttons.Length) throw new InvalidOperationException("Original menu button pool exhausted");
            Count = entries.Length;
            Selected = Mathf.Clamp(PlayerPrefs.GetInt("mainMenuSelection", 0), 0, Count - 1);
            Hovered = Selected;
            for (int i = 0; i < buttons.Length; i++)
            {
                var row = buttons[i];
                row.gameObject.SetActive(i < Count);
                if (i >= Count) continue;
                row.menu = this; row.index = i; row.entry = entries[i];
                row.title.text = LanguageService.Translate(entries[i].title);
                row.leftIcon.texture = art.Texture(entries[i].icon, 0);
                row.rightIcon.texture = art.Texture(entries[i].icon, 1);
                bool unlocked = state.story >= entries[i].unlockProgress || state.unlockAll;
                row.disabledOverlay.gameObject.SetActive(!unlocked);
                row.unlockText.gameObject.SetActive(!unlocked);
                row.unlockText.text = entries[i].unlockText;
                row.from = new Vector2(-150, -(90 + (i - Selected) * 29));
                row.target = new Vector2(i == Selected ? 24 : 18, -(90 + (i - Selected) * 29));
                ((RectTransform)row.transform).anchoredPosition = row.from;
                row.opacity.alpha = 0;
            }
            Paint();
        }
        public void Move(int delta, bool wrap)
        {
            if (!interactive || Count == 0 || !ReadyForInput) return;
            int index = wrap ? (Selected + delta + Count) % Count : Mathf.Clamp(Selected + delta, 0, Count - 1);
            if (index == Selected) return;
            Selected = Hovered = index;
            moved = Time.realtimeSinceStartupAsDouble; movementDuration = .5f;
            for (int i = 0; i < Count; i++)
            {
                buttons[i].from = ((RectTransform)buttons[i].transform).anchoredPosition;
                buttons[i].target = new Vector2(i == Selected ? 24 : 18, -(90 + (i - Selected) * 29));
            }
            Paint(); PlayCursor();
        }
        public void Hover(int index)
        {
            if (!interactive || !ReadyForInput || index < 0 || index >= Count || index == Hovered) return;
            Hovered = index; Paint(); PlayCursor();
        }
        void Paint()
        {
            for (int i = 0; i < Count; i++)
            {
                bool selected = i == Hovered;
                buttons[i].background.texture = art.Texture(selected ? "sp_43button_sel" : "sp_43button_unsel");
                buttons[i].title.color = selected ? Color.black : Color.white;
            }
        }
        void PlayCursor() { if (cursorSound != null) FmodAudio.For(effects).PlayOneShot(cursorSound); }
        public void Activate(int index)
        {
            if (!interactive || !ReadyForInput || index < 0 || index >= Count) return;
            var entry = buttons[index].entry;
            bool obscured = entry.obfuscate == 1 ? progress.alpha == 3 || progress.alpha == 4 :
                entry.obfuscate == 2 && progress.alpha == 3;
            if (obscured) return;
            if (progress.story < entry.unlockProgress && !progress.unlockAll)
            {
                if (lockedSound != null) FmodAudio.For(effects).PlayOneShot(lockedSound);
                return;
            }
            PlayerPrefs.SetInt("mainMenuSelection", index);
            Activated?.Invoke(entry);
        }
        void Update()
        {
            if (!initialized) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
            Sample(elapsed, (float)(Time.realtimeSinceStartupAsDouble - moved));
            if (subview) {
                float subElapsed = (float)(Time.realtimeSinceStartupAsDouble-subviewAt);
                if (profileSubview) {
                    float fade=1-OriginalSongTransition.OutExpo(Mathf.Clamp01(subElapsed));
                    portraitOpacity.alpha=fade;
                    for (int i=0;i<diamonds.Length;i++) {
                        var image=diamonds[i].GetComponent<RawImage>();
                        image.color=new Color(1,1,1,(i == 0 ? 1 : .5f)*fade);
                    }
                }
                for (int i = 0; i < Count; i++) {
                    float t = Mathf.Clamp01((subElapsed-i*3f/60)/(40f/60));
                    ((RectTransform)buttons[i].transform).anchoredPosition = subviewPositions[i]+new Vector2(-40*Mathf.Pow(t,5),0);
                    buttons[i].opacity.alpha = 1-(t <= 0 ? 0 : t >= 1 ? 1 : Mathf.Pow(2,10*t-10));
                    buttons[i].opacity.blocksRaycasts = false;
                }
                float rt = Mathf.Clamp01((subElapsed-15f/60)/(40f/60));
                ratingRoot.anchoredPosition = new Vector2(7,-Mathf.Lerp(7,-30,rt <= 0 ? 0 : rt >= 1 ? 1 : Mathf.Pow(2,10*rt-10)));
                return;
            }
            if (ratingSubview || !interactive || elapsed < 55f / 60) return;
            if (MobileInput.GetKeyDown(KeyCode.DownArrow)) Move(1, true);
            else if (MobileInput.GetKeyDown(KeyCode.UpArrow)) Move(-1, true);
            if (Input.mouseScrollDelta.y != 0) Move(Input.mouseScrollDelta.y < 0 ? 1 : -1, false);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Activate(Hovered);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6))) Cancelled?.Invoke();
        }
        bool ReadyForInput => !initialized || Time.realtimeSinceStartupAsDouble - started >= 55d / 60;
        public void Sample(float elapsed, float moveElapsed)
        {
            float move = OriginalSongTransition.OutExpo(Mathf.Clamp01(moveElapsed / movementDuration));
            for (int i = 0; i < Count; i++)
            {
                var row = buttons[i];
                ((RectTransform)row.transform).anchoredPosition = Vector2.LerpUnclamped(row.from, row.target, move);
                float fade = Mathf.Clamp01((elapsed - i * .05f) / (2f / 3));
                row.opacity.alpha = 1 - Mathf.Pow(1 - fade, 5);
                row.opacity.blocksRaycasts = interactive;
            }
            ratingRoot.anchoredPosition = new Vector2(7, -Mathf.Lerp(-26, 7,
                OriginalSongTransition.OutExpo(Mathf.Clamp01(elapsed / (2f / 3)))));
            float entry = Mathf.Clamp01((elapsed - 2f / 3) / (25f / 60));
            portraitOpacity.alpha = 1 - Mathf.Pow(1 - entry, 5);
            float turn = OriginalSongTransition.OutExpo(Mathf.Clamp01(elapsed / (25f / 60)));
            float scale = OriginalSongTransition.OutExpo(Mathf.Clamp01(elapsed / (2f / 3)));
            for (int i = 0; i < diamonds.Length; i++)
            {
                diamonds[i].GetComponent<RawImage>().color=new Color(1,1,1,i == 0 ? 1 : .5f);
                diamonds[i].localScale = Vector3.one * (i == 0 ? 60 : 65) * scale;
                float angle = i == 0 ? Mathf.Lerp(-45, 45, turn) :
                    Mathf.Lerp(-50, 40, turn) + Mathf.Max(0, elapsed - 25f / 60) * 60 * (i == 1 ? .5f : .75f);
                diamonds[i].localEulerAngles = new Vector3(0, 0, -angle);
            }
        }
        void OnDisable() { FmodAudio.Stop(music); }
    }
}
