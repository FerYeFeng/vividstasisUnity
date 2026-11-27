using System;
using UnityEngine;
using VividUnity;

public static class VerifyUiText
{
    public static void Main()
    {
        string[] blank = {null,"","null","NULL"," null ","\tnull\n"};
        foreach (var value in blank)
            if (BitmapText.DisplayValue(value) != "") throw new Exception("Empty UI value must remain blank.");
        string[] content = {"0","LORELEI","nullify","null;","A null value"," \u66f2\u540d "};
        foreach (var value in content)
            if (BitmapText.DisplayValue(value) != value) throw new Exception("Normal UI content changed.");
        var song = new Song {title="LORELEI",art="Art/collab_7boss.png"};
        if (!ReferenceEquals(song.ForChart(null),song)) throw new Exception("Absent chart overrides must preserve song metadata.");
        var chart = new ChartInfo {art="Art/generic.png"};
        if (song.ForChart(chart).art != chart.art) throw new Exception("Chart-specific jacket must override song art.");
        var quad=new Rect(-2,-4,8,10);
        var uv=new Rect(.1f,.2f,.4f,.5f);
        if (!BitmapText.ClipGlyph(ref quad,ref uv,new Rect(0,-3,5,7)) ||
            quad!=new Rect(0,-3,5,7) || Math.Abs(uv.xMin-.2f)>.00001 ||
            Math.Abs(uv.xMax-.45f)>.00001 || Math.Abs(uv.yMin-.25f)>.00001 ||
            Math.Abs(uv.yMax-.6f)>.00001)
            throw new Exception("Credit glyph hard clipping must trim geometry and preserve texel alignment.");
        quad=new Rect(110,-4,8,10); uv=new Rect(0,0,1,1);
        if (BitmapText.ClipGlyph(ref quad,ref uv,new Rect(0,-11,107,11)))
            throw new Exception("Offscreen credits must not extend into the track.");
        quad=new Rect(1,-8,5,7); uv=new Rect(.1f,.2f,.4f,.5f);
        var saved=uv;
        if (!BitmapText.ClipGlyph(ref quad,ref uv,new Rect(0,-11,107,11))||uv!=saved)
            throw new Exception("Unclipped credit glyphs must retain their exact UVs.");
        Console.WriteLine("PASS: empty-text, content, jacket metadata and hard-clipped credit geometry; no Unity initialization.");
    }
}
