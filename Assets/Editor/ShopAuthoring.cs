using System.IO;
using UnityEngine;
using VividUnity;

public static class ShopAuthoring
{
    public static void Build(SceneBindings ui, Transform root)
    {
        var layout = JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Shop/layout.json"));
        var objects = WorldcrossAuthoring.BuildNodes(layout,ui,root,"Shop");
        ui.shop = ui.gameObject.AddComponent<OriginalShop>();
        WorldcrossAuthoring.Bind(ui.shop,layout,objects);
    }
}
