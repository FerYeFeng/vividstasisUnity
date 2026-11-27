using System;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalSongTransition : MonoBehaviour
    {
        public RectTransform[] drapes;
        public RawImage background, jacket;
        public RectTransform jacketRoot;
        public CanvasGroup jacketOpacity;
        public Image flash;
        public OriginalTransitionText[] letters;
        public OriginalTransitionText courseProgress;
        public string CourseProgress { get; set; } = "";
        public AudioSource sound;
        public AudioClip startSound;
        public const double AlarmDelay = 1d / 60;
        public const double RoomChangeAt = AlarmDelay + 4;
        public const double FinishAt = RoomChangeAt + 2;
        double started, departureAt;
        Action enterRoom;
        bool prepared, changed;
        public bool IsRunning { get; private set; }
        public double Elapsed => Time.realtimeSinceStartupAsDouble - started;
        public static float OutExpo(float value) => value <= 0 ? 0 : value >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * value);
        public static float InExpo(float value) => value <= 0 ? 0 : value >= 1 ? 1 : Mathf.Pow(2, 10 * (value - 1));
        static float Progress(float time, float delay, float duration) => Mathf.Clamp01((time - delay) / duration);
        public void Begin(Song song, ChartInfo chart, Texture texture, string jacketDesigner, bool backstage)
        {
            started = Time.realtimeSinceStartupAsDouble;
            prepared = changed = false;
            enterRoom = null; departureAt = double.PositiveInfinity;
            IsRunning = true;
            gameObject.SetActive(true);
            jacket.texture = texture;
            string[] texts = { song.title, song.artist, "NOTE DESIGNER", "JACKET DESIGNER",
                backstage ? "BACKSTAGE" : chart.difficulty, "Level " + chart.level,
                chart.designer, jacketDesigner };
            for (int i = 0; i < letters.Length; i++) letters[i].text = texts[i] ?? "";
            if (courseProgress != null) courseProgress.text = CourseProgress;
            int index = RhythmApp.DiffIndex(chart.difficulty);
            letters[4].outline = GmlRuntime.PackedColor(backstage ? 7209215 :
                new double[] { 2793472, 16734464, 255, 16711858 }[Mathf.Clamp(index, 0, 3)]);
            if (startSound != null) FmodAudio.For(sound).PlayOneShot(startSound);
            Sample(0, -1);
        }
        public void Ready(Action onCovered)
        {
            enterRoom = onCovered;
            prepared = true;
        }
        public void Cancel()
        {
            enterRoom = null; IsRunning = false;
            if (sound != null) FmodAudio.For(sound).Stop();
            gameObject.SetActive(false);
        }
        void Update()
        {
            if (!IsRunning) return;
            double time = Elapsed;
            if (!changed && prepared && time >= RoomChangeAt)
            {
                changed = true; departureAt = time;
                var callback = enterRoom; enterRoom = null;
                callback?.Invoke();
            }
            Sample((float)time, changed ? (float)(time - departureAt) : -1);
            if (changed && time - departureAt >= 2) Cancel();
        }
        // Timings and coordinates are from o_transitionsong Create/Alarm_0.
        public void Sample(float time, float departure)
        {
            float entryTime = time - (float)AlarmDelay;
            for (int i = 0; i < drapes.Length; i++)
            {
                float enter = OutExpo(Progress(entryTime, i / 12f, 2f / 3));
                float exit = departure >= 0 ? InExpo(Progress(departure, i / 12f, 1)) : 0;
                drapes[i].anchoredPosition = new Vector2(7 + 18 * i - 180 + 180 * enter + 180 * exit,
                    -(360 - 180 * enter - 180 * exit));
            }
            float bgScale = OutExpo(Progress(time, 0, .75f));
            background.rectTransform.localScale = new Vector3(bgScale, bgScale, 1);
            background.color = new Color(1, 1, 1, departure < 0 ? 1 : 1 - OutExpo(Progress(departure, 0, 2)));
            float x = Mathf.Lerp(108, 38, (1 - Mathf.Cos(Mathf.PI * Progress(entryTime, 1, .5f))) / 2);
            float enterJacket = OutExpo(Progress(entryTime, 0, 1));
            jacketRoot.anchoredPosition = new Vector2(x, -15 * enterJacket);
            jacketOpacity.alpha = enterJacket * (departure < 0 ? 1 : 1 - Progress(departure, 0, 1));
            foreach (var line in letters) line.Sample(entryTime, departure);
            if (courseProgress != null) courseProgress.Sample(entryTime, departure);
            flash.color = new Color(1, 1, 1, .5f * Mathf.Pow(1 - Progress(time, 0, .5f), 5));
        }
    }
}
