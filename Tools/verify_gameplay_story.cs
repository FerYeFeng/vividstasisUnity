using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class VerifyGameplayStory
{
    public static void Main(string[] args)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 4096 };
        string folder = Path.Combine(args[0], "Assets/StreamingAssets/Story");
        var sources = json.Deserialize<NarrativeTranslationSources>(File.ReadAllText(Path.Combine(folder, "translation-source.json")));
        var catalog = NarrativeLocalization.MergeBatches(
            json.Deserialize<NarrativeTranslationCatalog>(File.ReadAllText(Path.Combine(folder, "localization.json"))),
            sources, Directory.GetFiles(Path.Combine(folder, "Translations"), "*.json")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => json.Deserialize<NarrativeTranslationBatch>(File.ReadAllText(path))));
        var library = json.Deserialize<GmlLibrary>(File.ReadAllText(Path.Combine(args[0], "Assets/StreamingAssets/Effects/scripts.json")));
        var spoken = library.nodes.Where(node => node.op == "call" && node.children.Length > 1 &&
            new[] { "text", "name_set" }.Contains(library.nodes[node.children[0]].text))
            .Select(node => library.nodes[node.children[1]]).Where(node => node.op == "string")
            .Select(node => node.text).Where(text => !string.IsNullOrEmpty(text)).Distinct().ToArray();
        int count = 0;
        foreach (int language in new[] { 1, 2 }) {
            var localize = new NarrativeLocalization(catalog, () => language);
            foreach (string original in spoken) {
                var entry = catalog.entries.SingleOrDefault(item => item.source == original);
                string translation = language == 1 ? entry?.zh : entry?.ja;
                if (string.IsNullOrWhiteSpace(translation))
                    throw new Exception("Missing gameplay translation (" + language + "): " + original);
                if (localize.Translate(original) != translation)
                    throw new Exception("Wrong gameplay translation: " + original);
                string wrapped = NarrativeTextLayout.Wrap(translation, 294, text => text.Length * 10d);
                if (wrapped.Split('\n').Any(line => System.Text.RegularExpressions.Regex
                    .Replace(line, @"`[a-z]\{[^}]*\}|`[a-z]", "").Length * 10 > 294))
                    throw new Exception("Gameplay dialogue exceeds its panel width: " + original);
                count++;
            }
        }
        Console.WriteLine("PASS: " + count + " gameplay dialogue/name translations and CJK wrapping checks.");
    }
}
