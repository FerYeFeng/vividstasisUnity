using UnityEngine;
using UnityEngine.EventSystems;

namespace VividUnity
{
    public sealed class BitmapSearchPointer : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        internal OriginalSongSearch owner;
        PointerEventData pending;
        bool drag;
        public void OnPointerDown(PointerEventData value) { pending = value; drag = false; }
        public void OnDrag(PointerEventData value) { pending = value; drag = true; }
        void LateUpdate()
        {
            if (pending == null) return;
            owner.Point(pending, drag); pending = null;
        }
    }
}
