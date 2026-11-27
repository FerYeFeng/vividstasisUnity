using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

public static class VerifyOriginalTransition
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var ui = UnityEngine.Object.FindFirstObjectByType<SceneBindings>();
        ui.mainMenu.gameObject.SetActive(false);
        ui.songSelect.SetActive(true);
        var transition = ui.songTransition;
        if (transition == null || transition.startSound == null || transition.drapes.Length != 8 ||
            transition.letters.Length != 8 || transition.letters.Any(line => line.font == null))
            throw new Exception("Original transition serialized bindings are incomplete");
        if (ui.roomTransition == null || ui.roomTransition.cue == null || ui.roomTransition.diamond.texture == null)
            throw new Exception("Original result transition serialized bindings are incomplete");
        ui.roomTransition.Sample(1);
        if (ui.roomTransition.diamond.rectTransform.localScale.x != 320)
            throw new Exception("Original diamond transition did not cover the room");
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText(Application.streamingAssetsPath + "/Library/catalog.json"));
        var song = catalog.songs.First(s => s.id == "pygmalion");
        var chart = song.charts.First(c => c.difficulty == "ENCORE");
        var metadata = SelectionData.Load().songs.First(s => s.id == song.id);
        var jacket = new Texture2D(2, 2);
        jacket.LoadImage(File.ReadAllBytes(Application.streamingAssetsPath + "/Library/" + song.ForChart(chart).art));
        transition.gameObject.SetActive(true);
        transition.Begin(song.ForChart(chart), chart, jacket, metadata.jacketDesigner, metadata.backstage);
        transition.Sample(1.016667f, -1);
        if (Math.Abs(transition.jacketRoot.anchoredPosition.x - 108) > .01)
            throw new Exception("Jacket moved before its chained source tween");
        transition.Sample(2.016667f, -1);
        for (int i = 0; i < 8; i++)
            if (Vector2.Distance(transition.drapes[i].anchoredPosition, new Vector2(7 + 18 * i, -180)) > .01)
                throw new Exception("Drape did not reach the source coordinates: " + i);
        if (Math.Abs(transition.jacketRoot.anchoredPosition.x - 38) > .01)
            throw new Exception("Jacket did not reach its source position");
        Directory.CreateDirectory("Verification");
        float[] frames = { 0, .25f, .75f, 1.25f, 2.25f, 3.9f, 4.25f, 4.75f, 5.5f, 6.016667f };
        var canvas = ui.songSelect.GetComponentInParent<Canvas>();
        var camera = Camera.main;
        var target = new RenderTexture(960, 540, 24);
        var oldMode = canvas.renderMode;
        int oldMask = camera.cullingMask;
        camera.cullingMask = 1; camera.orthographicSize = 90; camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
        foreach (float time in frames)
        {
            transition.Sample(time, time >= OriginalSongTransition.RoomChangeAt ?
                time - (float)OriginalSongTransition.RoomChangeAt : -1);
            Canvas.ForceUpdateCanvases(); camera.Render();
            var old = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
            File.WriteAllBytes("Verification/transition-" + time.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + ".png",
                pixels.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(pixels);
            RenderTexture.active = old;
        }
        canvas.renderMode = oldMode; camera.targetTexture = null; camera.cullingMask = oldMask;
        target.Release(); UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(jacket);
        transition.Cancel();
        File.WriteAllText("Verification/original-transition.txt",
            "PASS: serialized assets, 8 drapes, source tween chain and positions, 10 keyframe renders.\n" +
            "Authority: o_transitionsong Create/Alarm_0, o_transitionletter Draw_64, o_transitionjacket Draw_64.\n" +
            "Does not prove pixel equivalence. Special drapes, obscured jackets, course and level reveal remain unported.\n");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }
}
