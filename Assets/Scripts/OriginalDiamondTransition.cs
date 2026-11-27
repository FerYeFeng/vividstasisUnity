using System;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalDiamondTransition : MonoBehaviour
    {
        public RawImage diamond;
        public AudioSource sound;
        public AudioClip cue;
        double started;
        bool resultsEntry, changed;
        Color tint = Color.white;
        Action covered;
        public bool IsRunning { get; private set; }
        public void Begin(bool intoResults, Action onCovered, Color? color = null)
        {
            tint = color ?? Color.white;
            resultsEntry = intoResults; covered = onCovered; changed = false;
            started = Time.realtimeSinceStartupAsDouble;
            IsRunning = true; gameObject.SetActive(true);
            if (cue != null) FmodAudio.For(sound).PlayOneShot(cue);
            Sample(0);
        }
        public void Cancel()
        {
            IsRunning = false; covered = null;
            gameObject.SetActive(false);
        }
        void Update()
        {
            if (!IsRunning) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
            if (!changed && elapsed >= 1)
            {
                changed = true;
                var callback = covered; covered = null;
                callback?.Invoke();
            }
            Sample(elapsed);
            if (elapsed >= 1 + 1f / 3) Cancel();
        }
        public void Sample(float elapsed)
        {
            float t = Mathf.Clamp01(elapsed);
            float ease = 1 - (1 - t) * (1 - t);
            diamond.rectTransform.localScale = new Vector3(Mathf.Lerp(1, 320, ease),
                Mathf.Lerp(1, resultsEntry ? 180 : 320, ease), 1);
            float angle = resultsEntry ? -45 + 360 * OriginalSongTransition.OutExpo(t) : 0;
            diamond.rectTransform.localEulerAngles = new Vector3(0, 0, -(45 + angle));
            float alpha = elapsed <= 1 ? resultsEntry ? 1 - Mathf.Pow(1 - t, 5) : 1 :
                Mathf.Clamp01(1 - (elapsed - 1) * 60 * .05f);
            diamond.color = new Color(tint.r, tint.g, tint.b, alpha);
        }
    }
}
