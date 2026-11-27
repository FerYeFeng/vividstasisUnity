using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VividUnity;

public static class WorldcrossAuthoring
{
    [Serializable] public sealed class Layout { public Node[] nodes; public Binding[] bindings; }
    [Serializable] public sealed class Node
    {
        public string name, parent, kind, text, font, texture, assetFolder;
        public float x, y, width, height, pivotX, pivotY = 1;
        public int frame, align;
        public bool active = true;
        public float[] color;
    }
    [Serializable] public sealed class Binding { public string field; public string[] names; }

    public static void Build(SceneBindings ui, Transform root, OriginalArt art)
    {
        var layout = JsonUtility.FromJson<Layout>(File.ReadAllText("Assets/StreamingAssets/Worldcross/layout.json"));
        var worldcross = ui.gameObject.AddComponent<OriginalWorldcross>();
        ui.worldcross = worldcross;
        worldcross.art = art; worldcross.effects = ui.effects;
        var objects = BuildNodes(layout, ui, root, "Worldcross");
        Bind(worldcross, layout, objects);
        var background = objects["Worldcross"].AddComponent<WorldcrossBackground>();
        background.layers = new RawImage[5];
        for (int i = 0; i < 5; i++) background.layers[i] = objects["Background" + i].GetComponent<RawImage>();
        background.tileShader = Shader.Find("Vivid/WorldcrossTile");
        background.heatShader = Shader.Find("Vivid/Original/_filter_heathaze_shader");
    }
    public static Dictionary<string, GameObject> BuildNodes(Layout layout, SceneBindings ui, Transform root, string folder)
    {
        var objects = new Dictionary<string, GameObject>();
        foreach (var node in layout.nodes)
        {
            var go = new GameObject(node.name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(node.parent == "@root" ? root : node.parent == "@controller" ? ui.transform :
                node.parent == "@menu" ? ui.mainMenu.transform :
                node.parent == "@gameplay" && (node.name == "CourseHud" || node.name == "WorldcrossScoreHud") ?
                    ui.director.controllerHud.transform :
                node.parent == "@gameplay" ? ui.gameplay.transform :
                node.parent == "@results" ? ui.results.transform :
                node.parent == "@transition" ? ui.songTransition.transform : objects[node.parent].transform, false);
            go.layer = rect.parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(node.pivotX, node.pivotY);
            rect.anchoredPosition = new Vector2(node.x, -node.y);
            rect.sizeDelta = new Vector2(node.width, node.height);
            objects.Add(node.name, go);
            var color = node.color == null ? Color.white : new Color(node.color[0], node.color[1], node.color[2], node.color[3]);
            if (node.kind == "audio")
            {
                var audio = go.AddComponent<AudioSource>();
                audio.playOnAwake = false; audio.spatialBlend = 0;
            }
            else if (node.kind == "group") go.AddComponent<CanvasGroup>();
            else if (node.kind == "mask") go.AddComponent<RectMask2D>();
            else if (node.kind == "raw")
            {
                var image = go.AddComponent<RawImage>(); image.raycastTarget = false;
                image.color = color;
                if (!string.IsNullOrEmpty(node.texture)) {
                    string assetFolder = (node.assetFolder ?? folder).TrimEnd('/');
                    image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/" +
                        (assetFolder.Length == 0 ? "" : assetFolder + "/") + node.texture + "_" + node.frame + ".png");
                }
            }
            else if (node.kind == "image" || node.kind == "button")
            {
                var image = go.AddComponent<Image>(); image.color = color;
                if (node.kind == "button")
                {
                    var button = go.AddComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.None;
                    var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
                }
            }
            else if (node.kind == "text")
            {
                var text = go.AddComponent<BitmapText>();
                text.font = AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/Original/" + node.font + ".asset");
                text.text = node.text ?? ""; text.alignment = (TextAnchor)node.align; text.color = color;
                text.pixelSnap = true; text.fitHeight = false; text.raycastTarget = false;
            }
            else if (node.kind == "transition")
            {
                var text = go.AddComponent<OriginalTransitionText>();
                text.font = text.compactFont = AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/Original/fnt_superstar.asset");
                text.raycastTarget = false;
            }
            go.SetActive(node.active);
        }
        return objects;
    }
    public static void Bind(object target, Layout layout, Dictionary<string, GameObject> objects)
    {
        foreach (var binding in layout.bindings)
        {
            var field = target.GetType().GetField(binding.field, BindingFlags.Public | BindingFlags.Instance);
            if (field == null) throw new InvalidDataException("Unknown scene binding " + binding.field);
            Type type = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType;
            var values = Array.CreateInstance(type, binding.names.Length);
            for (int i = 0; i < values.Length; i++)
            {
                var go = objects[binding.names[i]];
                values.SetValue(type == typeof(GameObject) ? (object)go : go.GetComponent(type), i);
            }
            field.SetValue(target, field.FieldType.IsArray ? (object)values : values.GetValue(0));
        }
    }
}
