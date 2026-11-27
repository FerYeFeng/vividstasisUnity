using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VividUnity
{
    [Serializable] public sealed class NarrativeTextureCatalog
    {
        public NarrativeTextureGroup[] groups;
        public NarrativeTexturePage[] pages;
    }
    [Serializable] public sealed class NarrativeTextureGroup
    {
        public string name;
        public int[] pages;
    }
    [Serializable] public sealed class NarrativeTexturePage
    {
        public int id;
        public string[] sprites;
    }
    public sealed class NarrativeTextureLoader
    {
        readonly Dictionary<string, int[]> groups;
        readonly Dictionary<int, string[]> pages;
        readonly Func<string, bool> ready;
        readonly Action<string> prefetch;
        public NarrativeTextureLoader(NarrativeTextureCatalog catalog, Func<string, bool> ready,
            Action<string> prefetch)
        {
            groups = catalog.groups.ToDictionary(group => group.name, group => group.pages);
            pages = catalog.pages.ToDictionary(page => page.id, page => page.sprites);
            this.ready = ready;
            this.prefetch = prefetch;
        }
        public void Bind(GmlRuntime runtime)
        {
            runtime.BindNative("texturegroup_get_textures", args =>
                groups.TryGetValue(GmlRuntime.String(args[0]), out var ids) ?
                    ids.Select(id => (object)(double)id).ToList() :
                    throw new InvalidDataException("Unknown original narrative texture group: " +
                        GmlRuntime.String(args[0])));
            runtime.BindNative("texture_is_ready", args =>
                pages[(int)GmlRuntime.Number(args[0])].All(ready));
            runtime.BindNative("texture_prefetch", args => {
                foreach (string sprite in pages[(int)GmlRuntime.Number(args[0])]) {
                    if (!ready(sprite)) prefetch(sprite);
                    if (!ready(sprite))
                        throw new InvalidDataException("Original narrative sprite was not loaded: " + sprite);
                }
                return null;
            });
        }
    }
}
