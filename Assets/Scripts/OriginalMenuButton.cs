using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalMenuButton : MonoBehaviour, IPointerEnterHandler
    {
        public RawImage background, leftIcon, rightIcon, disabledOverlay;
        public BitmapText title, unlockText;
        public CanvasGroup opacity;
        public Button button;
        public OriginalMenuEntry entry;
        public OriginalMainMenu menu;
        public int index;
        [HideInInspector] public Vector2 from, target;
        public void OnPointerEnter(PointerEventData eventData) => menu.Hover(index);
    }
}
