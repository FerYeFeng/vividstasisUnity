using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VividUnity;

public static class SkinDeletionAudit
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Background tests only.");
        string previous=PlayerPrefs.GetString("osu.skin","");
        string temporary=Path.Combine(Path.GetTempPath(),"vivid-skin-delete-"+Guid.NewGuid().ToString("N"));
        string imported=null, bundled=null, id=null;
        int exit=0;
        void Check(bool condition,string message) {if(!condition) throw new Exception(message);}
        void Reload() => typeof(OsuSkins).GetMethod("Reset",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
        try {
            Directory.CreateDirectory(temporary);
            string archive=Path.Combine(temporary,"Deletion fixture.osk");
            using(var zip=ZipFile.Open(archive,ZipArchiveMode.Create))
                using(var writer=new StreamWriter(zip.CreateEntry("skin.ini").Open()))
                    writer.Write("[General]\nName: Deletion fixture\n[Mania]\nKeys: 4\n");
            OsuSkins.Import(archive);
            imported=OsuSkins.Selected.Folder;
            id=Path.GetFileName(imported);
            bundled=Path.Combine(Application.streamingAssetsPath,"OsuSkins",id);
            Check(!Directory.Exists(bundled),"Fixture collided with a bundled skin.");
            Directory.CreateDirectory(bundled);
            File.Copy(Path.Combine(imported,"skin.ini"),Path.Combine(bundled,"skin.ini"));
            Check(OsuSkins.DeleteSelected(),"Selected skin was not deleted.");
            Check(OsuSkins.Selected==null && OsuSkins.Index==0,"Deletion did not restore Original.");
            Check(!Directory.Exists(imported),"Imported files were left behind.");
            Reload();
            Check(Array.IndexOf(OsuSkins.Names,"Deletion fixture")<0,"Bundled duplicate reappeared after reload.");
            Check(!OsuSkins.DeleteSelected(),"Original must not be deletable.");
            OsuSkins.Import(archive);
            Check(OsuSkins.Selected!=null && Path.GetFileName(OsuSkins.Selected.Folder)==id,
                "Reimport did not restore the deleted skin.");
            Check(OsuSkins.DeleteSelected(),"Reimported skin could not be deleted.");
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/skin-deletion.txt",
                "PASS: imported-file deletion, active fallback, bundled duplicate hiding, restart persistence, Original protection, reimport.");
        }
        catch(Exception error) {Debug.LogException(error);exit=1;}
        finally {
            if(imported!=null && Directory.Exists(imported)) Directory.Delete(imported,true);
            if(bundled!=null && Directory.Exists(bundled)) Directory.Delete(bundled,true);
            if(Directory.Exists(temporary)) Directory.Delete(temporary,true);
            if(id!=null) PlayerPrefs.DeleteKey("osu.skin.removed."+id);
            PlayerPrefs.SetString("osu.skin",previous);PlayerPrefs.Save();Reload();
            EditorApplication.Exit(exit);
        }
    }
}
