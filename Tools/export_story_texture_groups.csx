using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

EnsureDataLoaded();
string project = @"E:\UnityDLProject\vividstasisUnity";
var report = JObject.Parse(File.ReadAllText(Path.Combine(project, "Verification/story-source.json")));
var names = new HashSet<string>(report["referencedNames"].Values<string>());
var sprites = Data.Sprites.Where(sprite => sprite != null && names.Contains(sprite.Name.Content)).ToArray();
var groups = Data.TextureGroupInfo.Where(group => group != null).Select(group => new {
    name = group.Name.Content,
    pages = group.TexturePages.Select(page => Data.EmbeddedTextures.IndexOf(page.Resource)).ToArray()
}).ToArray();
var pages = Data.EmbeddedTextures.Select((page, index) => new {
    id = index,
    sprites = sprites.Where(sprite => sprite.Textures.Any(frame =>
        frame?.Texture?.TexturePage == page)).Select(sprite => sprite.Name.Content).ToArray()
}).ToArray();
File.WriteAllText(Path.Combine(project, "Assets/StreamingAssets/Story/texture-groups.json"),
    JsonConvert.SerializeObject(new { groups, pages }, Formatting.Indented));
Console.WriteLine("Exported " + groups.Length + " original texture groups / " + pages.Length + " pages.");
