using System;
using VividUnity;

public static class ShopStateVerification
{
    static int checks;
    static void Check(bool ok, string message) { checks++; if (!ok) throw new Exception(message); }
    static void Near(double value,double expected,string message) => Check(Math.Abs(value-expected)<.000001,message);
    public static void Main()
    {
        try {
            var clicker = new ToriClicker();
            Near(clicker.Power,10,"initial pet power");
            Near(clicker.Multiplier,1,"initial multiplier");
            Near(clicker.PowerRequired,1000,"source first power threshold");
            Near(clicker.MultiRequired,100,"source first multiplier threshold");
            clicker.Pet();
            Near(clicker.score,10,"manual pet score");
            Near(clicker.clicks,1,"manual pet count");
            for (int i=0;i<60;i++) clicker.Pet(true);
            Near(clicker.score,70,"source 60 held ticks, rounded per tick");
            Near(clicker.clicks,1,"held score does not invent manual clicks");
            Near(clicker.Donate(false,100,25),25,"points capped by wallet");
            Near(clicker.powerExp,26,"donation added");
            Near(clicker.Donate(false,-100,100),0,"negative donation rejected");
            Near(clicker.Donate(false,100000,100000),974,"donation capped at threshold");
            Check(clicker.powerLevel==2,"power level advanced");
            Near(clicker.powerExp,0,"power experience reset");
            Near(clicker.Donate(true,100000,100000),99,"battery required from initial experience");
            Check(clicker.multiLevel==2,"multiplier level advanced");
            Near(clicker.multiExp,0,"multiplier experience reset");
            Check(!clicker.Ascend(),"insufficient ascension score rejected");
            clicker.score = clicker.AscensionCost;
            double power = clicker.Power, multi = clicker.Multiplier;
            Check(clicker.Ascend(),"ascension permitted at exact cost");
            Near(clicker.score,0,"ascension score spent");
            Near(clicker.Power,power*2,"ascension doubles pet power");
            Near(clicker.Multiplier,multi*2,"ascension doubles multiplier");
            Check(clicker.powerLevel==2 && clicker.multiLevel==2,"ascension preserves source upgrade levels");
            for (int level=1;level<=25;level++) {
                clicker.powerLevel=clicker.multiLevel=level;
                Near(clicker.PowerRequired,ToriClicker.Round(1000*Math.Min(level,9)+Math.Pow(level,2.5)-1),"power threshold "+level);
                Near(clicker.MultiRequired,ToriClicker.Round(100*Math.Min(level,9)+Math.Pow(level,2.2)-1),"multiplier threshold "+level);
            }
            Console.WriteLine("PASS: "+checks+" shop/clicker state assertions, no game/Unity launch.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: "+error); Environment.ExitCode=1; }
    }
}
