using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VividUnity
{
    public sealed class OriginalSongSearch : MonoBehaviour
    {
        public GameObject panel;
        public Button open, clear, close;
        public InputField input;
        public RectTransform viewport;
        public BitmapText query, placeholder, empty, tooltip;
        Vector2 viewportSize;
        RectTransform textViewport;
        Image bitmapCaret, bitmapSelection;
        float textScroll;
        public bool IsOpen => panel.activeSelf;
        public Action<bool> Changed;
        public void Initialize()
        {
            viewportSize = viewport.sizeDelta;
            input.customCaretColor = true;
            input.caretColor = Color.clear;
            input.selectionColor = Color.clear;
            var clip = new GameObject("SongSearchTextViewport", typeof(RectTransform), typeof(RectMask2D));
            textViewport = (RectTransform)clip.transform;
            textViewport.SetParent(query.transform.parent, false);
            textViewport.anchorMin = textViewport.anchorMax = textViewport.pivot = new Vector2(0, 1);
            textViewport.anchoredPosition = query.rectTransform.anchoredPosition;
            textViewport.sizeDelta = query.rectTransform.sizeDelta;
            query.transform.SetParent(textViewport, false);
            query.rectTransform.anchoredPosition = Vector2.zero;
            query.fit = false;
            query.raycastTarget = placeholder.raycastTarget = false;
            placeholder.transform.SetParent(textViewport, false);
            placeholder.rectTransform.anchoredPosition = Vector2.zero;
            bitmapSelection = NewImage("Selection", new Color(.35f, .65f, 1, .35f));
            bitmapSelection.transform.SetAsFirstSibling();
            bitmapCaret = NewImage("Caret", Color.white);
            var pointer = input.gameObject.AddComponent<BitmapSearchPointer>();
            pointer.owner = this;
            open.onClick.AddListener(() => SetOpen(!IsOpen));
            close.onClick.AddListener(() => SetOpen(false));
            clear.onClick.AddListener(() => { input.text = ""; input.ActivateInputField(); });
            input.onValueChanged.AddListener(_ => Refresh());
            panel.SetActive(false);
            input.gameObject.SetActive(false);
            Refresh();
        }
        Image NewImage(string name, Color color)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            node.transform.SetParent(textViewport, false);
            var image = node.GetComponent<Image>();
            image.color = color; image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = new Vector2(0, 1);
            return image;
        }
        public void SetOpen(bool value)
        {
            if (value == IsOpen) return;
            input.DeactivateInputField();
            panel.SetActive(value);
            input.gameObject.SetActive(value);
            viewport.sizeDelta = new Vector2(viewportSize.x, viewportSize.y - (value ? 18 : 0));
            if (!value) input.SetTextWithoutNotify("");
            textScroll = 0;
            Changed?.Invoke(value);
            Refresh();
            if (value) input.ActivateInputField();
        }
        public void Refresh(int count = -1)
        {
            string composition = input.isFocused ? Input.compositionString : "";
            query.text = input.text.Insert(Mathf.Clamp(input.caretPosition, 0, input.text.Length), composition);
            placeholder.text = LanguageService.Translate("Search all songs");
            placeholder.gameObject.SetActive(query.text.Length == 0);
            empty.text = LanguageService.Translate("No matching songs");
            if (count >= 0) empty.gameObject.SetActive(IsOpen && count == 0);
            tooltip.text = LanguageService.Translate("Search all songs");
            clear.interactable = input.text.Length != 0;
            if (textViewport != null) RefreshCaret(composition);
        }
        void RefreshCaret(string composition)
        {
            float width = textViewport.sizeDelta.x;
            int caret = Mathf.Clamp(input.caretPosition, 0, input.text.Length);
            float x = query.WidthInText(input.text.Substring(0, caret) + composition, query.text);
            float fullWidth = query.Width(query.text);
            textScroll = ScrollForCaret(textScroll, x, fullWidth, width);
            query.rectTransform.sizeDelta = new Vector2(Mathf.Max(width, fullWidth + 1), textViewport.sizeDelta.y);
            query.rectTransform.anchoredPosition = new Vector2(-textScroll, 0);
            bitmapCaret.rectTransform.anchoredPosition = new Vector2(x - textScroll, 0);
            bitmapCaret.rectTransform.sizeDelta = new Vector2(1, 10);
            bitmapCaret.gameObject.SetActive(IsOpen && input.isFocused &&
                input.selectionAnchorPosition == input.selectionFocusPosition &&
                Time.unscaledTime % 1 < .5f);
            int start = Mathf.Clamp(Mathf.Min(input.selectionAnchorPosition, input.selectionFocusPosition), 0, input.text.Length);
            int end = Mathf.Clamp(Mathf.Max(input.selectionAnchorPosition, input.selectionFocusPosition), 0, input.text.Length);
            float left = query.WidthInText(input.text.Substring(0, start), query.text),
                right = query.WidthInText(input.text.Substring(0, end), query.text);
            bitmapSelection.rectTransform.anchoredPosition = new Vector2(left - textScroll, 0);
            bitmapSelection.rectTransform.sizeDelta = new Vector2(right - left, 10);
            bitmapSelection.gameObject.SetActive(IsOpen && input.isFocused && end > start);
        }
        public static float ScrollForCaret(float scroll, float caret, float textWidth, float viewportWidth)
        {
            if (caret < scroll) scroll = caret;
            if (caret > scroll + viewportWidth - 1) scroll = caret - viewportWidth + 1;
            return Mathf.Clamp(scroll, 0, Mathf.Max(0, textWidth - viewportWidth + 1));
        }
        internal void Point(PointerEventData pointer, bool drag)
        {
            if (textViewport == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                textViewport, pointer.position, pointer.pressEventCamera, out var point)) return;
            float target = point.x + textScroll;
            int index = 0;
            float previous = 0;
            for (int i = 1; i <= input.text.Length; i++) {
                float next = query.WidthInText(input.text.Substring(0, i), query.text);
                if (target < (previous + next) / 2) break;
                index = i; previous = next;
            }
            if (!drag) input.selectionAnchorPosition = index;
            input.selectionFocusPosition = index;
            Refresh();
        }
        void LateUpdate()
        {
            if (IsOpen) Refresh();
            var canvas = open.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            tooltip.gameObject.SetActive(!IsOpen && open.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)open.transform, Input.mousePosition, camera));
        }
        public static Song[] Find(Song[] songs, string query)
        {
            string[] words = (query ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            return songs.Where(song => words.All(word =>
                Contains(song.title, word) || Contains(song.artist, word) || Contains(song.id, word) ||
                (song.charts ?? Array.Empty<ChartInfo>()).Any(chart =>
                    Contains(chart.title, word) || Contains(chart.artist, word)))).ToArray();
        }
        static bool Contains(string value, string query) =>
            (value ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
