using System;
using System.Linq;
using UnityEngine;
using VividUnity;

public static class VerifyOsuSkinLayout
{
    static int checks;
    static void Check(bool value,string message)
    {
        checks++;
        if(!value) throw new Exception(message);
    }
    static bool Close(float a,float b)=>Math.Abs(a-b)<.001;
    static GmlDraw Piece(float top,float bottom)=>new GmlDraw {points=new[] {
        new Vector2(115,top),new Vector2(137,top),new Vector2(137,bottom),new Vector2(115,bottom)}};
    static bool Same(Vector2 a,Vector2 b)=>(a-b).magnitude<.001f;
    public static void Main()
    {
        var column=OsuSkinLayout.ColumnColor("29,21,36,230");
        Check(Close(column.r,29f/255)&&Close(column.g,21f/255)&&Close(column.b,36f/255)&&
            Close(column.a,1),"Skin column color must retain RGB and use legacy doubled alpha.");
        Check(Close(OsuSkinLayout.ColumnColor("1,2,3,64").a,128f/255),"Translucent column alpha.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(256,256),62,62,22),new Vector2(44,44)),
            "Single-lane lighting uses twice the adapted size for visibility.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(128,128),62,62,22),new Vector2(44,44)),
            "Different source image resolutions must not change the adapted effect size.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,210),70,40,22),new Vector2(44f*40/70,44f*40/70)),
            "Fenger lighting width must retain its ratio to the adapted lane.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(420,420),70,40,22),new Vector2(44f*40/70,44f*40/70)),
            "High-resolution effect variants must keep the same displayed size.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,105),70,20,22),new Vector2(44f*20/70,22f*20/70)),
            "Per-lane lighting widths must preserve image aspect.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,210),70,40,45,true),new Vector2(45f*40/70,45f*40/70)),
            "LR lighting retains its previous size and follows the adapted wide lane.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,210),70,40,44),
            OsuSkinLayout.EffectSize(new Vector2(210,210),70,40,22)*2),
            "Changing actual lane width must scale the entire effect proportionally.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,210),70,0,22),new Vector2(44,44)),
            "Missing effect width uses the adapted lane width.");
        var holdSize=OsuSkinLayout.EffectSize(new Vector2(210,105),70,40,22,false,true);
        Check(Same(holdSize,new Vector2(22f*40/70,11f*40/70)),
            "Sustained hold particles preserve aspect without the tap enlargement.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,105),70,40,44,false,true),holdSize*2),
            "Hold particles follow the adapted lane width.");
        Check(Same(OsuSkinLayout.EffectSize(new Vector2(210,210),70,140,22,false,true),new Vector2(22,22)),
            "Oversized hold lighting stays within its lane.");
        Check(OsuSkinLayout.EffectSize(Vector2.zero,70,40,22)==Vector2.zero&&
            OsuSkinLayout.EffectSize(new Vector2(210,210),70,40,0)==Vector2.zero,
            "Missing texture or hidden lane must not produce invalid effect geometry.");
        var track=new GmlDraw {texture="sp_laneOverlay",depth=200,color=Color.white,points=new[] {
            new Vector2(0,0),new Vector2(320,0),new Vector2(320,180),new Vector2(0,180)}};
        var judgementLine=OsuSkinLayout.JudgementLine(track,144,new Vector2(420,50));
        Check(Close(judgementLine.points[1].x-judgementLine.points[0].x,93)&&
            Close(judgementLine.points[3].y-judgementLine.points[0].y,93f*50/420),
            "Skin judgement line must preserve image aspect instead of collapsing to one pixel.");
        Check(Close((judgementLine.points[0].y+judgementLine.points[2].y)/2,144)&&
            judgementLine.depth==200,"Skin hint must align with the hit line behind notes.");
        var movedLine=OsuSkinLayout.JudgementLine(track,120,new Vector2(420,50));
        Check(Close((movedLine.points[0].y+movedLine.points[2].y)/2,120),
            "Skin judgement line must follow chart-driven target changes.");
        var hiddenTrack=track.Copy();hiddenTrack.color=new Color(1,1,1,0);
        hiddenTrack.colors=new[] {Color.clear,Color.clear,Color.clear,Color.clear};
        var visibleLine=OsuSkinLayout.JudgementLine(hiddenTrack,144,new Vector2(420,50));
        Check(visibleLine.color.a==1 && visibleLine.colors==null,
            "Skin judgement line must not inherit the upper gameplay layer's hidden alpha.");
        foreach(bool rotated in new[] {false,true})
        foreach(bool held in new[] {false,true})
        foreach(float span in new[] {60f,2f}) {
            var tail=Piece(20,27);
            var body=Piece(23,20+span-(held?0:3));
            var head=held?null:Piece(20+span-7,20+span);
            Func<Vector2,Vector2> transform=p=>rotated?new Vector2(300-p.y,40+p.x):p;
            foreach(var part in new[] {tail,body,head}.Where(p=>p!=null))
                part.points=part.points.Select(transform).ToArray();
            var start=tail.points[0];
            var end=(head??body).points[3];
            OsuSkinLayout.StitchHold(body,head,tail,new Vector2(498,40),new Vector2(498,40));
            Check(Same(tail.points[0],start)&&Same((head??body).points[3],end),"Hold outer endpoints must remain fixed.");
            Check(Same((tail.points[0]+tail.points[3])/2,body.points[0])&&
                Same((tail.points[1]+tail.points[2])/2,body.points[1]),
                "Hold body must reach the tail centre beneath its transparent padding.");
            if(head!=null)
                Check(Same(body.points[3],(head.points[0]+head.points[3])/2)&&
                    Same(body.points[2],(head.points[1]+head.points[2])/2),
                    "Hold body must reach the head centre beneath its transparent padding.");
            Check(Vector2.Dot(body.points[3]-body.points[0],tail.points[3]-tail.points[0])>=0,
                "Short hold body must not invert.");
            if(span==60)
                Check(Close((tail.points[3]-tail.points[0]).magnitude,22f*40/498),
                    "Hold caps must preserve skin image aspect.");
            var saved=body.points.ToArray();
            OsuSkinLayout.StitchHold(body,head,tail,new Vector2(498,40),new Vector2(498,40));
            Check(body.points.SequenceEqual(saved),"Cached hold stitching must be idempotent.");
        }
        var original=Enumerable.Range(0,10).Select(i=>new BitmapGlyph {
            character='0'+i,x=10+i*32,y=40,width=i==1?13:15,height=16,advance=i==1?6:8
        }).Concat(new[] {new BitmapGlyph {character='%',x=167,y=8,width=19,height=18,advance=12}}).ToArray();
        var metrics=OsuSkinLayout.ComboMetrics(original,new Vector2(76,107),0);
        foreach(var glyph in metrics.Where(g=>g.character>='0'&&g.character<='9')) {
            Check(glyph.advance>glyph.width,"Skin digits overlap.");
            Check(glyph.width==8&&glyph.height==11,"Combo digits use the reduced height and preserve proportions.");
            Check(Math.Abs(glyph.width/(float)glyph.height-76f/107)<.04,"Digit aspect changed.");
        }
        Check(metrics.Last().character=='%' && metrics.Last().advance==12,"Non-digit metrics must remain.");
        Check(OsuSkinLayout.UsesSkinNote("sp_note_chip_normal",0),"Regular note skin disabled.");
        Check(!OsuSkinLayout.UsesSkinNote("sp_note_bumper_normal",4),"LR texture must remain original.");
        Check(!OsuSkinLayout.UsesSkinNote("sp_note_bumper_normal",5),"Middle LR texture must remain original.");
        Check(!OsuSkinLayout.UsesSkinNote("sp_note_bumper_normal",6),"Right LR texture must remain original.");
        Check(!OsuSkinLayout.UsesSkinNote("sp_note_chip_mine_normal",0),"Original mine retained.");
        foreach(string cover in new[] {"sp_holdnote_overlay","sp_holdnote_overlay_stargazers","sp_holdnote_overlay_stopmotion"})
            Check(OsuSkinLayout.IsBottomCover(cover),"Original bottom cover must not obscure the skin: "+cover);
        Check(!OsuSkinLayout.IsBottomCover("sp_note_hold_normal"),"Hold notes are not bottom covers.");
        Check(!OsuSkinLayout.IsBottomCover(null),"Missing sprite is not a bottom cover.");
        foreach(bool rotated in new[] {false,true}) {
            var points=Piece(80,87).points;
            if(rotated) points=points.Select(p=>new Vector2(300-p.y,40+p.x)).ToArray();
            var sized=OsuSkinLayout.NoteQuad(points,new Vector2(150,150));
            Check(Close((sized[1]-sized[0]).magnitude,22) &&
                Close((sized[3]-sized[0]).magnitude,22),"Square skin canvas keeps its aspect.");
            Check(Same((sized[0]+sized[2])/2,(points[0]+points[2])/2),"Skin note centre follows original chart.");
        }
        var stage=OsuSkinLayout.StageRect(126,22,80,144,430,new Vector2(260,1536),true);
        var lowStage=OsuSkinLayout.StageRect(126,22,80,144,430,new Vector2(130,768),false);
        Check(Close(stage.height,132) && Close(stage.yMax,157.75f),"Full-height keys align to the skin hit position.");
        Check(stage==lowStage,"High-resolution keys keep the same geometry.");
        foreach(int orientation in new[] {0,1,2})
        foreach(float length in new[] {3f,80f}) {
            var tail=Piece(20,27);
            var body=Piece(23,20+length-3);
            var head=Piece(20+length-7,20+length);
            foreach(var piece in new[] {tail,body,head})
                piece.points=piece.points.Select(p=>orientation==1?new Vector2(300-p.y,40+p.x):
                    orientation==2?new Vector2(p.x,180-p.y):p).ToArray();
            head.points=OsuSkinLayout.NoteQuad(head.points,new Vector2(150,150));
            tail.points=OsuSkinLayout.NoteQuad(tail.points,new Vector2(150,150));
            OsuSkinLayout.StitchHold(body,head,tail,new Vector2(150,150),new Vector2(150,150));
            Check(Same((tail.points[0]+tail.points[3])/2,body.points[0])&&
                Same((tail.points[1]+tail.points[2])/2,body.points[1])&&
                Same(body.points[3],(head.points[0]+head.points[3])/2)&&
                Same(body.points[2],(head.points[1]+head.points[2])/2),
                "Both padded hold caps connect at their centres under rotation, reverse scroll and short durations.");
            if(length==80) Check(Close((head.points[3]-head.points[0]).magnitude,22),
                "New Era hold cap keeps its full canvas aspect.");
        }
        foreach (bool mirror in new[] {false,true}) {
            for(int lane=0;lane<3;lane++)
            {
                Check(OsuSkinLayout.HitLane(new Note {kind=1,lane=lane},mirror)==(mirror?2-lane:lane),
                    "LR lighting must retain its explicit lane under mirror.");
                Check(OsuSkinLayout.HitX(new Note {kind=1,lane=lane},mirror)==137+(mirror?2-lane:lane)*23,
                    "LR skin effect must use original wide-note hit centre, including mirror.");
            }
            for(int lane=0;lane<4;lane++)
                Check(OsuSkinLayout.HitX(new Note {kind=0,lane=lane},mirror)==126+(mirror?3-lane:lane)*23,
                    "Regular skin effect centre.");
        }
        string[] labels={"A.CRITICAL","CRITICAL","GREAT","GOOD","FAILED"};
        for(int i=0;i<labels.Length;i++) {
            Check(OsuSkinLayout.JudgementFrame(labels[i]+" 123")==i+1,"Text judgement mapping.");
            var source=new GmlDraw {kind="text",owner="obj_judgement_display",text=labels[i]+" 123",
                alignment=1,phase=73,depth=-380,target="surface:1",color=new Color(1,0,0,.4f),
                points=new[] {new Vector2(160,150)}};
            var result=OsuSkinLayout.TextJudgement(source,new Vector2(228,60),10,18);
            Check(result.Length==2&&result[0].kind=="sprite"&&result[0].texture=="osu-judgement:"+(i+1),
                "Text path must generate skin plate.");
            Check(result[1].text=="123"&&result[1].alignment==0,"Keep inline combo.");
            Check(Close(result[0].color.a,.4f)&&result[0].color.r==1&&result[0].color.g==1,
                "Keep alpha and original skin colors.");
            Check(result.All(command=>command.target=="surface:1"&&command.phase==73&&command.depth==-380),
                "Keep original draw target, phase and depth.");
            Check(Same(result[1].scale,source.scale*.5f),"Inline judgement count must shrink with the plate.");
            float left=result[0].points[0].x,right=result[1].points[0].x+9;
            Check(Close((left+right)/2,160)&&Close((result[0].points[0].y+result[0].points[2].y)/2,155),
                "Smaller skin judgement must retain horizontal and vertical centre.");
            Check(Close(result[0].points[2].y-result[0].points[1].y,5),"Text judgement reduced to 50 percent.");
            Check(Close((result[0].points[1].x-result[0].points[0].x)/
                (result[0].points[2].y-result[0].points[1].y),228f/60),"Judgement aspect.");
            Check(source.kind=="text"&&source.text==labels[i]+" 123","Keep source command intact.");
        }
        var quad=new[] {new Vector2(130,24),new Vector2(190,24),new Vector2(190,32),new Vector2(130,32)};
        var fitted=OsuSkinLayout.FitQuad(quad,new Vector2(228,60),OsuSkinLayout.JudgementScale);
        Check(Close((fitted[0].x+fitted[2].x)/2,160)&&Close((fitted[0].y+fitted[2].y)/2,28),
            "Image judgement must keep original centre.");
        Check(Close(fitted[1].x-fitted[0].x,15.2f)&&Close(fitted[2].y-fitted[1].y,4),
            "Image judgement must shrink to 50 percent and preserve aspect.");
        Check(Close(OsuSkinLayout.FlashAlpha(0,.267),.8f),"Requested 80 percent hit opacity.");
        Check(Close(OsuSkinLayout.FlashAlpha(.13,.267),.8f),"Main animation frames retain 80 percent opacity.");
        Check(OsuSkinLayout.FlashAlpha(.24,.267)>0&&OsuSkinLayout.FlashAlpha(.24,.267)<.8f,
            "Only the animation ending should fade.");
        Check(OsuSkinLayout.FlashAlpha(.26,.267)<OsuSkinLayout.FlashAlpha(.24,.267),
            "Final fade must be continuous.");
        Check(OsuSkinLayout.FlashAlpha(.3,.267)==0,"Flash ends cleanly.");
        Check(OsuSkinLayout.FlashAlpha(0,0)==0&&OsuSkinLayout.FlashAlpha(-.01,.267)==0,
            "Inactive flash must not render.");
        var state=new OsuSkinPress();
        Check(state.Sample(0)==0,"Unpressed lanes start invisible.");
        state.Set(true,10);
        Check(state.Height(10)==0&&Close(state.Height(10.04),.5f)&&state.Height(10.08)==1,
            "Press height must extend from the bottom over 80 ms.");
        Check(state.Sample(10)==1&&state.Sample(10.04)==1&&state.Sample(15)==1,
            "Stage light retains its skin brightness while extending.");
        state.Set(false,15);
        Check(state.Sample(15)==1 && Close(state.Sample(15.125),.5f),"Release fades linearly over 250 ms.");
        state.Set(false,15.125);
        Check(Close(state.Sample(15.2),.2f) && state.Sample(15.25)==0,"Unchanged input must not restart release.");
        state.Set(true,16);
        float beforeRelease=state.Height(16.01);
        state.Set(false,16.01);
        Check(Close(state.Height(16.01),beforeRelease),"Quick release must preserve current extension.");
        float beforeRepress=state.Height(16.02);
        state.Set(true,16.02);
        Check(Close(state.Height(16.02),beforeRepress)&&state.Height(16.1)>.999f,
            "Quick repress extends from the current height without a geometry jump.");
        state.Reset();
        Check(state.Sample(0)==0,"Restart clears prior press and release state.");
        var other=new OsuSkinPress();
        state.Set(true,1);
        Check(other.Sample(1)==0,"Lane press state must be independent.");
        Check(OsuSkinLayout.IsOriginalPress(new GmlDraw {owner="o_pressindicator",texture="sp_pressindicator_iidxstyle"}) &&
            OsuSkinLayout.IsOriginalPress(new GmlDraw {owner="o_pressindicator",texture="sp_pressindicator_iidxstyle_allison"}),
            "Both original beam styles must be suppressed under osu skins.");
        Check(!OsuSkinLayout.IsOriginalPress(new GmlDraw {owner="o_pressindicator",texture="osu-key:0"}),
            "Skin key-down images must remain available.");
        var tint=OsuSkinLayout.ColumnColor("255,209,209,150",false);
        var pressed=OsuSkinLayout.PressCommand(126,22,144,new Vector2(128,1280),tint,.5f,1,1,12,151.5);
        Check(pressed.texture=="osu-presslight"&&pressed.owner=="osu-column-light"&&
            pressed.blendDestination==(int)UnityEngine.Rendering.BlendMode.One,
            "osu column light uses additive blending so dark Arcaea artwork illuminates the track.");
        Check(Close(pressed.color.a,.5f*150/255)&&Close(pressed.color.g,209f/255),
            "Press light uses skin tint and alpha plus the lane opacity setting.");
        Check(Same(pressed.points[3],new Vector2(115,144))&&Same(pressed.points[2],new Vector2(137,144)),
            "Skin press light keeps its original bottom and lane alignment.");
        Check(Close((pressed.points[3]-pressed.points[0]).magnitude,220)&&pressed.frame==12,
            "Uncropped stage light retains its aspect and configured animation frame.");
        var attacking=OsuSkinLayout.PressCommand(126,22,144,new Vector2(128,1280),tint,.5f,1,.5f,12,151.5);
        Check(Close(attacking.color.a,pressed.color.a)&&
            Close((attacking.points[3]-attacking.points[0]).magnitude,110)&&
            Same(attacking.points[3],pressed.points[3])&&Same(attacking.points[2],pressed.points[2]),
            "Mid-attack stretches vertically from the fixed bottom without dimming the skin.");
        var fading=OsuSkinLayout.PressCommand(126,22,144,new Vector2(128,1280),tint,.5f,.5f,.5f,12,151.5);
        Check(Close((fading.points[3]-fading.points[0]).magnitude,110)&&
            Close((fading.points[1]-fading.points[0]).magnitude,22),
            "osu release shrinks height while retaining full column width.");
        Check(Close(fading.color.a,pressed.color.a/2)&&Same(fading.points[3],pressed.points[3])&&
            fading.depth>151,"Release keeps the judgement-line anchor and remains behind notes.");
        Check(OsuSkinLayout.PressCommand(126,22,144,new Vector2(128,1280),tint,.5f,0,0,12,151.5)==null,
            "Finished release produces no draw command.");
        Console.WriteLine("PASS: "+checks+" skin typography, original LR, text judgement and press-light checks.");
    }
}
