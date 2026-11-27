using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

EnsureDataLoaded();
string folder = @"E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Story";
var resources = Data.Scripts.Where(s => s != null && s.Name.Content.StartsWith("Ease"))
    .Select(s => new { name=s.Name.Content, code=s.Code?.Name.Content }).ToArray();
Console.WriteLine(JsonConvert.SerializeObject(resources, Formatting.Indented));
var property = Data.GetType().GetProperty("AnimationCurves");
var curves = property?.GetValue(Data);
File.WriteAllText(Path.Combine(folder,"animation-curves.json"), JsonConvert.SerializeObject(new {
    curves=curves, scripts=resources
},Formatting.Indented));
Console.WriteLine("Exported original animation curve data.");
