using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalRatingDisplay : MonoBehaviour
    {
        public OriginalArt art;
        public RawImage classImage, ratingBacking, star;
        public BitmapText value;
        public BitmapFont[] fonts;
        public void Refresh(float rating, int highestClass)
        {
            var info = OriginalMenuData.Load().ratingClasses.Last(row => rating >= row.threshold);
            value.font = fonts[info.font];
            value.text = rating.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            classImage.texture = art.Texture("sp_classes", Mathf.Clamp(highestClass, 0, 13));
            ratingBacking.texture = art.Texture("sp_rate1225_star", info.font * 6 + 5);
            star.texture = art.Texture("sp_rate1225_star", info.font * 6 + info.plus);
        }
        void OnEnable() => Refresh(RatingProfile.Display, PlayerPrefs.GetInt("profile.highest_class", 0));
    }
}
