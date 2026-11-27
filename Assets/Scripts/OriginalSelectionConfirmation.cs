using System;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    // o_songselect_Create and o_songselect_newconfirm draw/step events.
    public sealed class OriginalSelectionConfirmation : MonoBehaviour
    {
        public RectTransform optionsPanel, content;
        public BitmapText[] values;
        public BitmapText[] labels;
        public BitmapText beginLabel;
        public Button[] optionButtons, decreaseButtons, increaseButtons;
        public RawImage cursorArrows;
        public CanvasGroup topControls;
        public Action<int, int> Change;
        public Action<int> Focus;
        public Action Begin;
        SceneBindings ui;
        SongRow selected;
        double started;
        float scrollY;
        int cursor;
        Vector2 originalContent;

        public void Initialize(SceneBindings bindings)
        {
            ui = bindings;
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int index = i;
                optionButtons[i].onClick.AddListener(() => { Focus?.Invoke(index); Change?.Invoke(index, 1); });
                decreaseButtons[i].onClick.AddListener(() => { Focus?.Invoke(index); Change?.Invoke(index, -1); });
                increaseButtons[i].onClick.AddListener(() => { Focus?.Invoke(index); Change?.Invoke(index, 1); });
            }
        }
        public void Open(string songId)
        {
            string[] names = { "Difficulty", "Note Sounds", "Top Display", "Scroll Speed", "Mirror Mode", "Boost Type", "Gauge Type" };
            for (int i = 0; i < labels.Length; i++) labels[i].text = LanguageService.Translate(names[i]);
            beginLabel.text = LanguageService.Translate("BEGIN SONG");
            selected = Array.Find(ui.rows, row => row.songId == songId);
            originalContent = ui.content.anchoredPosition;
            started = Time.realtimeSinceStartupAsDouble;
            scrollY = 0;
            SetCursor(0);
        }
        public void SetCursor(int value)
        {
            cursor = value;
            cursorArrows.rectTransform.anchoredPosition = new Vector2(2, -(value * 22 + (value == 7 ? 1 : 12)));
        }
        public void Sample(float seconds)
        {
            float t = Mathf.Clamp01((seconds - .25f));
            float ease = t < .5f ? 2 * t * t : 1 - Mathf.Pow(-2 * t + 2, 2) / 2;
            optionsPanel.anchoredPosition = new Vector2(Mathf.Lerp(-110, 4, ease), -60);
            float rowT = 1 - Mathf.Pow(1 - Mathf.Clamp01(seconds * 2), 2);
            if (selected != null)
            {
                float targetY = -selected.GetComponent<RectTransform>().anchoredPosition.y - 1;
                ui.content.anchoredPosition = new Vector2(0, Mathf.Lerp(originalContent.y, targetY, rowT));
            }
            float alpha = 1 - Mathf.Sin(Mathf.Clamp01(seconds * 2) * Mathf.PI / 2);
            if (topControls != null) { topControls.alpha = alpha; topControls.blocksRaycasts = false; }
            foreach (var row in ui.rows)
            {
                var group = row.GetComponent<CanvasGroup>();
                group.alpha = row == selected ? 1 : alpha;
                group.blocksRaycasts = false;
            }
        }
        void Update()
        {
            if (ui == null) return;
            Sample((float)(Time.realtimeSinceStartupAsDouble - started));
            float target = Mathf.Clamp(22 * (cursor - 2), 0, 7 * 22 + 13 - 104);
            scrollY = Mathf.Lerp(scrollY, target, 1 - Mathf.Pow(.8f, Time.unscaledDeltaTime * 60));
            content.anchoredPosition = new Vector2(0, scrollY);
        }
        public void Restore()
        {
            if (topControls != null) { topControls.alpha = 1; topControls.blocksRaycasts = true; }
            foreach (var row in ui.rows)
            {
                var group = row.GetComponent<CanvasGroup>();
                group.alpha = 1; group.blocksRaycasts = true;
            }
        }
    }
}
