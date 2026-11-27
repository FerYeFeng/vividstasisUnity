using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalCredits : MonoBehaviour
    {
        [Serializable] public sealed class SpriteSlot
        {
            public RawImage image;
            public int line = -1;
            public float entered, departed = -1;
        }
        public OriginalArt art;
        public OriginalCreditText[] texts;
        public SpriteSlot[] sprites;
        public RawImage[] rain;
        public AudioSource music;
        public AudioClip track;
        public Action Finished;
        public OriginalCreditsData data;
        double started;
        bool inactive;
        readonly Dictionary<int, OriginalCreditText> liveTexts = new Dictionary<int, OriginalCreditText>();
        readonly Dictionary<int, SpriteSlot> liveSprites = new Dictionary<int, SpriteSlot>();
        public void Show()
        {
            gameObject.SetActive(true);
            data = OriginalCreditsData.Create(art);
            if (data.missing.Length > 0) throw new InvalidOperationException("Missing original credits calls: " + string.Join(", ", data.missing));
            foreach (var slot in texts) { slot.lineIndex = -1; slot.gameObject.SetActive(false); }
            foreach (var slot in sprites) { slot.line = -1; slot.image.gameObject.SetActive(false); }
            liveTexts.Clear(); liveSprites.Clear();
            started = Time.realtimeSinceStartupAsDouble;
            inactive = false;
            FmodAudio.For(music).SetClip(track); FmodAudio.For(music).loop = false; FmodAudio.For(music).Play();
        }
        void Update()
        {
            if (data == null || inactive) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
            Sample(elapsed);
            if (MobileInput.GetKeyDown(KeyCode.Escape) || elapsed >= track.length) Exit();
        }
        public void Exit()
        {
            if (inactive) return;
            inactive = true; FmodAudio.For(music).Stop(); Finished?.Invoke();
        }
        public void Sample(float elapsed)
        {
            if (data == null) return;
            double offset = -data.height * Math.Min(1, elapsed / track.length);
            for (int index = 0; index < data.lines.Count; index++)
            {
                var line = data.lines[index];
                if (string.IsNullOrEmpty(line.sprite))
                {
                    float y = (float)(line.y + offset);
                    bool onscreen = y >= 10 && y <= 170;
                    liveTexts.TryGetValue(index, out var slot);
                    if (slot == null && onscreen)
                    {
                        slot = texts.FirstOrDefault(item => item.lineIndex < 0);
                        if (slot == null) throw new InvalidOperationException("Original credits text pool exhausted");
                        slot.lineIndex = index; slot.line = line; slot.font = art.Font(line.font);
                        liveTexts[index] = slot;
                        slot.entered = elapsed; slot.departed = -1; slot.gameObject.SetActive(true);
                    }
                    if (slot == null) continue;
                    if (!onscreen && slot.departed < 0) slot.departed = elapsed;
                    slot.rectTransform.anchoredPosition = new Vector2(160, -y);
                    slot.colorTime = Time.realtimeSinceStartupAsDouble;
                    slot.Sample(elapsed);
                    if (slot.departed >= 0 && elapsed > slot.departed + line.text.Length / 30f + .52f)
                    {
                        slot.lineIndex = -1; slot.gameObject.SetActive(false);
                        liveTexts.Remove(index);
                    }
                }
                else
                {
                    var sprite = art.Sprite(line.sprite);
                    float y = (float)(line.y + sprite.height / 2d + offset);
                    bool onscreen = y >= 10 && y <= 170;
                    liveSprites.TryGetValue(index, out var slot);
                    if (slot == null && onscreen)
                    {
                        slot = sprites.FirstOrDefault(item => item.line < 0);
                        if (slot == null) throw new InvalidOperationException("Original credits sprite pool exhausted");
                        slot.line = index; slot.entered = elapsed; slot.departed = -1;
                        liveSprites[index] = slot;
                        slot.image.texture = sprite.frames[0];
                        slot.image.rectTransform.sizeDelta = new Vector2(sprite.width, sprite.height);
                        slot.image.rectTransform.pivot = new Vector2(sprite.x / (float)sprite.width, 1 - sprite.y / (float)sprite.height);
                        slot.image.gameObject.SetActive(true);
                    }
                    if (slot == null) continue;
                    if (!onscreen && slot.departed < 0) slot.departed = elapsed;
                    float scale = slot.departed < 0 ?
                        (float)GmlRuntime.EaseByName("EaseOutBack", Mathf.Clamp01((elapsed - slot.entered) * 2), 0, 1, 1) :
                        1 - (float)GmlRuntime.EaseByName("EaseInBack", Mathf.Clamp01((elapsed - slot.departed) * 2), 0, 1, 1);
                    slot.image.rectTransform.anchoredPosition = new Vector2(160, -y);
                    bool visible = Mathf.Abs(scale) > .000001f;
                    slot.image.enabled = visible;
                    slot.image.rectTransform.localScale = visible ? new Vector3(scale, scale, 1) : Vector3.one;
                    if (slot.departed >= 0 && elapsed >= slot.departed + .5f)
                    {
                        slot.line = -1; slot.image.gameObject.SetActive(false);
                        liveSprites.Remove(index);
                    }
                }
            }
            foreach (var image in rain)
            {
                image.texture = art.Texture("sp_raingrad", elapsed * 15);
                image.uvRect = new Rect(elapsed * 60 / image.texture.width, 0,
                    320f / image.texture.width, 180f / image.texture.height);
            }
        }
        void OnDisable() { FmodAudio.Stop(music); }
    }
}
