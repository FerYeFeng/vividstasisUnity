using UnityEngine;
using UnityEngine.UI;
namespace VividUnity
{
    public sealed class SongRow : MonoBehaviour
    {
        public string songId;
        public Button button;
        public RawImage background, difficultyIcon, crop, favourite, lamp;
        public Button favouriteButton;
        public Texture2D[] lampFrames;
        public BitmapText title, grade;
        public Texture2D normal, selected;
    }
}
