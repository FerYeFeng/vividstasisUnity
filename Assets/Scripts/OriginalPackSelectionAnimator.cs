using UnityEngine;

namespace VividUnity
{
    public sealed class OriginalPackSelectionAnimator : MonoBehaviour
    {
        public RectTransform[] cards;
        public CanvasGroup opacity;
        public OriginalMenuBackground background;
        Vector2[] from;
        int cursor;
        double opened, moved;
        float backgroundTime;
        void OnEnable()
        {
            if (background == null || opacity == null) return;
            opened = Time.realtimeSinceStartupAsDouble;
            backgroundTime = background.LastRenderedTime;
            background.sourceView.SetActive(true);
            opacity.alpha = 0;
        }
        public void SetCursor(int value, bool animate)
        {
            cursor = value;
            if (from == null) from = new Vector2[cards.Length];
            moved = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < cards.Length; i++)
            {
                if (!animate) cards[i].anchoredPosition = new Vector2(30, -(60 + (i - cursor) * 70));
                from[i] = cards[i].anchoredPosition;
            }
        }
        void Update()
        {
            if (from == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            opacity.alpha = Mathf.Sin(Mathf.Clamp01((float)(now - opened) * 2) * Mathf.PI / 2);
            float t = Mathf.Clamp01((float)(now - moved) * 4);
            float ease = 1 - (1 - t) * (1 - t);
            for (int i = 0; i < cards.Length; i++)
                cards[i].anchoredPosition = Vector2.Lerp(from[i], new Vector2(30, -(60 + (i - cursor) * 70)), ease);
            backgroundTime += Time.unscaledDeltaTime;
            background.sourceView.SetActive(true);
            background.Render(backgroundTime);
        }
    }
}
