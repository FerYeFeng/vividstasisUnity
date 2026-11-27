using System.Collections.Generic;
using UnityEngine;

namespace VividUnity
{
    public static class MobileInput
    {
        static readonly HashSet<KeyCode> held=new HashSet<KeyCode>();
        static readonly HashSet<KeyCode> down=new HashSet<KeyCode>(), up=new HashSet<KeyCode>();
        static readonly HashSet<KeyCode> buttons=new HashSet<KeyCode>();
        public static bool GetKey(KeyCode key) => Input.GetKey(key) || held.Contains(key);
        public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key) || down.Contains(key);
        public static bool GetKeyUp(KeyCode key) => Input.GetKeyUp(key) || up.Contains(key);
        public static void Button(KeyCode key,bool pressed) { if(pressed) buttons.Add(key); else buttons.Remove(key); }
        public static void Sample(IEnumerable<KeyCode> touches)
        {
            var next=new HashSet<KeyCode>(buttons);
            next.UnionWith(touches);
            down.Clear(); up.Clear();
            foreach(var key in next) if(!held.Contains(key)) down.Add(key);
            foreach(var key in held) if(!next.Contains(key)) up.Add(key);
            held.Clear(); held.UnionWith(next);
        }
        public static void Clear() { held.Clear();down.Clear();up.Clear();buttons.Clear(); }
    }
}
