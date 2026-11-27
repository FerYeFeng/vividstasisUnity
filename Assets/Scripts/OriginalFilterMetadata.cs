using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public static class OriginalFilterMetadata
    {
        public static IEnumerable<KeyValuePair<string, GmlObject>> SourceFilters(GmlRuntime runtime) =>
            runtime.layers.Where(entry => GmlRuntime.Number(GmlRuntime.Member(entry.Value, "depth")) >= 300 &&
                GmlRuntime.Truth(GmlRuntime.Member(entry.Value, "visible")) &&
                (entry.Key == "glow" || GmlRuntime.String(GmlRuntime.Member(entry.Value, "effect")) != ""))
                .OrderByDescending(entry => GmlRuntime.Number(GmlRuntime.Member(entry.Value, "depth")));
        public static float UnderwaterAmount(GmlRuntime runtime, string layerName, GmlObject layer)
        {
            // Only the common chromatic layer is driven by the global chart mod.
            return (float)(layerName == "FX_chroma" ? runtime.Mod("fx_chroma_distort") :
                GmlRuntime.Number(GmlRuntime.Member(layer, "g_Distort2Amount")));
        }
        [Serializable] sealed class Library { public Filter[] filters; }
        [Serializable] sealed class Filter { public string name; public Parameter[] parameters; }
        [Serializable] sealed class Parameter
        {
            public string name, samplerOptions;
            public bool timeModulated;
            public float timeScale;
        }
        static Dictionary<string, Dictionary<string, Parameter>> definitions;
        static Parameter Find(string effect, string name)
        {
            if (definitions == null)
            {
                var library = JsonUtility.FromJson<Library>(File.ReadAllText(
                    Path.Combine(ContentFiles.Root, "OriginalScenes/filters.json")));
                definitions = new Dictionary<string, Dictionary<string, Parameter>>();
                foreach (var filter in library.filters)
                {
                    var parameters = new Dictionary<string, Parameter>();
                    foreach (var parameter in filter.parameters) parameters.Add(parameter.name, parameter);
                    definitions.Add(filter.name, parameters);
                }
            }
            return definitions.TryGetValue(effect, out var fields) &&
                fields.TryGetValue(name, out var field) ? field : null;
        }
        public static float Value(string effect, string name, float value, float elapsed)
        {
            var field = Find(effect, name);
            return field != null && field.timeModulated ? value * elapsed * field.timeScale : value;
        }
        public static void ConfigureSampler(string effect, string name, Texture texture)
        {
            var field = Find(effect, name);
            if (texture == null || field == null || string.IsNullOrEmpty(field.samplerOptions)) return;
            var options = field.samplerOptions.Split('|');
            texture.wrapMode = Array.IndexOf(options, "repeat") >= 0 ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.filterMode = Array.IndexOf(options, "filter") >= 0 ? FilterMode.Bilinear : FilterMode.Point;
        }
    }
}
