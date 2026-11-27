using System;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalSystemOptions : MonoBehaviour
    {
        public RectTransform normalRows, selectedRows;
        public BitmapText[] normalNames, normalValues, selectedNames, selectedValues;
        public BitmapText category, description;
        public BitmapFont[] fonts;
        public RawImage cursor;
        public Button previousCategory, nextCategory, decrease, increase;
        public Button[] rowButtons;
        public AudioSource music, sounds;
        public AudioClip track, moveSound, categorySound, valueSound;
        public Action<int> Changed, Activate;
        public Action Closed;
        public Action BindingsChanged;
        bool bindingPage, waitingForKey;
        int[] bindingIds;
        int savedSelection;
        readonly string[] bindingNames = { "Lane 1", "Lane 2", "Lane 3", "Lane 4", "Restart", "Confirm / Enter", "Back / Cancel" };
        public int Tab { get; private set; }
        public int Selection { get; private set; }
        public int SelectedId => OriginalOptions.Library.categories[Tab].options[Selection];
        float baseY = 38, fromY = 38;
        double moved;
        void Awake()
        {
            previousCategory.onClick.AddListener(() => ChangeTab(-1));
            nextCategory.onClick.AddListener(() => ChangeTab(1));
            decrease.onClick.AddListener(() => ChangeValue(-1, false));
            increase.onClick.AddListener(() => ChangeValue(1, false));
            for (int i = 0; i < rowButtons.Length; i++)
            {
                int index = i;
                rowButtons[i].onClick.AddListener(() => Focus(index));
            }
        }
        public void Open()
        {
            if (bindingPage) CloseBindings();
            Tab = Selection = 0;
            baseY = fromY = 38;
            moved = Time.realtimeSinceStartupAsDouble;
            Refresh();
            FmodAudio.For(music).SetClip(track); FmodAudio.For(music).loop = true; FmodAudio.For(music).Play();
            Sample(1);
        }
        void OnDisable() { FmodAudio.Stop(music); }
        public void ChangeTab(int delta)
        {
            if (bindingPage) return;
            Tab = (Tab + delta + OriginalOptions.Library.categories.Length) % OriginalOptions.Library.categories.Length;
            Selection = 0; Move(); Refresh(); Play(categorySound);
        }
        public void OpenLaneSettings()
        {
            ChangeTab(Array.FindIndex(OriginalOptions.Library.categories, item => item.title == "Lane Layout") - Tab);
        }
        public void MoveSelection(int delta, bool wrap = true)
        {
            int count = bindingPage ? bindingIds.Length : OriginalOptions.Library.categories[Tab].options.Length;
            int next = wrap ? (Selection + delta + count) % count :
                Mathf.Clamp(Selection + delta, 0, count - 1);
            if (next == Selection) return;
            Selection = next;
            Move(); Refresh(); Play(moveSound);
        }
        void Focus(int index)
        {
            if (bindingPage)
            {
                if (waitingForKey || index >= bindingIds.Length) return;
                Selection = index; waitingForKey = true; Refresh(); return;
            }
            if (index >= OriginalOptions.Library.categories[Tab].options.Length) return;
            if (Selection == index)
            {
                if (OriginalOptions.Library.options[SelectedId].type <= 1)
                    ChangeValue(1, MobileInput.GetKey(KeyCode.LeftShift) || MobileInput.GetKey(KeyCode.RightShift));
                else Activate?.Invoke(SelectedId);
                return;
            }
            Selection = index; Move(); Refresh(); Play(moveSound);
        }
        void Move() { fromY = baseY; moved = Time.realtimeSinceStartupAsDouble; }
        public void ChangeValue(int delta, bool fine)
        {
            if (bindingPage) { if (!waitingForKey) { waitingForKey = true; Refresh(); } return; }
            var option = OriginalOptions.Library.options[SelectedId];
            if (option.type > 1) return;
            float step = option.type == 0 ? 1 : option.increments[fine ? 0 : 1];
            OriginalOptions.Set(option.id, OriginalOptions.Get(option.id) + delta * step);
            Changed?.Invoke(option.id); Refresh(); Play(valueSound);
        }
        public void Refresh()
        {
            if (bindingPage) { RefreshBindings(); return; }
            var data = OriginalOptions.Library;
            var tab = data.categories[Tab];
            var font = fonts[Mathf.Clamp((int)OriginalOptions.Get(49), 0, fonts.Length - 1)];
            category.font = description.font = font;
            category.SetAllDirty(); description.SetAllDirty();
            category.text = LanguageService.Translate(tab.title);
            for (int i = 0; i < normalNames.Length; i++)
            {
                bool visible = i < tab.options.Length;
                normalNames[i].transform.parent.gameObject.SetActive(visible);
                selectedNames[i].transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;
                int id = tab.options[i];
                normalNames[i].font = normalValues[i].font = selectedNames[i].font = selectedValues[i].font = font;
                normalNames[i].SetAllDirty(); normalValues[i].SetAllDirty();
                selectedNames[i].SetAllDirty(); selectedValues[i].SetAllDirty();
                normalNames[i].text = selectedNames[i].text = OriginalOptions.Name(id);
                normalValues[i].text = selectedValues[i].text = OriginalOptions.Display(id);
                foreach (var label in new[] { normalNames[i], normalValues[i], selectedNames[i], selectedValues[i] })
                {
                    label.fit = label.fitHeight = true;
                    label.rectTransform.sizeDelta = new Vector2(196, 9);
                    label.rectTransform.anchoredPosition = new Vector2(0,
                        label == normalNames[i] || label == selectedNames[i] ? -1 : -10);
                    label.SetVerticesDirty();
                }
            }
            description.text = Wrap(OriginalOptions.Description(SelectedId), description, 192);
        }
        static string Wrap(string text, BitmapText label, float width)
        {
            string result = "", line = "";
            foreach (char character in text)
            {
                if (character == '\n') { result += line + "\n"; line = ""; continue; }
                if (label.Width(line + character) > width)
                {
                    int space = line.LastIndexOf(' ');
                    if (space >= 0) { result += line.Substring(0, space) + "\n"; line = line.Substring(space + 1); }
                    else { result += line + "\n"; line = ""; }
                }
                line += character;
            }
            return result + line;
        }
        void Update()
        {
            if (bindingPage)
            {
                if (waitingForKey)
                {
                    if (Input.GetMouseButtonDown(1)) { waitingForKey = false; Refresh(); return; }
                    foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                    {
                        if (key == KeyCode.None || (int)key >= (int)KeyCode.Mouse0 || !MobileInput.GetKeyDown(key)) continue;
                        int id = bindingIds[Selection];
                        if (id == 5 && key == RhythmApp.BindingKey(6) || id == 6 && key == RhythmApp.BindingKey(5)) return;
                        RhythmApp.SaveBinding(id, key); BindingsChanged?.Invoke();
                        waitingForKey = false; Refresh(); Play(valueSound); return;
                    }
                    return;
                }
                if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) { CloseBindings(); return; }
                if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) { waitingForKey = true; Refresh(); return; }
                if (MobileInput.GetKeyDown(KeyCode.LeftControl) || MobileInput.GetKeyDown(KeyCode.RightControl))
                {
                    for (int i = 0; i < 7; i++) RhythmApp.SaveBinding(i, RhythmApp.DefaultBinding(i));
                    BindingsChanged?.Invoke(); Refresh(); return;
                }
                int direction = MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 :
                    Input.mouseScrollDelta.y > 0 ? -1 : Input.mouseScrollDelta.y < 0 ? 1 : 0;
                if (direction != 0) MoveSelection(direction, Input.mouseScrollDelta.y == 0);
                return;
            }
            if (MobileInput.GetKeyDown(KeyCode.W)) ChangeTab(-1);
            if (MobileInput.GetKeyDown(KeyCode.E)) ChangeTab(1);
            if (MobileInput.GetKeyDown(KeyCode.UpArrow)) MoveSelection(-1);
            if (MobileInput.GetKeyDown(KeyCode.DownArrow)) MoveSelection(1);
            if (Input.mouseScrollDelta.y != 0)
                MoveSelection(Input.mouseScrollDelta.y > 0 ? -1 : 1, false);
            bool fine = MobileInput.GetKey(KeyCode.LeftShift) || MobileInput.GetKey(KeyCode.RightShift);
            if (MobileInput.GetKeyDown(KeyCode.LeftArrow)) ChangeValue(-1, fine);
            if (MobileInput.GetKeyDown(KeyCode.RightArrow)) ChangeValue(1, fine);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) Activate?.Invoke(SelectedId);
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Closed?.Invoke();
            Sample((float)(Time.realtimeSinceStartupAsDouble - moved) / (40f / 60));
        }
        public void Sample(float progress)
        {
            if (bindingPage) return;
            float t = Mathf.Clamp01(progress);
            baseY = Mathf.Lerp(fromY, 38 - Selection * 23, 1 - Mathf.Pow(1 - t, 5));
            normalRows.anchoredPosition = new Vector2(0, -baseY);
            selectedRows.anchoredPosition = new Vector2(0, -(baseY - 38));
            cursor.rectTransform.anchoredPosition = new Vector2(23, -(baseY - 38 + Selection * 23 + 10));
        }
        public void OpenBindings()
        {
            savedSelection = Selection;
            bindingPage = true; waitingForKey = false; Selection = 0;
            bindingIds = OriginalOptions.Get(14) != 0 ? new[] { 0, 1, 2, 3, 4, 5, 6 } : new[] { 0, 1, 2, 3, 5, 6 };
            previousCategory.gameObject.SetActive(false); nextCategory.gameObject.SetActive(false);
            selectedRows.parent.gameObject.SetActive(false);
            normalRows.parent.GetComponent<RectMask2D>().enabled = false;
            normalRows.parent.Find("OriginalNormalBackground").gameObject.SetActive(false);
            transform.Find("sp_options2025").gameObject.SetActive(false);
            normalRows.anchoredPosition = Vector2.zero;
            Refresh();
        }
        void RefreshBindings()
        {
            category.text = LanguageService.Translate("Controller Settings");
            description.text = LanguageService.Translate(waitingForKey ? "Press any key to assign it." : "Press CTRL to reset to default");
            description.rectTransform.anchoredPosition = new Vector2(64, -160);
            description.rectTransform.sizeDelta = new Vector2(192, 10);
            description.fit = description.fitHeight = true;
            var font = fonts[Mathf.Clamp((int)OriginalOptions.Get(49), 0, fonts.Length - 1)];
            for (int i = 0; i < normalNames.Length; i++)
            {
                normalNames[i].transform.parent.gameObject.SetActive(i < bindingIds.Length);
                if (i >= bindingIds.Length) continue;
                int id = bindingIds[i];
                var row = (RectTransform)normalNames[i].transform.parent;
                row.anchoredPosition = new Vector2(0, -(id < 5 ? 19 + id * 10 : 91 + (id - 5) * 10));
                rowButtons[i].GetComponent<RectTransform>().sizeDelta = new Vector2(196, 10);
                normalNames[i].font = normalValues[i].font = font;
                normalNames[i].text = LanguageService.Translate(bindingNames[id]);
                normalValues[i].text = waitingForKey && i == Selection ? "..." : RhythmApp.BindingKey(id).ToString();
                normalNames[i].color = i == Selection ? Color.cyan : Color.white;
                normalNames[i].alignment = TextAnchor.UpperLeft;
                normalValues[i].alignment = TextAnchor.UpperRight;
                normalNames[i].rectTransform.anchoredPosition = new Vector2(14, 0);
                normalValues[i].rectTransform.anchoredPosition = new Vector2(145, 0);
                normalNames[i].rectTransform.sizeDelta = new Vector2(130, 9);
                normalValues[i].rectTransform.sizeDelta = new Vector2(40, 9);
                normalNames[i].fit = normalValues[i].fit = normalNames[i].fitHeight = normalValues[i].fitHeight = true;
                normalNames[i].SetAllDirty(); normalValues[i].SetAllDirty();
            }
            for (int i = 7; i <= 8; i++)
            {
                normalNames[i].transform.parent.gameObject.SetActive(true);
                ((RectTransform)normalNames[i].transform.parent).anchoredPosition =
                    new Vector2(0, i == 7 ? -9 : -81);
                normalNames[i].font = font;
                normalNames[i].text = LanguageService.Translate(i == 7 ? "Gameplay Bindings" : "Menu Bindings");
                normalNames[i].alignment = TextAnchor.UpperCenter;
                normalNames[i].color = Color.gray;
                normalNames[i].fit = normalNames[i].fitHeight = true;
                normalNames[i].rectTransform.anchoredPosition = Vector2.zero;
                normalNames[i].rectTransform.sizeDelta = new Vector2(196, 9);
                normalValues[i].text = "";
                rowButtons[i].interactable = false;
                normalNames[i].SetAllDirty();
            }
        }
        void CloseBindings()
        {
            bindingPage = waitingForKey = false; Selection = savedSelection;
            previousCategory.gameObject.SetActive(true); nextCategory.gameObject.SetActive(true);
            selectedRows.parent.gameObject.SetActive(true);
            normalRows.parent.GetComponent<RectMask2D>().enabled = true;
            normalRows.parent.Find("OriginalNormalBackground").gameObject.SetActive(true);
            transform.Find("sp_options2025").gameObject.SetActive(true);
            description.rectTransform.anchoredPosition = new Vector2(64, -148);
            description.rectTransform.sizeDelta = new Vector2(192, 32);
            description.fit = description.fitHeight = false;
            for (int i = 0; i < normalNames.Length; i++)
            {
                ((RectTransform)normalNames[i].transform.parent).anchoredPosition = new Vector2(0, -i * 23);
                rowButtons[i].GetComponent<RectTransform>().sizeDelta = new Vector2(196, 23);
                rowButtons[i].interactable = true;
                normalNames[i].color = Color.white;
                normalNames[i].alignment = normalValues[i].alignment = TextAnchor.UpperCenter;
            }
            Refresh(); Sample(1);
        }
        void Play(AudioClip clip) { if (clip != null) FmodAudio.For(sounds).PlayOneShot(clip); }
    }
}
