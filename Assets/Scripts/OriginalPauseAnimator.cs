using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalPauseAnimator : MonoBehaviour
    {
        public RawImage bar, menu, cursor;
        public Texture2D[] menuFrames;
        public bool noRetry;
        public int selection;
        public float barWidth, menuHeight;
        double started;
        bool closing;
        public bool IsAnimating { get; private set; }
        public int Selection => selection;

        public void Open(bool hideRetry)
        {
            Place(bar, new Vector2(320, 7), new Vector2(160, 3), 160);
            Place(menu, new Vector2(173, 25), new Vector2(86, 12), 160);
            Place(cursor, new Vector2(47, 13), new Vector2(0, 6), 88);
            noRetry = hideRetry;
            selection = 0;
            closing = false;
            started = Time.realtimeSinceStartupAsDouble;
            IsAnimating = true;
            gameObject.SetActive(true);
            Sample(0);
        }
        public void Close()
        {
            if (closing || !gameObject.activeSelf) return;
            closing = true;
            IsAnimating = true;
            started = Time.realtimeSinceStartupAsDouble;
            Sample(0);
        }
        public void Move(int delta, bool wrap = true)
        {
            if (closing) return;
            if (noRetry)
                selection = wrap ? (selection == 0 ? 2 : 0) :
                    Mathf.Clamp(selection + delta * 2, 0, 2);
            else selection = wrap ? (selection + delta + 3) % 3 : Mathf.Clamp(selection + delta, 0, 2);
            cursor.rectTransform.anchoredPosition = new Vector2(88 + 48 * selection, -89);
        }
        void Update()
        {
            if (!IsAnimating) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
            Sample(elapsed);
            if (elapsed >= (closing ? .25f : .45f))
            {
                IsAnimating = false;
                if (closing) gameObject.SetActive(false);
            }
        }
        public void Sample(float elapsed)
        {
            float t = OriginalSongTransition.OutExpo(Mathf.Clamp01(elapsed / .25f));
            if (closing) t = 1 - t;
            barWidth = t;
            menuHeight = closing ? t :
                OriginalSongTransition.OutExpo(Mathf.Clamp01((elapsed - .2f) / .25f));
            if (menuFrames != null && menuFrames.Length > 0)
                menu.texture = menuFrames[Mathf.Clamp(noRetry ? 1 : 0, 0, menuFrames.Length - 1)];
            bar.rectTransform.localScale = new Vector3(barWidth, 1, 1);
            menu.rectTransform.localScale = new Vector3(1, menuHeight, 1);
            cursor.rectTransform.localScale = new Vector3(1, menuHeight, 1);
            cursor.rectTransform.anchoredPosition = new Vector2(88 + 48 * selection, -89);
        }
        static void Place(RawImage image, Vector2 size, Vector2 origin, float x)
        {
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(origin.x / size.x, 1 - origin.y / size.y);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(x, -89);
        }
    }
}
