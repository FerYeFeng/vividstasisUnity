using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class MobileKey : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public KeyCode key;
        public void OnPointerDown(PointerEventData data) => MobileInput.Button(key,true);
        public void OnPointerUp(PointerEventData data) => MobileInput.Button(key,false);
        void OnDisable() => MobileInput.Button(key,false);
    }
    [DefaultExecutionOrder(-2000)]
    public sealed class MobileControls : MonoBehaviour
    {
        RhythmApp app;
        GameObject navigation;
        readonly List<KeyCode> touches=new List<KeyCode>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(FindFirstObjectByType<RhythmApp>()!=null)
                new GameObject("TouchControls").AddComponent<MobileControls>();
#endif
        }
        void Start()
        {
            app=FindFirstObjectByType<RhythmApp>();
            var canvas=gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=30000;
            var scaler=gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(960,540);
            scaler.matchWidthOrHeight=.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            navigation=new GameObject("Navigation",typeof(RectTransform));
            navigation.transform.SetParent(transform,false);
            var root=(RectTransform)navigation.transform;
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            Key(navigation.transform,"<",KeyCode.LeftArrow,16,70);
            Key(navigation.transform,">",KeyCode.RightArrow,136,70);
            Key(navigation.transform,"^",KeyCode.UpArrow,76,130);
            Key(navigation.transform,"v",KeyCode.DownArrow,76,10);
            Key(navigation.transform,"OK",RhythmApp.BindingKey(5),872,10);
            Key(navigation.transform,"W",KeyCode.W,792,10);
            Key(navigation.transform,"P",KeyCode.P,712,10);
            var back=Key(transform,"<",RhythmApp.BindingKey(6),872,454);
            back.name="BackPause";
        }
        GameObject Key(Transform parent,string label,KeyCode key,float x,float y)
        {
            var go=new GameObject("Touch"+key,typeof(RectTransform),typeof(Image),typeof(MobileKey));
            go.transform.SetParent(parent,false);
            var rt=(RectTransform)go.transform;
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.zero;
            rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(60,60);
            go.GetComponent<Image>().color=new Color(.1f,.1f,.1f,.45f);
            go.GetComponent<MobileKey>().key=key;
            var text=new GameObject("Label",typeof(RectTransform),typeof(BitmapText));
            text.transform.SetParent(go.transform,false);
            var tr=(RectTransform)text.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;
            tr.offsetMin=tr.offsetMax=Vector2.zero;
            var graphic=text.GetComponent<BitmapText>();graphic.font=PixelLanguageFont.Get();
            graphic.alignment=TextAnchor.MiddleCenter;graphic.scale=3;graphic.text=label;graphic.raycastTarget=false;
            return go;
        }
        void Update()
        {
            touches.Clear();
            if(app!=null) {
                if(navigation!=null) navigation.SetActive(!app.IsPlaying);
                if(app.IsPlaying) {
                    for(int i=0;i<Input.touchCount;i++) {
                        var touch=Input.GetTouch(i);
                        if(touch.phase==TouchPhase.Ended || touch.phase==TouchPhase.Canceled) continue;
                        if(touch.position.y>Screen.height*.65f) continue;
                        int lane=Mathf.Clamp((int)(touch.position.x/Screen.width*4),0,3);
                        touches.Add(RhythmApp.BindingKey(lane));
                    }
                }
            }
            MobileInput.Sample(touches);
        }
        void OnApplicationFocus(bool focus) { if(!focus) MobileInput.Clear(); }
        void OnDestroy() => MobileInput.Clear();
    }
}
