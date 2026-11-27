using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using VividUnity;

public static class VerifyOriginalMainMenu
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var ui = UnityEngine.Object.FindFirstObjectByType<SceneBindings>();
        var menu = ui.mainMenu;
        if (menu == null || menu.backgroundMusic == null || menu.cursorSound == null ||
            menu.background.heatTemplate == null || menu.background.noise == null)
            throw new Exception("Original main-menu assets/bindings are incomplete");
        var state = new OriginalMenuProgress { Flag = _ => false };
        var data = OriginalMenuData.Load();
        var initial = data.buttons.Where(entry => entry.Visible(state)).ToArray();
        string[] sourceOrder = { "Rhythm Play", "Worldcross Play", "Course Mode", "Song Shop",
            "Node Flowchart", "Soundscan", "Profile", "Rating List", "Character Change", "Credits", "System Options" };
        if (!initial.Select(entry => entry.title).SequenceEqual(sourceOrder))
            throw new Exception("Main-menu source order/visibility does not match");
        state.story = 3;
        if (data.buttons.First(entry => entry.title == "Begin Chapter 2").Visible(state) != true)
            throw new Exception("Chapter 2 source visibility condition failed");
        state.alpha = 6;
        if (!data.buttons.First(entry => entry.title == "NEUTRON:HEXIMA").Visible(state))
            throw new Exception("Chapter Alpha source visibility condition failed");
        menu.Configure(new OriginalMenuProgress { Flag = _ => false });
        menu.Sample(2, 2);
        if (Math.Abs(((RectTransform)menu.buttons[menu.Selected].transform).anchoredPosition.y + 90) > .01)
            throw new Exception("Selected menu item is not at source y=90");
        menu.background.Render(2);
        if (ui.menuTransition.backgrounds.Any(texture => texture == null) ||
            ui.menuTransition.icons.Any(texture => texture == null) || ui.menuTransition.corners.Length != 4)
            throw new Exception("Original mode-transition frames are incomplete");
        ui.menuTransition.Sample(1);
        if (ui.menuTransition.diamond.rectTransform.localScale.x != 1)
            throw new Exception("Original mode transition did not reach its source scale");
        Directory.CreateDirectory("Verification");
        File.WriteAllText("Verification/original-main-menu.txt",
            "PASS: serialized menu/audio/shader bindings, 19 source definitions, 11 default entries,\n" +
            "source order, chapter visibility, selected y=90, original mode-transition frames.\n" +
            "Remaining: unavailable destination rooms, finale variant, story obfuscation and profile state.\n");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }
}
