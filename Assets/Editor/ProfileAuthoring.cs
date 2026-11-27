using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VividUnity;

public static class ProfileAuthoring
{
    public static void Build(SceneBindings ui,Transform root)
    {
        var layout=JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Profile/layout.json"));
        var objects=WorldcrossAuthoring.BuildNodes(layout,ui,root,"Profile");
        ui.profile=ui.gameObject.AddComponent<OriginalProfile>();
        WorldcrossAuthoring.Bind(ui.profile,layout,objects);
        ui.profile.backgrounds=Enumerable.Range(0,3).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Profile/sp_statprofile_"+i+".png")).ToArray();
        ui.profile.ratingFonts=Enumerable.Range(0,13).Select(i =>
            AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/Original/sp_rate1225_"+i+".asset")).ToArray();
    }
}
