using System;
using System.IO;
using UnityEngine;

namespace VividUnity
{
    public static class ContentFiles
    {
        public static string Root
        {
            get {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Path.Combine(Application.persistentDataPath, "Content");
#else
                return Application.streamingAssetsPath;
#endif
            }
        }
        public static string Version => Resources.Load<TextAsset>("AndroidContentVersion")?.text.Trim() ?? "";
        public static bool Ready => File.Exists(Path.Combine(Root,".ready")) &&
            ReadReadyVersion() == Version &&
            File.Exists(Path.Combine(Root,"Library/catalog.json"));

        static string ReadReadyVersion()
        {
            try { return File.ReadAllText(Path.Combine(Root,".ready")).Trim(); }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
    }
}
