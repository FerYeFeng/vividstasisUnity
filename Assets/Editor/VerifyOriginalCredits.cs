using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

public static class VerifyOriginalCredits
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Credits.unity");
        var ui = UnityEngine.Object.FindFirstObjectByType<SceneBindings>();
        var credits = ui.credits;
        if (credits == null || credits.track == null) throw new Exception("Original credits bindings/audio missing");
        var data = OriginalCreditsData.Create(credits.art);
        if (Math.Abs(GmlRuntime.EaseByName("EaseInBack", .25, 0, 1, 1) + .0641365625) > .000001)
            throw new Exception("Original credits departure easing does not match");
        if (data.missing.Length > 0) throw new Exception("Credits source missing calls: " + string.Join(", ", data.missing));
        if (data.height <= 1000 || !data.lines.Any(line => line.text == "Cheryl Stelli") ||
            !data.lines.Any(line => line.text == "Thank you for playing!") ||
            !data.lines.Any(line => line.sprite == "sp_cred_teamvs"))
            throw new Exception("Original credit sequence is incomplete");
        foreach (var line in data.lines)
            if (!string.IsNullOrEmpty(line.sprite) && credits.art.Sprite(line.sprite) == null)
                throw new Exception("Original credit sprite missing: " + line.sprite);
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/original-credits.txt", "PASS: original make_credits and get_ver_num scripts,\n" +
            data.lines.Count + " expanded source entries, height " + data.height + ", no missing calls/assets.\n" +
            "Credits length derives from original music; narrative ending variants remain unported.\n");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }
}
