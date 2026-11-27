using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VividUnity;

public static class VerifySongSearch
{
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        var json = new JavaScriptSerializer {MaxJsonLength=int.MaxValue};
        var catalog = json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],
            "Assets/StreamingAssets/Library/catalog.json")));
        Check(OriginalSongSearch.Find(catalog.songs,"").Length==catalog.songs.Length,"Empty query omits songs.");
        Check(OriginalSongSearch.Find(catalog.songs," \t ").Length==catalog.songs.Length,"Whitespace query omits songs.");
        foreach (var song in catalog.songs)
        {
            Check(OriginalSongSearch.Find(catalog.songs,song.title).Contains(song),"Cannot find title: "+song.id);
            Check(OriginalSongSearch.Find(catalog.songs,song.id.ToUpperInvariant()).Contains(song),"Cannot find ID: "+song.id);
            Check(OriginalSongSearch.Find(catalog.songs,song.artist).Contains(song),"Cannot find artist: "+song.id);
        }
        Check(OriginalSongSearch.Find(catalog.songs,"__no_song_matches_this__").Length==0,"No-result query retains rows.");
        var sample = new[] {
            new Song {id="one",title="中文曲名",artist="Artist",charts=new[] {
                new ChartInfo {title="Alternate Title",artist="Guest"}}},
            new Song {id="two",title="別の曲",artist="Other"},
            new Song {id="three",title=null,artist=null}
        };
        Check(OriginalSongSearch.Find(sample,"中文").Single().id=="one","Chinese substring failed.");
        Check(OriginalSongSearch.Find(sample,"別の").Single().id=="two","Japanese substring failed.");
        Check(OriginalSongSearch.Find(sample,"  guest   alternate ").Single().id=="one","Alternate chart metadata failed.");
        Check(OriginalSongSearch.Find(sample,"Artist 不匹配").Length==0,"All query words must match.");
        Check(OriginalSongSearch.ScrollForCaret(0, 200, 250, 160)==41, "Caret must scroll into view.");
        Check(OriginalSongSearch.ScrollForCaret(80, 10, 250, 160)==10, "Moving caret back must scroll left.");
        Check(OriginalSongSearch.ScrollForCaret(80, 30, 40, 160)==0, "Short query must reset scrolling.");
        Console.WriteLine("PASS: "+checks+" search checks across "+catalog.songs.Length+" songs.");
    }
}
