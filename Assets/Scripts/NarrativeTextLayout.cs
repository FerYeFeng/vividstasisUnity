using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace VividUnity
{
    public static class NarrativeTextLayout
    {
        sealed class Token
        {
            public string text;
            public bool markup;
        }
        static List<Token> Tokens(string text)
        {
            var result = new List<Token>();
            for (int i = 0; i < text.Length;) {
                if (text[i] == '`' && i + 2 < text.Length && text[i + 2] == '{') {
                    int end = text.IndexOf('}', i + 3);
                    if (end >= 0) {
                        result.Add(new Token { text = text.Substring(i, end - i + 1), markup = true });
                        i = end + 1;
                        continue;
                    }
                }
                if (text[i] == '`' && i + 1 < text.Length) {
                    result.Add(new Token { text = text.Substring(i, 2), markup = text[i + 1] != '`' });
                    i += 2;
                    continue;
                }
                string element = StringInfo.GetNextTextElement(text, i);
                result.Add(new Token { text = element });
                i += element.Length;
            }
            return result;
        }
        static string Visible(Token token) => token.markup ? "" : token.text == "``" ? "`" : token.text;
        static bool Closing(string text) => text.Length == 1 &&
            "\u3001\u3002\uff0c\uff0e\uff01\uff1f\uff1a\uff1b\u2019\u201d\uff09\u3011\u300b\u3009\u300d\u300f\u2026".Contains(text);
        static bool Opening(string text) => text.Length == 1 &&
            "\u2018\u201c\uff08\u3010\u300a\u3008\u300c\u300e".Contains(text);
        static bool Latin(string text) => text.Length == 1 &&
            (char.IsLetterOrDigit(text[0]) && text[0] < 0x3000 || "_'-".Contains(text));

        public static string Wrap(string text, double width, Func<string, double> measure)
        {
            if (string.IsNullOrEmpty(text) || width <= 0) return text ?? "";
            var output = new StringBuilder();
            var line = new List<Token>();
            Action flush = () => {
                foreach (var token in line) output.Append(token.text);
                output.Append('\n');
                line.Clear();
            };
            foreach (var token in Tokens(text.Replace("\r\n", "\n").Replace("\r", "\n"))) {
                if (token.text == "\n") { flush(); continue; }
                line.Add(token);
                if (token.markup) continue;
                string visible = string.Concat(line.Select(Visible));
                if (measure(visible) <= width) continue;
                int split = line.Count - 1;
                while (split > 0 && line[split - 1].markup) split--;
                // Keep Latin words intact when they fit, and avoid a Chinese closing mark at line start.
                if (Latin(Visible(token))) {
                    int start = split;
                    while (start > 0 && (line[start - 1].markup || Latin(Visible(line[start - 1])))) start--;
                    if (start > 0) split = start;
                }
                else if (Closing(Visible(token))) {
                    int previous = split - 1;
                    while (previous >= 0 && line[previous].markup) previous--;
                    if (previous > 0) split = previous;
                }
                while (split > 0 && (line[split - 1].markup || Opening(Visible(line[split - 1])))) split--;
                if (split <= 0) {
                    split = line.Count - 1;
                    if (split <= 0) continue;
                }
                var carry = line.Skip(split).ToList();
                line.RemoveRange(split, line.Count - split);
                while (line.Count > 0 && line[line.Count - 1].text == " ") line.RemoveAt(line.Count - 1);
                flush();
                while (carry.Count > 0 && carry[0].text == " ") carry.RemoveAt(0);
                line.AddRange(carry);
            }
            foreach (var token in line) output.Append(token.text);
            return output.ToString();
        }
        public static List<string> Pages(string text, double width, int lines, Func<string, double> measure)
        {
            var wrapped = Wrap(text, width, measure).Split('\n');
            var pages = new List<string>();
            var active = new StringBuilder();
            for (int from = 0; from < wrapped.Length; from += Math.Max(1, lines)) {
                string page = string.Join("\n", wrapped.Skip(from).Take(Math.Max(1, lines)));
                pages.Add(active + page);
                foreach (var token in Tokens(page)) {
                    if (!token.markup) continue;
                    if (token.text == "`r") active.Clear();
                    else if (token.text.StartsWith("`c{", StringComparison.Ordinal) ||
                        token.text.StartsWith("`e{", StringComparison.Ordinal)) active.Append(token.text);
                }
            }
            return pages;
        }
    }
}
