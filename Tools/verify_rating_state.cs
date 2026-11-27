using System;
using System.Collections.Generic;
using VividUnity;

public static class RatingStateVerification
{
    static int checks;
    static void Check(bool ok,string name) { checks++; if (!ok) throw new Exception(name); }
    static void Near(double value,double expected,string name) => Check(Math.Abs(value-expected)<.000001,name);
    public static void Main()
    {
        try {
            Near(RatingState.Normal(599999,12,0),0,"below rating minimum");
            Near(RatingState.Normal(600000,12,0),5.5,"rating minimum");
            Near(RatingState.Normal(950000,12,0),12.5,"950000 boundary");
            Near(RatingState.Normal(980000,12,0),13,"980000 boundary");
            Near(RatingState.Normal(1000000,12,0),14,"1000000 boundary");
            Near(RatingState.Normal(1008000,12,0),14.8,"1008000 cap");
            Near(RatingState.Normal(1010000,12,2),15,"lamp addition");
            Near(RatingState.Normal(1008000,12.25,0),15.1,"source half-up constant");
            foreach (var pair in new[] { new[]{.8,.25},new[]{.9,.5},new[]{.93,.7},new[]{.96,.85},new[]{.98,.95},new[]{.99,.98},new[]{1d,1d} })
                Near(RatingState.Ex(pair[0],9),pair[1],"EX boundary "+pair[0]);
            Near(RatingState.Ex(.799999,9),0,"EX below minimum");
            var empty = RatingState.Calculate(new RatingRecord[0]);
            Near(empty.Total,0,"empty profile has no fabricated rating");
            var rows = new List<RatingRecord>();
            for (int song=0;song<40;song++) for (int diff=0;diff<4;diff++)
                rows.Add(new RatingRecord { songId="song"+song,title="Song "+song,originalId=song,difficultyIndex=diff,
                    score=1010000,constant=12,lamp=2,exScore=300,exPercent=1 });
            var summary = RatingState.Calculate(rows);
            Check(summary.best30.Length==30 && summary.ex10.Length==10,"original top list caps");
            Near(summary.normal,15000,"normal average uses fixed 30 denominator");
            Near(summary.extra,1330,"source EX constant scaling");
            double completion = Math.Pow(15,1.7005483074552052)*10;
            Near(summary.completion,completion,"highest chart completion propagates");
            Check(summary.best30[0].record.originalId==0 && summary.best30[0].record.difficultyIndex==3,"source sort tie order");
            var one = RatingState.Calculate(new[] { rows[0] });
            Near(one.normal,500,"one record still divides by 30");
            Near(one.extra,133,"one EX record still divides by 10");
            Near(one.completion,completion/3,"opening completion receives only one difficulty share");
            var banned = RatingState.Calculate(new[] { new RatingRecord { songId="plaudite",score=1010000,constant=20,exPercent=1 } });
            Near(banned.Total,0,"original special chart excluded");
            Near(RatingState.Calculate(new[] { new RatingRecord { songId="tutorial",title="Chart-specific title",
                baseTitle="Tutorial",score=1010000,constant=0 } }).completion,0,"completion uses original base song title");
            Check(RatingState.IndividualFont(4.9)==1 && RatingState.IndividualFont(5)==2,
                "individual rating font thresholds differ from profile");
            Check(RatingState.IndividualFont(17.99)==10 && RatingState.IndividualFont(18)==11,"individual high rating fonts");
            var catalog = new Catalog { songs=new[] { new Song { id="key-test",title="Song",charts=new[] {
                new ChartInfo { difficulty="OPENING",constant=3 },new ChartInfo { difficulty="ENCORE",
                    constant=12,title="Variant" }
            } } } };
            var selection = new SelectionData { songs=new[] { new SelectionSong { id="key-test",
                title="Original Song",originalId=42,backstage=true } } };
            var integerKeys = new HashSet<string>();
            var realKeys = new HashSet<string>();
            var mapped = RatingProfile.Read(catalog,selection,key => { integerKeys.Add(key); return key.EndsWith(".lamp") ? 2 : 980000; },
                key => { realKeys.Add(key); return .99f; });
            Check(mapped.Length==2 && mapped[0].difficultyIndex==0 && mapped[1].difficultyIndex==3,
                "catalog uppercase difficulty values map to source difficulty indices");
            Check(mapped[1].title=="Variant" && mapped[1].baseTitle=="Original Song" && mapped[1].backstage,
                "chart title overrides preserve completion title and backstage color");
            Check(mapped[0].originalId==42 && mapped[1].exScore==980000 && mapped[1].lamp==2,"score record fields are independent");
            Check(integerKeys.Contains("score.key-test.ENCORE") && integerKeys.Contains("score.key-test.OPENING.ex") &&
                realKeys.Contains("score.key-test.ENCORE.exPercent"),"read actual existing score key casing and suffixes");
            var leaders = new List<RatingLeaderboardEntry>();
            RatingLeaderboard.Append(leaders,new[] {
                new RatingLeaderboardEntry { user=4,score=22501,timestamp=0 },
                new RatingLeaderboardEntry { user=5,score=21000,timestamp=0 },
                new RatingLeaderboardEntry { user=1,score=20000,timestamp=2 },
                new RatingLeaderboardEntry { user=2,score=20000,timestamp=1 },
                new RatingLeaderboardEntry { user=3,score=19000,timestamp=0 },
            },22500,new HashSet<ulong> { 5 });
            Check(leaders.Count==3 && leaders[0].user==2 && leaders[1].user==1,"original leaderboard filtering and tie timestamps");
            Check(leaders[0].rank==1 && leaders[1].rank==1 && leaders[2].rank==3,"original competition ranks after filtering");
            RatingLeaderboard.Append(leaders,new[] { new RatingLeaderboardEntry { user=8,score=19000,timestamp=0 },
                new RatingLeaderboardEntry { user=9,score=18000,timestamp=0 } },22500,null);
            Check(leaders[2].user==8 && leaders[2].rank==3 && leaders[4].rank==5,"pagination preserves ties and user-id tie sorting");
            Check(OriginalRatingWindow.ExGrade(.99)==6 && OriginalRatingWindow.ExGrade(1)==7 &&
                OriginalRatingWindow.ExGrade(.799)==0,"original EX star frames");
            Console.WriteLine("PASS: "+checks+" source rating assertions; no game or Unity launch.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: "+error); Environment.ExitCode=1; }
    }
}
