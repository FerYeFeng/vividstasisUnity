using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class NarrativeTranslation
    {
        public string source, zh, ja;
    }
    [Serializable] public sealed class NarrativeTranslationCatalog
    {
        public NarrativeTranslation[] entries;
    }
    [Serializable] public sealed class NarrativeTranslationSources
    {
        public NarrativeTranslationSource[] episodes;
    }
    [Serializable] public sealed class NarrativeTranslationSource
    {
        public string episode, sourceHash;
        public string[] sources;
    }
    [Serializable] public sealed class NarrativeTranslationBatch
    {
        public string episode, sourceHash;
        public string[] zh, ja;
    }
    public sealed class NarrativeLocalization
    {
        readonly Dictionary<string, NarrativeTranslation> entries = new Dictionary<string, NarrativeTranslation>();
        readonly Func<int> language;
        public NarrativeLocalization(NarrativeTranslationCatalog catalog, Func<int> language)
        {
            this.language = language;
            foreach (var entry in catalog.entries) entries.Add(entry.source, entry);
        }
        public string Translate(string source)
        {
            if(source==null || !entries.TryGetValue(source,out var entry)) return source;
            int current = language();
            if (current == 0) return source;
            string translated = current == 2 ? entry.ja : entry.zh;
            return string.IsNullOrEmpty(translated) ? source : translated;
        }
        public static NarrativeTranslationCatalog MergeBatches(NarrativeTranslationCatalog catalog,
            NarrativeTranslationSources sources, IEnumerable<NarrativeTranslationBatch> batches)
        {
            var merged = catalog.entries.ToDictionary(entry => entry.source,
                entry => new NarrativeTranslation { source=entry.source, zh=entry.zh, ja=entry.ja });
            foreach (var batch in batches) {
                var source = sources.episodes.Single(entry => entry.episode == batch.episode);
                if (source.sourceHash != batch.sourceHash || batch.zh == null ||
                    source.sources.Length != batch.zh.Length ||
                    batch.ja != null && source.sources.Length != batch.ja.Length)
                    throw new InvalidDataException("Narrative translation does not match its original: " + batch.episode);
                for (int i=0; i<source.sources.Length; i++) {
                    string original = source.sources[i], translated = batch.zh[i];
                    if (string.IsNullOrWhiteSpace(translated))
                        throw new InvalidDataException("Empty narrative translation: " + batch.episode + "/" + i);
                    if (!merged.TryGetValue(original, out var entry))
                        merged.Add(original, entry = new NarrativeTranslation { source=original });
                    if (!string.IsNullOrEmpty(entry.zh) && entry.zh != translated)
                        throw new InvalidDataException("Conflicting narrative translation: " + original);
                    entry.zh = translated;
                    if (batch.ja != null) {
                        if (string.IsNullOrWhiteSpace(batch.ja[i]))
                            throw new InvalidDataException("Empty Japanese narrative translation: " + batch.episode + "/" + i);
                        if (!string.IsNullOrEmpty(entry.ja) && entry.ja != batch.ja[i])
                            throw new InvalidDataException("Conflicting Japanese narrative translation: " + original);
                        entry.ja = batch.ja[i];
                    }
                }
            }
            return new NarrativeTranslationCatalog { entries=merged.Values.ToArray() };
        }
        public static NarrativeLocalization Load()
        {
            string folder = Path.Combine(ContentFiles.Root, "Story");
            var catalog = JsonUtility.FromJson<NarrativeTranslationCatalog>(File.ReadAllText(
                Path.Combine(folder, "localization.json")));
            string batches = Path.Combine(folder, "Translations");
            if (Directory.Exists(batches))
                catalog = MergeBatches(catalog, JsonUtility.FromJson<NarrativeTranslationSources>(
                    File.ReadAllText(Path.Combine(folder, "translation-source.json"))),
                    Directory.GetFiles(batches, "*.json").OrderBy(path => path, StringComparer.Ordinal)
                        .Select(path => JsonUtility.FromJson<NarrativeTranslationBatch>(File.ReadAllText(path))));
            catalog = Supplement(catalog, JsonUtility.FromJson<NarrativeTranslationCatalog>(File.ReadAllText(
                Path.Combine(folder, "localization-supplement.json"))));
            return new NarrativeLocalization(catalog, () => LanguageService.Current);
        }
        public static NarrativeTranslationCatalog Supplement(NarrativeTranslationCatalog catalog,
            NarrativeTranslationCatalog additional)
        {
            var merged=catalog.entries.ToDictionary(e=>e.source,
                e=>new NarrativeTranslation {source=e.source,zh=e.zh,ja=e.ja});
            foreach(var entry in additional.entries) {
                if(string.IsNullOrWhiteSpace(entry.source) || string.IsNullOrWhiteSpace(entry.zh) ||
                    string.IsNullOrWhiteSpace(entry.ja))
                    throw new InvalidDataException("Incomplete supplemental narrative translation.");
                if(!merged.TryGetValue(entry.source,out var existing))
                    merged.Add(entry.source,new NarrativeTranslation {source=entry.source,zh=entry.zh,ja=entry.ja});
                else {
                    if(string.IsNullOrEmpty(existing.zh)) existing.zh=entry.zh;
                    if(string.IsNullOrEmpty(existing.ja)) existing.ja=entry.ja;
                }
            }
            return new NarrativeTranslationCatalog {entries=merged.Values.ToArray()};
        }
    }
}
