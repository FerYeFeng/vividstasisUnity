using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public static class RatingProfile
    {
        public static RatingSummary Current { get; private set; }
        public static double Stored => Current?.Total ?? PlayerPrefs.GetFloat("profile.rating", 0)*1000d;
        public static float Display => (float)(Stored/1000);
        public static RatingSummary Refresh(Catalog catalog, SelectionData selection)
        {
            Current = RatingState.Calculate(Read(catalog,selection,
                key => PlayerPrefs.GetInt(key,0),key => PlayerPrefs.GetFloat(key,0)));
            PlayerPrefs.SetFloat("profile.rating",Display);
            foreach (int threshold in new[] {2000,5000,8000,10000,13000})
                if (Current.Total >= threshold) PlayerPrefs.SetInt("achievements.rating_"+threshold,1);
            return Current;
        }
        public static RatingRecord[] Read(Catalog catalog, SelectionData selection,
            Func<string,int> integer, Func<string,float> real)
        {
            var metadata = selection.songs.ToDictionary(song => song.id);
            var rows = new List<RatingRecord>();
            foreach (var song in catalog.songs)
            {
                metadata.TryGetValue(song.id,out var info);
                foreach (var chart in song.charts)
                {
                    int difficulty = Array.IndexOf(new[] { "OPENING","MIDDLE","FINALE","ENCORE","BACKSTAGE" },chart.difficulty.ToUpperInvariant());
                    if (difficulty < 0) throw new InvalidOperationException("Unknown rating difficulty: "+chart.difficulty);
                    if (difficulty == 4) difficulty = 3;
                    string key = "score."+song.id+"."+chart.difficulty;
                    rows.Add(new RatingRecord {
                        songId=song.id,title=song.ForChart(chart).title,baseTitle=info?.title ?? song.title,
                        difficulty=chart.difficulty,backstage=difficulty == 3 && (info?.backstage ?? false),
                        originalId=info?.originalId ?? 0,difficultyIndex=difficulty,constant=chart.constant,
                        score=integer(key),exScore=integer(key+".ex"),lamp=integer(key+".lamp"),
                        exPercent=real(key+".exPercent")
                    });
                }
            }
            return rows.ToArray();
        }
    }
}
