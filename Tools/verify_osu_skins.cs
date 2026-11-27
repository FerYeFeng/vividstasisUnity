using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using VividUnity;

public static class VerifyOsuSkins
{
    static int checks;
    static void Check(bool value, string description)
    {
        checks++;
        if (!value) throw new Exception(description);
    }
    static void Zip(string path, params string[] entries)
    {
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            for (int i = 0; i < entries.Length; i += 2)
                using (var writer = new StreamWriter(zip.CreateEntry(entries[i]).Open()))
                    writer.Write(entries[i+1]);
    }
    public static void Main(string[] args)
    {
        string source = @"E:/osu/exports/Arcaea ConflictSide-Style V1.2.1a [Arcaea ConflictSide-Style] (25_3gwy & Ah0geGWY).osk";
        string bundled = Path.Combine(args[0], "Assets/StreamingAssets/OsuSkins");
        string folder = OsuSkinArchive.Import(source, bundled);
        var skin = new OsuSkinProfile(folder);
        Check(OsuSkinArchive.Import(source, bundled) == folder, "Duplicate import");
        Check(skin.Name.Contains("Arcaea ConflictSide"), "Skin display name");
        Check(skin.FrameRate == 60, "Animation speed");
        Check(skin.Setting("Keys", "") == "4", "Four-key section");
        Check(skin.Setting("ColumnWidth", "") == "62,62,62,62", "Other key-count sections overwrite 4K");
        Check(skin.ComboPrefix == "combo", "Combo prefix");
        foreach (int lane in Enumerable.Range(0, 4))
            foreach (string part in new[] { "Note", "Head", "Body", "Tail" })
                Check(skin.Note(lane, part) != null, "Missing " + lane + " " + part);
        Check(skin.Note(0, "Note").EndsWith("@2x.png"), "Prefer high-resolution image");
        Check(skin.Note(0, "Note") == skin.Note(3, "Note"), "Outer columns");
        Check(skin.Note(1, "Note") == skin.Note(2, "Note"), "Inner columns");
        Check(skin.Animation("lightingN").Length == 16, "Hit flash animation");
        Check(skin.Animation("lightingL").Length == 2, "Sustained hold lighting");
        Check(skin.Image("mania-stage-light") != null, "Press lighting");
        Check(skin.StageLight().Length>0 && skin.StageLightRate==60,"Default skin press light and timing.");
        Check(skin.LightingWidth(false,0)==62 && skin.LightingWidth(true,0)==62,
            "Missing explicit lighting widths must fall back to the column width.");
        Check(skin.Animation(skin.Setting("StageBottom","mania-stage-bottom")).Length>0,"Skin bottom resource");
        foreach (string judgement in new[] { "mania-hit300g", "mania-hit300", "mania-hit200", "mania-hit100", "mania-hit0" })
            Check(skin.Animation(judgement).Length > 0, "Judgement missing: " + judgement);
        foreach (int digit in Enumerable.Range(0, 10))
            Check(skin.Image(skin.ComboPrefix + "-" + digit) != null, "Combo digit");
        Check(skin.HitSound() == null, "UI sounds must not be treated as hit sounds");
        var fenger = new OsuSkinProfile(OsuSkinArchive.Import(
            @"E:/osu/exports/Fenger私人用 [FengerPri] (LN_Yonya) (1).osk", bundled));
        Check(fenger.FrameRate==60,"Automatic -1 animation rate must not become 1 FPS.");
        Check(fenger.Lighting(false).Length==12 && fenger.Lighting(true).Length==8,
            "Fenger normal and hold lighting frames.");
        Check(fenger.LightingRate(false)==60 && fenger.LightingRate(true)==24,
            "Hit and hold lighting must use their own animation rates.");
        Check(fenger.ColumnWidth(0)==70 && fenger.LightingWidth(false,0)==40 &&
            fenger.LightingWidth(true,0)==40,"Fenger independent explosion and hold-light widths.");
        Check(fenger.StageLight().Length==0,"Missing root stage light must use visible skin-coloured fallback.");
        for(int bank=0;bank<3;bank++)
            Check(Path.GetFileName(fenger.HitSound(bank))==new[] {"normal-hitnormal.wav","soft-hitnormal.wav",
                "drum-hitnormal.wav"}[bank],"Selected skin sample bank.");
        for(int lane=0;lane<4;lane++) {
            Check(fenger.Note(lane,"Body").EndsWith("noteL.png"),"Custom FK hold-body path.");
            Check(fenger.Note(lane,"Tail").EndsWith("noteT.png"),"Transparent tail must remain a skin asset.");
            Check(fenger.Note(lane,"Head")==fenger.Note(lane,"Note"),"Custom hold head aliases a skin note.");
        }
        var bodyPng=File.ReadAllBytes(fenger.Note(0,"Body"));
        Check(OsuSkinPng.Reduce(bodyPng,4096,out int bodyWidth,out int bodyHeight,out var bodyPixels),
            "Oversized hold image requires CPU reduction before Unity texture upload.");
        Check(bodyWidth==128 && bodyHeight==4096,"GPU-safe hold-body dimensions.");
        using(var hash=SHA256.Create())
            Check(BitConverter.ToString(hash.ComputeHash(bodyPixels)).Replace("-","").ToLowerInvariant()==
                "3086657ba86650d13cb264fe95d6f8f3d8da0d8234b6332318443709a83ae09c",
                "Reduced body pixels must match independent PNG decoding, including alpha and orientation.");
        Check(!OsuSkinPng.Reduce(File.ReadAllBytes(fenger.Note(0,"Tail")),4096,out _,out _,out _),
            "Small transparent assets use the ordinary decoder.");
        var voez=new OsuSkinProfile(OsuSkinArchive.Import(
            @"E:/eDownload/Project VOEZ v3.1 for 169.osk",bundled));
        Check(voez.FrameRate==30,"VOEZ animation rate.");
        for(int lane=0;lane<4;lane++) {
            Check(voez.NoteAnimation(lane,"Body").Length==9,"VOEZ animated-only hold body.");
            Check(voez.Note(lane,"Body").EndsWith("-0@2x.png"),"Animated body first-frame fallback.");
            Check(voez.NoteFrame(lane,"Body",.1)==3 && voez.NoteFrame(lane,"Body",.3)==0,
                "Hold animation follows elapsed seconds and loops.");
        }
        var era=new OsuSkinProfile(OsuSkinArchive.Import(@"E:/eDownload/- #-K- New Era.osk",bundled));
        Check(era.FrameRate==48,"New Era animation rate.");
        var directions=new[] {"left","down","up","right"};
        for(int lane=0;lane<4;lane++) {
            Check(era.Note(lane,"Note").EndsWith("mania-note"+directions[lane]+"@2x.png"),
                "New Era per-column note mapping.");
            foreach(string part in new[] {"Head","Body","Tail"})
                Check(era.Note(lane,part)!=null,"New Era hold "+part);
            Check(era.Image(era.Setting("KeyImage"+lane+"D",""))!=null,"New Era key-down mapping.");
        }
        Check(voez.HitSound()!=null && era.HitSound()!=null,"Both skins provide their own hit audio.");
        string temporary = Path.Combine(Path.GetTempPath(), "vivid-osu-skin-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try {
            string archive = Path.Combine(temporary, "nested.osk");
            Zip(archive, "Nested/skin.ini",
                "[General]\nName: Custom\n[Mania]\nKeys: 7\nNoteImage0: Wrong\n[Mania]\nNoteImage0: MyNote\nKeys: 4\n[Mania]\nKeys: 5\nNoteImage0: Wrong\n",
                "Nested/MyNote.PNG", "png", "Nested/normal-hitnormal.OGG", "audio",
                "Nested/CustomFX-0.png","png","Nested/CustomFX-1.png","png");
            var custom = new OsuSkinProfile(OsuSkinArchive.Import(archive, Path.Combine(temporary, "skins")));
            Check(custom.Name == "Custom", "Nested skin.ini");
            Check(custom.Note(0,"Note").EndsWith("MyNote.PNG"), "Custom image and case-insensitive extension");
            Check(custom.HitSound().EndsWith(".OGG"), "Hit sound extension");
            Check(custom.HitSound(2)==custom.HitSound(),"Missing sample bank falls back within the skin.");
            custom.Mania["LightingN"]="CustomFX";
            Check(custom.Lighting(false).Length==2,"Configured LightingN image name.");
            custom.Mania["StageLight"]="CustomFX";
            custom.Mania["LightFramePerSecond"]="25";
            Check(custom.StageLight().Length==2 && custom.StageLightRate==25,"Configured StageLight path and animation speed.");
            custom.Mania["LightingNWidth"]="20,40,60,80";
            custom.Mania["LightingLWidth"]="80,60,40,20";
            Check(Enumerable.Range(0,4).All(lane=>custom.LightingWidth(false,lane)==20+20*lane&&
                custom.LightingWidth(true,lane)==80-20*lane),"Each lane has independent N and L lighting widths.");
            Zip(Path.Combine(temporary,"bad.osk"), "skin.ini", "[General]", "../escape.png", "escape");
            bool rejected = false;
            try { OsuSkinArchive.Import(Path.Combine(temporary,"bad.osk"), Path.Combine(temporary,"skins")); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && !File.Exists(Path.Combine(temporary,"escape.png")), "Archive path traversal");
            Zip(Path.Combine(temporary,"missing.osk"), "note.png", "png");
            rejected = false;
            try { OsuSkinArchive.Import(Path.Combine(temporary,"missing.osk"), Path.Combine(temporary,"skins")); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Missing skin.ini must fail cleanly");
            Check(!Directory.GetDirectories(Path.Combine(temporary,"skins")).Any(path => path.EndsWith(".importing")),
                "Failed import leaves temporary folders");
        }
        finally { Directory.Delete(temporary, true); }
        Console.WriteLine("PASS: " + checks + " osu skin archive checks, supplied skin bundled: " + folder);
    }
}
