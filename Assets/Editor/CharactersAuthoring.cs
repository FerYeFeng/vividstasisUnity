using System.IO;
using UnityEngine;
using VividUnity;

public static class CharactersAuthoring
{
    public static void Build(SceneBindings ui, Transform root)
    {
        var layout = JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Characters/layout.json"));
        var objects = WorldcrossAuthoring.BuildNodes(layout,ui,root,"Characters");
        ui.characters = ui.gameObject.AddComponent<OriginalCharacters>();
        WorldcrossAuthoring.Bind(ui.characters,layout,objects);
    }
}
