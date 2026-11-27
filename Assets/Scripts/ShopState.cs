using System;

namespace VividUnity
{
    [Serializable] public sealed class ShopSong
    {
        public string id, title;
        public int originalId, cost, requirement;
    }
    [Serializable] public sealed class ShopOutfit
    {
        public string title, key, unlock_hint;
        public int cost;
    }
    [Serializable] public sealed class ShopLibrary
    {
        public ShopSong[] songs;
        public ShopOutfit[] outfits;
    }
    [Serializable] public sealed class ToriClicker
    {
        public int powerLevel = 1, multiLevel = 1, ascension = 1;
        public double powerExp = 1, multiExp = 1, score, clicks;
        public double AscensionMultiplier => Math.Pow(2, ascension) / 2;
        public double Power => Round(Math.Pow(powerLevel, powerLevel / 20d) + powerLevel - 1) * 10 * AscensionMultiplier;
        public double Multiplier => Round(Math.Pow(multiLevel, multiLevel / 40d) + multiLevel - 1) * AscensionMultiplier;
        public double PowerRequired => Round(1000 * Math.Min(powerLevel, 9) + Math.Pow(powerLevel, 2.5) - 1);
        public double MultiRequired => Round(100 * Math.Min(multiLevel, 9) + Math.Pow(multiLevel, 2.2) - 1);
        public double AscensionCost => Round(Math.Pow(1010000, 1 + (ascension - 1) / 10d));
        public static double Round(double value) => Math.Round(value, MidpointRounding.AwayFromZero);
        public void Pet(bool held = false)
        {
            if (!held) clicks++;
            score += Round(Power * Multiplier * (held ? .05 : 1));
        }
        public double Donate(bool battery, double amount, double available)
        {
            double required = battery ? MultiRequired - multiExp : PowerRequired - powerExp;
            double donated = Math.Max(0, Math.Min(Math.Floor(amount), Math.Min(available, required)));
            if (donated <= 0) return 0;
            if (battery) {
                multiExp += donated;
                if (multiExp >= MultiRequired) { multiLevel++; multiExp = 0; }
            }
            else {
                powerExp += donated;
                if (powerExp >= PowerRequired) { powerLevel++; powerExp = 0; }
            }
            return donated;
        }
        public bool Ascend()
        {
            if (score < AscensionCost) return false;
            score -= AscensionCost;
            ascension++;
            return true;
        }
    }
}
