using System;
using System.Runtime.InteropServices;

namespace VividUnity
{
    public static class OsuSkinPicker
    {
        public static bool ChooseAndroid(string receiver)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var player=new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity"))
            using(var picker=new UnityEngine.AndroidJavaClass("com.vividunity.ContentPicker"))
                picker.CallStatic("choose",activity,receiver,UnityEngine.Application.temporaryCachePath,"",true);
            return true;
#else
            return false;
#endif
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        sealed class OpenFile
        {
            public int size = Marshal.SizeOf(typeof(OpenFile));
            public IntPtr owner, instance;
            public string filter = "osu! skin (*.osk)\0*.osk\0\0";
            public IntPtr customFilter;
            public int customMax, filterIndex = 1;
            [MarshalAs(UnmanagedType.LPWStr)] public string file = new string('\0', 32768);
            public int fileMax = 32768;
            public string fileTitle;
            public int fileTitleMax;
            public string initialDirectory, title = "Import osu! skin";
            public int flags = 0x00080000 | 0x00001000 | 0x00000800;
            public short fileOffset, extensionOffset;
            public string defaultExtension = "osk";
            public IntPtr data, hook;
            public string template;
            public IntPtr reserved;
            public int reserved2, flagsEx;
        }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetOpenFileNameW([In, Out] OpenFile value);
        public static string Choose()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            var file = new OpenFile();
            return GetOpenFileNameW(file) ? file.file.TrimEnd('\0') : null;
        }
    }
}
