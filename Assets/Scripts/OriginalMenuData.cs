using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class OriginalMenuData
    {
        public OriginalMenuEntry[] buttons;
        public OriginalRatingClass[] ratingClasses;
        public GmlFlatNode[] nodes;
        static OriginalMenuData loaded;
        public static OriginalMenuData Load()
        {
            if (loaded == null)
            {
                loaded = JsonUtility.FromJson<OriginalMenuData>(
                    File.ReadAllText(Path.Combine(ContentFiles.Root, "OriginalScenes/main-menu.json")));
                foreach (var entry in loaded.buttons) entry.conditionNodes = loaded.nodes;
            }
            return loaded;
        }
    }
    [Serializable] public sealed class OriginalRatingClass
    {
        public float threshold;
        public string name;
        public int font, plus;
    }
    [Serializable] public sealed class OriginalMenuEntry
    {
        public string title, icon, destination, action, episode, unlockText;
        public int unlockProgress, graphic, obfuscate;
        public bool menuTransition;
        public int[] conditions;
        [NonSerialized] public GmlFlatNode[] conditionNodes;
        public bool Visible(OriginalMenuProgress progress) =>
            progress.unlockAll || conditions.All(condition => Evaluate(condition, progress) != 0);
        double Evaluate(int index, OriginalMenuProgress progress)
        {
            var node = conditionNodes[index];
            var children = node.children ?? Array.Empty<int>();
            switch (node.op)
            {
                case "number": return node.number;
                case "member": return node.text == "story_progress" ? progress.story : node.text == "alpha_story_progress" ? progress.alpha : 0;
                case "name": return node.text == "true" ? 1 : progress.Flag(node.text) ? 1 : 0;
                case "call":
                    if (conditionNodes[children[0]].text == "get_story_flag") return progress.Flag(conditionNodes[children[1]].text) ? 1 : 0;
                    throw new InvalidDataException("Unsupported original menu condition call: " + conditionNodes[children[0]].text);
                case "binary":
                    double a = Evaluate(children[0], progress), b = Evaluate(children[1], progress);
                    switch (node.text)
                    {
                        case "==": return a == b ? 1 : 0;
                        case ">=": return a >= b ? 1 : 0;
                        case "<": return a < b ? 1 : 0;
                        default: throw new InvalidDataException("Unsupported original menu condition: " + node.text);
                    }
                default: throw new InvalidDataException("Unsupported original menu condition node: " + node.op);
            }
        }
    }
    public sealed class OriginalMenuProgress
    {
        public int story, alpha;
        public bool unlockAll;
        public Func<string, bool> Flag = name => PlayerPrefs.GetInt("profile." + name, 0) != 0;
        public static OriginalMenuProgress Load() => new OriginalMenuProgress {
            story = 34,
            alpha = 17,
            unlockAll = true
        };
    }
}
