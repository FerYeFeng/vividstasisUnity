using System;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed class OsuSkinPress
    {
        bool pressed;
        double changedAt = double.NegativeInfinity;
        float fromOpacity, fromHeight;
        public void Reset() { pressed=false; changedAt=double.NegativeInfinity; fromOpacity=fromHeight=0; }
        public void Set(bool value, double time)
        {
            if(value==pressed) return;
            fromOpacity=Sample(time);
            fromHeight=Height(time);
            pressed=value;
            changedAt=time;
        }
        float Release(double time) => (float)Math.Max(0,Math.Min(1,1-(time-changedAt)/.25));
        public float Height(double time) => pressed ?
            fromHeight+(1-fromHeight)*(float)Math.Max(0,Math.Min(1,(time-changedAt)/.08)) :
            fromHeight*Release(time);
        public float Sample(double time) => pressed ? 1 : fromOpacity*Release(time);
    }

    public static class OsuSkinLayout
    {
        public const float JudgementScale = .5f;
        public const float ComboScale = .7f;
        public const float HitOpacity = .8f;
        public static bool IsBottomCover(string name) => name == "sp_holdnote_overlay" ||
            (name?.StartsWith("sp_holdnote_overlay_",StringComparison.Ordinal) ?? false);
        public static Color ColumnColor(string rgba, bool doubleAlpha = true)
        {
            var values=rgba.Split(',');
            var color=new Color(0,0,0,1);
            for(int i=0;i<Math.Min(4,values.Length);i++)
                if(float.TryParse(values[i],System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,out float value)) color[i]=value/255;
            if(doubleAlpha) color.a=Math.Min(1,color.a*2);
            return color;
        }
        public static Vector2 EffectSize(Vector2 image, float columnWidth, float effectWidth, float adaptedWidth,
            bool wide = false, bool hold = false)
        {
            if (image.x <= 0 || image.y <= 0 || adaptedWidth <= 0) return Vector2.zero;
            float width=effectWidth>0?effectWidth:columnWidth;
            float targetWidth=adaptedWidth*width/Math.Max(1,columnWidth)*(wide || hold?1:2);
            if(hold) targetWidth=Math.Min(adaptedWidth,targetWidth);
            return image*(targetWidth/image.x);
        }
        public static Vector2[] NoteQuad(Vector2[] points, Vector2 image)
        {
            var across=points[1]-points[0];
            var vertical=points[3]-points[0];
            if(vertical.magnitude<.001f || image.x<=0) return points;
            var dy=vertical/vertical.magnitude*(across.magnitude*image.y/image.x)/2;
            var center=(points[0]+points[2])/2;
            return new[] {center-across/2-dy,center+across/2-dy,
                center+across/2+dy,center-across/2+dy};
        }
        public static Rect StageRect(float center, float width, float columnWidth, float targetY,
            float hitPosition, Vector2 image, bool highResolution)
        {
            float scale=width/Math.Max(1,columnWidth);
            float height=image.y*(highResolution?.3125f:.625f)*scale;
            float bottom=targetY+(480-hitPosition)*scale;
            return new Rect(center-width/2,bottom-height,width,height);
        }
        public static void StitchHold(GmlDraw body, GmlDraw head, GmlDraw tail, Vector2 headSize, Vector2 tailSize)
        {
            if(body==null||tail==null||body.skinHoldStitched) return;
            var across=tail.points[1]-tail.points[0];
            var vertical=tail.points[3]-tail.points[0];
            float width=across.magnitude;
            if(vertical.magnitude<.001f||width<.001f) return;
            var direction=vertical/vertical.magnitude;
            var origin=tail.points[0];
            float length=Math.Max(0,Vector2.Dot((head??body).points[3]-origin,direction));
            float tailHeight=Math.Min(vertical.magnitude,width*tailSize.y/Math.Max(1,tailSize.x));
            float headHeight=head==null?0:Math.Min((head.points[3]-head.points[0]).magnitude,
                width*headSize.y/Math.Max(1,headSize.x));
            float caps=tailHeight+headHeight;
            if(caps>length&&caps>0) {tailHeight*=length/caps;headHeight*=length/caps;}
            void Slice(GmlDraw command,float top,float bottom)
            {
                if(command==null) return;
                command.points=new[] {origin+direction*top,origin+across+direction*top,
                    origin+across+direction*bottom,origin+direction*bottom};
                command.skinHoldStitched=true;
            }
            Slice(tail,0,tailHeight);
            // Both caps can have transparent padding; connect beneath their centres.
            Slice(body,tailHeight/2,Math.Max(tailHeight/2,length-headHeight/2));
            Slice(head,Math.Max(tailHeight,length-headHeight),length);
        }
        public static int HitLane(Note note, bool mirror) =>
            mirror ? note.Wide ? 2 - note.lane : 3 - note.lane : note.lane;
        public static float HitX(Note note, bool mirror)
        {
            int lane = HitLane(note,mirror);
            return note.Wide ? 137 + lane * 23 : 126 + lane * 23;
        }
        public static GmlDraw JudgementLine(GmlDraw track,double targetY,Vector2 image)
        {
            float height=93*image.y/Math.Max(1,image.x);
            var origin=track.points[0];
            var horizontal=(track.points[1]-origin)/320;
            var vertical=(track.points[3]-origin)/180;
            var top=origin+horizontal*114+vertical*((float)targetY-height/2);
            var line=track.Copy();
            line.texture="osu-judgement-line"; line.owner="osu-judgement-line";
            line.color=Color.white;line.colors=null;
            line.points=new[] {top,top+horizontal*93,top+horizontal*93+vertical*height,top+vertical*height};
            line.uv=new Rect(0,0,1,1);
            return line;
        }
        public static bool UsesSkinNote(string name, int lane) => lane >= 0 && lane < 4 &&
            name != null && name.StartsWith("sp_note_", StringComparison.Ordinal) &&
            !name.Contains("bumper") && !name.Contains("mine") && !name.Contains("timing");
        public static Vector2 Fit(Vector2 image, Vector2 bounds)
        {
            float scale = Math.Min(bounds.x / Math.Max(1, image.x), bounds.y / Math.Max(1, image.y));
            return new Vector2(image.x * scale, image.y * scale);
        }
        public static BitmapGlyph[] ComboMetrics(BitmapGlyph[] original, Vector2 sourceSize, float overlap)
        {
            var digits = original.Where(glyph => glyph.character >= '0' && glyph.character <= '9').ToArray();
            Vector2 size = Fit(sourceSize, new Vector2(digits.Max(glyph=>glyph.width), digits.Max(glyph=>glyph.height))*ComboScale);
            int width = Math.Max(1, (int)Math.Round(size.x)), height = Math.Max(1, (int)Math.Round(size.y));
            int advance = Math.Max(width, width + 1 - (int)Math.Round(overlap * height / Math.Max(1, sourceSize.y)));
            return original.Select(glyph => {
                if (glyph.character < '0' || glyph.character > '9') return glyph;
                glyph.width=width; glyph.height=height; glyph.advance=advance; glyph.offset=0;
                return glyph;
            }).ToArray();
        }
        static readonly string[] labels = {"A.CRITICAL", "CRITICAL", "GREAT", "GOOD", "FAILED"};
        public static int JudgementFrame(string text)
        {
            for (int i = 0; i < labels.Length; i++)
                if (text == labels[i] || text != null && text.StartsWith(labels[i] + " ", StringComparison.Ordinal)) return i + 1;
            return 0;
        }
        public static GmlDraw[] TextJudgement(GmlDraw source, Vector2 textureSize, float textHeight, float suffixWidth)
        {
            int judge = JudgementFrame(source.text);
            if (judge == 0) return new[] {source};
            string suffix = source.text.Substring(labels[judge-1].Length).TrimStart();
            Vector2 size = Fit(textureSize, new Vector2(60, textHeight)) * JudgementScale;
            float gap = suffix.Length == 0 ? 0 : 2;
            float total = (size.x + gap + suffixWidth*JudgementScale) * source.scale.x;
            float left = source.points[0].x - (source.alignment == 1 ? total / 2 : source.alignment == 2 ? total : 0);
            float top = source.points[0].y + (textHeight - size.y) * source.scale.y / 2;
            var image = source.Copy();
            image.kind="sprite"; image.text=null; image.texture="osu-judgement:"+judge;
            image.color=new Color(1,1,1,source.color.a); image.colors=null;
            image.uv=new Rect(0,0,1,1);
            float width=size.x*source.scale.x, height=size.y*source.scale.y;
            image.points=new[] {new Vector2(left,top),new Vector2(left+width,top),
                new Vector2(left+width,top+height),new Vector2(left,top+height)};
            if (suffix.Length == 0) return new[] {image};
            var count = source.Copy();
            count.text=suffix; count.alignment=0;
            count.scale=source.scale*JudgementScale;
            count.points=new[] {new Vector2(left+width+gap*source.scale.x,
                source.points[0].y+textHeight*(1-JudgementScale)*source.scale.y/2)};
            return new[] {image,count};
        }
        public static Vector2[] FitQuad(Vector2[] points, Vector2 textureSize, float scale = 1)
        {
            var horizontal=points[1]-points[0];
            var vertical=points[3]-points[0];
            var size=Fit(textureSize,new Vector2(horizontal.magnitude,vertical.magnitude)) * scale;
            var dx=horizontal*size.x/Math.Max(.001f,horizontal.magnitude)/2;
            var dy=vertical*size.y/Math.Max(.001f,vertical.magnitude)/2;
            var center=(points[0]+points[2])/2;
            return new[] {center-dx-dy,center+dx-dy,center+dx+dy,center-dx+dy};
        }
        public static float FlashAlpha(double age, double duration)
        {
            if (duration <= 0 || age < 0 || age >= duration) return 0;
            double fade = Math.Min(.06, duration * .25);
            return HitOpacity * (float)Math.Min(1, (duration - age) / fade);
        }
        public static bool IsOriginalPress(GmlDraw command) => command.owner=="o_pressindicator" &&
            ((command.texture?.StartsWith("sp_pressindicator_iidxstyle",StringComparison.Ordinal)??false) ||
                command.texture=="osu-presslight");
        public static GmlDraw PressCommand(float center, float width, float bottom, Vector2 imageSize,
            Color tint, float opacity, float amount, float heightScale, double frame, double depth)
        {
            if(amount<=0 || heightScale<=0 || width<=0 || imageSize.x<=0 || imageSize.y<=0) return null;
            amount=Math.Min(1,amount);
            float left=center-width/2, height=width*imageSize.y/imageSize.x*Math.Min(1,heightScale);
            return new GmlDraw {kind="sprite",texture="osu-presslight",owner="osu-column-light",
                frame=frame,depth=depth,color=new Color(tint.r,tint.g,tint.b,
                    tint.a*Math.Max(0,Math.Min(1,opacity))*amount),
                points=new[] {new Vector2(left,bottom-height),new Vector2(left+width,bottom-height),
                    new Vector2(left+width,bottom),new Vector2(left,bottom)},
                blendSource=(int)UnityEngine.Rendering.BlendMode.SrcAlpha,
                blendDestination=(int)UnityEngine.Rendering.BlendMode.One};
        }
    }
}
