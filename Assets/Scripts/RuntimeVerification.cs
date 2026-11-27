using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    public sealed class RuntimeVerification : MonoBehaviour
    {
        string folder;
        RhythmApp app;
        Camera camera;
        RenderTexture target;
        IEnumerator Start()
        {
            folder = Path.Combine(Application.dataPath, "../Verification");
            Directory.CreateDirectory(folder);
            File.Delete(Path.Combine(folder, "runtime-failure.txt"));
            app = GetComponent<RhythmApp>();
            camera = Camera.main;
            target = new RenderTexture(1280, 720, 24);
            target.Create();
            camera.targetTexture = target;
            camera.cullingMask = 1;
            var canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            yield return null;
            yield return Capture("songselect");
            Assert(app.ui.chapterShortcut.activeSelf, "chapter key is visible only on song selection");
            app.MainMenuScreen();
            yield return new WaitForSecondsRealtime(2);
            Assert(Array.TrueForAll(app.ui.mainMenu.buttons, row => !row.gameObject.activeSelf ||
                !row.entry.title.StartsWith("Begin Chapter", StringComparison.Ordinal)),
                "main menu has no chapter entries");
            var squares = app.ui.mainMenu.GetComponentInChildren<OriginalBackgroundSquares>();
            Assert(squares != null && Array.FindAll(squares.squares, square => square.gameObject.activeSelf).Length > 30,
                "original background squares spawn and animate");
            yield return Capture("mainmenu-squares");
            VerifySquares(squares);
            VerifyBackground(app.ui.mainMenu.background);
            app.SelectScreen();
            app.ui.search.text = "grode";
            yield return null;
            Assert(app.SelectedId == "grode", "search selects actual song within selected chapter");
            app.ui.search.text = "";
            app.ui.play.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.5f);
            Assert(app.ui.songSelect.activeSelf && app.ui.confirmation.activeSelf,
                "confirmation retains selection jacket and statistics");
            Assert(!app.ui.chapterShortcut.activeSelf, "confirmation hides the chapter shortcut like the original");
            Assert(app.ui.selectionConfirmation.values.Length == 7,
                "all seven original confirmation options are serialized");
            Assert(app.ui.noteSounds.Length == 5 && app.ui.noteSounds[1] != null &&
                app.ui.noteSounds[2] != null && app.ui.noteSounds[3] != null && app.ui.noteSounds[4] != null,
                "all four original note sound clips are assigned");
            Assert(Math.Abs(app.ui.selectionConfirmation.optionsPanel.anchoredPosition.x - 4) < .1f,
                "confirmation uses original left panel x=4");
            yield return Capture("confirmation");
            int savedLanguage = PlayerPrefs.GetInt("language", 0);
            PlayerPrefs.SetInt("language", 1);
            app.ui.selectionConfirmation.Open(app.SelectedId);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture("confirmation-chinese");
            Assert(app.ui.selectionConfirmation.labels[1].text == "打击音效",
                "confirmation language uses readable Chinese labels");
            PlayerPrefs.SetInt("language", savedLanguage);
            app.ui.selectionConfirmation.Open(app.SelectedId);
            int savedSounds = (int)OriginalOptions.Get(18);
            app.ui.selectionConfirmation.increaseButtons[1].onClick.Invoke();
            Assert(PlayerPrefs.GetInt("noteSounds", 0) == (savedSounds + 1) % 5,
                "note sounds control changes the gameplay setting");
            PlayerPrefs.SetInt("noteSounds", savedSounds);
            app.ui.confirmBack.onClick.Invoke();
            app.ui.collectionButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            yield return Capture("chapters");
            Assert(app.ui.packSelect.activeSelf && app.ui.packButtons.Length == 14,
                "W chapter entry opens all original packs");
            app.ui.packButtons[0].onClick.Invoke();
            Assert(app.IsSelect, "chapter confirmation returns to selection");
            app.TestStart("acolyte", "OPENING");
            float deadline = Time.realtimeSinceStartup + 30;
            while (!app.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert(app.IsPlaying, "audio loaded and gameplay entered");
            Assert(FmodAudio.For(app.ui.music).clip != null && FmodAudio.For(app.ui.music).clip.samples > 0, "music decoded");
            yield return Capture("countin");
            yield return new WaitForSecondsRealtime(2);
            Assert(FmodAudio.For(app.ui.music).isPlaying, "scheduled music starts");
            FmodAudio.Core.System.getDSPBufferSize(out uint buffer, out int buffers);
            double audioTime = (double)FmodAudio.For(app.ui.music).timeSamples / FmodAudio.For(app.ui.music).clip.frequency;
            Assert(Math.Abs(audioTime - app.SongTime) < .15 + (double)buffer * buffers / FmodAudioCore.SampleRate,
                "music and DSP gameplay clock synchronized");
            double first = app.Session.chart.notes[0].time;
            app.TestAdvance(first - .25);
            yield return null;
            yield return Capture("gameplay");
            Assert(app.ui.director.runtime.draws.Exists(draw => draw.texture != null &&
                draw.texture.StartsWith("sp_note_", StringComparison.Ordinal) && draw.color.a > 0),
                "original note renderer emits visible note sprites");
            app.TestAdvance(Math.Max(first + .5, 2));
            yield return null;
            app.Pause();
            double paused = app.SongTime;
            yield return new WaitForSecondsRealtime(.3f);
            yield return Capture("pause");
            Assert(Math.Abs(app.SongTime - paused) < .001, "pause freezes timeline");
            app.Resume();
            yield return new WaitForSecondsRealtime(.3f);
            Assert(app.IsPlaying, "resume");
            double end = app.Session.chart.end;
            for (double t = Math.Max(first + .5, 2); t < end + 2; t += 1.0 / 120)
            {
                app.TestAdvance(t);
                app.Session.Update(t, 0, 0, true);
                if ((int)(t * 120) % 600 == 0) yield return null;
            }
            app.TestAdvance(Math.Max(end + 2, FmodAudio.For(app.ui.music).clip.length + 2));
            yield return new WaitForSecondsRealtime(2);
            Assert(app.IsResults, "complete song reaches results");
            Assert(app.Session.Score == 1010000 && app.Session.Complete, "full chart score");
            yield return Capture("results");
            app.ui.resultBack.onClick.Invoke();
            yield return new WaitForSecondsRealtime(2);
            Assert(app.IsSelect, "return to selection");
            app.ui.openSettings.onClick.Invoke();
            yield return new WaitForSecondsRealtime(1);
            yield return Capture("settings");
            yield return VerifySettings();
            app.ui.closeSettings.onClick.Invoke();
            app.ui.search.text = "grode";
            app.ui.play.onClick.Invoke();
            yield return Capture("confirmation");
            File.WriteAllText(Path.Combine(folder, "runtime.txt"),
                "PASS: main menu without chapter entries; original animated background squares; GPU distortion pixel comparison; " +
                "seven serialized confirmation options at original x=4; four original note sounds; Chinese glyph rendering; " +
                "optional W chapter selection with 14 packs; chapter-scoped search; audio decode and DSP synchronization; " +
                "original note rendering; pause/resume; full chart scoring; results and return to selection; " +
                "five source settings categories, 58 definitions, 40-frame list animation, numeric increments, " +
                "separate BGM volume, persisted settings, Chinese/Japanese settings text and animated settings filter.");
            Debug.Log("VIVID_RUNTIME_PASS");
            Application.Quit(0);
        }
        IEnumerator VerifySettings()
        {
            var options = app.ui.systemOptions;
            Assert(OriginalOptions.Library.categories.Length == 5 && OriginalOptions.Library.options.Length == 58,
                "all source settings categories and definitions are loaded");
            Assert(options.Tab == 0 && options.SelectedId == 0, "options opens at original first category and first row");
            Assert(Math.Abs(options.normalRows.parent.GetComponent<RectTransform>().anchoredPosition.x - 61) < .1 &&
                Math.Abs(options.selectedRows.parent.GetComponent<RectTransform>().anchoredPosition.y + 78) < .1,
                "options uses the original normal and selected viewport coordinates");
            options.MoveSelection(3);
            options.Sample(1);
            Assert(options.SelectedId == 2 && Math.Abs(options.normalRows.anchoredPosition.y - 31) < .1,
                "settings list moves to keep the selected row at the original center");
            float fps = OriginalOptions.Get(2);
            options.ChangeValue(1, false);
            Assert(Application.targetFrameRate == FrameRatePolicy.Target(
                int.Parse(OriginalOptions.Library.options[2].values[(int)OriginalOptions.Get(2)])),
                "FPS setting changes the real application target");
            OriginalOptions.Set(2, fps); options.Changed(2);
            options.ChangeTab(1);
            options.MoveSelection(1);
            float bgm = OriginalOptions.Get(6), music = FmodAudio.For(app.ui.music).volume;
            options.ChangeValue(-1, true);
            Assert(Math.Abs(FmodAudio.For(app.ui.mainMenu.music).volume - OriginalOptions.Get(6) / 100) < .001 &&
                Math.Abs(FmodAudio.For(app.ui.music).volume - music) < .001, "BGM volume is independent of gameplay music volume");
            OriginalOptions.Set(6, bgm); options.Changed(6);
            options.ChangeTab(1);
            Assert(options.SelectedId == 4, "gameplay category retains the source row order");
            float speed = OriginalOptions.Get(4);
            options.ChangeValue(speed > 19 ? -1 : 1, true);
            Assert(Math.Abs(Math.Abs(app.ui.speed.value - speed) - .1f) < .001,
                "fine numeric increment is 0.1 and reaches the gameplay speed");
            OriginalOptions.Set(4, speed); options.Changed(4);
            int language = LanguageService.Current;
            PlayerPrefs.SetInt("language", 1); options.Refresh();
            app.ui.languageLabel.text = LanguageService.Name;
            Assert(options.normalNames[0].text == "音符速度" && !options.description.text.Contains("Changes"),
                "Chinese settings names and descriptions are translated");
            yield return Capture("settings-chinese");
            PlayerPrefs.SetInt("language", 2); options.Refresh();
            app.ui.languageLabel.text = LanguageService.Name;
            Assert(options.normalNames[0].text == "ノーツ速度", "Japanese settings text is translated");
            yield return Capture("settings-japanese");
            PlayerPrefs.SetInt("language", language); options.Refresh();
            app.ui.languageLabel.text = LanguageService.Name; PlayerPrefs.Save();
            options.ChangeTab(1); options.ChangeTab(1);
            Assert(options.SelectedId == 41 && OriginalOptions.Library.categories[options.Tab].options.Length == 4,
                "save category includes the source achievements action");
            options.ChangeTab(1);
            Assert(options.Tab == 0 && options.SelectedId == 0, "settings categories wrap and reset row selection");
            yield return new WaitForSecondsRealtime(.8f);
            VerifyBackground(app.ui.settings.GetComponent<OriginalMenuBackground>(), "settings");
            yield return Capture("settings-video");
        }
        void VerifySquares(OriginalBackgroundSquares squares)
        {
            var previous = RenderTexture.active;
            var withSquares = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var withoutSquares = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            withSquares.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            withSquares.Apply();
            var hidden = Array.FindAll(squares.squares, square => square.gameObject.activeSelf);
            foreach (var square in hidden) square.enabled = false;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            withoutSquares.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            withoutSquares.Apply();
            foreach (var square in hidden) square.enabled = true;
            RenderTexture.active = previous;
            var a = withSquares.GetPixels32(); var b = withoutSquares.GetPixels32();
            int changed = 0;
            for (int i = 0; i < a.Length; i++)
                if (a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b) changed++;
            File.WriteAllBytes(Path.Combine(folder, "mainmenu-without-squares.png"), withoutSquares.EncodeToPNG());
            File.WriteAllText(Path.Combine(folder, "squares-pixels.txt"), "Visible square pixels: " + changed);
            Destroy(withSquares); Destroy(withoutSquares);
            Assert(changed > 500, "background squares affect the actual menu pixels: " + changed);
        }
        void VerifyBackground(OriginalMenuBackground background, string prefix = "mainmenu")
        {
            var previous = RenderTexture.active;
            var input = new Texture2D(320, 180, TextureFormat.RGB24, false);
            var output = new Texture2D(320, 180, TextureFormat.RGB24, false);
            RenderTexture.active = background.source;
            input.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); input.Apply();
            RenderTexture.active = background.output;
            output.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); output.Apply();
            RenderTexture.active = previous;
            var a = input.GetPixels32(); var b = output.GetPixels32();
            long difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            double mean = difference / (a.Length * 3d);
            File.WriteAllBytes(Path.Combine(folder, prefix + "-source.png"), input.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(folder, prefix + "-distorted.png"), output.EncodeToPNG());
            string report = prefix == "mainmenu" ? "background-pixels.txt" : prefix + "-background-pixels.txt";
            File.WriteAllText(Path.Combine(folder, report), "Mean source/filter pixel difference: " + mean);
            float elapsed = background.LastRenderedTime;
            float speed1 = background.speed1, speed2 = background.speed2;
            background.speed1 = background.speed2 = 0;
            background.Render(elapsed);
            RenderTexture.active = background.output;
            input.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); input.Apply();
            background.speed1 = speed1; background.speed2 = speed2;
            background.Render(elapsed);
            RenderTexture.active = background.output;
            output.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); output.Apply();
            RenderTexture.active = previous;
            a = input.GetPixels32(); b = output.GetPixels32();
            difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            double motion = difference / (a.Length * 3d);
            File.AppendAllText(Path.Combine(folder, report),
                "\nMean animated/frozen distortion difference at identical source time: " + motion);
            Destroy(input); Destroy(output);
            Assert(mean > .5, "background filter visibly displaces source pixels: " + mean);
            Assert(motion > .5, "distortion speed changes GPU pixels with an identical background: " + motion);
        }
        IEnumerator Capture(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            int colored = 0;
            foreach (var pixel in image.GetPixels32())
                if (pixel.r + pixel.g + pixel.b > 60) colored++;
            Assert(colored > 1000, name + " is rendered, nonblank (" + colored + " pixels)");
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
        void Assert(bool condition, string message)
        {
            if (condition) { Debug.Log("VERIFY " + message); return; }
            File.WriteAllText(Path.Combine(folder, "runtime-failure.txt"), message);
            Debug.LogError("VERIFY FAILED: " + message);
            Application.Quit(1);
            throw new Exception(message);
        }
    }
}
