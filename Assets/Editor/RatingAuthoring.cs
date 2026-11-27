using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VividUnity;

public static class RatingAuthoring
{
    public static void Build(SceneBindings ui,Transform root)
    {
        var layout = JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Rating/layout.json"));
        var objects = WorldcrossAuthoring.BuildNodes(layout,ui,root,"Rating");
        ui.ratingWindow = ui.gameObject.AddComponent<OriginalRatingWindow>();
        WorldcrossAuthoring.Bind(ui.ratingWindow,layout,objects);
        ui.ratingWindow.backgrounds = Enumerable.Range(0,4).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Rating/sp_ratingWindow0_"+i+".png")).ToArray();
        ui.ratingWindow.exStars = Enumerable.Range(0,8).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Rating/sp_dxstars_"+i+".png")).ToArray();
        ui.ratingWindow.checkTextures = Enumerable.Range(0,2).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Rating/sp_check_"+i+".png")).ToArray();
        ui.ratingWindow.saveTextures = Enumerable.Range(0,2).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Rating/sp_saveimage_"+i+".png")).ToArray();
        ui.ratingWindow.ratingFonts = Enumerable.Range(0,13).Select(i =>
            AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/Original/sp_rate1225_"+i+".asset")).ToArray();
    }
}
