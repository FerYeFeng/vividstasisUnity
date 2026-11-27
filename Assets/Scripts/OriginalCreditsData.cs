using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed class OriginalCreditLine
    {
        public string text, font, sprite;
        public double y;
        public Color first = Color.white, second = Color.white;
    }
    public sealed class OriginalCreditsData
    {
        public readonly List<OriginalCreditLine> lines = new List<OriginalCreditLine>();
        public double height;
        public string[] missing;
        public static OriginalCreditsData Create(OriginalArt art, int variant = 0)
        {
            var runtime = new GmlRuntime(GmlRuntime.LoadLibrary("OriginalScenes/credits-scripts.json")) {
                SpriteSize = art.Size, SpriteOrigin = art.Origin, MeasureText = art.Measure
            };
            runtime.global["profile_file"] = "unity-profile";
            runtime.BindNative("get_story_progress", _ => (double)PlayerPrefs.GetInt("profile.story_progress", 0));
            runtime.BindNative("get_alpha_story_progress", _ => (double)PlayerPrefs.GetInt("profile.alpha_story_progress", 0));
            runtime.BindNative("ini_read_real", args => (double)PlayerPrefs.GetFloat(
                GmlRuntime.String(args[0]) + "." + GmlRuntime.String(args[1]), (float)GmlRuntime.Number(args[2])));
            runtime.Invoke(runtime.global["make_credits"], runtime.global, (double)variant);
            var result = new OriginalCreditsData {
                height = GmlRuntime.Number(runtime.global["credits_height"]),
                missing = runtime.missing.OrderBy(name => name).ToArray()
            };
            foreach (var item in (List<object>)runtime.global["credits"])
            {
                string Field(string name) => GmlRuntime.String(GmlRuntime.Member(item, name));
                double ypos = GmlRuntime.Number(GmlRuntime.Member(item, "ypos"));
                void Add(string text, double y, string font = "fnt_monacovs", Color? first = null, Color? second = null)
                {
                    result.lines.Add(new OriginalCreditLine { text = text, y = y, font = font,
                        first = first ?? Color.white, second = second ?? Color.white });
                }
                switch (Field("type"))
                {
                    case "sprite":
                        result.lines.Add(new OriginalCreditLine { sprite = Field("sprite"), y = ypos });
                        break;
                    case "team":
                    case "contributor":
                        bool team = Field("type") == "team";
                        Add(Field("name"), ypos, "fnt_credits", team ?
                            GmlRuntime.PackedColor(GmlRuntime.Number(GmlRuntime.Member(item, "color1"))) : Color.white,
                            team ? GmlRuntime.PackedColor(GmlRuntime.Number(GmlRuntime.Member(item, "color2"))) : Color.white);
                        double offset = 17;
                        if (team && Field("username") != "")
                        {
                            Add(Field("username"), ypos + offset); offset += 17;
                        }
                        foreach (var role in (List<object>)GmlRuntime.Member(item, "roles"))
                        {
                            Add(GmlRuntime.String(role), ypos + offset); offset += 10;
                        }
                        break;
                    case "song":
                        Add(Field("name"), ypos, "fnt_credits");
                        Add(Field("artist"), ypos + 17);
                        break;
                    case "special":
                        double specialOffset = 17;
                        foreach (var name in (List<object>)GmlRuntime.Member(item, "names"))
                        {
                            Add(GmlRuntime.String(name), ypos + specialOffset); specialOffset += 10;
                        }
                        break;
                }
            }
            return result;
        }
    }
}
