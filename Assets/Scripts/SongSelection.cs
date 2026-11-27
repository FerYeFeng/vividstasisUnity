using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class SelectionData
    {
        public SongPack[] packs;
        public SelectionSong[] songs;
        public OriginalChartStats[] stats;
        public static SelectionData Load() => JsonUtility.FromJson<SelectionData>(
            File.ReadAllText(Path.Combine(ContentFiles.Root, "Library/selection.json")));
    }
    [Serializable] public sealed class SongPack
    {
        public string id, name, description;
        public string[] songs;
        public double color1, color2;
    }
    [Serializable] public sealed class SelectionSong
    {
        public string id, title, version, jacketDesigner;
        public int originalId;
        public string[] artists, encoreArtists;
        public bool backstage, original;
    }
    [Serializable] public sealed class OriginalChartStats
    {
        public string file, checksum;
        public double[] values;
        public double weight;
        public double[] Display(Song song, ChartInfo chart)
        {
            double length = chart.duration > 0 ? chart.duration : song.duration;
            length = Math.Max(1, length);
            double average = values[6];
            if (song.id == "plaudite" || song.id == "n7") { length /= 2; average *= 2; }
            double multi = values[5];
            double power = ((values[4] - values[3] + average + multi * .75) / (length / 3) * 4) / 1.25;
            double chip = Math.Pow(Math.Max(((values[0] / 1.5 - multi / 2.5) / (length / 20) + power) - 20, 0), 1.025);
            double stream = Math.Pow(Math.Max(0, average * 5 + power / 2 - Math.Min(300, Math.Max(0, multi)) / 10 - 40), 1.025);
            double t1 = (values[2] / 2 + values[1] / 2) / (length / 20);
            double t2 = ((values[8] / 2300 + values[9] / 2300) - Math.Max(0, (length - 180) / 2.5)) / 1.5;
            double tech = Math.Pow(Math.Max(0, t1 + power + t2 - 20), 1.025);
            double chord = Math.Pow(Math.Max(0, multi / 1.5 / (length / 20) + power), 1.025);
            return new[] { chip, tech, stream, chord, values[7] * 4 - 30,
                weight > 0 ? Math.Pow(weight, .77) : 0 };
        }
    }
    public sealed class SongSelectionEntry
    {
        public Song song;
        public ChartInfo chart;
        public string sortArtist;
        public int sourceOrder;
    }
    public sealed class SongSelection
    {
        public readonly SelectionData data;
        public readonly Catalog catalog;
        public readonly Dictionary<string, SelectionSong> metadata;
        public readonly Dictionary<string, OriginalChartStats> statistics;
        readonly Dictionary<string, Song> songs;
        readonly Func<string, bool> favourite;
        readonly Func<string, string, int> score;
        public int pack, primary, secondary, sort, minimum, maximum = 22;
        public bool reverse;
        public string query = "";
        public SongSelectionEntry[] entries = Array.Empty<SongSelectionEntry>();
        public SongSelection(Catalog catalog, SelectionData data, Func<string, bool> favourite,
            Func<string, string, int> score)
        {
            this.catalog = catalog; this.data = data; this.favourite = favourite; this.score = score;
            songs = catalog.songs.ToDictionary(song => song.id);
            metadata = data.songs.ToDictionary(song => song.id);
            statistics = data.stats.ToDictionary(stat => stat.file);
            pack = Array.FindIndex(data.packs, pack => pack.id == "all");
        }
        public IEnumerable<string> PackSongs(int index) => data.packs[index].id == "favourites" ?
            data.packs.First(pack => pack.id == "all").songs.Where(favourite) : data.packs[index].songs;
        public void Refresh()
        {
            int low = Math.Min(primary, secondary), high = Math.Max(primary, secondary);
            int min = Math.Min(minimum, maximum), max = Math.Max(minimum, maximum);
            var list = new List<SongSelectionEntry>();
            foreach (string id in PackSongs(pack))
            {
                if (!songs.TryGetValue(id, out var song)) continue;
                if (query.Length != 0 && song.title.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    song.artist.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                for (int difficulty = low; difficulty <= high; difficulty++)
                {
                    var chart = song.charts.FirstOrDefault(chart => RhythmApp.DiffIndex(chart.difficulty) == difficulty);
                    if (chart == null && low == 3 && high == 3)
                        chart = song.charts.FirstOrDefault(chart => chart.difficulty == "FINALE");
                    if (chart == null) continue;
                    int level = LevelRangeIndex(chart.constant);
                    if (level != -1 && (level < min || level > max)) continue;
                    var artists = chart.difficulty == "ENCORE" ? metadata[id].encoreArtists : metadata[id].artists;
                    foreach (string artist in sort == 4 ? artists : new[] { song.artist })
                        list.Add(new SongSelectionEntry { song = song, chart = chart,
                            sortArtist = artist, sourceOrder = list.Count });
                }
            }
            list.Sort(Compare);
            if (reverse) list.Reverse();
            entries = list.ToArray();
        }
        int Compare(SongSelectionEntry left, SongSelectionEntry right)
        {
            int compared = 0;
            switch (sort)
            {
                case 1: compared = string.CompareOrdinal(Romaji(metadata[left.song.id].title),
                    Romaji(metadata[right.song.id].title)); break;
                case 2: compared = left.chart.constant.CompareTo(right.chart.constant); break;
                case 3: compared = score(right.song.id, right.chart.difficulty).CompareTo(score(left.song.id, left.chart.difficulty)); break;
                case 4: compared = string.CompareOrdinal(Romaji(left.sortArtist), Romaji(right.sortArtist)); break;
                case 5: compared = CompareVersions(metadata[left.song.id].version, metadata[right.song.id].version); break;
            }
            return compared != 0 ? compared : left.sourceOrder.CompareTo(right.sourceOrder);
        }
        static string Romaji(string value) => value.Replace("\u3042", "A").ToLowerInvariant();
        static int CompareVersions(string left, string right)
        {
            var a = left.Split('.'); var b = right.Split('.');
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                if (i >= a.Length) return -1;
                if (i >= b.Length) return 1;
                double.TryParse(a[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double x);
                double.TryParse(b[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double y);
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }
        public static int LevelRangeIndex(double constant)
        {
            int level = (int)Math.Floor(constant);
            if (level >= 12) level += level - 11;
            if (constant % 1 >= .5) level++;
            return level - 1;
        }
        public static double Rating(int score, double constant, int lamp)
        {
            constant = Math.Round(constant * 10, MidpointRounding.AwayFromZero) / 10;
            double value = score >= 1008000 ? constant + 2.8 :
                score >= 1000000 ? (score - 1000000) / 10000d + constant + 2 :
                score >= 980000 ? (score - 980000) / 20000d + constant + 1 :
                score >= 950000 ? (score - 950000) / 60000d + constant + .5 :
                (score - 950000) / 50000d + constant + .5;
            return (score < 600000 ? 0 : Math.Max(0, value)) + lamp * .1;
        }
        public static string ExGrade(double percentage) => percentage >= 1 ? "MAX" :
            percentage >= .99 ? "PLATINUM" : percentage >= .98 ? "GOLD" :
            percentage >= .96 ? "SILVER" : percentage >= .93 ? "BRONZE" :
            percentage >= .9 ? "GOOD" : percentage >= .8 ? "OKAY" : "NONE";
    }
}
