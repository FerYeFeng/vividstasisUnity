using System;
using System.Collections.Generic;
using System.Linq;

namespace VividUnity
{
    [Serializable] public sealed class ProfileAchievement
    {
        public string name,description,key;
        public int overlay;
        public bool hidden;
    }
    [Serializable] public sealed class ProfileFlag { public string section,key; }
    [Serializable] public sealed class ProfileReward { public int requirement,type; public double amount; }
    [Serializable] public sealed class ProfileMap
    {
        public int id,maximum;
        public string name,section;
        public ProfileReward[] rewards;
    }
    [Serializable] public sealed class ProfileDefinition
    {
        public ProfileAchievement[] achievements;
        public string[] tablets,storeOutfits;
        public int[] rpgSongs,storeSongs,soundscanOrder,freeEventNodes;
        public int crystalCount,eventNodeCount;
        public ProfileFlag[] miscFlags;
        public ProfileMap[] soundscanMaps,legacyMaps;
    }
    [Serializable] public sealed class ProfileTitle
    {
        public string name,key,description,sprite;
        public bool drawName;
        public string Name(int medals) => name.Replace("{soundscan_medals}",medals.ToString());
        public string Description(int medals) => description.Replace("{soundscan_medals}",medals.ToString());
    }
    [Serializable] public sealed class ProfileTitles { public ProfileTitle[] titles; }
    public sealed class ProfileSnapshot
    {
        public int[] charts = new int[4],fullCombos = new int[4],allCriticals = new int[4];
        public double mainCompletion,extraCompletion,moneyCap,batteryCap;
    }
    public static class ProfileState
    {
        public static ProfileSnapshot Calculate(ProfileDefinition definition,IEnumerable<RatingRecord> records,
            Func<string,double> read,Func<string,string> text,bool unlockAll)
        {
            var result=new ProfileSnapshot { moneyCap=10000,batteryCap=1000 };
            foreach (var record in records)
            {
                string title=record.baseTitle ?? record.title;
                if (title == "N/A" || title == "Song Name" || title == "Tutorial") continue;
                int difficulty=record.difficultyIndex;
                result.charts[difficulty]++;
                if (record.lamp >= 1) result.fullCombos[difficulty]++;
                if (record.lamp >= 2) result.allCriticals[difficulty]++;
            }
            int mainMaximum=definition.eventNodeCount*3+(definition.storeSongs.Length+definition.storeOutfits.Length)*3+
                definition.tablets.Length*3+Enumerable.Range(1,Math.Max(0,definition.crystalCount-1)).Count(i => i != 30)*2+definition.rpgSongs.Length*3+
                definition.miscFlags.Length*4;
            var nodes=ParseSet(text("profile.unlocked_event_nodes_v2"));
            nodes.UnionWith(definition.freeEventNodes ?? Array.Empty<int>());
            var crystals=ParseSet(text("betweenspace.crystals"));
            int mainPoints=unlockAll ? definition.eventNodeCount*3 :
                nodes.Count(index => index >= 0 && index < definition.eventNodeCount)*3;
            mainPoints+=definition.storeSongs.Count(id => unlockAll || read("shop.ul"+id)>0)*3;
            mainPoints+=definition.storeOutfits.Count(key => unlockAll || read("shop.portrait_"+key)>0)*3;
            mainPoints+=definition.tablets.Count(key => unlockAll || read("betweenspace.tu_"+key)>0)*3;
            for (int i=1;i<definition.crystalCount;i++)
                if (i != 30 && crystals.Contains(i)) mainPoints+=2;
            mainPoints+=definition.rpgSongs.Count(id => unlockAll || read("betweenspace.su_"+id)>0)*3;
            mainPoints+=definition.miscFlags.Count(flag => read(flag.section+"."+flag.key)>0)*4;
            result.mainCompletion=mainMaximum == 0 ? 0 : mainPoints*100d/mainMaximum;
            double scan=0,scanMaximum=0;
            foreach (int id in definition.soundscanOrder)
            {
                var map=definition.soundscanMaps.First(item => item.id == id);
                scanMaximum+=map.maximum; scan+=read("ssv2.map"+id+"progress");
            }
            double gems=0;
            foreach (int id in definition.rpgSongs)
            {
                if (!unlockAll && read("betweenspace.su_"+id)<=0) continue;
                int inherited=12;
                for (int difficulty=2;difficulty>=0;difficulty--)
                {
                    string key="betweenspace.sg_"+id+"_"+new[] {"opn","mid","fin"}[difficulty];
                    string saved=text(key);
                    int grade=string.IsNullOrEmpty(saved) ? 12 : (int)read(key);
                    inherited=Math.Min(inherited,grade);
                    gems+=CrystalGain(inherited);
                }
            }
            result.extraCompletion=(definition.rpgSongs.Length == 0 ? 0 : gems/(definition.rpgSongs.Length*30)*5)+
                (scanMaximum == 0 ? 0 : scan/scanMaximum*5)+read("tama.finalkey")+
                Enumerable.Range(0,38).Count(i => read("fish.seen"+i)>0)/38d+
                (read("profile.scarlet_quest") >= 4 ? 1 : 0);
            foreach (var map in definition.legacyMaps.Concat(definition.soundscanMaps))
            {
                if (map.section == "ssv2" && map.id == 9) continue;
                foreach (var reward in map.rewards)
                    if (read(map.section+".map"+map.id+"progress") >= reward.requirement)
                    {
                        if (reward.type == 5) result.moneyCap+=reward.amount;
                        if (reward.type == 6) result.batteryCap+=reward.amount;
                    }
            }
            double clears=read("ssv2.map9clears");
            if (clears >= 1)
            {
                result.moneyCap+=100*(clears-1); result.batteryCap+=50*(clears-1);
                if (read("ssv2.map9progress")>=50000) result.batteryCap+=50;
            }
            result.moneyCap+=read("ssv2.point_boost"); result.batteryCap+=read("ssv2.battery_boost");
            return result;
        }
        public static int CrystalGain(int grade) => grade <= 2 ? 10 : grade == 3 ? 9 : grade == 4 ? 8 :
            grade == 5 ? 7 : grade == 6 ? 6 : grade == 7 ? 4 : grade == 8 ? 2 : 0;
        public static string[] GameplayAchievements(int score,double constant,double speed,bool complete,int[] counts)
        {
            var keys=new List<string>();
            if (score >= 980000) keys.Add("game_s_grade");
            if (constant >= 10 && score >= 850000) keys.Add("game_unstoppable");
            if (speed >= 8) keys.Add("game_speedreader");
            if (score >= 1000000) keys.Add("game_millionplus");
            if (complete) {
                if (counts[4] == 0) {
                    keys.Add("game_good_fc");
                    if (counts[3] == 0) {
                        keys.Add("game_great_fc");
                        if (counts[2] == 0) keys.Add("game_allcritical");
                    }
                }
                if (counts[4] == 1) keys.Add("game_flagged");
            }
            return keys.ToArray();
        }
        static HashSet<int> ParseSet(string value)
        {
            var set=new HashSet<int>();
            foreach (string token in value.Split(new[] {',',';'},StringSplitOptions.RemoveEmptyEntries))
                if (int.TryParse(token,out int index)) set.Add(index);
            return set;
        }
    }
}
