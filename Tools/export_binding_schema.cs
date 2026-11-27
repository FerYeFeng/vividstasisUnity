using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using UnityEngine;
using UnityEngine.UI;
using VividUnity;

public static class ExportBindingSchema
{
    public static void Main(string[] args)
    {
        var types = typeof(SceneBindings).Assembly.GetTypes()
            .Concat(new[] {typeof(Image),typeof(RawImage),typeof(Button),typeof(Slider),typeof(Toggle),
                typeof(ScrollRect),typeof(InputField),typeof(Text),typeof(Outline),typeof(Shadow),typeof(Canvas),
                typeof(CanvasGroup),typeof(AudioSource),typeof(Camera),typeof(Transform),
                typeof(RectTransform),typeof(GameObject),typeof(CanvasRenderer),typeof(Texture2D),
                typeof(RenderTexture),typeof(Material),typeof(Shader),typeof(AudioClip),typeof(Font),typeof(Sprite)})
            .Where(t => typeof(UnityEngine.Object).IsAssignableFrom(t));
        var schema = new Dictionary<string,object>();
        foreach (var type in types) {
            var bases = new List<string>();
            for (var current = type; current != null; current = current.BaseType) bases.Add(current.Name);
            var fields = new Dictionary<string,object>();
            for (var current = type; current != null; current = current.BaseType)
                foreach (var field in current.GetFields(BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)) {
                    if (!field.IsPublic && !field.IsDefined(typeof(SerializeField),true)) continue;
                    var element = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType;
                    if (typeof(UnityEngine.Object).IsAssignableFrom(element))
                        fields[field.Name] = new { type = element.Name, array = field.FieldType.IsArray };
                }
            schema[type.Name] = new { bases, fields };
        }
        File.WriteAllText(args[0],new JavaScriptSerializer().Serialize(schema));
        Console.WriteLine("Exported managed binding types without initializing Unity.");
    }
}
