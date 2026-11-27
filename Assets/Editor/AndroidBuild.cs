using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Android;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VividUnity;

public static class AndroidBuild
{
    [Serializable] sealed class Glyphs { public BitmapGlyph[] glyphs; }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use the isolated build project.");
        string source=Environment.GetEnvironmentVariable("VIVID_ANDROID_CONTENT_SOURCE");
        string output=Environment.GetEnvironmentVariable("VIVID_ANDROID_OUTPUT");
        if(string.IsNullOrEmpty(source) || string.IsNullOrEmpty(output))
            throw new InvalidOperationException("Android content source/output were not configured.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        Directory.CreateDirectory("Assets/AndroidBootstrap");
        File.Copy(Path.Combine(source,"PixelFonts/zh_hans.png"),"Assets/AndroidBootstrap/Chinese.png",true);
        AssetDatabase.Refresh();
        var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/AndroidBootstrap/Chinese.png");
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.filterMode=FilterMode.Point; importer.mipmapEnabled=false;
        importer.npotScale=TextureImporterNPOTScale.None; importer.maxTextureSize=8192;
        importer.SaveAndReimport();
        var font=AssetDatabase.LoadAssetAtPath<BitmapFont>("Assets/AndroidBootstrap/Chinese.asset");
        if(font==null) {
            font=ScriptableObject.CreateInstance<BitmapFont>();
            AssetDatabase.CreateAsset(font,"Assets/AndroidBootstrap/Chinese.asset");
        }
        font.atlas=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AndroidBootstrap/Chinese.png");
        font.glyphs=JsonUtility.FromJson<Glyphs>(File.ReadAllText(Path.Combine(source,"PixelFonts/zh_hans.json"))).glyphs;
        font.lineHeight=10;
        EditorUtility.SetDirty(font);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("AndroidContentImport",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),
            typeof(AndroidBootstrap));
        root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(960,540);
        var camera=new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.03f,.03f,.04f);
        camera.cullingMask=0;
        new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
        Text(root.transform,font,"vivid/stasis",new Vector2(0,100),new Vector2(800,60),5);
        var status=Text(root.transform,font,"首次启动需要导入配套资源包\n请选择 vividstasis-content.zip",Vector2.zero,
            new Vector2(800,80),2);
        var buttonObject=new GameObject("Import",typeof(RectTransform),typeof(Image),typeof(Button));
        buttonObject.transform.SetParent(root.transform,false);
        var rect=(RectTransform)buttonObject.transform;
        rect.sizeDelta=new Vector2(300,64); rect.anchoredPosition=new Vector2(0,-110);
        buttonObject.GetComponent<Image>().color=new Color(.12f,.28f,.28f);
        Text(buttonObject.transform,font,"导入资源包",Vector2.zero,new Vector2(300,64),2);
        var bootstrap=root.GetComponent<AndroidBootstrap>();
        bootstrap.status=status;bootstrap.importButton=buttonObject.GetComponent<Button>();
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/AndroidBootstrap.unity");
        PlayerSettings.companyName="Local";
        PlayerSettings.productName="vividstasis Unity";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.local.vividstasisunity");
        PlayerSettings.bundleVersion="0.1.20261017";
        PlayerSettings.Android.bundleVersionCode=20261017;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.applicationEntry=AndroidApplicationEntry.Activity;
        PlayerSettings.Android.useCustomKeystore=false;
        PlayerSettings.Android.forceSDCardPermission=false;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android,ManagedStrippingLevel.Minimal);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[] {GraphicsDeviceType.OpenGLES3});
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait=false; PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
        PlayerSettings.Android.splitApplicationBinary=false;
        EditorUserBuildSettings.buildAppBundle=false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
        AssetDatabase.SaveAssets();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[] {"Assets/Scenes/AndroidBootstrap.unity","Assets/Scenes/Main.unity"},
            locationPathName=output,target=BuildTarget.Android,options=BuildOptions.None
        });
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"build-result.txt"),
            report.summary.result+"\n"+report.summary.totalSize+" bytes\n"+report.summary.totalTime);
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Android build failed.");
        Debug.Log("VIVID_ANDROID_BUILD_SUCCESS "+output);
    }
    static BitmapText Text(Transform parent,BitmapFont font,string value,Vector2 position,Vector2 size,float scale)
    {
        var go=new GameObject("Text",typeof(RectTransform),typeof(BitmapText));
        go.transform.SetParent(parent,false);
        var rt=(RectTransform)go.transform; rt.sizeDelta=size;rt.anchoredPosition=position;
        var text=go.GetComponent<BitmapText>();
        text.font=font;text.scale=scale;text.alignment=TextAnchor.MiddleCenter;
        text.text=value;text.raycastTarget=false;
        return text;
    }
}

public sealed class AndroidZip64Fix : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 0;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string gradle = Path.Combine(path, "build.gradle");
        if (!File.Exists(gradle)) return;
        const string marker = "// vividstasis zip64";
        string text = File.ReadAllText(gradle);
        if (text.Contains(marker)) return;
        File.AppendAllText(gradle,
            Environment.NewLine + marker + Environment.NewLine +
            "tasks.withType(Zip).configureEach { zip64 = true }" + Environment.NewLine);
    }
}
