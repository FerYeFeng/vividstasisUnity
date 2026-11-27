using System;
using System.Linq;
using VividUnity;

public static class VerifyWorldcrossPresentation
{
    static int assertions;
    static void Check(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }
    static void Near(double value,double expected,string message) => Check(Math.Abs(value-expected)<.000001,message);
    public static void Main()
    {
        Check(WorldcrossPresentation.WrapTitle("one two three",7,s=>s.Length)=="one two\nthree","original word wrapping");
        Check(WorldcrossPresentation.WrapTitle("abcdefghij",4,s=>s.Length)=="abcd\nefgh\nij","long unspaced titles remain inside panel");
        Check(WorldcrossPresentation.WrapTitle("\u4e00\u4e8c\u4e09\u56db\u4e94",2,s=>s.Length)=="\u4e00\u4e8c\n\u4e09\u56db\n\u4e94","CJK titles wrap without spaces");
        Check(WorldcrossPresentation.WrapTitle("one\ntwo",20,s=>s.Length)=="one\ntwo","title keeps explicit line breaks");
        Check(WorldcrossPresentation.WrapTitle("a\u0301b\u0301",2,s=>new System.Globalization.StringInfo(s).LengthInTextElements)=="a\u0301b\u0301","combining characters stay intact");
        Check(WorldcrossPresentation.WrapTitle("\ud83d\ude00\ud83d\ude01",1,s=>new System.Globalization.StringInfo(s).LengthInTextElements)=="\ud83d\ude00\n\ud83d\ude01","surrogate pairs stay intact");
        Near(WorldcrossPresentation.MemberScrollY(0),25,"member list preserves original negative parent offset");
        for (int i=0;i<8;i++)
            Near(25-WorldcrossPresentation.MemberScrollY(35)+25+35*i,25+35*i-35,
                "scrolled member "+i+" matches original room coordinates");
        Near(WorldcrossPresentation.StickerAlpha(0),0,"sticker starts transparent");
        Near(WorldcrossPresentation.StickerAlpha(.5),1,"sticker reaches full opacity");
        Near(WorldcrossPresentation.StickerAlpha(1),1,"sticker stays opaque until original frame-60 expiry");
        Near(WorldcrossPresentation.StickerAlpha(1.25),.96875,"original EaseInExpo outgoing alpha");
        Near(WorldcrossPresentation.StickerAlpha(1.5),0,"sticker finishes transparent");
        Near(WorldcrossPresentation.StickerScale(0),0,"sticker starts at zero scale");
        Check(WorldcrossPresentation.StickerScale(.3)>1,"original EaseOutBack overshoots");
        Near(WorldcrossPresentation.StickerScale(.5),1,"sticker settles at full scale");
        Near(WorldcrossPresentation.TrayY(179,true,0),179,"tray starts at actual position");
        Near(WorldcrossPresentation.TrayY(179,true,.375),130.5625,"tray uses original Expo easing");
        Near(WorldcrossPresentation.TrayY(179,true,.75),129,"tray opens fully after 750ms");
        Near(WorldcrossPresentation.TrayY(129,false,.75),179,"tray closes fully after 750ms");
        byte[] pixels={255,0,0,255,0,255,0,128,0,0,255,64,255,255,0,0};
        var flipped=WorldcrossPresentation.AvatarPixels(2,2,pixels);
        Check(flipped.Take(8).SequenceEqual(pixels.Skip(8)) &&
            flipped.Skip(8).SequenceEqual(pixels.Take(8)),"Steam RGBA rows flip without channel/alpha corruption");
        Check(WorldcrossPresentation.AvatarPixels(2,2,flipped).SequenceEqual(pixels),"avatar flip is reversible");
        bool rejected=false;
        try { WorldcrossPresentation.AvatarPixels(2,2,new byte[8]); }
        catch (ArgumentException) { rejected=true; }
        Check(rejected,"reject incomplete avatar buffers");
        Console.WriteLine("PASS: "+assertions+" Worldcross geometry, original animation and avatar pixel assertions.");
    }
}
