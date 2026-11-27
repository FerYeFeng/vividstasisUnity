using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        sealed class StoryAction
        {
            public string kind;
            public object function;
            public GmlObject self;
            public double began = double.NaN;
        }
        sealed class StorySequence
        {
            public readonly List<StoryAction> steps = new List<StoryAction>();
            public int cursor;
            public bool cancelled;
        }
        readonly List<StorySequence> stories = new List<StorySequence>();
        StorySequence buildingStory;
        public string storyName = "", storyText = "";
        public Action<double> SeekAudio;
        public Action<double> SpeedAudio;
        public Action<double, double> VolumeAudio;
        public Action<string> PlaySound;
        Color storyTint = Color.clear;
        Color storyTintFrom = Color.clear;
        double storyTintStart = double.NaN;
        double storyTintDuration;
        string storyLayoutSource, storyLayoutText;
        double storyLayoutHeight;
        int storyLayoutRevision = -1;
        Func<string, string, double> storyLayoutMeasure, storyLayoutMeasureHeight;

        void SetupStoryNatives()
        {
            natives["__CoroutineBegin"] = (env, a) =>
            {
                buildingStory = new StorySequence();
                stories.Add(buildingStory);
                Invoke(a[0], env.self);
                return null;
            };
            foreach (var kind in new[] { "Await", "Then", "Delay", "If", "EndIf" })
            {
                string captured = kind;
                natives["__Coroutine" + kind] = (env, a) =>
                {
                    buildingStory.steps.Add(new StoryAction { kind = captured, function = a[0], self = env.self });
                    return null;
                };
            }
            Register("__CoroutineEnd", a =>
            {
                var sequence = buildingStory;
                buildingStory = null;
                return new Dictionary<string, object> {
                    { "Cancel", (GmlNative)((_, __) => { sequence.cancelled = true; return null; }) } };
            });
            Register("c_play", a => time >= Arg(a, 0) * 1000);
            Register("c_playm", a => time >= Arg(a, 0) * 60000 + Arg(a, 1) * 1000 + Arg(a, 2));
            Register("name_set", a => { storyName = TextArg(a, 0); return null; });
            Register("text", a => { storyText = Regex.Replace(TextArg(a, 0), @"`[a-z]\{[^}]*\}", ""); return null; });
            Register("text_clear", a => { storyText = ""; return null; });
            natives["create_portrait_object"] = (env, a) =>
            {
                var portrait = Create("obj_storyportrait", Arg(a, 0), Arg(a, 1), -600,
                    new Dictionary<string, object> {
                        { "portrait", TextArg(a, 2) },
                        { "facing_right", Truth(a.Length > 3 ? a[3] : false) },
                        { "scale_port", Arg(a, 4, .1) }
                    });
                portrait["sprite_index"] = TextArg(a, 2);
                portrait["image_alpha"] = 1d;
                return portrait;
            };
            natives["move_portrait_object"] = (env, a) =>
            {
                if (a.Length > 0 && a[0] is GmlObject portrait)
                {
                    var args = new object[Math.Max(0, a.Length - 1)];
                    if (args.Length > 0) Array.Copy(a, 1, args, 0, args.Length);
                    Invoke(Member(portrait, "move"), portrait, args);
                }
                return null;
            };
            natives["fade_tint"] = (env, a) =>
            {
                storyTintFrom = storyTint;
                storyTint = PackedColor(Arg(a, 0, 0));
                storyTint.a = (float)Arg(a, 1, 0);
                storyTintStart = time;
                storyTintDuration = Math.Max(0, Arg(a, 2) * 1000 / Math.Max(1, Number(global["gamefps"])));
                return null;
            };
            natives["set_tint_color"] = (env, a) =>
            {
                storyTint = PackedColor(Arg(a, 0, 0));
                storyTint.a = (float)Arg(a, 1, 0);
                storyTintFrom = storyTint;
                storyTintStart = double.NaN;
                return null;
            };
            Register("precise_audio_set_time", a => { SeekAudio?.Invoke(Arg(a, 0)); return null; });
            Register("precise_audio_set_speed", a => { SpeedAudio?.Invoke(Arg(a, 0)); return null; });
            Register("precise_audio_set_volume", a => { VolumeAudio?.Invoke(Arg(a, 0), Arg(a, 1)); return null; });
            Register("audio_play_sound", a => { PlaySound?.Invoke(TextArg(a, 0)); return null; });
            Register("audio_sound_gain", a => { VolumeAudio?.Invoke(Arg(a, 1), Arg(a, 2) / 1000); return null; });
            Register("audio_pause_sound", a => { SpeedAudio?.Invoke(0); return null; });
            natives["TweenEasyMove"] = (env, a) =>
            {
                double delay = Arg(a, 4) / 60 * 1000, duration = Arg(a, 5) / 60 * 1000;
                tweens.Add(new Tween { target = env.self, property = "x", start = time + delay,
                    duration = duration, from = Arg(a, 0), to = Arg(a, 2), ease = TextArg(a, 6) });
                tweens.Add(new Tween { target = env.self, property = "y", start = time + delay,
                    duration = duration, from = Arg(a, 1), to = Arg(a, 3), ease = TextArg(a, 6) });
                return null;
            };
            natives["TweenEasyFade"] = (env, a) =>
            {
                tweens.Add(new Tween { target = env.self, property = "image_alpha", start = time + Arg(a, 2) / 60 * 1000,
                    duration = Arg(a, 3) / 60 * 1000, from = Arg(a, 0), to = Arg(a, 1), ease = TextArg(a, 4) });
                return null;
            };
            natives["TweenEasyRotate"] = (env,a) => {
                tweens.RemoveAll(t=>t.target==env.self && t.property=="image_angle");
                tweens.Add(new Tween { target=env.self,property="image_angle",start=time+Arg(a,2)/60*1000,
                    duration=Arg(a,3)/60*1000,from=Arg(a,0),to=Arg(a,1),ease=TextArg(a,4) });
                return null; };
            natives["TweenEasyScale"] = (env,a) => {
                tweens.RemoveAll(t=>t.target==env.self && (t.property=="image_xscale" || t.property=="image_yscale"));
                foreach(int axis in new[]{0,1}) tweens.Add(new Tween {target=env.self,
                    property=axis==0?"image_xscale":"image_yscale",start=time+Arg(a,4)/60*1000,duration=Arg(a,5)/60*1000,
                    from=Arg(a,axis),to=Arg(a,axis+2),ease=TextArg(a,6)});
                return null; };
            natives["TweenFire"] = (env,a) => {
                var target=a[0] as GmlObject ?? env.self;
                bool seconds=Truth(a[3]); double unit=seconds?1000:1000d/60;
                for(int i=6;i+2<a.Length;i+=3)
                    tweens.Add(new Tween {target=target,property=TextArg(a,i),start=time+Arg(a,4)*unit,
                        duration=Arg(a,5)*unit,from=Arg(a,i+1),to=Arg(a,i+2),ease=TextArg(a,1)});
                return null; };
            Register("game_set_speed", a => { global["gamefps"]=Arg(a,0); return null; });
        }
        void StepStories()
        {
            foreach (var story in stories.ToArray())
            {
                while (!story.cancelled && story.cursor < story.steps.Count)
                {
                    var action = story.steps[story.cursor];
                    if (action.kind == "If" && !Truth(Invoke(action.function,action.self)))
                    {
                        int depth=1;
                        while(++story.cursor<story.steps.Count) {
                            if(story.steps[story.cursor].kind=="If") depth++;
                            if(story.steps[story.cursor].kind=="EndIf") { depth--; if(depth==0) break; }
                        }
                        continue;
                    }
                    if (action.kind == "Await" && !Truth(Invoke(action.function, action.self))) break;
                    if (action.kind == "Delay")
                    {
                        if (double.IsNaN(action.began)) action.began = time;
                        if (time - action.began < Number(Invoke(action.function, action.self))) break;
                    }
                    if (action.kind == "Then" || action.kind == "EndIf") Invoke(action.function, action.self);
                    story.cursor++;
                }
                if (story.cancelled || story.cursor == story.steps.Count) stories.Remove(story);
            }
        }
        void StepStoryTint()
        {
            if (double.IsNaN(storyTintStart)) return;
            double amount = storyTintDuration <= 0 ? 1 : Math.Max(0, Math.Min(1, (time - storyTintStart) / storyTintDuration));
            storyTint = Color.Lerp(storyTintFrom, storyTint, (float)amount);
            if (amount >= 1) storyTintStart = double.NaN;
        }
        void DrawStory()
        {
            drawingOwner = "gameplay-story";
            var box = instances.Find(o => !o.destroyed && o.type == "o_textbox");
            drawingDepth = box == null ? -2500 : Number(Member(box, "depth"));
            drawShader = null; drawMatrix = Matrix4x4.identity; surfaceTarget = null;
            if (storyTint.a > 0)
                Rectangle(0, 0, 320, 180, false, storyTint);
            if (!string.IsNullOrEmpty(storyText))
            {
                if (storyLayoutSource != storyText || storyLayoutRevision != TextLayoutRevision ||
                    storyLayoutMeasure != MeasureText || storyLayoutMeasureHeight != MeasureTextHeight)
                {
                    storyLayoutSource = storyText;
                    storyLayoutRevision = TextLayoutRevision;
                    storyLayoutMeasure = MeasureText;
                    storyLayoutMeasureHeight = MeasureTextHeight;
                    storyLayoutText = NarrativeTextLayout.Wrap(storyText, 294,
                        value => MeasureText?.Invoke("fnt_phosphor", value) ?? value.Length * 5d);
                    storyLayoutHeight = MeasureTextHeight?.Invoke("fnt_phosphor", storyLayoutText) ??
                        (storyLayoutText.Count(ch => ch == '\n') + 1) * 10d;
                }
                double panelHeight = Math.Max(48, storyLayoutHeight + 18);
                double y = box == null ? 132 : Number(Member(box, "y"));
                y -= (panelHeight - 48) * Math.Max(0, Math.Min(1, (180 - y) / 48));
                Rectangle(0, y, 320, y + panelHeight, false, new Color(0, 0, 0, .85f));
                var name = Command("text", null, new[] { new Vector2(12, (float)y + 4) }, Color.white);
                name.text = storyName; name.font = "fnt_phosphor"; name.alignment = 0;
                var text = Command("text", null, new[] { new Vector2(12, (float)y + 14) }, Color.white);
                text.text = storyLayoutText;
                text.font = "fnt_phosphor"; text.alignment = 0;
            }
        }
        string WrapText(string text, double width)
        {
            return WorldcrossPresentation.WrapTitle(text ?? "", Math.Max(1,width),
                value => MeasureText?.Invoke(drawFont,value) ?? value.Length*5d);
        }
    }
}
