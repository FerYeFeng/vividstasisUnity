using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed class RatingImage : IDisposable
    {
        const int Width = 1081, Height = 1332;
        [Serializable] sealed class Titles { public Title[] titles; }
        [Serializable] sealed class Title { public string name,key,description,sprite; public bool drawName; }
        [Serializable] sealed class Glyphs { public BitmapGlyph[] glyphs; }
        readonly Dictionary<string,Texture2D> textures = new Dictionary<string,Texture2D>();
        readonly Dictionary<string,BitmapFont> fonts = new Dictionary<string,BitmapFont>();
        readonly Color32[] pixels = new Color32[Width*Height];
        readonly Dictionary<Texture2D,Color32[]> pixelCache = new Dictionary<Texture2D,Color32[]>();
        readonly BitmapFont[] ratingFonts;
        public RatingImage(BitmapFont[] ratingFonts) { this.ratingFonts=ratingFonts; }
        Texture2D Texture(string name)
        {
            if (!textures.TryGetValue(name,out var image))
            {
                string path = Path.Combine(ContentFiles.Root,
                    name.StartsWith("PixelFonts/") ? name+".png" : "Rating/"+name+".png");
                image = new Texture2D(2,2,TextureFormat.RGBA32,false) { name=name };
                image.LoadImage(File.ReadAllBytes(path)); textures.Add(name,image);
            }
            return image;
        }
        BitmapFont Font(string name)
        {
            if (fonts.TryGetValue(name,out var font)) return font;
            string[] lines = File.ReadAllLines(Path.Combine(ContentFiles.Root,"Rating",name+".csv"));
            font = ScriptableObject.CreateInstance<BitmapFont>(); font.atlas=Texture(name); font.lineHeight=10;
            font.glyphs = lines.Skip(1).Where(line => line.Length > 0).Select(line => {
                int[] v = line.Split(';').Select(value => int.Parse(value,CultureInfo.InvariantCulture)).ToArray();
                return new BitmapGlyph { character=v[0],x=v[1],y=v[2],width=v[3],height=v[4],advance=v[5],offset=v[6] };
            }).ToArray();
            fonts.Add(name,font); return font;
        }
        void Blend(int x,int y,Color32 source,Color tint)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            int at = (Height-1-y)*Width+x;
            Color32 target = pixels[at];
            float alpha = source.a/255f*tint.a;
            pixels[at] = new Color32((byte)(source.r*tint.r*alpha+target.r*(1-alpha)),
                (byte)(source.g*tint.g*alpha+target.g*(1-alpha)),
                (byte)(source.b*tint.b*alpha+target.b*(1-alpha)),255);
        }
        void Image(Texture2D image,int x,int y,int width = 0,int height = 0)
        {
            if (width == 0) width=image.width;
            if (height == 0) height=image.height;
            Color32[] data = Pixels(image);
            for (int py = 0; py < height; py++) for (int px = 0; px < width; px++)
            {
                int sx=px*image.width/width,sy=image.height-1-py*image.height/height;
                Blend(x+px,y+py,data[sy*image.width+sx],Color.white);
            }
        }
        Color32[] Pixels(Texture2D image)
        {
            if (!pixelCache.TryGetValue(image,out var data)) pixelCache.Add(image,data=image.GetPixels32());
            return data;
        }
        int Measure(BitmapFont font,string value) => value.Sum(ch => font.TryGet(ch,out var glyph) ? glyph.advance : 0);
        void Text(BitmapFont font,string value,int x,int y,int scale=1,int align=0,Color? tint=null,int maxWidth=0)
        {
            if (value.Any(ch => ch > 127 && !font.TryGet(ch,out _)))
            {
                string key="PixelFonts/"+(LanguageService.Current == 2 ? "ja" : "zh_hans");
                if (!fonts.TryGetValue(key,out var fallback))
                {
                    fallback=ScriptableObject.CreateInstance<BitmapFont>(); fallback.atlas=Texture(key);
                    fallback.glyphs=JsonUtility.FromJson<Glyphs>(File.ReadAllText(
                        Path.Combine(ContentFiles.Root,key+".json"))).glyphs;
                    fonts.Add(key,fallback);
                }
                font=fallback;
            }
            if (maxWidth > 0)
                while (value.Length > 0 && Measure(font,value)*scale > maxWidth) value=value.Substring(0,value.Length-1);
            int width=Measure(font,value)*scale;
            if (align == 1) x-=width/2;
            if (align == 2) x-=width;
            Texture2D atlas = Texture(font.atlas.name);
            Color32[] data = Pixels(atlas);
            foreach (char ch in value)
            {
                if (!font.TryGet(ch,out var glyph)) continue;
                for (int py=0;py<glyph.height;py++) for (int px=0;px<glyph.width;px++)
                {
                    Color32 color = data[(atlas.height-1-glyph.y-py)*atlas.width+glyph.x+px];
                    for (int dy=0;dy<scale;dy++) for (int dx=0;dx<scale;dx++)
                        Blend(x+(glyph.offset+px)*scale+dx,y+(glyph.yOffset+py)*scale+dy,color,tint ?? Color.white);
                }
                x+=glyph.advance*scale;
            }
        }
        public string Save(RatingSummary summary,Catalog catalog,int background,bool includeTitle,bool includeConstants)
        {
            Array.Clear(pixels,0,pixels.Length);
            Image(Texture("ratingimage_bg"+(background+1)+"_0"),0,0);
            Image(Texture("ratingimage_entryheader_0"),38,155);
            Image(Texture("ratingimage_topbar_0"),38,38);
            var monaco=Font("fnt_monacovs"); var body=Font("fnt_rateimg");
            if (includeTitle)
            {
                Image(Texture("ratingimage_title_0"),55,85);
                var titles = JsonUtility.FromJson<Titles>(File.ReadAllText(
                    Path.Combine(ContentFiles.Root,"Rating/titles.json"))).titles;
                string key=PlayerPrefs.GetString("profile.selected_title","default");
                var title=titles.FirstOrDefault(item => item.key == key) ?? titles[0];
                string titleName=title.name.Replace("{soundscan_medals}",
                    PlayerPrefs.GetInt("profile.soundscan_medals",0).ToString(CultureInfo.InvariantCulture));
                var icon=Texture(title.sprite+"_0"); Image(icon,57,87,icon.width*2,icon.height*2);
                if (title.drawName) {
                    for (int dy=-2;dy<=2;dy++) for (int dx=-2;dx<=2;dx++)
                        Text(body,titleName,202+dx,84+dy,2,tint:Color.black);
                    Text(body,titleName,202,84,2);
                }
            }
            Text(monaco,PlayerPrefs.GetString("profile.name","A"),55,includeTitle ? 61 : 79,2);
            var info=OriginalMenuData.Load().ratingClasses.Last(item => summary.Total/1000 >= item.threshold);
            Text(monaco,"Player Rating",389,62,2); Text(monaco,"Rating Class",588,62,2);
            Text(monaco,"Completion Bonus",786,62,2);
            Text(ratingFonts[info.font],Number(summary.Total/1000),473,89,3,1);
            Text(body,info.name,662,77,3,1);
            Text(body,Number(summary.completion/1000),888,77,3,1);
            for (int i=0;i<30;i++) Entry(summary.best30,i,catalog,false,38+240*(i%3),215+109*(i/3),includeConstants,body);
            for (int i=0;i<10;i++) Entry(summary.ex10,i,catalog,true,808,215+109*i,includeConstants,body);
            var output=new Color32[Width*2*Height*2];
            for (int y=0;y<Height*2;y++) for (int x=0;x<Width*2;x++)
                output[y*Width*2+x]=pixels[(y/2)*Width+x/2];
            var texture=new Texture2D(Width*2,Height*2,TextureFormat.RGBA32,false);
            try
            {
                texture.SetPixels32(output); texture.Apply();
                string path=Path.Combine(Application.persistentDataPath,"rating.png");
                File.WriteAllBytes(path,texture.EncodeToPNG());
                return path;
            }
            finally { UnityEngine.Object.Destroy(texture); }
        }
        void Entry(RatingEntry[] entries,int index,Catalog catalog,bool extra,int x,int y,bool constants,BitmapFont font)
        {
            if (index >= entries.Length) { Image(Texture("ratingimage_entry_5"),x,y); return; }
            var entry=entries[index]; var record=entry.record;
            var song=catalog.songs.First(item => item.id == record.songId);
            var chart=song.charts.First(item => item.difficulty == record.difficulty);
            var playing=song.ForChart(chart);
            int frame=record.backstage ? 4 : record.difficultyIndex;
            Image(Texture("ratingimage_entry_"+frame),x,y);
            Text(font,playing.title,x+108,y+1,maxWidth:112);
            Text(font,playing.artist,x+108,y+13,maxWidth:112);
            string difficulty=record.backstage ? "Backstage" : new[] { "Opening","Middle","Finale","Encore" }[record.difficultyIndex];
            Text(font,difficulty+" "+chart.level+(constants ? " ("+record.constant.ToString("0.0",CultureInfo.InvariantCulture)+")" : ""),
                x+108,y+25,tint:GmlRuntime.PackedColor(record.backstage ? 14156031 :
                    new[] { 65398,16757248,7935,16711858 }[record.difficultyIndex]));
            Text(font,extra ? "EX Score: "+record.exScore : "Score: "+record.score.ToString("N0",CultureInfo.InvariantCulture),x+108,y+44);
            Text(font,extra ? "Percentage: "+(record.exPercent*100).ToString("0.00",CultureInfo.InvariantCulture) :
                "Grade: "+(record.score == 0 ? "" : RhythmApp.Grade(record.score)),x+108,y+56);
            string[] grades = { "No Grade","Okay","Good","Bronze","Silver","Gold","Platinum","Maximum" };
            Text(font,extra ? "EX Grade: "+grades[OriginalRatingWindow.ExGrade(record.exPercent)] :
                record.lamp == 2 ? "All Critical" : record.lamp == 1 ? "Full Combo" : "Cleared",x+108,y+68);
            Text(ratingFonts[extra ? 12 : RatingState.IndividualFont(entry.value/1000)],Number(entry.value/1000),x+110,y+85,2);
            Text(font,"# "+(index+1),x+221,y+88,align:2);
            string jacket=Path.Combine(ContentFiles.Root,"Library",playing.art);
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try { image.LoadImage(File.ReadAllBytes(jacket)); Image(image,x+2,y+2,100,100); }
            finally { pixelCache.Remove(image); UnityEngine.Object.Destroy(image); }
        }
        static string Number(double value) => value.ToString("0.000",CultureInfo.InvariantCulture);
        public void Dispose()
        {
            foreach (var image in textures.Values) UnityEngine.Object.Destroy(image);
            foreach (var font in fonts.Values) UnityEngine.Object.Destroy(font);
            textures.Clear(); fonts.Clear();
            pixelCache.Clear();
        }
    }
}
