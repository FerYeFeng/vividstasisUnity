using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VividUnity;

public static class SceneAuthoring
{
    static BitmapFont font, scoreFont, comboFont;
    static SceneBindings ui;
    static OriginalArt art;
    [Serializable] sealed class Origin { public string name; public int width, height, x, y, frames, speedType; public double speed; }
    [Serializable] sealed class Origins { public Origin[] sprites; }
    static Texture2D Tex(string name, int frame = 0) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/" + name + "_" + frame + ".png");

    [MenuItem("VividStasis/Rebuild Original Scenes")]
    public static void Create()
    {
        Directory.CreateDirectory("Assets/Scenes");
        foreach (string path in Directory.GetFiles("Assets/Original", "*.png"))
        {
            var importer = AssetImporter.GetAtPath(path.Replace('\\', '/')) as TextureImporter;
            if (importer == null) continue;
            if (importer.filterMode == FilterMode.Point && importer.textureCompression == TextureImporterCompression.Uncompressed &&
                importer.npotScale == TextureImporterNPOTScale.None) continue;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 8192;
            importer.SaveAndReimport();
        }
        font = MakeFont("fnt_phosphor");
        scoreFont = MakeFont("fnt_credits");
        comboFont = MakeFont("fnt_combo");
        art = MakeArt();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var controller = new GameObject("VividStasis", typeof(SceneBindings), typeof(RhythmApp));
        ui = controller.GetComponent<SceneBindings>();
        controller.GetComponent<RhythmApp>().ui = ui;
        ui.music = Audio(controller, "Music");
        ui.preview = Audio(controller, "Preview");
        ui.effects = Audio(controller, "HitSound");
        ui.noteSounds = new[] { null, AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/notesnd_1.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/notesnd_2.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/notesnd_3.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_note_hit.ogg") };
        var camera = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.cullingMask = 0;
        camera.tag = "MainCamera";
        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().pixelPerfect = true;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        var root = Node(canvas.transform, "Original320x180", new Rect(0, 0, 320, 180));
        root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
        root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = Vector2.zero;
        BuildMainMenu(root);
        BuildCredits(root);
        BuildSelect(root);
        BuildPacks(root);
        BuildPlay(root);
        ui.narrative = controller.AddComponent<OriginalNarrative>();
        ui.narrative.director = ui.director;
        ui.narrative.sounds = Enumerable.Range(0,8).Select(i => Audio(controller,"NarrativeAudio"+i)).ToArray();
        WorldcrossAuthoring.Build(ui, root, art);
        BuildResults(root);
        BuildConfirmation(root);
        BuildSettings(root);
        BuildPause(root);
        ui.loading = Node(root, "AudioPreparation", new Rect(0, 0, 320, 180)).gameObject;
        ui.error = Text(root, "Status", new Rect(2, 176, 316, 4), "", Color.red);
        BuildSongTransition(root);
        BuildDiamondTransition(root);
        BuildMenuTransition(root);
        CourseAuthoring.Build(ui, root);
        ShopAuthoring.Build(ui, root);
        CharactersAuthoring.Build(ui, root);
        RatingAuthoring.Build(ui, root);
        ProfileAuthoring.Build(ui, root);
        FlowchartAuthoring.Build(ui, root);
        foreach (var view in new[] { ui.packSelect, ui.gameplay, ui.results, ui.pause, ui.settings, ui.confirmation, ui.loading })
            view.SetActive(false);
        ui.gameplaySource.SetActive(false);
        ui.songTransition.gameObject.SetActive(false);
        ui.roomTransition.gameObject.SetActive(false);
        ui.menuTransition.gameObject.SetActive(false);
        ui.mainMenu.gameObject.SetActive(true);
        ui.songSelect.SetActive(false);
        ui.credits.gameObject.SetActive(false);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
        ui.mainMenu.gameObject.SetActive(false); ui.worldcross.view.SetActive(true);
        controller.GetComponent<RhythmApp>().startAtWorldcross = true;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Worldcross.unity");
        controller.GetComponent<RhythmApp>().startAtWorldcross = false;
        ui.worldcross.view.SetActive(false);
        ui.courses.view.SetActive(true);
        controller.GetComponent<RhythmApp>().startAtCourses = true;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Courses.unity");
        controller.GetComponent<RhythmApp>().startAtCourses = false;
        ui.courses.view.SetActive(false);
        ui.shop.view.SetActive(true);
        controller.GetComponent<RhythmApp>().startAtShop = true;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/SongShop.unity");
        controller.GetComponent<RhythmApp>().startAtShop = false;
        ui.shop.view.SetActive(false);
        ui.mainMenu.gameObject.SetActive(false); ui.credits.gameObject.SetActive(true);
        controller.GetComponent<RhythmApp>().startAtMainMenu = false;
        controller.GetComponent<RhythmApp>().startAtCredits = true;
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Credits.unity");
        ui.credits.gameObject.SetActive(false);
        controller.GetComponent<RhythmApp>().startAtCredits = false;
        // These scenes expose each editable surface immediately in the editor.
        ui.mainMenu.gameObject.SetActive(false);
        controller.GetComponent<RhythmApp>().startAtMainMenu = false;
        ui.songSelect.SetActive(false); ui.gameplay.SetActive(true); ui.gameplaySource.SetActive(true);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Gameplay.unity");
        ui.gameplay.SetActive(false); ui.gameplaySource.SetActive(false); ui.songSelect.SetActive(true);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/SongSelect.unity");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
        AssetDatabase.SaveAssets();
        Debug.Log("VIVID_SCENES_SAVED");
    }
    static OriginalArt MakeArt()
    {
        const string path = "Assets/Original/OriginalArt.asset";
        var result = AssetDatabase.LoadAssetAtPath<OriginalArt>(path);
        if (result == null) { result = ScriptableObject.CreateInstance<OriginalArt>(); AssetDatabase.CreateAsset(result, path); }
        var origins = JsonUtility.FromJson<Origins>(File.ReadAllText("Assets/StreamingAssets/Effects/origins.json"));
        result.sprites = origins.sprites.Where(o => Tex(o.name) != null).Select(o => new OriginalSprite {
            name = o.name, width = o.width, height = o.height, x = o.x, y = o.y,
            speed=o.speed,speedType=o.speedType,
            frames = Enumerable.Range(0, o.frames).Select(i => Tex(o.name, i)).ToArray()
        }).ToArray();
        Directory.CreateDirectory("Assets/Original/Materials");
        result.shaders = Directory.GetFiles("Assets/Shaders/Original", "*.shader").Select(p =>
        {
            string name = Path.GetFileNameWithoutExtension(p);
            string materialPath = "Assets/Original/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(p.Replace('\\', '/'));
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
            else material.shader = shader;
            EditorUtility.SetDirty(material);
            return new OriginalShader { name = name, material = material };
        }).ToArray();
        result.font = font;
        result.fonts=Directory.GetFiles("Assets/Original","fnt_*.csv").Select(p=>Path.GetFileNameWithoutExtension(p))
            .Where(name=>File.Exists("Assets/Original/"+name+".png"))
            .Select(name=>new OriginalFont {name=name,font=MakeFont(name)}).ToArray();
        EditorUtility.SetDirty(result);
        return result;
    }
    static BitmapFont MakeSpriteFont(string sprite)
    {
        string path = "Assets/Original/" + sprite + ".asset";
        var result = AssetDatabase.LoadAssetAtPath<BitmapFont>(path);
        if (result == null) { result = ScriptableObject.CreateInstance<BitmapFont>(); AssetDatabase.CreateAsset(result, path); }
        var frames = new List<Texture2D>();
        for (int i = 0; File.Exists("Assets/Original/" + sprite + "_" + i + ".png"); i++)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            image.LoadImage(File.ReadAllBytes("Assets/Original/" + sprite + "_" + i + ".png"));
            int left = image.width, right = -1;
            var pixels = image.GetPixels32();
            for (int y = 0; y < image.height; y++)
                for (int x = 0; x < image.width; x++)
                    if (pixels[y * image.width + x].a > 0) { left = Math.Min(left, x); right = Math.Max(right, x); }
            var crop = new Texture2D(Math.Max(1, right - left + 1), image.height, TextureFormat.RGBA32, false);
            if (right >= left) crop.SetPixels(image.GetPixels(left, 0, crop.width, crop.height));
            else crop.SetPixels(new Color[crop.width * crop.height]);
            crop.Apply(); frames.Add(crop);
            UnityEngine.Object.DestroyImmediate(image);
        }
        var atlas = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        var rects = atlas.PackTextures(frames.ToArray(), 1, 512);
        string atlasPath = "Assets/Original/" + sprite + "_font.png";
        File.WriteAllBytes(atlasPath, atlas.EncodeToPNG());
        AssetDatabase.ImportAsset(atlasPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
        importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        result.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
        result.glyphs = rects.Select((rect, i) => new BitmapGlyph {
            character = 43 + i, x = Mathf.RoundToInt(rect.x * atlas.width),
            y = Mathf.RoundToInt((1 - rect.yMax) * atlas.height), width = frames[i].width,
            height = frames[i].height, advance = frames[i].width + 1
        }).ToArray();
        result.lineHeight = frames[0].height; result.verticalOffset = 0;
        foreach (var frame in frames) UnityEngine.Object.DestroyImmediate(frame);
        UnityEngine.Object.DestroyImmediate(atlas);
        EditorUtility.SetDirty(result);
        return result;
    }
    static void BuildCredits(RectTransform root)
    {
        var view = Panel(root, "OriginalCredits", new Rect(0, 0, 320, 180), Color.black);
        view.gameObject.AddComponent<RectMask2D>();
        var credits = view.gameObject.AddComponent<OriginalCredits>();
        ui.credits = credits; credits.art = art;
        credits.music = Audio(view.gameObject, "OriginalCreditsMusic");
        credits.track = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/music_credits_medley.ogg");
        credits.rain = new RawImage[2];
        credits.rain[0] = Image(view, "OriginalRainBackground", new Rect(0, 0, 320, 180), Tex("sp_raingrad"));
        var image = Image(view, "OriginalEventlineBackground", new Rect(0, 0, 320, 180), Tex("bg_eventline"));
        image.color = new Color(1, 1, 1, 131f / 255);
        credits.rain[1] = Image(view, "OriginalRainForeground", new Rect(0, 0, 320, 180), Tex("sp_raingrad"));
        foreach (var rain in credits.rain)
            rain.uvRect = new Rect(0, 0, 320f / rain.texture.width, 180f / rain.texture.height);
        credits.texts = new OriginalCreditText[48];
        for (int i = 0; i < credits.texts.Length; i++)
        {
            var holder = Node(view, "OriginalCreditsText" + i.ToString("00"), new Rect(160, 999, 320, 20));
            credits.texts[i] = holder.gameObject.AddComponent<OriginalCreditText>();
            credits.texts[i].font = font; credits.texts[i].raycastTarget = false;
            holder.gameObject.SetActive(false);
        }
        credits.sprites = new OriginalCredits.SpriteSlot[10];
        for (int i = 0; i < credits.sprites.Length; i++)
        {
            var holder = Image(view, "OriginalCreditsSprite" + i.ToString("00"), new Rect(160, 999, 320, 180), null);
            credits.sprites[i] = new OriginalCredits.SpriteSlot { image = holder };
            holder.gameObject.SetActive(false);
        }
    }
    static OriginalRatingDisplay BuildRating(Transform parent)
    {
        var root = Node(parent, "OriginalRatingBox", new Rect(7, 7, 95, 19));
        Original(root, "sp_ratingBoxClasses", 0, 0);
        var display = root.gameObject.AddComponent<OriginalRatingDisplay>();
        display.art = art;
        display.classImage = Original(root, "sp_classes", 1, 1);
        display.ratingBacking = Image(root, "RatingBacking", new Rect(48, 2, 45, 15), Tex("sp_rate1225_star", 5));
        display.star = Original(root, "sp_rate1225_star", 50, 6);
        display.value = Text(root, "RatingValue", new Rect(50, 6, 43, 9), "0.000", Color.white, TextAnchor.UpperRight);
        display.fonts = Enumerable.Range(0, 13).Select(i => MakeSpriteFont("sp_rate1225_" + i)).ToArray();
        display.Refresh(0, 0);
        return display;
    }
    static void BuildMainMenu(RectTransform root)
    {
        var view = Panel(root, "OriginalMainMenu", new Rect(0, 0, 320, 180), Color.black);
        view.gameObject.AddComponent<RectMask2D>();
        ui.mainMenu = view.gameObject.AddComponent<OriginalMainMenu>();
        var menu = ui.mainMenu;
        menu.art = art;
        menu.music = Audio(view.gameObject, "OriginalMenuMusic");
        menu.effects = Audio(view.gameObject, "OriginalMenuSounds");
        menu.backgroundMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/_2024mainmenu.ogg");
        menu.cursorSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_cursor.ogg");
        menu.lockedSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/buzzer.ogg");
        var source = RenderCanvas("MainMenuBackground", 26, out var camera, out var texture);
        menu.background = view.gameObject.AddComponent<OriginalMenuBackground>();
        menu.background.sourceView = source.gameObject;
        menu.background.sourceCamera = camera; menu.background.source = texture;
        string outputPath = "Assets/Original/MainMenuBackgroundPost.renderTexture";
        var output = AssetDatabase.LoadAssetAtPath<RenderTexture>(outputPath);
        if (output == null)
        {
            output = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            AssetDatabase.CreateAsset(output, outputPath);
        }
        menu.background.output = output;
        menu.background.heatTemplate = art.Shader("_filter_heathaze_shader");
        menu.background.noise = Tex("_filter_heathaze_noise_sprite");
        foreach (string name in new[] { "sp_v3bg_mainmenu", "_filter_heathaze_noise_sprite" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Original/" + name + "_0.png");
            importer.wrapMode = TextureWrapMode.Repeat; importer.SaveAndReimport();
        }
        menu.background.gradients = new RawImage[2];
        for (int i = 0; i < 2; i++)
        {
            var gradient = Image(source, "OriginalGradient" + i, new Rect(0, 0, 320, 180), Tex("sp_v3bg_mainmenu"));
            gradient.color = new Color(1, 1, 1, i == 0 ? 1 : 131f / 255);
            gradient.uvRect = new Rect(0, 0, 1, 180f / gradient.texture.height);
            menu.background.gradients[i] = gradient;
        }
        Original(source, "sp_v4bg_pattern", 0, 0);
        SetLayer(source, 26);
        var display = Image(view, "OriginalFilteredBackground", new Rect(0, 0, 320, 180), null);
        display.texture = output;
        BuildBackgroundSquares(view);
        menu.diamonds = new RectTransform[3];
        for (int i = 0; i < 3; i++)
        {
            var diamond = Original(view, "sp_mainmenuCharacterDiamond", 290, 150);
            diamond.rectTransform.pivot = new Vector2(.5f, .5f);
            diamond.rectTransform.anchoredPosition = new Vector2(290, -150);
            diamond.color = new Color(1, 1, 1, i == 0 ? 1 : .5f);
            menu.diamonds[i] = diamond.rectTransform;
        }
        var banner1 = Original(view, "sp_newmainBanner", 0, 0);
        var banner2 = Original(view, "sp_newmainBanner", 0, 0);
        var banner3 = Original(view, "sp_invertBanner", 0, 136);
        var portrait = Tex("sp_cs_satfull");
        var portraitImporter = (TextureImporter)AssetImporter.GetAtPath("Assets/Original/sp_cs_satfull_0.png");
        portraitImporter.filterMode = FilterMode.Bilinear; portraitImporter.SaveAndReimport();
        menu.portrait = Image(view, "OriginalMenuPortrait", new Rect(0, 0, portrait.width * .166f, portrait.height * .166f), portrait);
        menu.portraitOpacity = menu.portrait.gameObject.AddComponent<CanvasGroup>();
        menu.buttons = new OriginalMenuButton[19];
        var monaco = MakeFont("fnt_monacovs");
        for (int i = 0; i < menu.buttons.Length; i++)
        {
            var holder = Node(view, "OriginalMenuButton" + i.ToString("00"), new Rect(18, 90 + i * 29, 150, 25));
            var row = holder.gameObject.AddComponent<OriginalMenuButton>();
            menu.buttons[i] = row;
            row.opacity = holder.gameObject.AddComponent<CanvasGroup>();
            row.background = Original(holder, "sp_43button_unsel", 0, 0);
            var hitArea = holder.gameObject.AddComponent<Image>(); hitArea.color = Color.clear;
            row.button = holder.gameObject.AddComponent<Button>(); row.button.targetGraphic = hitArea;
            row.button.transition = Selectable.Transition.None;
            row.button.navigation = new Navigation { mode = Navigation.Mode.None };
            row.leftIcon = Original(holder, "sp_icon_rhythm_play", 4, 3, 0);
            row.rightIcon = Original(holder, "sp_icon_rhythm_play", 128, 3, 1);
            row.title = Text(holder, "Title", new Rect(24, 8, 102, 15), "", Color.white, TextAnchor.UpperCenter);
            row.title.font = monaco; row.title.fit = false;
            row.disabledOverlay = Original(holder, "sp_43button_disable", 0, 0);
            row.disabledOverlay.color = new Color(1, 1, 1, .5f);
            row.unlockText = Text(holder, "UnlockCondition", new Rect(2, 8, 146, 15), "", Color.white, TextAnchor.UpperCenter);
            row.unlockText.font = monaco; row.unlockText.fit = false;
            row.unlockText.gameObject.AddComponent<OriginalTextOutline>();
        }
        banner1.transform.SetAsLastSibling(); banner2.transform.SetAsLastSibling(); banner3.transform.SetAsLastSibling();
        menu.portrait.transform.SetAsLastSibling();
        menu.ratingRoot = BuildRating(view).GetComponent<RectTransform>();
        menu.Configure(OriginalMenuProgress.Load());
        menu.Sample(2, 2);
    }
    static void BuildBackgroundSquares(RectTransform view)
    {
        var holder = Node(view, "OriginalBackgroundSquares", new Rect(0, 0, 320, 180));
        holder.gameObject.AddComponent<RectMask2D>();
        var animation = holder.gameObject.AddComponent<OriginalBackgroundSquares>();
        animation.squares = new RawImage[121];
        for (int i = 0; i < animation.squares.Length; i++)
        {
            var image = Image(holder, "BackgroundSquare" + i, new Rect(0, 0, 0, 0), Tex("sp_v4bg_rect"));
            image.rectTransform.pivot = new Vector2(.5f, .5f);
            image.color = Color.black;
            animation.squares[i] = image;
        }
    }
    static void BuildMenuTransition(RectTransform root)
    {
        var view = Panel(root, "OriginalMenuRoomTransition", new Rect(0, 0, 320, 180), Color.clear);
        view.gameObject.AddComponent<RectMask2D>();
        var transition = view.gameObject.AddComponent<OriginalMenuTransition>();
        ui.menuTransition = transition;
        transition.backgrounds = Enumerable.Range(0, 9).Select(i => Tex("sp_menutrans_bg", i)).ToArray();
        transition.icons = Enumerable.Range(0, 9).Select(i => Tex("sp_menutrans_diamonds", i)).ToArray();
        transition.background = Image(view, "OriginalTransitionBackground", new Rect(0, 0, 320, 180), transition.backgrounds[0]);
        transition.corners = new RectTransform[4];
        for (int i = 0; i < 4; i++)
            transition.corners[i] = Original(view, "sp_menutrans_corners", 0, 0, i).rectTransform;
        transition.diamond = Original(view, "sp_menutrans_diamonds", 160, 90);
        transition.diamond.rectTransform.pivot = new Vector2(.5f, .5f);
        transition.diamond.rectTransform.anchoredPosition = new Vector2(160, -90);
        transition.sound = Audio(view.gameObject, "OriginalMenuTransitionSound");
        transition.beginSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_beginsong.ogg");
        transition.leaveSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_keys.ogg");
    }
    static void BuildSongTransition(RectTransform root)
    {
        var view = Node(root, "OriginalSongTransition", new Rect(0, 0, 320, 180));
        view.gameObject.AddComponent<RectMask2D>();
        ui.songTransition = view.gameObject.AddComponent<OriginalSongTransition>();
        var transition = ui.songTransition;
        transition.sound = Audio(view.gameObject, "OriginalStartSound");
        transition.startSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_startsong_2024.ogg");
        transition.background = Original(view, "sp_transitionbg", 0, 0);
        transition.background.rectTransform.pivot = new Vector2(.5f, .5f);
        transition.background.rectTransform.anchoredPosition = new Vector2(160, -90);
        transition.drapes = new RectTransform[8];
        for (int i = 0; i < 8; i++)
        {
            var drape = Original(view, "sp_newtransitiondrapes", 0, 180, i);
            drape.rectTransform.pivot = new Vector2(0, 0);
            transition.drapes[i] = drape.rectTransform;
        }
        transition.letters = new OriginalTransitionText[8];
        Vector2[] positions = { new Vector2(39, 136), new Vector2(39, 152),
            new Vector2(151, 38), new Vector2(151, 72), new Vector2(281, 136),
            new Vector2(281, 151), new Vector2(151, 50), new Vector2(151, 85) };
        float[] delays = { 0, 0, 1.5f, 1.7f, .2f, .2f, 1.8f, 2 };
        var monaco = MakeFont("fnt_monacovs");
        for (int i = 0; i < 8; i++)
        {
            var rt = Node(view, "OriginalLetterLine" + i, new Rect(positions[i], new Vector2(320, 20)));
            var line = rt.gameObject.AddComponent<OriginalTransitionText>();
            line.font = i < 6 ? monaco : font;
            line.compactFont = font; line.compactWhenWide = i == 0 || i == 1 || i == 4;
            line.rightAligned = i == 4 || i == 5;
            line.delay = delays[i]; line.raycastTarget = false;
            transition.letters[i] = line;
        }
        transition.jacketRoot = Node(view, "OriginalTransitionJacket", new Rect(108, 0, 104, 104));
        transition.jacketOpacity = transition.jacketRoot.gameObject.AddComponent<CanvasGroup>();
        Original(transition.jacketRoot, "sp_transitionjacket", 0, 0);
        transition.jacket = Image(transition.jacketRoot, "SelectedJacket", new Rect(2, 2, 100, 100), null);
        transition.flash = Panel(view, "OriginalStartFlash", new Rect(0, 0, 320, 180), Color.clear).GetComponent<Image>();
        // A serialized input shield covers the room during preparation and reveal.
        transition.flash.raycastTarget = true;
    }
    static void BuildDiamondTransition(RectTransform root)
    {
        var view = Node(root, "OriginalDiamondRoomTransition", new Rect(0, 0, 320, 180));
        view.gameObject.AddComponent<RectMask2D>();
        var shield = view.gameObject.AddComponent<Image>();
        shield.color = Color.clear;
        ui.roomTransition = view.gameObject.AddComponent<OriginalDiamondTransition>();
        ui.roomTransition.sound = Audio(view.gameObject, "OriginalRoomTransitionSound");
        ui.roomTransition.cue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_beginsong.ogg");
        ui.roomTransition.diamond = Original(view, "sp_transition_diamond", 160, 90);
        ui.roomTransition.diamond.rectTransform.pivot = new Vector2(.5f, .5f);
        ui.roomTransition.diamond.rectTransform.anchoredPosition = new Vector2(160, -90);
    }
    static RectTransform RenderCanvas(string name, int layer, out Camera camera, out RenderTexture texture)
    {
        string path = "Assets/Original/" + name + ".renderTexture";
        texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (texture == null)
        {
            texture = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32) {
                filterMode = FilterMode.Point, antiAliasing = 1 };
            AssetDatabase.CreateAsset(texture, path);
        }
        camera = new GameObject(name + "Camera", typeof(Camera)).GetComponent<Camera>();
        camera.orthographic = true; camera.orthographicSize = 90;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << layer; camera.targetTexture = texture; camera.enabled = false;
        var canvas = new GameObject(name + "Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvas.layer = layer;
        var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera;
        c.worldCamera = camera; c.planeDistance = 1; c.pixelPerfect = true;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        var root = Node(canvas.transform, name + "320x180", new Rect(0, 0, 320, 180));
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = Vector2.zero;
        return root;
    }
    static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root) SetLayer(child, layer);
    }
    static EffectSlot[] EffectPool(Transform parent, string name, int count)
    {
        var holder = Node(parent, name, new Rect(0, 0, 320, 180));
        var slots = new EffectSlot[count];
        for (int i = 0; i < count; i++)
        {
            var rt = Node(holder, name + i.ToString("0000"), new Rect(0, 0, 320, 180));
            var graphic = rt.gameObject.AddComponent<EffectGraphic>();
            graphic.raycastTarget = false; graphic.gameObject.SetActive(false);
            var text = Text(holder, name + "Text" + i.ToString("0000"), new Rect(0, 0, 320, 18), "", Color.white);
            text.fit = false; text.gameObject.SetActive(false);
            slots[i] = new EffectSlot { graphic = graphic, text = text };
        }
        return slots;
    }

    static BitmapFont MakeFont(string name)
    {
        string path = "Assets/Original/" + name + ".asset";
        var result = AssetDatabase.LoadAssetAtPath<BitmapFont>(path);
        if (result == null) { result = ScriptableObject.CreateInstance<BitmapFont>(); AssetDatabase.CreateAsset(result, path); }
        result.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/" + name + ".png");
        var lines = File.ReadAllLines("Assets/Original/" + name + ".csv").Skip(1);
        result.glyphs = lines.Select(line =>
        {
            var parts = line.Split(';').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            return new BitmapGlyph { character = parts[0], x = parts[1], y = parts[2], width = parts[3],
                height = parts[4], advance = parts[5], offset = parts[6] };
        }).ToArray();
        result.lineHeight = 10;
        result.verticalOffset = name == "fnt_phosphor" ? 7 : 0;
        EditorUtility.SetDirty(result);
        return result;
    }
    static AudioSource Audio(GameObject parent, string name)
    {
        var child = new GameObject(name, typeof(AudioSource)); child.transform.SetParent(parent.transform);
        var source = child.GetComponent<AudioSource>();
        source.playOnAwake = false; source.spatialBlend = 0;
        return source;
    }
    static RectTransform Node(Transform parent, string name, Rect rect)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(rect.x, -rect.y); rt.sizeDelta = rect.size;
        return rt;
    }
    static RectTransform Panel(Transform parent, string name, Rect rect, Color color)
    {
        var rt = Node(parent, name, rect); rt.gameObject.AddComponent<Image>().color = color; return rt;
    }
    static RawImage Image(Transform parent, string name, Rect rect, Texture2D texture)
    {
        var rt = Node(parent, name, rect);
        var image = rt.gameObject.AddComponent<RawImage>(); image.texture = texture; image.raycastTarget = false; return image;
    }
    static RawImage Original(Transform parent, string name, float x, float y, int frame = 0)
    {
        var texture = Tex(name, frame);
        if (texture == null) throw new Exception("Missing original sprite " + name + "_" + frame);
        return Image(parent, name, new Rect(x, y, texture.width, texture.height), texture);
    }
    static BitmapText Text(Transform parent, string name, Rect rect, string value, Color color,
        TextAnchor alignment = TextAnchor.UpperLeft)
    {
        var rt = Node(parent, name, rect); var t = rt.gameObject.AddComponent<BitmapText>();
        t.font = font; t.text = value; t.color = color; t.alignment = alignment; t.raycastTarget = false; return t;
    }
    static Button Button(Transform parent, string name, Rect rect, string value, Color? color = null)
    {
        var rt = Panel(parent, name, rect, color ?? new Color(.16f, .18f, .2f));
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = rt.GetComponent<Image>();
        if (button.targetGraphic.color.a == 0)
            button.targetGraphic.canvasRenderer.cullTransparentMesh = false;
        var colors = button.colors; colors.selectedColor = Color.white; button.colors = colors;
        Text(rt, "Label", new Rect(2, 1, rect.width - 4, rect.height - 2), value, Color.white, TextAnchor.MiddleCenter);
        var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
        return button;
    }
    static Slider Slider(Transform parent, string name, Rect rect, float min, float max, float value)
    {
        var rt = Node(parent, name, rect); var slider = rt.gameObject.AddComponent<Slider>();
        Panel(rt, "Track", new Rect(0, 4, rect.width, 1), new Color(.4f, .4f, .4f));
        var fillArea = Node(rt, "FillArea", new Rect(0, 4, rect.width, 1));
        var fill = Panel(fillArea, "Fill", new Rect(0, 0, rect.width, 1), Color.cyan);
        fill.sizeDelta = Vector2.zero;
        fill.anchoredPosition = Vector2.zero;
        var handleArea = Node(rt, "HandleArea", new Rect(3, 0, rect.width - 6, 9));
        var handle = Panel(handleArea, "Handle", new Rect(0, 0, 3, 9), Color.white);
        handle.sizeDelta = new Vector2(3, 0);
        handle.anchoredPosition = Vector2.zero;
        slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = min; slider.maxValue = max; slider.value = value;
        return slider;
    }
    static Toggle Toggle(Transform parent, string name, float x, float y, string text)
    {
        var rt = Node(parent, name, new Rect(x, y, 80, 12)); var toggle = rt.gameObject.AddComponent<Toggle>();
        var box = Panel(rt, "Box", new Rect(0, 1, 8, 8), new Color(.25f, .25f, .25f));
        var check = Panel(box, "Check", new Rect(2, 2, 4, 4), Color.cyan);
        toggle.targetGraphic = box.GetComponent<Image>(); toggle.graphic = check.GetComponent<Image>();
        toggle.isOn = false; Text(rt, "Label", new Rect(12, 0, 66, 12), text, Color.white);
        return toggle;
    }
    static void BuildSelect(RectTransform root)
    {
        var view = Panel(root, "SongSelect", new Rect(0, 0, 320, 180), Color.black);
        ui.songSelect = view.gameObject;
        var source = RenderCanvas("SongSelectBackground", 25, out var bgCamera, out var bgTexture);
        var bg = view.gameObject.AddComponent<OriginalMenuBackground>();
        bg.sourceView = source.gameObject; bg.sourceCamera = bgCamera; bg.source = bgTexture;
        const string bgPath = "Assets/Original/SongSelectBackgroundPost.renderTexture";
        bg.output = AssetDatabase.LoadAssetAtPath<RenderTexture>(bgPath);
        if (bg.output == null) {
            bg.output = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            AssetDatabase.CreateAsset(bg.output, bgPath);
        }
        bg.heatTemplate = art.Shader("_filter_heathaze_shader"); bg.noise = Tex("_filter_heathaze_noise_sprite");
        bg.speed1 = bg.speed2 = .026f; bg.amount1 = bg.amount2 = 49;
        bg.gradients = new RawImage[2];
        for (int i = 0; i < 2; i++)
            bg.gradients[i] = Image(source, "OriginalGradient" + i, new Rect(0, 0, 320, 180), Tex("sp_v3bg_mainmenu"));
        Original(source, "sp_v4bg_pattern", 0, 0);
        SetLayer(source, 25);
        Image(view, "OriginalFilteredBackground", new Rect(0, 0, 320, 180), null).texture = bg.output;
        BuildBackgroundSquares(view);
        Panel(view, "TopShade", new Rect(0, 0, 320, 13), new Color(0, 0, 0, .8f));
        Panel(view, "BottomShade", new Rect(0, 167, 320, 13), new Color(0, 0, 0, .8f));
        Panel(view, "RightShade", new Rect(209, 14, 111, 152), new Color(0, 0, 0, .8f));
        ui.selectedTitle = Text(view, "SongTitle", new Rect(2, 2, 278, 10), "Acolyte", Color.white, TextAnchor.UpperRight);
        ui.selectedArtist = Text(view, "Artist", new Rect(282, 2, 36, 10), "Stelli", GmlRuntime.PackedColor(8289918), TextAnchor.UpperRight);
        ui.originalBadge = Original(view, "sp_originalgimmick", 2, 2);
        Panel(view, "TopDivider", new Rect(0, 13, 320, 1), Color.white);
        Panel(view, "BottomDivider", new Rect(0, 166, 320, 1), Color.white);
        Panel(view, "RightDivider", new Rect(208, 13, 1, 153), Color.white);
        Panel(view, "HeaderDivider", new Rect(0, 33, 208, 1), Color.white);
        Panel(view, "SortDivider", new Rect(96, 14, 1, 19), Color.white);
        Panel(view, "DifficultyDivider", new Rect(146, 14, 1, 19), Color.white);
        ui.difficultyButtons = new Button[4]; ui.difficultyTexts = new BitmapText[4];
        for (int i = 0; i < 4; i++)
        {
            ui.difficultyButtons[i] = Button(view, "Difficulty" + i, new Rect(150 + i * 14, 17, 12, 12),
                "?", Color.clear);
            ui.difficultyTexts[i] = ui.difficultyButtons[i].GetComponentInChildren<BitmapText>();
        }
        var rating = BuildRating(view);
        rating.GetComponent<RectTransform>().anchoredPosition = new Vector2(1, -14);
        ui.openSettings = Button(view, "Settings", new Rect(1, 14, 94, 18), "", Color.clear);
        var searchNode = Panel(view, "Search", new Rect(4, 152, 198, 12), new Color(.06f, .06f, .06f));
        ui.search = searchNode.gameObject.AddComponent<InputField>();
        var searchTextNode = Node(searchNode, "Text", new Rect(3, 1, 192, 10));
        var searchText = searchTextNode.gameObject.AddComponent<UnityEngine.UI.Text>();
        searchText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        searchText.fontSize = 8; searchText.color = Color.white; searchText.supportRichText = false;
        ui.search.textComponent = searchText;
        var placeholderNode = Node(searchNode, "Placeholder", new Rect(3, 1, 192, 10));
        var placeholder = placeholderNode.gameObject.AddComponent<UnityEngine.UI.Text>();
        placeholder.font = searchText.font; placeholder.fontSize = 8; placeholder.text = "Search"; placeholder.color = Color.gray;
        ui.search.placeholder = placeholder;
        searchNode.gameObject.SetActive(false);
        var viewport = Node(view, "SongViewport", new Rect(0, 35, 207, 131));
        viewport.gameObject.AddComponent<RectMask2D>();
        ui.scroll = viewport.gameObject.AddComponent<ScrollRect>();
        ui.content = Node(viewport, "SongRows", new Rect(0, 0, 207, 6000));
        ui.scroll.viewport = viewport; ui.scroll.content = ui.content;
        ui.scroll.horizontal = false; ui.scroll.scrollSensitivity = 13;
        ui.scroll.movementType = ScrollRect.MovementType.Unrestricted;
        ui.scroll.enabled = false;
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText("Assets/StreamingAssets/Library/catalog.json"));
        var rows = new List<SongRow>();
        for (int i = 0; i < catalog.songs.Length; i++)
        {
            var song = catalog.songs[i];
            var rowRt = Node(ui.content, song.id, new Rect(4, i * 26, 199, 23));
            var row = rowRt.gameObject.AddComponent<SongRow>(); row.songId = song.id;
            rowRt.gameObject.AddComponent<CanvasGroup>();
            row.normal = Tex("sp_songselect_track", 0); row.selected = Tex("sp_songselect_track", 1);
            row.background = Image(rowRt, "Track", new Rect(0, 0, 199, 23), row.normal);
            row.background.raycastTarget = true;
            row.button = rowRt.gameObject.AddComponent<Button>(); row.button.targetGraphic = row.background;
            var nav = row.button.navigation; nav.mode = Navigation.Mode.None; row.button.navigation = nav;
            var jacket = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/StreamingAssets/Library/" + song.art);
            row.crop = Image(rowRt, "JacketStrip", new Rect(22, 2, 155, 19), jacket);
            row.crop.uvRect = new Rect(0, .44f, 1, .12f); row.crop.color = new Color(1, 1, 1, .3f);
            row.title = Text(rowRt, "Title", new Rect(22, 7, 154, 10), song.title, Color.white, TextAnchor.UpperCenter);
            row.grade = Text(rowRt, "Grade", new Rect(178, 2, 20, 10), "", Color.white, TextAnchor.UpperCenter);
            row.difficultyIcon = Image(rowRt, "Difficulty", new Rect(2, 2, 18, 19), Tex("sp_sqdiffs2_opn", 1));
            row.lampFrames = Enumerable.Range(0, 3).Select(frame => Tex("sp_songobject_lamp", frame)).ToArray();
            row.lamp = Original(rowRt, "sp_songobject_lamp", 178, 12);
            row.favourite = Original(rowRt, "sp_favourite", 194, -3);
            row.favouriteButton = Button(rowRt, "FavouriteHitArea", new Rect(190, -3, 13, 13), "", Color.clear);
            rows.Add(row);
        }
        ui.rows = rows.ToArray();
        ui.difficultySprites = new Texture2D[140];
        string[] diffNames = { "sp_sqdiffs2_opn", "sp_sqdiffs2_mid", "sp_sqdiffs2_fin", "sp_sqdiffs2_enc" };
        for (int d = 0; d < 4; d++) for (int n = 0; n < 28; n++) ui.difficultySprites[d * 28 + n] = Tex(diffNames[d], n);
        for (int n = 0; n < 28; n++) ui.difficultySprites[112 + n] = Tex("sp_newdifficultynumbers", n);
        ui.levelSprites = Enumerable.Range(0, 4).Select(i => Tex("sp_newdifficultyindicator", i)).ToArray();
        Panel(view, "JacketFrame", new Rect(214, 19, 100, 100), Color.white);
        ui.jacket = Image(view, "Jacket", new Rect(214, 19, 100, 100),
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/StreamingAssets/Library/Art/acolyte.png"));
        string[] labels = { "RECORD", "BPM", "LENGTH", "NOTES" };
        var values = new BitmapText[4];
        Color[] colors = new double[] { 4500479, 16757828, 4521945, 13059327 }.Select(GmlRuntime.PackedColor).ToArray();
        for (int i = 0; i < 4; i++)
        {
            Text(view, labels[i], new Rect(213, 123 + i * 10, 53, 17), labels[i], colors[i]);
            values[i] = Text(view, labels[i] + "Value", new Rect(264, 123 + i * 10, 52, 17), "0", Color.white, TextAnchor.UpperRight);
        }
        ui.record = values[0]; ui.bpm = values[1]; ui.length = values[2]; ui.notes = values[3];
        ui.collectionLabel = Text(view, "Collection", new Rect(11, 169, 160, 17), "Main Story", Color.white);
        var chapterKey = Panel(view, "ChapterShortcut", new Rect(0, 168, 9, 11), Color.white);
        Text(chapterKey, "Key", new Rect(2, 1, 7, 10), "W", Color.black);
        ui.chapterShortcut = chapterKey.gameObject;
        ui.collectionButton = Button(view, "CollectionButton", new Rect(2, 167, 176, 13), "", Color.clear);
        ui.collectionButton.transform.SetAsLastSibling();
        ui.selectionSettings = Button(view, "SelectionSettings", new Rect(223, 167, 94, 13), "", Color.clear);
        ui.selectionSettingsLabel = Text((RectTransform)ui.selectionSettings.transform, "SelectionSettingsLabel",
            new Rect(0, 1, 94, 11), "P  System Options", Color.white, TextAnchor.UpperRight);
        ui.designer = Text(view, "Designer", new Rect(214, 169, 100, 17), "", Color.gray, TextAnchor.UpperRight);
        ui.designer.gameObject.SetActive(false);
        ui.play = Button(view, "ConfirmSong", new Rect(214, 19, 100, 100), "", new Color(1, 1, 1, 0));
        BuildSongSearch(view);
    }
    static void BuildSongSearch(RectTransform view)
    {
        var search = ui.gameObject.AddComponent<OriginalSongSearch>();
        ui.songSearch = search;
        search.input = ui.search;
        search.viewport = ui.scroll.viewport;
        search.open = Button(view, "SongSearchOpen", new Rect(180, 167, 27, 13), "", Color.clear);
        Image(search.open.transform, "SongSearchIcon", new Rect(9, 2, 9, 9),
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Original/SongSearch/SongSearchIcon_0.png"));
        var panel = Panel(view, "SongSearchPanel", new Rect(2, 148, 204, 18), new Color(.025f, .025f, .025f));
        search.panel = panel.gameObject;
        ui.search.transform.SetParent(panel, false);
        var field = (RectTransform)ui.search.transform;
        field.anchoredPosition = new Vector2(5, -3);
        field.sizeDelta = new Vector2(160, 11);
        ui.search.GetComponent<Image>().color = Color.clear;
        ui.search.textComponent.color = Color.clear;
        ui.search.textComponent.rectTransform.anchoredPosition = Vector2.zero;
        ui.search.textComponent.rectTransform.sizeDelta = new Vector2(160, 11);
        ui.search.placeholder.gameObject.SetActive(false);
        ui.search.placeholder = null;
        ui.search.customCaretColor = true;
        ui.search.caretColor = Color.white;
        ui.search.characterLimit = 120;
        search.query = Text(panel, "SongSearchQuery", new Rect(5, 3, 160, 11), "", Color.white);
        search.placeholder = Text(panel, "SongSearchPlaceholder", new Rect(5, 3, 160, 11),
            "Search all songs", Color.gray);
        search.clear = Button(panel, "SongSearchClear", new Rect(169, 2, 14, 14), "x", Color.clear);
        search.close = Button(panel, "SongSearchClose", new Rect(186, 2, 14, 14), "<", Color.clear);
        search.empty = Text(view, "SongSearchEmpty", new Rect(12, 85, 184, 22),
            "No matching songs", Color.white, TextAnchor.MiddleCenter);
        search.tooltip = Text(view, "SongSearchTooltip", new Rect(97, 153, 109, 12),
            "Search all songs", Color.white, TextAnchor.UpperRight);
        search.empty.gameObject.SetActive(false);
        search.tooltip.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
    }
    static void BuildPacks(RectTransform root)
    {
        var view = Panel(root, "ChapterSelect", new Rect(0, 0, 320, 180), Color.clear);
        ui.packSelect = view.gameObject;
        ui.packAnimation = view.gameObject.AddComponent<OriginalPackSelectionAnimator>();
        ui.packAnimation.opacity = view.gameObject.AddComponent<CanvasGroup>();
        ui.packAnimation.background = ui.songSelect.GetComponent<OriginalMenuBackground>();
        ui.packAnimation.cards = new RectTransform[14];
        Image(view, "OriginalFilteredBackground", new Rect(0, 0, 320, 180), null).texture =
            ui.songSelect.GetComponent<OriginalMenuBackground>().output;
        BuildBackgroundSquares(view);
        ui.packButtons = new Button[14];
        ui.packLabels = new BitmapText[14];
        ui.packDescriptions = new BitmapText[14];
        ui.packGradients = new RawImage[14];
        ui.packStatistics = new BitmapText[42];
        for (int i = 0; i < 14; i++)
        {
            var row = Panel(view, "Pack" + i, new Rect(30, 60 + i * 70, 260, 60), Color.black);
            ui.packAnimation.cards[i] = row;
            var button = row.gameObject.AddComponent<Button>();
            row.gameObject.AddComponent<CanvasGroup>();
            button.targetGraphic = row.GetComponent<Image>();
            ui.packButtons[i] = button;
            Original(row, "sp_pack_object", 0, 0);
            ui.packGradients[i] = Image(row, "OriginalPackColors", new Rect(3, 3, 253, 53), null);
            Original(row, "sp_pack_gradient", 3, 3);
            ui.packLabels[i] = Text(row, "Name", new Rect(8, 4, 244, 16), "Main Story", Color.white, TextAnchor.UpperCenter);
            ui.packLabels[i].font = scoreFont;
            ui.packDescriptions[i] = Text(row, "Description", new Rect(8, 21, 244, 12), "", Color.white, TextAnchor.UpperCenter);
            for (int n = 0; n < 3; n++) {
                Text(row, "StatisticLabel" + n, new Rect(25 + n * 70, 35, 70, 10),
                    new[] { "FC", "AC", "Total Score" }[n], Color.white, TextAnchor.UpperCenter);
                ui.packStatistics[i * 3 + n] = Text(row, "Statistic" + n,
                    new Rect(25 + n * 70, 45, 70, 10), "0", Color.white, TextAnchor.UpperCenter);
            }
            ui.packDescriptions[i].fit = true;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
        }
    }
    static void BuildPlay(RectTransform root)
    {
        var display = Node(root, "Gameplay", new Rect(0, 0, 320, 180)); ui.gameplay = display.gameObject;
        ui.director = display.gameObject.AddComponent<EffectDirector>();
        ui.director.tiltedShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/TiltedGameplay.shader");
        ui.director.art = art;
        var source = RenderCanvas("GameplaySource", 30, out ui.director.sourceCamera, out ui.director.sourceTexture);
        ui.director.tiltedCamera = new GameObject("TiltedGameplayPerspectiveCamera", typeof(Camera)).GetComponent<Camera>();
        ui.director.tiltedCamera.enabled = false;
        ui.director.tiltedCamera.orthographic = false;
        ui.director.tiltedCamera.fieldOfView = 50;
        ui.director.tiltedCamera.cullingMask = ui.director.sourceCamera.cullingMask;
        ui.director.tiltedCamera.targetTexture = ui.director.sourceTexture;
        ui.director.tiltedCamera.clearFlags = CameraClearFlags.Nothing;
        var composition = RenderCanvas("GameplayProxies", 29, out ui.director.compositionCamera, out ui.director.compositionTexture);
        var post = RenderCanvas("GameplayPost", 28, out ui.director.postCamera, out ui.director.postTexture);
        var surfaces = RenderCanvas("GameplaySurfaces", 27, out ui.director.surfaceCamera, out var surfaceTexture);
        ui.director.surfaceRoot = surfaces;
        ui.director.surfaceSlots = EffectPool(surfaces, "OriginalSurfaces", 1024);
        var view = Panel(source, "EditableGameplay", new Rect(0, 0, 320, 180), Color.black);
        ui.gameplaySource = view.gameObject;
        ui.director.background = EffectPool(view, "BackgroundEffects", 1024);
        var clipped = Node(view, "NotesViewport", new Rect(0, 0, 320, 166)); clipped.gameObject.AddComponent<RectMask2D>();
        ui.field = clipped.gameObject.AddComponent<Playfield>();
        ui.field.chips = Enumerable.Range(0, 2).Select(i => Tex("sp_note_chip_normal", i)).ToArray();
        ui.field.holds = Enumerable.Range(0, 2).Select(i => Tex("sp_note_hold_normal", i)).ToArray();
        ui.field.mines = Enumerable.Range(0, 2).Select(i => Tex("sp_note_chip_mine_normal", i)).ToArray();
        ui.field.bumpers = Enumerable.Range(0, 3).Select(i => Tex("sp_note_bumper_normal", i)).ToArray();
        ui.field.timedBumpers = Enumerable.Range(0, 3).Select(i => Tex("sp_note_bumper_timing_normal", i)).ToArray();
        ui.field.bumperMines = Enumerable.Range(0, 3).Select(i => Tex("sp_note_bumper_mine_normal", i)).ToArray();
        ui.field.keyGlows = new RawImage[4];
        for (int i = 0; i < 4; i++)
        {
            var glow = Image(view, "KeyGlow" + i, new Rect(115 + i * 23, 143, 22, 18), null);
            glow.color = i < 2 ? new Color(0, .65f, 1, 0) : new Color(1, 0, .45f, 0);
            ui.field.keyGlows[i] = glow;
        }
        ui.field.pool = new NoteVisual[256];
        for (int i = 0; i < ui.field.pool.Length; i++)
        {
            var rt = Node(clipped, "Note" + i.ToString("000"), new Rect(0, 0, 320, 166));
            var body = Image(rt, "HoldBody", new Rect(), Tex("sp_note_hold_normal"));
            var tail = Image(rt, "HoldTail", new Rect(), Tex("sp_note_chip_normal"));
            var head = Image(rt, "Head", new Rect(), Tex("sp_note_chip_normal"));
            ui.field.pool[i] = new NoteVisual { root = rt, body = body, tail = tail, head = head };
            rt.gameObject.SetActive(false);
        }
        ui.director.foreground = EffectPool(view, "HitAndSongEffects", 1024);
        var hud = Node(view, "ControllerHud", new Rect(0, 0, 320, 180));
        ui.director.controllerHud = hud.gameObject.AddComponent<CanvasGroup>();
        view = hud;
        Original(view, "sp_gameplayoverlay2024", 0, 0);
        Original(view, "sp_2024cc_score", 259, 2);
        Original(view, "sp_2024cc_score", 259, 18, 2);
        ui.score = Text(view, "Score", new Rect(258, 1, 64, 17), "0", Color.white, TextAnchor.UpperCenter);
        ui.score.font = scoreFont;
        ui.score.fit = false;
        ui.score.pixelSnap = true;
        ui.exScore = Text(view, "EXScore", new Rect(263, 19, 64, 17), "0", Color.white, TextAnchor.UpperCenter);
        ui.exScore.fit = false;
        ui.exScore.pixelSnap = true;
        ui.combo = Text(view, "Combo", new Rect(134, 12, 74, 32), "0", Color.white, TextAnchor.UpperCenter);
        ui.combo.font = comboFont;
        ui.judgement = Text(view, "Judgement", new Rect(114, 150, 93, 18), "", Color.yellow, TextAnchor.UpperCenter);
        ui.director.combo = ui.combo;
        ui.director.textJudge = ui.judgement;
        ui.director.earlyLate = Text(view, "EarlyLate", new Rect(114, 156, 93, 18), "", Color.white, TextAnchor.UpperCenter);
        ui.director.judgeSprite = Image(view, "OriginalJudgement", new Rect(130, 24, 60, 8), Tex("sp_judgements"));
        ui.director.judgeFrames = Enumerable.Range(0, 6).Select(i => Tex("sp_judgements", i)).ToArray();
        ui.songLabel = Text(view, "SongLabel", new Rect(3, 168, 150, 17), "Acolyte", Color.white);
        ui.songLabel.gradient = true; ui.songLabel.gradientTop = GmlRuntime.PackedColor(7209215);
        ui.songLabel.gradientBottom = GmlRuntime.PackedColor(16711896);
        ui.songArtistLabel = Text(view, "SongArtistLabel", new Rect(62, 168, 140, 17), "Stelli",
            Color.white);
        ui.songArtistLabel.gradient = true; ui.songArtistLabel.gradientTop = GmlRuntime.PackedColor(16711858);
        ui.songArtistLabel.gradientBottom = GmlRuntime.PackedColor(16719647);
        ui.songSlashLabel = Text(view, "SongSlashLabel", new Rect(55, 168, 8, 17), "/", Color.white);
        foreach (var label in new[] {ui.songLabel, ui.songArtistLabel, ui.songSlashLabel})
            label.pixelSnap = true;
        ui.gameDifficulty = Original(view, "sp_newdifficultyindicator", 274, 167);
        Original(view, "sp_newdifficultylevel", 277, 170);
        ui.difficultyLabel = Text(view, "DifficultyLabel", new Rect(277, 168, 22, 9), "", Color.white);
        ui.difficultyLabel.gameObject.SetActive(false);
        ui.gameLevel = Original(view, "sp_newdifficultynumbers", 300, 169, 1);
        ui.time = Text(view, "Time", new Rect(2, 20, 100, 17), "0:00", Color.gray);
        ui.autoplayProgress = Slider(view, "AutoplayProgress", new Rect(2, 36, 100, 3), 0, 1, 0);
        ui.autoplayProgress.gameObject.SetActive(false);
        ui.autoplayProgress.interactable = true;
        ui.autoplayProgress.GetComponent<RectTransform>().pivot = new Vector2(0, .5f);
        ui.counters = new BitmapText[5]; ui.counterRows = new GameObject[5];
        string[] names = { "A-CRIT", "CRIT", "GREAT", "GOOD", "FAILED" };
        Color[] cols = { new Color(1, .6f, 0), Color.yellow, Color.green, Color.cyan, Color.red };
        for (int i = 0; i < 5; i++)
        {
            var counterRow = Node(view, names[i] + "Row", new Rect(0, 0, 100, 9));
            counterRow.gameObject.SetActive(false); ui.counterRows[i] = counterRow.gameObject;
            Text(counterRow, names[i], new Rect(5, 0, 63, 17), names[i], cols[i]);
            ui.counters[i] = Text(counterRow, names[i] + "Count", new Rect(76, 0, 22, 17), "0", Color.white, TextAnchor.UpperCenter);
            counterRow.anchoredPosition = new Vector2(0, -(119 + i * 9));
        }
        ui.pauseButton = Button(display, "PauseHitArea", new Rect(0, 1, 55, 12), "", new Color(1, 1, 1, 0));
        ui.retry = Button(display, "RetryHitArea", new Rect(259, 44, 59, 12), "", new Color(1, 1, 1, 0));
        ui.retry.gameObject.SetActive(false);
        ui.director.composition = EffectPool(composition, "ProxySurfaces", 256);
        ui.director.post = EffectPool(post, "PostSurfaces", 256);
        ui.director.display = Image(display, "RenderedGameplay", new Rect(0, 0, 320, 180), null);
        ui.director.display.texture = ui.director.postTexture;
        ui.director.display.transform.SetAsFirstSibling();
        SetLayer(source, 30); SetLayer(composition, 29); SetLayer(post, 28); SetLayer(surfaces, 27);
        ui.director.ConfigureGameplayLayers();
    }
    static void BuildResults(RectTransform root)
    {
        ResultsAuthoring.Build(ui, root);
    }
    static void BuildConfirmation(RectTransform root)
    {
        var view = Node(root, "SongConfirmation", new Rect(0, 0, 320, 180));
        ui.confirmation = view.gameObject;
        ui.confirmTitle = Text(view, "HiddenSongBinding", new Rect(), "", Color.clear);
        ui.confirmArtist = Text(view, "HiddenArtistBinding", new Rect(), "", Color.clear);
        ui.confirmChapter = Text(view, "HiddenPackBinding", new Rect(), "", Color.clear);
        ui.confirmDesigner = Text(view, "ChartDesigner", new Rect(1, 22, 144, 10), "", Color.white);
        var animator = view.gameObject.AddComponent<OriginalSelectionConfirmation>();
        ui.selectionConfirmation = animator;
        var top = Node(ui.songSelect.transform, "SelectionControls", new Rect(0, 0, 320, 180));
        animator.topControls = top.gameObject.AddComponent<CanvasGroup>();
        foreach (string name in new[] { "Settings", "OriginalRatingBox", "HeaderDivider", "SortDivider" })
            ui.songSelect.transform.Find(name).SetParent(top, false);
        var options = Panel(view, "Options", new Rect(4, 60, 108, 104), Color.black);
        Panel(options, "Border", new Rect(1, 1, 106, 103), Color.white);
        var clip = Node(options, "OptionsViewport", new Rect(1, 1, 106, 102));
        clip.gameObject.AddComponent<RectMask2D>();
        var content = Panel(clip, "OptionRows", new Rect(0, 0, 106, 167), Color.white);
        animator.optionsPanel = options; animator.content = content;
        string[] names = { "Difficulty", "Note Sounds", "Top Display", "Scroll Speed", "Mirror Mode", "Boost Type", "Gauge Type" };
        animator.values = new BitmapText[7]; animator.labels = new BitmapText[7]; animator.optionButtons = new Button[7];
        animator.decreaseButtons = new Button[7]; animator.increaseButtons = new Button[7];
        for (int i = 0; i < names.Length; i++) {
            animator.labels[i] = Text(content, "Label" + i, new Rect(1, i * 22, 104, 11), names[i], Color.black, TextAnchor.UpperCenter);
            Panel(content, "ValueStripe" + i, new Rect(1, 11 + i * 22, 104, 11), Color.black);
            animator.values[i] = Text(content, "Value" + i, new Rect(12, 12 + i * 22, 82, 10), "", Color.white, TextAnchor.UpperCenter);
            animator.optionButtons[i] = Button(content, "Option" + i, new Rect(12, 11 + i * 22, 82, 11), "", Color.clear);
            animator.decreaseButtons[i] = Button(content, "Decrease" + i, new Rect(1, 11 + i * 22, 11, 11), "", Color.clear);
            animator.increaseButtons[i] = Button(content, "Increase" + i, new Rect(94, 11 + i * 22, 11, 11), "", Color.clear);
        }
        ui.confirmDifficulty = animator.values[0]; ui.confirmNoteSounds = animator.values[1];
        ui.confirmTopDisplay = animator.values[2]; ui.confirmSpeed = animator.values[3]; ui.confirmDecrypt = animator.values[6];
        ui.confirmPlay = Button(content, "BeginSong", new Rect(1, 155, 104, 11), "BEGIN SONG", Color.white);
        ui.confirmPlay.GetComponentInChildren<BitmapText>().color = Color.black;
        animator.beginLabel = ui.confirmPlay.GetComponentInChildren<BitmapText>();
        animator.cursorArrows = Original(content, "sp_songconfirm_arrows", 2, 12);
        ui.confirmBack = Button(view, "BackHitArea", new Rect(0, 0, 0, 0), "", Color.clear);
    }
    static void BuildPause(RectTransform root)
    {
        var view = Panel(root, "Pause", new Rect(0, 0, 320, 180), Color.clear); ui.pause = view.gameObject;
        var animator = view.gameObject.AddComponent<OriginalPauseAnimator>(); ui.pauseAnimator = animator;
        animator.bar = Image(view, "PauseBar", new Rect(0, 86, 320, 7), Tex("sp_2024pause_bar"));
        animator.menu = Image(view, "PauseMenu", new Rect(74, 77, 173, 25), Tex("sp_2024pause_menu"));
        animator.cursor = Image(view, "PauseCursor", new Rect(88, 83, 47, 13), Tex("sp_2024pause_cursor"));
        animator.menuFrames = Enumerable.Range(0, 3).Select(i => Tex("sp_2024pause_menu", i)).ToArray();
        ui.resume = Button(view, "Resume", new Rect(88, 83, 47, 13), "", new Color(1, 1, 1, 0));
        ui.pauseRetry = Button(view, "Retry", new Rect(136, 83, 47, 13), "", new Color(1, 1, 1, 0));
        ui.pauseBack = Button(view, "SongSelect", new Rect(184, 83, 47, 13), "", new Color(1, 1, 1, 0));
    }
    static void BuildSettings(RectTransform root)
    {
        var view = Panel(root, "Settings", new Rect(0, 0, 320, 180), Color.black);
        ui.settings = view.gameObject;
        view.gameObject.AddComponent<RectMask2D>();
        var options = view.gameObject.AddComponent<OriginalSystemOptions>(); ui.systemOptions = options;
        options.fonts = new[] { MakeFont("fnt_monacovs"), font, MakeFont("fnt_phosphor_2a") };
        var source = RenderCanvas("SystemOptionsBackground", 24, out var camera, out var texture);
        var backdrop = Original(source, "bg_eventline", 0, 0);
        backdrop.color = new Color32(178, 0, 255, 255);
        SetLayer(source, 24);
        var filter = view.gameObject.AddComponent<OriginalMenuBackground>();
        filter.sourceView = source.gameObject; filter.sourceCamera = camera; filter.source = texture;
        const string outputPath = "Assets/Original/SystemOptionsBackgroundPost.renderTexture";
        var output = AssetDatabase.LoadAssetAtPath<RenderTexture>(outputPath);
        if (output == null)
        {
            output = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            AssetDatabase.CreateAsset(output, outputPath);
        }
        filter.output = output; filter.effect = "_filter_underwater";
        filter.heatTemplate = art.Shader("_filter_underwater_shader");
        filter.noise = Tex("_filter_underwater_noise_sprite");
        filter.gradients = Array.Empty<RawImage>();
        filter.speed1 = .024f; filter.speed2 = .025f;
        filter.scale1 = filter.scale2 = new Vector2(35, 35);
        filter.amount1 = 23; filter.amount2 = 18; filter.chromaSpread = 7.5f; filter.camOffsetScale = 0;
        Image(view, "OriginalFilteredBackground", new Rect(0, 0, 320, 180), null).texture = output;
        Original(view, "sp_options2025", 59, 20);
        options.category = ui.settingsCategory = Text(view, "Category", new Rect(61, 24, 196, 10),
            "Video / Performance", Color.white, TextAnchor.UpperCenter);
        options.category.fit = false;
        options.description = ui.settingsDescription = Text(view, "Description", new Rect(64, 148, 192, 32), "", Color.white);
        options.description.fit = false;
        options.previousCategory = Button(view, "PreviousCategory", new Rect(51, 22, 9, 10), "W", Color.white);
        options.nextCategory = Button(view, "NextCategory", new Rect(262, 22, 9, 10), "E", Color.white);
        options.previousCategory.GetComponentInChildren<BitmapText>().color = Color.black;
        options.nextCategory.GetComponentInChildren<BitmapText>().color = Color.black;
        var normal = Node(view, "NormalViewport", new Rect(61, 40, 196, 99));
        normal.gameObject.AddComponent<RectMask2D>();
        Image(normal, "OriginalNormalBackground", new Rect(0, 0, 196, 99), Tex("sp_options2025_bg1"));
        options.normalRows = Node(normal, "Rows", new Rect(0, 38, 196, 460));
        var selected = Node(view, "SelectedViewport", new Rect(61, 78, 196, 23));
        selected.gameObject.AddComponent<RectMask2D>();
        Image(selected, "OriginalSelectedBackground", new Rect(0, -38, 196, 99), Tex("sp_options2025_bg2"));
        options.cursor = Original(selected, "sp_newopt_cursors", 23, 12);
        options.selectedRows = Node(selected, "Rows", new Rect(0, 0, 196, 460));
        options.normalNames = new BitmapText[20]; options.normalValues = new BitmapText[20];
        options.selectedNames = new BitmapText[20]; options.selectedValues = new BitmapText[20];
        options.rowButtons = new Button[20];
        for (int i = 0; i < 20; i++)
        {
            var row = Node(options.normalRows, "Option" + i, new Rect(0, i * 23, 196, 23));
            options.rowButtons[i] = Button(row, "Select", new Rect(0, 0, 196, 23), "", Color.clear);
            options.normalNames[i] = Text(row, "Name", new Rect(0, 3, 196, 10), "", Color.white, TextAnchor.UpperCenter);
            options.normalValues[i] = Text(row, "Value", new Rect(0, 13, 196, 10), "", Color.white, TextAnchor.UpperCenter);
            var selectedRow = Node(options.selectedRows, "Option" + i, new Rect(0, i * 23, 196, 23));
            options.selectedNames[i] = Text(selectedRow, "Name", new Rect(0, 3, 196, 10), "", Color.black, TextAnchor.UpperCenter);
            options.selectedValues[i] = Text(selectedRow, "Value", new Rect(0, 13, 196, 10), "", Color.white, TextAnchor.UpperCenter);
            options.normalNames[i].fit = options.normalValues[i].fit = false;
            options.selectedNames[i].fit = options.selectedValues[i].fit = false;
        }
        options.decrease = Button(selected, "Decrease", new Rect(23, 12, 12, 11), "", Color.clear);
        options.increase = Button(selected, "Increase", new Rect(161, 12, 12, 11), "", Color.clear);
        options.music = Audio(view.gameObject, "OriginalOptionsMusic"); options.sounds = Audio(view.gameObject, "OriginalOptionsSounds");
        options.track = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sysmusic_green_menu.ogg");
        options.moveSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_cursorOLD.ogg");
        options.categorySound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/sfx_songsel_selectOLD.ogg");
        options.valueSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/notesnd_3.ogg");
        ui.languageLabel = Text(view, "Language", new Rect(2, 166, 56, 12), "English", Color.white);
        ui.languageButton = Button(view, "LanguageButton", new Rect(0, 164, 58, 16), "", Color.clear);
        ui.closeSettings = Button(view, "Close", new Rect(0, 0, 0, 0), "", Color.clear);
        // Gameplay consumes these serialized value holders; the original list is the visible editor.
        var state = Node(view, "GameplaySettingValues", new Rect(0, 0, 0, 0));
        ui.speed = Slider(state, "Speed", new Rect(0, 0, 0, 0), 1, 20, 5);
        ui.offset = Slider(state, "Offset", new Rect(0, 0, 0, 0), -100000, 100000, 0); ui.offset.wholeNumbers = true;
        ui.volume = Slider(state, "Volume", new Rect(0, 0, 0, 0), 0, 1, 1);
        ui.speedValue = Text(state, "SpeedValue", new Rect(0, 0, 0, 0), "", Color.white);
        ui.offsetValue = Text(state, "OffsetValue", new Rect(0, 0, 0, 0), "", Color.white);
        ui.autoplay = Toggle(state, "Autoplay", 0, 0, "");
        ui.mirror = Toggle(state, "Mirror", 0, 0, "");
        ui.keyButtons = new Button[4]; ui.keyTexts = new BitmapText[4];
        for (int i = 0; i < 4; i++)
        {
            ui.keyButtons[i] = Button(state, "Key" + i, new Rect(0, 0, 0, 0), new[] { "D", "F", "J", "K" }[i]);
            ui.keyTexts[i] = ui.keyButtons[i].GetComponentInChildren<BitmapText>();
        }
        state.gameObject.SetActive(false);
    }
}
