using System;
using System.Collections.Generic;
using System.Globalization;

namespace VividUnity
{
    public static class WorldcrossPresentation
    {
        public static string WrapTitle(string title, double width, Func<string, double> measure)
        {
            var lines = new List<string>();
            foreach (var paragraph in title.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')) {
                string line = "";
                foreach (var word in paragraph.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries)) {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && measure(next) > width) { lines.Add(line); line = ""; }
                    if (measure(word) <= width) { line += (line.Length == 0 ? "" : " ") + word; continue; }
                    // Keep surrogate pairs and combining marks together when a word exceeds the panel.
                    var characters = StringInfo.GetTextElementEnumerator(word);
                    while (characters.MoveNext()) {
                        string element = characters.GetTextElement();
                        if (line.Length > 0 && measure(line + element) > width) { lines.Add(line); line = ""; }
                        line += element;
                    }
                }
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }
        public static double MemberScrollY(double offset) => 25 + offset;
        public static double StickerAlpha(double age)
        {
            if (age <= 0 || age >= 1.5) return 0;
            if (age < .5) return 1 - Math.Pow(2,-20*age);
            if (age <= 1) return 1;
            return 1 - Math.Pow(2,20*(age-1.5));
        }
        public static double StickerScale(double age)
        {
            double t = Math.Max(0,Math.Min(1,age*2))-1;
            return 1 + 2.70158*t*t*t + 1.70158*t*t;
        }
        public static double TrayY(double from, bool open, double age)
        {
            double t = Math.Max(0,Math.Min(1,age/.75));
            double target = open ? 129 : 179;
            if (t == 0) return from;
            if (t == 1) return target;
            return target + (from-target)*Math.Pow(2,-10*t);
        }
        public static byte[] AvatarPixels(int width, int height, byte[] bytes)
        {
            if (width <= 0 || height <= 0 || width > 256 || height > 256 ||
                bytes == null || bytes.Length != width*height*4)
                throw new ArgumentException("Invalid Steam avatar dimensions or pixels.");
            var flipped = new byte[bytes.Length];
            for (int y=0;y<height;y++)
                Buffer.BlockCopy(bytes,y*width*4,flipped,(height-y-1)*width*4,width*4);
            return flipped;
        }
    }
}
