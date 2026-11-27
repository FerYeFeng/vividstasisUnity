using System;
using UnityEngine;
using UnityEngine.UI;
namespace VividUnity
{
    public sealed class Playfield : MonoBehaviour
    {
        public NoteVisual[] pool;
        public RawImage[] keyGlows;
        public Texture2D[] chips, holds, bumpers, timedBumpers, mines, bumperMines;
        public PlaySession session;
        public double songTime;
        public float scrollSpeed = 3;
        public int held;
        public bool mirror;
        public EffectDirector effects;
        readonly float[] flashes = new float[4];
        public int VisibleCount { get; private set; }
        public void Hit(Note note, Judge judge)
        {
            if (judge == Judge.Failed) return;
            for (int i = 0; i < 4; i++)
                if ((note.InputMask & (1 << i)) != 0) flashes[mirror ? 3 - i : i] = 1;
        }
        void LateUpdate()
        {
            for (int i = 0; i < 4; i++)
            {
                flashes[i] = Mathf.Max(0, flashes[i] - Time.unscaledDeltaTime * 4);
                if (i >= keyGlows.Length) continue;
                if (effects?.runtime?.noteRenderer != null)
                {
                    keyGlows[i].gameObject.SetActive(false);
                    continue;
                }
                var c = keyGlows[i].color;
                c.a = (held & (1 << (mirror ? 3 - i : i))) != 0 ? .8f : flashes[i] * .65f;
                keyGlows[i].color = c;
            }
            int used = 0;
            if (session != null && effects?.runtime?.noteRenderer == null)
                foreach (var note in session.chart.notes)
                {
                    int state = session.states[note.index];
                    if (state == 2) continue;
                    var mods = effects?.runtime;
                    int visualLane = note.Wide ? 4 + note.lane : note.lane;
                    double time = songTime;
                    if (mods != null && mods.Mod("freeze") != 0) time = mods.Mod("freeze") / 1000;
                    double distance = (note.time - time) * 1000;
                    double endDistance = (note.end - time) * 1000;
                    float y = mods != null ? (float)mods.NoteY(distance, visualLane) : 144 - (float)(note.time - songTime) * 100 * scrollSpeed;
                    float endY = mods != null ? (float)mods.NoteY(endDistance, visualLane) : 144 - (float)(note.end - songTime) * 100 * scrollSpeed;
                    if (note.time * 1000 > (mods?.Mod("drawuntil", double.PositiveInfinity) ?? double.PositiveInfinity)) continue;
                    if (Math.Max(y, endY) < -50 || Math.Min(y, endY) > 230) continue;
                    if (used >= pool.Length) { Debug.LogError("Note pool exhausted"); break; }
                    var view = pool[used++];
                    view.root.gameObject.SetActive(true);
                    int lane = mirror ? (note.Wide ? 2 - note.lane : 3 - note.lane) : note.lane;
                    float x = note.Wide ? 137 + lane * 23 : 126 + lane * 23;
                    x += mods != null ? (float)mods.NoteX(distance) : 0;
                    var chip = chips[lane >= 2 ? 1 : 0];
                    if (note.Wide) chip = (note.kind == 8 ? timedBumpers : note.Mine ? bumperMines : bumpers)[lane];
                    else if (note.Mine) chip = mines[lane >= 2 ? 1 : 0];
                    Place(view.head, chip, x, y + 3, state == 0);
                    float alpha = mods != null ? (float)mods.Mod("notealp", 1) : 1;
                    if (state == 1 && !session.HoldHeld(note.index)) alpha *= .5f;
                    view.head.color = new Color(1, 1, 1, alpha);
                    view.head.rectTransform.localRotation = Quaternion.Euler(0, 0, note.kind == 2 ? 0 : -(float)(mods?.Mod("noterot") ?? 0));
                    if (note.kind == 2)
                    {
                        y += 3; endY += 9;
                        if (state == 1) { y = Mathf.Min(y, 140); endY = Mathf.Min(endY, 140); }
                        Place(view.tail, chips[lane >= 2 ? 1 : 0], x, endY, true);
                        view.tail.color = new Color(1, 1, 1, alpha);
                        view.body.texture = holds[lane >= 2 ? 1 : 0];
                        view.body.gameObject.SetActive(true);
                        view.body.color = new Color(1, 1, 1, alpha);
                        view.body.rectTransform.anchoredPosition = new Vector2(x - 11, -Mathf.Min(y, endY) - 4);
                        view.body.rectTransform.sizeDelta = new Vector2(22, state == 1 ? Mathf.Abs(y - endY) : Mathf.Max(0, Mathf.Abs(y - endY) - 7));
                    }
                    else { view.tail.gameObject.SetActive(false); view.body.gameObject.SetActive(false); }
                }
            for (int i = used; i < pool.Length; i++) pool[i].root.gameObject.SetActive(false);
            VisibleCount = used;
        }
        static void Place(RawImage image, Texture2D texture, float x, float y, bool visible)
        {
            image.gameObject.SetActive(visible);
            if (!visible || texture == null) return;
            image.texture = texture;
            image.rectTransform.sizeDelta = new Vector2(texture.width, texture.height);
            image.rectTransform.anchoredPosition = new Vector2(x - texture.width / 2, -y + 3);
        }
    }
}
