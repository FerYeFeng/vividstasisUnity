using System;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalMenuTransition : MonoBehaviour
    {
        public RawImage background, diamond;
        public RectTransform[] corners;
        public Texture2D[] backgrounds, icons;
        public AudioSource sound;
        public AudioClip beginSound, leaveSound;
        Action covered;
        double started;
        bool changed;
        public bool IsRunning { get; private set; }
        public void Begin(int graphic, Action onCovered)
        {
            background.texture = backgrounds[graphic]; diamond.texture = icons[graphic];
            covered = onCovered; changed = false;
            started = Time.realtimeSinceStartupAsDouble;
            IsRunning = true; gameObject.SetActive(true);
            if (beginSound != null) FmodAudio.For(sound).PlayOneShot(beginSound);
            Sample(0);
        }
        void Update()
        {
            if (!IsRunning) return;
            float time = (float)(Time.realtimeSinceStartupAsDouble - started);
            if (!changed && time >= 1)
            {
                changed = true;
                if (leaveSound != null) FmodAudio.For(sound).PlayOneShot(leaveSound);
                var action = covered; covered = null; action?.Invoke();
            }
            Sample(time);
            if (time >= 2) { IsRunning = false; gameObject.SetActive(false); }
        }
        public void Sample(float time)
        {
            float entry = OriginalSongTransition.OutExpo(Mathf.Clamp01(time));
            float exit = time < 1 ? 0 : OriginalSongTransition.InExpo(Mathf.Clamp01((time - 1) * 2));
            float corner = time < 1 ? 100 * (1 - entry) : 100 * exit;
            Vector2[] positions = { new Vector2(-corner, -corner), new Vector2(165 + corner, -corner),
                new Vector2(165 + corner, 95 + corner), new Vector2(-corner, 95 + corner) };
            for (int i = 0; i < corners.Length; i++) corners[i].anchoredPosition = new Vector2(positions[i].x, -positions[i].y);
            float alpha = time < 1 ? Mathf.Clamp01(time * 2) : 1 - Mathf.Clamp01((time - 1.25f) * 4);
            background.color = new Color(1, 1, 1, alpha);
            float scale = time < 1 ? entry : 1 + exit;
            diamond.rectTransform.localScale = new Vector3(scale, scale, 1);
            diamond.rectTransform.localEulerAngles = new Vector3(0, 0, time < 1 ? 180 * (1 - entry) : -180 * exit);
            diamond.color = new Color(1, 1, 1, time < 1 ? 1 : 1 - Mathf.Clamp01((time - 1) * 2));
        }
    }
}
