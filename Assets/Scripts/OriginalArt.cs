using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class OriginalSprite
    {
        public string name;
        public int width, height, x, y;
        public double speed;
        public int speedType;
        public Texture2D[] frames;
    }
    [Serializable] public sealed class OriginalShader { public string name; public Material material; }
    [Serializable] public sealed class OriginalFont { public string name; public BitmapFont font; }
    [CreateAssetMenu(menuName = "VividStasis/Original Art")]
    public sealed class OriginalArt : ScriptableObject
    {
        public OriginalSprite[] sprites;
        public OriginalShader[] shaders;
        public BitmapFont font;
        public OriginalFont[] fonts;
        Dictionary<string, OriginalSprite> lookup;
        Dictionary<string, Material> materials;
        [Serializable] sealed class PressSpriteLibrary { public PressSprite[] sprites; }
        [Serializable] sealed class PressSprite { public string name; public int width, height, x, y, count; }
        bool pressSpritesLoaded;
        [Serializable] sealed class ExternalSprites { public ExternalSprite[] sprites; }
        [Serializable] sealed class ExternalSprite {
            public string name; public int width, height, x, y, count, speedType; public double speed;
        }
        readonly Dictionary<string, ExternalSprite> storySprites = new Dictionary<string, ExternalSprite>();
        readonly List<Texture2D> storyTextures = new List<Texture2D>();
        readonly HashSet<string> loadedStorySprites = new HashSet<string>();
        bool storySpritesLoaded;
        void InitializeLookup()
        {
            if (lookup != null) return;
            lookup = new Dictionary<string, OriginalSprite>();
            foreach (var sprite in sprites) lookup[sprite.name] = sprite;
        }
        public bool IsSpriteLoaded(string name)
        {
            InitializeLookup();
            return lookup.TryGetValue(name, out var sprite) && sprite.frames != null &&
                sprite.frames.All(frame => frame != null);
        }
        public OriginalSprite Sprite(string name)
        {
            InitializeLookup();
            if (!pressSpritesLoaded && (name == "sp_pressindicator_iidxstyle" || name == "sp_pressindicator_iidxstyle_allison"))
            {
                string folder = Path.Combine(ContentFiles.Root, "OriginalSprites");
                var library = JsonUtility.FromJson<PressSpriteLibrary>(File.ReadAllText(Path.Combine(folder, "press-indicators.json")));
                foreach (var entry in library.sprites)
                {
                    var frames = new Texture2D[entry.count];
                    for (int i = 0; i < frames.Length; i++)
                    {
                        frames[i] = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                        frames[i].LoadImage(File.ReadAllBytes(Path.Combine(folder, entry.name + "_" + i + ".png")));
                    }
                    lookup[entry.name] = new OriginalSprite { name = entry.name, width = entry.width, height = entry.height,
                        x = entry.x, y = entry.y, frames = frames };
                }
                pressSpritesLoaded = true;
            }
            if (name == null) return null;
            if (lookup.TryGetValue(name, out var sprite)) return sprite;
            if (name.StartsWith("song_",StringComparison.Ordinal))
            {
                string file=Path.Combine(ContentFiles.Root,"Library","Art",name.Substring(5)+".png");
                if (File.Exists(file))
                {
                    var texture=new Texture2D(2,2) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                    if (texture.LoadImage(File.ReadAllBytes(file)))
                    {
                        sprite=new OriginalSprite {name=name,width=texture.width,height=texture.height,
                            frames=new[] {texture}};
                        lookup[name]=sprite; storyTextures.Add(texture); loadedStorySprites.Add(name);
                        return sprite;
                    }
                    Destroy(texture);
                }
            }
            string storyFolder = Path.Combine(ContentFiles.Root, "Story", "Art");
            if (!storySpritesLoaded)
            {
                string metadata = Path.Combine(storyFolder, "sprites.json");
                if (File.Exists(metadata))
                    foreach (var entry in JsonUtility.FromJson<ExternalSprites>(File.ReadAllText(metadata)).sprites)
                        storySprites[entry.name] = entry;
                storySpritesLoaded = true;
            }
            if (!storySprites.TryGetValue(name, out var source)) return null;
            var storyFrames = new Texture2D[source.count];
            for (int i = 0; i < storyFrames.Length; i++)
            {
                var texture = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                texture.LoadImage(File.ReadAllBytes(Path.Combine(storyFolder, name + "_" + i + ".png")));
                storyFrames[i] = texture; storyTextures.Add(texture);
            }
            sprite = new OriginalSprite { name = name, width = source.width, height = source.height,
                x = source.x, y = source.y, speed = source.speed, speedType = source.speedType, frames = storyFrames };
            lookup[name] = sprite;
            loadedStorySprites.Add(name);
            return sprite;
        }
        void OnDisable()
        {
            foreach (var texture in storyTextures) if (texture != null) Destroy(texture);
            if (lookup != null) foreach (var name in loadedStorySprites) lookup.Remove(name);
            storyTextures.Clear(); loadedStorySprites.Clear(); storySprites.Clear(); storySpritesLoaded = false;
        }
        public Texture2D Texture(string name, double frame = 0)
        {
            var sprite = Sprite(name);
            if (sprite == null || sprite.frames.Length == 0) return null;
            int i = (int)Math.Floor(frame) % sprite.frames.Length;
            return sprite.frames[i < 0 ? i + sprite.frames.Length : i];
        }
        public Material Shader(string name)
        {
            if (materials == null) { materials = new Dictionary<string, Material>(); foreach (var s in shaders) materials[s.name] = s.material; }
            if (name == null) return null;
            if (materials.TryGetValue(name, out var material)) return material;
            material = Resources.Load<Material>("OriginalNarrative/" + name);
            if (material != null) materials[name] = material;
            return material;
        }
        public Vector2 Size(string name)
        {
            var sprite = Sprite(name);
            return sprite != null ? new Vector2(sprite.width, sprite.height) : Vector2.zero;
        }
        public Vector2 Origin(string name)
        {
            var sprite = Sprite(name);
            return sprite != null ? new Vector2(sprite.x, sprite.y) : Vector2.zero;
        }
        public BitmapFont Font(string name)
        {
            if(fonts!=null) foreach(var entry in fonts) if(entry.name==name) return entry.font;
            return font;
        }
        public BitmapFont NarrativeFont(string name) => LanguageService.Current == 0 ? Font(name) : PixelLanguageFont.Get();
        public double MeasureNarrative(string name, string text) => Measure(NarrativeFont(name), text);
        public double MeasureNarrativeHeight(string name, string text) =>
            ((text ?? "").Count(ch => ch == '\n') + 1) * (NarrativeFont(name)?.lineHeight ?? 0);
        public double Measure(string name,string text)
        {
            var selected=Font(name); if(selected==null) return 0;
            if (!string.IsNullOrEmpty(text) && Array.Exists(text.ToCharArray(),
                ch => ch > 127 && !selected.TryGet(ch, out _))) selected=PixelLanguageFont.Get();
            return Measure(selected, text);
        }
        static double Measure(BitmapFont selected, string text)
        {
            if (selected == null) return 0;
            double width=0,max=0;
            foreach(char ch in text ?? "") {
                if(ch=='\n') { max=Math.Max(max,width); width=0; }
                else if(selected.TryGet(ch,out var glyph)) width+=glyph.advance;
            }
            return Math.Max(max,width);
        }
        public double MeasureHeight(string name, string text)
        {
            var selected=Font(name); if(selected==null) return 0;
            if (!string.IsNullOrEmpty(text) && Array.Exists(text.ToCharArray(),
                ch => ch > 127 && !selected.TryGet(ch, out _))) selected=PixelLanguageFont.Get();
            return ((text ?? "").Count(ch => ch == '\n') + 1) * selected.lineHeight;
        }
        public double Playback(string name)
        {
            var sprite=Sprite(name);
            return sprite==null || sprite.frames.Length<2 ? 0 : sprite.speed*(sprite.speedType==1 ? 60 : 1);
        }
    }
}
