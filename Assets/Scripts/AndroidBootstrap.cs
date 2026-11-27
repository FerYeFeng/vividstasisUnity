using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System;
using System.IO;

namespace VividUnity
{
    public sealed class AndroidBootstrap : MonoBehaviour
    {
        public BitmapText status;
        public Button importButton;
        bool loading;
        string LogPath => Path.Combine(Application.persistentDataPath, "Content", "startup.log");

        void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                File.AppendAllText(LogPath,
                    DateTime.UtcNow.ToString("O") + " " + message + Environment.NewLine);
            }
            catch { }
            Debug.Log("[AndroidBootstrap] " + message);
        }

        void Start()
        {
            Log("bootstrap start; persistent=" + Application.persistentDataPath);
            FrameRatePolicy.Apply(120, false);
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            importButton.onClick.AddListener(Import);
#if UNITY_ANDROID && !UNITY_EDITOR
            bool ready = ContentFiles.Ready;
            Log("content ready=" + ready + "; root=" + ContentFiles.Root);
            if(ready) EnterGame();
#else
            EnterGame();
#endif
        }
        void Import()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Log("opening content picker");
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var picker=new AndroidJavaClass("com.vividunity.ContentPicker"))
                picker.CallStatic("choose",activity,gameObject.name,Application.persistentDataPath,ContentFiles.Version,false);
            importButton.interactable=false;
#endif
        }
        [UnityEngine.Scripting.Preserve]
        public void ImportProgress(string value) { status.text=value; }
        [UnityEngine.Scripting.Preserve]
        public void ImportFinished(string value)
        {
            Log("import finished: " + value);
            try
            {
                if(value=="OK" && ContentFiles.Ready) EnterGame();
                else {
                    status.text=value=="CANCEL" ? "请选择 vividstasis-content.zip 资源包" : value;
                    importButton.interactable=true;
                }
            }
            catch(Exception error)
            {
                Log("import callback error: " + error);
                status.text="启动失败，请查看 startup.log";
                importButton.interactable=true;
            }
        }
        void EnterGame()
        {
            if(loading) return;
            loading=true;
            Log("loading Main scene");
            var operation = SceneManager.LoadSceneAsync("Main");
            if(operation == null)
            {
                loading=false;
                Log("LoadSceneAsync returned null");
                status.text="无法加载主场景";
                importButton.interactable=true;
                return;
            }
            operation.completed+=loaded=> {
                Log("Main scene load completed");
#if UNITY_ANDROID && !UNITY_EDITOR
                if(FindFirstObjectByType<MobileControls>()==null)
                    new GameObject("TouchControls").AddComponent<MobileControls>();
#endif
            };
        }
    }
}
