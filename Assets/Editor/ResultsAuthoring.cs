using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VividUnity;

public static class ResultsAuthoring
{
    public static void Build(SceneBindings ui, Transform root)
    {
        var container = new GameObject("Results",typeof(RectTransform),typeof(Image));
        var rect = (RectTransform)container.transform;
        rect.SetParent(root,false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
        rect.sizeDelta = new Vector2(320,180);
        container.GetComponent<Image>().color = Color.black;
        ui.results = container;
        var layout = JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Results/layout.json"));
        var objects = WorldcrossAuthoring.BuildNodes(layout,ui,root,"Results");
        var results = ui.gameObject.AddComponent<OriginalResults>();
        ui.originalResults = results;
        WorldcrossAuthoring.Bind(results,layout,objects);
        var barObject = new GameObject("ResultGaugeBar",typeof(RectTransform),typeof(RawImage));
        barObject.layer = 5;
        var barRect = (RectTransform)barObject.transform;
        barRect.SetParent(results.view.transform,false);
        barRect.anchorMin = barRect.anchorMax = barRect.pivot = new Vector2(0,1);
        barRect.anchoredPosition = new Vector2(229,-112); barRect.sizeDelta = new Vector2(65,10);
        results.gaugeBar = barObject.GetComponent<RawImage>(); results.gaugeBar.raycastTarget = false;
        results.gaugeBar.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Results/sp_2023res_earningbar_0.png");
        var gaugeObject = new GameObject("ResultGaugeValue",typeof(RectTransform),typeof(BitmapText));
        gaugeObject.layer = 5;
        var gaugeRect = (RectTransform)gaugeObject.transform;
        gaugeRect.SetParent(results.view.transform,false);
        gaugeRect.anchorMin = gaugeRect.anchorMax = gaugeRect.pivot = new Vector2(0,1);
        gaugeRect.anchoredPosition = new Vector2(289,-113); gaugeRect.sizeDelta = new Vector2(32,10);
        results.gaugeValue = gaugeObject.GetComponent<BitmapText>();
        results.gaugeValue.font = results.gauge.font; results.gaugeValue.color = Color.red;
        results.gaugeValue.alignment = TextAnchor.UpperCenter; results.gaugeValue.pixelSnap = true;
        results.gaugeValue.raycastTarget = false;
        barObject.SetActive(false); gaugeObject.SetActive(false);
        results.particleFrames = Enumerable.Range(0,4).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/pt_diamonddust_"+i+".png")).ToArray();
        results.particles = new RawImage[128];
        for (int i=0;i<results.particles.Length;i++) {
            var go = new GameObject("ResultParticle"+i,typeof(RectTransform),typeof(RawImage)); go.layer=5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(results.view.transform,false); rt.SetSiblingIndex(2+i);
            rt.anchorMin=rt.anchorMax=new Vector2(0,1); rt.pivot=new Vector2(.5f,.5f); rt.sizeDelta=new Vector2(9,9);
            results.particles[i]=go.GetComponent<RawImage>(); results.particles[i].raycastTarget=false;
            go.SetActive(false);
        }
        results.flash.transform.SetAsLastSibling();
        Texture2D[] Frames(string name,int count) => Enumerable.Range(0,count).Select(i =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/Results/"+name+"_"+i+".png")).ToArray();
        results.songFrames = Frames("sp_2023res_songwindow",8);
        results.judgeFrames = Frames("sp_resultJudgementsNew",2);
        results.advancedFrames = Frames("sp_2023res_advancedwindow",2);
        results.boostFrames = Frames("sp_2023res_boost",6);
        results.earningFrames = Frames("sp_2023res_earningwindow",3);
        results.classFrames = Frames("sp_classes",14);
        results.starFrames = Frames("sp_rate1225_star",72);
        results.lineTexture = Frames("bg_eventline",1)[0];
        results.noise = Frames("_filter_heathaze_noise_sprite",1)[0];
        results.heatShader = Shader.Find("Vivid/Original/_filter_heathaze_shader");
        results.ratingFonts = Enumerable.Range(0,13).Select(i =>
            AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/Original/sp_rate1225_"+i+".asset")).ToArray();
        BitmapText Text(string name) => objects[name].GetComponent<BitmapText>();
        ui.resultTitle = Text("ResultTitle"); ui.resultScore = results.score; ui.resultStatus = results.gauge;
        ui.resultJudgements = results.judges;
        ui.resultMetrics = new[] {results.stats[2],results.stats[0],results.stats[1],results.stats[3],
            results.stats[3],results.stats[3],results.record};
        ui.resultBack = objects["ResultContinue"].GetComponent<Button>();
        ui.resultRetry = objects["ResultRetry"].GetComponent<Button>();
        foreach (var pair in objects) {
            var text = pair.Value.GetComponent<BitmapText>();
            if (text == null) continue;
            text.fit = new[] {"ResultTitle","ResultArtist","PlayerName","PlayerTitle"}.Contains(pair.Key);
            if (!new[] {"ResultScore","ResultGrade","ResultRecord","ResultRecordLabel","ResultDifficulty","ResultLevel"}.Contains(pair.Key)) continue;
            var outline = pair.Value.AddComponent<OriginalResultOutline>();
            outline.width = pair.Key == "ResultScore" || pair.Key == "ResultGrade" ? 2 : 1;
            if (pair.Key == "ResultDifficulty" || pair.Key == "ResultLevel") {
                outline.outlineColor = Color.black; outline.drawShadow = false;
            }
        }
    }
}
