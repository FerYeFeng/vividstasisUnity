using System;
using System.Collections.Generic;
using System.Linq;
using VividUnity;

public static class ProfileVerification
{
    static int checks;
    static void Check(bool value,string name) { checks++; if (!value) throw new Exception(name); }
    static void Near(double value,double expected,string name) => Check(Math.Abs(value-expected)<.000001,name);
    public static void Main()
    {
        try
        {
            var data=new ProfileDefinition {
                eventNodeCount=2,freeEventNodes=new[]{0},storeSongs=new[]{9},storeOutfits=new[]{"outfit"},
                tablets=new[]{"tablet"},crystalCount=32,rpgSongs=new[]{42},
                miscFlags=new[]{new ProfileFlag {section="chapter1",key="lock"}},
                soundscanOrder=new[]{0},soundscanMaps=new[]{
                    new ProfileMap {id=0,section="ssv2",maximum=100,rewards=new[]{
                        new ProfileReward {requirement=50,type=5,amount=1000},
                        new ProfileReward {requirement=100,type=6,amount=100} }},
                    new ProfileMap {id=9,section="ssv2",maximum=100,rewards=new[]{
                        new ProfileReward {requirement=0,type=5,amount=99999} }}
                },
                legacyMaps=new[]{new ProfileMap {id=0,section="soundscan",maximum=100,rewards=new[]{
                    new ProfileReward {requirement=100,type=5,amount=2000} }}}
            };
            var values=new Dictionary<string,double>();
            var strings=new Dictionary<string,string>();
            Func<string,double> read=key => values.TryGetValue(key,out double value) ? value : 0;
            Func<string,string> text=key => strings.TryGetValue(key,out string value) ? value :
                values.ContainsKey(key) ? values[key].ToString() : "";
            var records=new[] {
                new RatingRecord {songId="s",title="Song",difficultyIndex=0,lamp=1},
                new RatingRecord {songId="s",title="Song",difficultyIndex=3,lamp=2},
                new RatingRecord {songId="t",baseTitle="Tutorial",title="Variant",difficultyIndex=2,lamp=2}
            };
            var zero=ProfileState.Calculate(data,records,read,text,false);
            Check(zero.charts.SequenceEqual(new[]{1,0,0,1}),"chart counts exclude tutorial and retain real difficulties");
            Check(zero.fullCombos.SequenceEqual(new[]{1,0,0,1}),"AC counts toward FC");
            Check(zero.allCriticals.SequenceEqual(new[]{0,0,0,1}),"FC does not count toward AC");
            Near(zero.mainCompletion,3d/82*100,"free node contributes to real zero-record completion");
            Near(zero.extraCompletion,0,"no invented collection completion");
            Near(zero.moneyCap,10000,"base money cap"); Near(zero.batteryCap,1000,"base battery cap");
            var unlocked=ProfileState.Calculate(data,records,read,text,true);
            Near(unlocked.mainCompletion,18d/82*100,"content unlock does not invent crystals or misc flags");
            Near(unlocked.extraCompletion,0,"content unlock does not invent grades or trophies");
            strings["profile.unlocked_event_nodes_v2"]="0,1,1,99";
            strings["betweenspace.crystals"]=string.Join(",",Enumerable.Range(0,32));
            foreach (string key in new[]{"shop.ul9","shop.portrait_outfit","betweenspace.tu_tablet",
                "betweenspace.su_42","chapter1.lock","tama.finalkey"}) values[key]=1;
            values["ssv2.map0progress"]=100;
            values["soundscan.map0progress"]=100;
            values["ssv2.map9progress"]=50000; values["ssv2.map9clears"]=3;
            values["ssv2.point_boost"]=70; values["ssv2.battery_boost"]=20;
            values["profile.scarlet_quest"]=4;
            values["betweenspace.sg_42_fin"]=0;
            for (int i=0;i<38;i++) values["fish.seen"+i]=1;
            var complete=ProfileState.Calculate(data,records,read,text,false);
            Near(complete.mainCompletion,100,"all real completion components and excluded crystal zero/thirty");
            Near(complete.extraCompletion,13,"original 5+5+1+1+1 extra completion");
            Near(complete.moneyCap,13270,"legacy and current rewards, void clears and point boost");
            Near(complete.batteryCap,1270,"battery rewards, void threshold and boost");
            values["betweenspace.sg_42_fin"]=8;
            Near(ProfileState.Calculate(data,records,read,text,false).extraCompletion,9,"higher-grade inheritance gives six crystals");
            Check(Enumerable.Range(0,13).Select(ProfileState.CrystalGain).SequenceEqual(new[]{10,10,10,9,8,7,6,4,2,0,0,0,0}),
                "source grade-to-crystal mapping");
            var title=new ProfileTitle {name="Legacy Scanner: {soundscan_medals}",description="Collected {soundscan_medals} medals"};
            Check(title.Name(17)=="Legacy Scanner: 17" && title.Description(17)=="Collected 17 medals","source legacy title expression");
            var good=ProfileState.GameplayAchievements(1010000,12,8,true,new[]{10,0,0,0,0});
            Check(new[]{"game_s_grade","game_unstoppable","game_speedreader","game_millionplus",
                "game_good_fc","game_great_fc","game_allcritical"}.All(good.Contains),"completed result achievements");
            Check(!ProfileState.GameplayAchievements(1000000,12,8,false,new int[5]).Contains("game_good_fc"),
                "early completion cannot earn FC");
            Check(ProfileState.GameplayAchievements(0,0,1,true,new[]{0,0,0,0,1}).SequenceEqual(new[]{"game_flagged"}),
                "one-miss achievement");
            Console.WriteLine("PASS: "+checks+" original profile rule assertions; no Unity/game launch.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: "+error); Environment.ExitCode=1; }
    }
}
