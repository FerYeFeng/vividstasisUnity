using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using UnityEngine;
using VividUnity;

public static class VerifyRoomSession
{
    sealed class MapLibrary { public MapRoom[] rooms; }
    sealed class MapRoom { public string name; public MapLayer[] layers; }
    sealed class MapLayer {
        public string name; public double x,y,depth; public bool visible,tilemapLayer;
        public GmlTilemapRecord tilemap;
    }
    sealed class GlyphLibrary { public BitmapGlyph[] glyphs; }
    static JavaScriptSerializer json = new JavaScriptSerializer {MaxJsonLength=int.MaxValue, RecursionLimit=4096};
    static GmlLibrary Library(string path)
    {
        var library = json.Deserialize<GmlLibrary>(File.ReadAllText(path));
        var nodes = library.nodes.Select(n => new GmlNode {op=n.op,text=n.text,number=n.number}).ToArray();
        for (int i=0;i<nodes.Length;i++) nodes[i].nodes=library.nodes[i].children.Select(id=>nodes[id]).ToArray();
        foreach(var entry in library.globals) entry.ast=nodes[entry.root];
        foreach(var definition in library.objects) foreach(var entry in definition.events) entry.ast=nodes[entry.root];
        return library;
    }
    static object ConvertData(object value)
    {
        if(value is Dictionary<string,object> dictionary) return dictionary.ToDictionary(pair=>pair.Key,pair=>ConvertData(pair.Value));
        if(value is object[] array) return array.Select(ConvertData).ToList();
        if(value is int || value is decimal || value is float) return System.Convert.ToDouble(value);
        return value;
    }
    static int assertions;
    static IEnumerable<string> DialogueLiterals(GmlNode node)
    {
        if(node.op=="call" && node.nodes.Length>1 && node.nodes[0].op=="name" &&
            new[]{"text","text_pos","name_set"}.Contains(node.nodes[0].text) && node.nodes[1].op=="string" &&
            !string.IsNullOrEmpty(node.nodes[1].text)) yield return node.nodes[1].text;
        foreach(var child in node.nodes)
            foreach(var value in DialogueLiterals(child)) yield return value;
    }
    static void Check(bool condition,string failure) {assertions++;if(!condition)throw new Exception(failure);}
    static void VerifySongLaunch()
    {
        var globals = new Dictionary<string,object>();
        var options = new Dictionary<string,object> {
            {"soundscan",true}, {"clear_room","scene_soundscan"}, {"skip_results",true},
            {"results_room","custom_results"}, {"decrypt_style",new Dictionary<string,object>{{"index",7d}}}
        };
        OriginalSongLaunch.Apply(globals,options);
        Check(GmlRuntime.Truth(globals["in_soundscan"]),"Launch did not map soundscan to in_soundscan.");
        Check(GmlRuntime.Truth(globals["skip_results"]),"Launch lost an explicit skip-results option.");
        Check((string)globals["results_room"]=="custom_results","Launch lost a custom results room.");
        Check(ReferenceEquals(globals["decrypt_mode"],options["decrypt_style"]),"Launch lost the original gauge style.");
        foreach(string outcome in new[]{"clear","fail","quit"})
            Check(OriginalSongLaunch.ReturnRoom(options,outcome)=="scene_soundscan",
                "Launch did not inherit clear_room for "+outcome);
        options["fail_room"]="failed";
        Check(OriginalSongLaunch.ReturnRoom(options,"quit")=="failed","Quit did not inherit fail_room.");
        options["quit_room"]="quit";
        Check(OriginalSongLaunch.ReturnRoom(options,"quit")=="quit","Launch lost an explicit quit room.");
        options["fail_room"]=null; options["quit_room"]=null;
        Check(OriginalSongLaunch.ReturnRoom(options,"quit")=="scene_soundscan","Undefined rooms did not inherit defaults.");
        foreach(string name in new[]{"in_betweenspace","course_mode","obscure_info","skip_results_transition",
            "skip_fc_indicator","actually_skip_results","boundary_shatter"}) globals[name]=true;
        OriginalSongLaunch.Apply(globals,null);
        foreach(string name in new[]{"in_soundscan","in_betweenspace","course_mode","obscure_info","skip_results",
            "skip_results_transition","skip_fc_indicator","actually_skip_results","boundary_shatter"})
            Check(!GmlRuntime.Truth(globals[name]),"Ordinary launch retained stale flag: "+name);
        Check((string)globals["results_room"]=="scene_results_2023","Ordinary launch retained the previous results room.");
        Check(GmlRuntime.Truth(globals["started_song"]),"Launch did not mark the song started.");
        foreach(string outcome in new[]{"clear","fail","quit"})
            Check(OriginalSongLaunch.ReturnRoom(null,outcome)=="scene_songselect_old",
                "Ordinary launch has the wrong default destination for "+outcome);
        var live = new Dictionary<string,object> {
            {"song_id",17d},{"chart_id","dual"},{"difficulty_name"," "},
            {"name","Dual"},{"audio_id","music_chart_dual"},{"difficulty_number","0"},
            {"note_designer","original"},{"artist","original artist"}
        };
        var shatter = OriginalSongLaunch.ShatterOptions(live,null);
        OriginalSongLaunch.Apply(globals,shatter);
        Check(GmlRuntime.Truth(globals["boundary_shatter"]) && GmlRuntime.Truth(globals["song_shatter"]),
            "SHATTER launch lost its original gameplay mode.");
        Check(OriginalSongLaunch.ReturnRoom(shatter,"quit")=="scene_songselect_old_shatter",
            "SHATTER launch returned to ordinary song selection.");
        var content = new OriginalContent {
            charts=new[]{"Charts/dual/SHATTER.vsb","Charts/dual/OPENING_STORY.vsb"},
            audio=new[]{new OriginalContentAudio {
                name="music_chart_dual",file="Audio/Original/dual.ogg",duration=222
            }}
        };
        var normal = new ChartInfo {file="Charts/dual/OPENING.vsb",difficulty="OPENING",
            audio="Audio/mapped.ogg",duration=220};
        var song = new Song {id="dual"};
        live["jacket"]="song_dual";
        var shatterSong=OriginalChartVariants.NarrativeSong(new Song {id="unrelated",title="Wrong song"},live,true);
        Check(shatterSong.id=="dual" && shatterSong.title=="Dual" &&
            shatterSong.art=="../Story/Art/song_dual_0.png",
            "SHATTER's independent song ID selected an unrelated ordinary song.");
        var variant = OriginalChartVariants.Resolve(song,normal,live,4,shatter,content);
        Check(variant.file=="Charts/dual/SHATTER.vsb" && variant.audio=="Audio/Original/dual.ogg" &&
            variant.level=="0" && variant.title=="Dual",
            "SHATTER used ordinary chart, audio or title metadata.");
        globals["songname"]="stale story title";globals["loadjacket"]="";
        OriginalSongLaunch.ApplyMetadata(globals,shatterSong,variant,17,4);
        Check((string)globals["loadjacket"]=="selected_jacket" && (string)globals["songname"]=="Dual" &&
            (string)globals["df_load"]=="SHATTER" && (double)globals["songselect_difficulty"]==4,
            "Narrative gameplay retained stale story metadata or an empty jacket texture.");
        live["audio_id"]="unity_audio_17_0";
        variant=OriginalChartVariants.Resolve(song,normal,live,0,
            new Dictionary<string,object>{{"force_chart","OPENING_STORY"}},content);
        Check(variant.file=="Charts/dual/OPENING_STORY.vsb" && variant.audio==normal.audio,
            "Forced story chart discarded mapped original audio.");
        bool rejected=false;
        try { OriginalChartVariants.Resolve(song,normal,live,2,null,content); }
        catch(FileNotFoundException) {rejected=true;}
        Check(rejected,"Missing original variant silently fell back to another chart.");
        Check(OriginalChartVariants.IndicatorFrame("OPENING_STORY")==0 &&
            OriginalChartVariants.IndicatorFrame("ENCORE_STORY")==3 &&
            OriginalChartVariants.IndicatorFrame("SHATTER")==4 &&
            OriginalChartVariants.IndicatorFrame("PRELUDE")==4 &&
            OriginalChartVariants.IndicatorFrame("ENCORE",true)==5,
            "Original special charts use invalid or incorrect difficulty indicator frames.");
    }
    static void VerifySoundscanResults(GmlRuntime runtime, Dictionary<string,object> saved)
    {
        var previousGlobals=new Dictionary<string,object>(runtime.global);
        var previousSaved=new Dictionary<string,object>(saved);
        try {
            runtime.global["in_soundscan"]=true;
            runtime.global["last_soundscan_map"]=3d;
            runtime.global["soundscan_gate"]=null;
            runtime.global["soundscan_multiplier"]=2d;
            runtime.global["soundscan_boosting"]=0d;
            runtime.global["ss_boost_multipliers"]=new List<object>{1d,1.5d};
            saved["ssv2.progression_points"]=0d;
            var session=new PlaySession(new Chart{total=10,notes=Array.Empty<Note>()});
            session.weight=7; session.counts[4]=1;
            var result=SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(result["base_ep"])==70 && GmlRuntime.Number(result["path_ep"])==70,
                "Original result branch lost base or route exploration points.");
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==140,
                "Original result branch computed incorrect route exploration points.");
            SoundscanGameplay.Complete(runtime,session,true);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==-140,
                "Original failed route did not negate exploration points.");
            session.counts[4]=0;
            for(int detail=0;detail<7;detail++) {
                session.detailedCounts[detail]=1;
                result=SoundscanGameplay.Complete(runtime,session,false);
                double expectedBase=detail==3 ? 160 : detail==2 || detail==4 ? 130 : 100;
                Check(GmlRuntime.Number(result["base_ep"])==expectedBase &&
                    GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==expectedBase*2,
                    "Original exploration bonus lost split-judgment mapping at index "+detail);
                session.detailedCounts[detail]=0;
            }
            session.counts[4]=1;
            runtime.global["soundscan_boosting"]=1d;
            result=SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(result["boost_ep"])==70 &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==210,
                "Original boost-ticket multiplier did not apply to route points.");
            saved["ssv2.progression_points"]=4d;
            SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==252,
                "Original medal bonus did not multiply boosted exploration points.");
            runtime.global["last_soundscan_map"]=102d;
            SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==70,
                "Arcade incorrectly received route, ticket or medal multipliers.");
            SoundscanGameplay.Complete(runtime,session,true);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==-1,
                "Arcade failure did not produce the original run-over sentinel.");
            runtime.global["last_soundscan_map"]=3d;
            double grade=GmlRuntime.Number(runtime.Invoke("get_score_grade",runtime.global,700000d));
            var requirements=new Dictionary<string,object>{{"grade",grade}};
            runtime.global["soundscan_gate"]=new Dictionary<string,object>{{"requirements",requirements}};
            saved["ssv2.map3gate"]=2d; saved["ssv2.map3reserve"]=17d;
            SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==269 &&
                GmlRuntime.Number(saved["ssv2.map3gate"])==3 && GmlRuntime.Number(saved["ssv2.map3reserve"])==0,
                "Successful gate did not advance once, transfer reserve points and clear the reserve.");
            requirements["grade"]=grade-1;
            saved["ssv2.map3reserve"]=17d;
            SoundscanGameplay.Complete(runtime,session,false);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==0 &&
                GmlRuntime.Number(saved["ssv2.map3gate"])==3 && GmlRuntime.Number(saved["ssv2.map3reserve"])==17,
                "A failed grade gate incorrectly granted progression or consumed reserve points.");
            requirements["grade"]=grade;
            SoundscanGameplay.Complete(runtime,session,true);
            Check(GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==0 &&
                GmlRuntime.Number(saved["ssv2.map3gate"])==3,
                "Failed gameplay at a gate incorrectly granted progression.");
            runtime.global["in_soundscan"]=false;
            Check(SoundscanGameplay.Complete(runtime,session,false)==null &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==0,
                "Ordinary gameplay ran the Soundscan reward branch.");
            var launchOptions=new Dictionary<string,object>{{"soundscan",true},{"clear_room","scene_soundscan"}};
            runtime.global["soundscan_gate"]=null;
            runtime.global["soundscan_multiplier"]=2d;
            runtime.global["soundscan_boosting"]=0d;
            saved["ssv2.progression_points"]=0d;
            runtime.global["soundscan_earned_ep"]=999d;
            var attempt=new OriginalSongAttempt(runtime,launchOptions);
            Check(attempt.IsSoundscan && !attempt.Settled && GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==0,
                "Actual gameplay attempt retained stale exploration points or lost its launch mode.");
            attempt.Finish("clear",session,17,"FINALE",73);
            Check(attempt.Settled && attempt.Outcome=="clear" && attempt.SoundscanResult!=null &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==140,
                "Actual gameplay attempt did not settle exploration points.");
            Check(GmlRuntime.Number(runtime.global["song_id_last"])==17 && (string)runtime.global["df_load"]=="FINALE" &&
                GmlRuntime.Number(runtime.global["currentscore"])==session.Score &&
                GmlRuntime.Number(runtime.global["gamescore"])==session.ExScore && GmlRuntime.Number(runtime.global["gauge_hp"])==73,
                "Gameplay return lost Arcade song, difficulty, score or HP.");
            var settledResult=attempt.SoundscanResult;
            attempt.Finish("fail",session,99,"OPENING",0);
            Check(attempt.Outcome=="clear" && ReferenceEquals(settledResult,attempt.SoundscanResult) &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==140 && GmlRuntime.Number(runtime.global["gauge_hp"])==73,
                "Result return settled twice or overwrote the original outcome.");
            var quit=new OriginalSongAttempt(runtime,launchOptions);
            quit.Finish("quit",session,17,"FINALE",70);
            Check(quit.Settled && quit.Outcome=="quit" && quit.SoundscanResult==null &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==0,"Quit incorrectly granted exploration points.");
            var failure=new OriginalSongAttempt(runtime,launchOptions);
            failure.Finish("fail",session,17,"FINALE",0);
            failure.Finish("clear",session,17,"FINALE",100);
            Check(failure.Outcome=="fail" && GmlRuntime.Truth(runtime.global["failed"]) &&
                GmlRuntime.Number(runtime.global["soundscan_earned_ep"])==-140 && GmlRuntime.Number(runtime.global["gauge_hp"])==0,
                "Failed results were converted into a clear by the result-screen lifecycle.");
            var ordinary=new OriginalSongAttempt(runtime,null);
            ordinary.Finish("clear",session,17,"FINALE",100);
            Check(!ordinary.IsSoundscan && ordinary.SoundscanResult==null,
                "An ordinary room song used Soundscan settlement.");
        }
        finally {
            runtime.global.Clear(); foreach(var pair in previousGlobals) runtime.global[pair.Key]=pair.Value;
            saved.Clear(); foreach(var pair in previousSaved) saved[pair.Key]=pair.Value;
        }
    }
    static void VerifyParticleIsolation()
    {
        var runtime = new GmlRuntime(new GmlLibrary {
            objects = Array.Empty<GmlDefinition>(), globals = Array.Empty<GmlEvent>()
        });
        Check((string)runtime.Invoke("string_copy",runtime.global,"abc",99d,10d)=="" &&
            (string)runtime.Invoke("string_copy",runtime.global,"",1d,5d)=="",
            "Original save decoding must allow reading past the end of a string.");
        Check((string)runtime.Invoke("string_copy",runtime.global,"abc",2d,99d)=="bc" &&
            (string)runtime.Invoke("string_copy",runtime.global,"abc",2d,-1d)=="",
            "Original string_copy did not clamp its requested length.");
        Check((string)runtime.Invoke("string_digits",runtime.global,"A-1;2.3!")=="123" &&
            (string)runtime.Invoke("string_digits",runtime.global,";~!")=="" &&
            (string)runtime.Invoke("string_digits",runtime.global,"")=="",
            "Arcade saved-stage decoding cannot identify the boundary between chart IDs and encoded scores.");
        Check(((List<object>)runtime.Invoke("string_split",runtime.global,"1;;2;",";")).SequenceEqual(
            new object[]{"1","","2",""}) &&
            ((List<object>)runtime.Invoke("string_split",runtime.global,"1;;2;",";",true)).SequenceEqual(new object[]{"1","2"}),
            "Original string_split lost empty-field or remove-empty semantics.");
        Check(((List<object>)runtime.Invoke("string_split",runtime.global,"1|2|3|4|5","|",false,3d)).SequenceEqual(
            new object[]{"1","2","3","4|5"}),"Original string_split lost its maximum-splits remainder.");
        runtime.Step(1, 1d / 30);
        runtime.Draw();
        Check(runtime.draws.Any(command => command.owner == "background-particles"),
            "Gameplay background particles were disabled outside story rooms.");
        runtime.GameplayContext = false;
        runtime.Step(2, 1d / 60);
        runtime.Draw();
        Check(!runtime.draws.Any(command => command.owner == "background-particles" ||
            command.owner == "lane-hit-particles"),
            "Previously generated gameplay particles leaked into narrative presentation.");
        object group = runtime.Invoke("particle_system_create", runtime.global, 0d);
        runtime.Invoke("particle_system_add_particle", runtime.global, group,
            160d, 90d, 0d, 0d, 0d, 0d, 1d, 1d, 1d, 0d, 16777215d);
        runtime.Invoke("particle_system_draw", runtime.global, group, "pt_square");
        runtime.Draw();
        Check(runtime.draws.Any(command => command.texture == "pt_square"),
            "Narrative-owned particles were suppressed with gameplay particles.");
        runtime.GameplayContext = true;
        runtime.Step(3, 1d / 30);
        runtime.Draw();
        Check(runtime.draws.Any(command => command.owner == "background-particles"),
            "Gameplay particles did not resume after leaving narrative presentation.");
    }
    static void VerifyArcadePointer()
    {
        var runtime=new GmlRuntime(new GmlLibrary {objects=Array.Empty<GmlDefinition>(),globals=Array.Empty<GmlEvent>()});
        runtime.room="scene_soundscan";
        runtime.BindHostFunction("play_se",values=>null);
        var presses=new List<int>();
        Func<double,double,bool,int,bool> pointer=(x,y,click,wheel)=>{
            presses.Clear();return OriginalArcadeInput.TryHandle(runtime,x,y,click,wheel,presses.Add);
        };
        Check(!pointer(160,90,true,0),"Arcade pointer captured a different Soundscan menu.");
        var menu=new GmlObject {type="o_soundscan_arcademapselect",["active"]=true,["openness"]=1d,
            ["x"]=0d,["y"]=0d,["max_options"]=5d,["challenge"]=true,["cursor_pos"]=0d};
        runtime.instances.Add(menu);
        Check(pointer(140,145,true,0) && presses.Count==0 && GmlRuntime.Number(menu["cursor_pos"])==4,
            "Clicking an Arcade difficulty did not select it without confirmation.");
        pointer(140,145,true,0);Check(presses.SequenceEqual(new[]{4}),"Second difficulty click did not confirm.");
        pointer(20,145,true,0);Check(presses.Count==0,"Blank Arcade space triggered confirmation.");
        pointer(140,145,false,-1);Check(presses.SequenceEqual(new[]{14}),"Difficulty wheel did not move down.");
        menu["active"]=false;pointer(140,145,true,-1);
        Check(presses.Count==0,"Inactive difficulty menu accepted pointer input.");
        menu["active"]=true;menu["openness"]=.5d;pointer(140,145,true,-1);
        Check(presses.Count==0,"Opening difficulty animation accepted pointer input.");
        menu["openness"]=1d;menu["y"]=10d;menu["challenge"]=false;menu["max_options"]=4d;
        pointer(140,41,true,0);Check(GmlRuntime.Number(menu["cursor_pos"])==0 && presses.Count==0,
            "Four-difficulty layout ignored its original top offset or moving origin.");
        var vice=new GmlObject {type="o_soundscan_arcadeviceselect",["active"]=true,["x"]=120d,["y"]=36d,
            ["cursor_pos"]=0d,["unlocked_level"]=2d};
        runtime.instances.Add(vice);
        pointer(130,65,true,0);Check(GmlRuntime.Number(vice["cursor_pos"])==2 && presses.Count==0,
            "Vice click did not select its original row.");
        pointer(130,65,true,0);Check(presses.SequenceEqual(new[]{4}),"Second Vice click did not confirm.");
        pointer(130,78,true,0);Check(presses.Count==0 && GmlRuntime.Number(vice["cursor_pos"])==2,
            "Locked Vice row was selectable.");
        pointer(130,65,false,1);Check(presses.SequenceEqual(new[]{13}),"Vice wheel did not move up.");
        vice.destroyed=true;
        var map=new GmlObject {type="o_soundscan_arcademap",["active"]=true,["x"]=0d,["y"]=10d,
            ["selected_path"]=0d,["reroll_cost"]=250d,["unlock_queue"]=new List<object>()};
        runtime.instances.Add(map);
        pointer(130,55,true,0);Check(GmlRuntime.Number(map["selected_path"])==1 && presses.Count==0 &&
            GmlRuntime.Truth(map["redraw_paths"]),"Route click did not select/redraw the path at its moving origin.");
        pointer(130,55,true,0);Check(presses.SequenceEqual(new[]{4}),"Second route click did not confirm.");
        pointer(130,55,true,-1);Check(presses.SequenceEqual(new[]{4}),
            "Simultaneous wheel and click changed the route before confirming it.");
        pointer(114,55,true,0);Check(presses.Count==0,"Gap between Arcade routes triggered confirmation.");
        pointer(130,55,false,-1);Check(presses.SequenceEqual(new[]{12}),"Arcade route wheel did not move right.");
        pointer(200,22,true,0);Check(presses.SequenceEqual(new[]{10}),"Reroll click did not dispatch original Shift action.");
        pointer(200,179,true,0);Check(presses.SequenceEqual(new[]{8}),"Heal click did not dispatch original Tab action.");
        runtime.global["soundscan_arcade_vice_level"]=6d;pointer(200,179,true,0);
        Check(presses.Count==0,"Hidden Vice healing control accepted a click.");
        map["unlock_queue"]=new List<object>{"reward"};map["unlock_box_alpha"]=1d;map["unlock_box_yscale"]=1d;
        pointer(130,55,true,-1);Check(presses.Count==0,"Reward modal leaked click/wheel into underlying route.");
        pointer(160,90,true,0);Check(presses.SequenceEqual(new[]{4}),"Visible original reward popup did not confirm.");
        map["unlock_box_alpha"]=.5d;pointer(160,90,true,0);
        Check(presses.Count==0,"Opening reward popup accepted a premature click.");
        var reward=new GmlObject {type="o_soundscan_arcadereward",["cursor_pos"]=0d,["image_index"]=0d,
            ["cursor_x"]=new List<object>{185d,209d,233d,257d,281d}};
        runtime.instances.Add(reward);
        pointer(237,134,true,0);Check(GmlRuntime.Number(reward["cursor_pos"])==2 && presses.Count==0,
            "Reward icon click did not select medals without immediately claiming them.");
        pointer(237,134,true,0);Check(presses.SequenceEqual(new[]{4}),"Second reward click did not confirm.");
        pointer(237,108,true,0);Check(presses.Count==0,"Reward description text claimed a reward.");
        reward["image_index"]=1d;pointer(285,143,true,0);
        Check(GmlRuntime.Number(reward["cursor_pos"])==4 && presses.Count==0,"Vice reward icon row ignored its vertical offset.");
        pointer(285,143,false,1);Check(presses.SequenceEqual(new[]{11}),"Reward wheel did not move left.");
        pointer(321,143,true,-1);Check(presses.Count==0,"Pointer outside the original viewport triggered an action.");
        runtime.room="scene_story";Check(!pointer(237,134,true,-1),"Arcade input captured story input.");
    }
    static void VerifySoundscanPointer()
    {
        var runtime=new GmlRuntime(new GmlLibrary {objects=Array.Empty<GmlDefinition>(),globals=Array.Empty<GmlEvent>()});
        runtime.room="scene_soundscan";
        var presses=new List<int>();
        Func<double,double,bool,int,bool> pointer=(x,y,click,wheel)=> {
            presses.Clear();return OriginalSoundscanInput.TryHandle(runtime,x,y,click,wheel,id=>presses.Add(id));
        };
        var maps=new List<object>{new Dictionary<string,object>{{"map_id",0d}},new Dictionary<string,object>{{"map_id",99d}},
            new Dictionary<string,object>{{"map_id",101d}}};
        var list=new GmlObject {type="o_soundscan_mapselect",["maps"]=maps,["selected"]=0d,["y"]=0d,["active"]=true};
        runtime.instances.Add(list);
        pointer(10,110,true,0);
        Check(GmlRuntime.Number(list["selected"])==1 && presses.Count==0 && GmlRuntime.Truth(list["redraw_info_panel"]),
            "Map click did not select and invalidate the original information surface.");
        pointer(10,110,true,-1);Check(presses.SequenceEqual(new[]{4}),"Map click and wheel changed selection before confirmation.");
        pointer(10,104,true,0);Check(presses.Count==0,"Map row gap confirmed the current map.");
        pointer(200,110,true,0);Check(presses.Count==0,"Map information panel confirmed the current map.");
        pointer(10,145,true,0);Check(GmlRuntime.Number(list["selected"])==1 && presses.Count==0,"Invisible Void entry accepted a click.");
        list["void_clears"]=1d;list["void_alpha"]=1d;
        pointer(10,145,true,0);Check(GmlRuntime.Number(list["selected"])==2 && presses.Count==0,"Visible Void entry could not be selected.");
        pointer(10,90,false,1);Check(presses.SequenceEqual(new[]{13}),"Map wheel did not move up.");
        list["y"]=30d;list["selected"]=0d;
        pointer(10,80,true,0);Check(GmlRuntime.Number(list["selected"])==1,"Map hit test ignored its scrolling origin.");
        list["active"]=false;
        Check(!pointer(10,80,true,0),"Inactive map list captured another Soundscan page's input.");
        var shop=new GmlObject {type="o_soundscan_shop",["active"]=true,["y"]=15d,["cursor_pos"]=0d,
            ["items"]=new List<object>{new List<object>{45d,500d},new List<object>{55d,1200d},new List<object>{97d,100d}}};
        runtime.instances.Add(shop);
        pointer(150,72,true,0);Check(GmlRuntime.Number(shop["cursor_pos"])==1 && presses.Count==0,"Shop hit test ignored its animated origin.");
        pointer(150,72,true,0);Check(presses.SequenceEqual(new[]{4}),"Second shop click did not buy the selected ticket.");
        pointer(150,100,true,0);Check(presses.Count==0,"Shop artwork gap bought a ticket.");
        pointer(80,72,true,0);Check(presses.Count==0,"Shop character artwork bought a ticket.");
        pointer(150,72,false,-1);Check(presses.SequenceEqual(new[]{14}),"Shop wheel did not move down.");
        shop["active"]=false;Check(pointer(150,72,true,1) && presses.Count==0,"Closing shop leaked input to its background.");
        shop.destroyed=true;
        var spec=new GmlObject {type="o_soundscan_spec",["active"]=true,["y"]=10d,["cursor_pos"]=0d};
        runtime.instances.Add(spec);
        pointer(100,105,true,0);Check(GmlRuntime.Number(spec["cursor_pos"])==2 && presses.Count==0,"Medal row click did not select Extra Tickets.");
        pointer(100,105,true,0);Check(presses.SequenceEqual(new[]{4}),"Medal row repeat click did not allocate a medal.");
        pointer(100,122,true,0);Check(presses.Count==0,"Medal count display triggered respec.");
        pointer(100,132,true,0);Check(GmlRuntime.Number(spec["cursor_pos"])==3 && presses.Count==0,"Respec was not selected separately from purchase.");
        pointer(100,132,true,0);Check(presses.SequenceEqual(new[]{4}),"Respec could not be confirmed by mouse.");
        pointer(100,100,false,1);Check(presses.SequenceEqual(new[]{13}),"Medal wheel did not move up.");
        Check(pointer(-1,100,true,0) && presses.Count==0,"Outside-viewport click escaped the medal page.");
        spec.destroyed=true;
        var gate=new Dictionary<string,object>{{"bypass_cost",double.PositiveInfinity},{"requirements",new Dictionary<string,object>{{"difficulty",2d}}}};
        var route=new GmlObject {type="o_soundscan_map",["active"]=true,["x"]=4d,["y"]=10d,["selected_path"]=0d,
            ["all_gates"]=new List<object>{gate},["current_gate"]=0d,["at_gate"]=false,["unlock_queue"]=new List<object>()};
        runtime.instances.Add(route);
        pointer(125,60,true,0);Check(GmlRuntime.Number(route["selected_path"])==1 && presses.Count==0 &&
            GmlRuntime.Truth(route["redraw"]),"Route click ignored the original moving origin or opened confirmation early.");
        pointer(125,60,true,-1);Check(presses.SequenceEqual(new[]{4}),"Selected route click did not confirm before wheel navigation.");
        pointer(118,60,true,0);Check(presses.Count==0,"Two-pixel route gap confirmed a song.");
        pointer(100,20,true,0);Check(presses.SequenceEqual(new[]{13}),"Difficulty upper half did not choose the previous difficulty.");
        pointer(100,32,true,0);Check(presses.SequenceEqual(new[]{14}),"Difficulty lower half did not choose the next difficulty.");
        pointer(40,60,false,-1);Check(presses.SequenceEqual(new[]{12}),"Route wheel did not move horizontally.");
        pointer(100,20,false,1);Check(presses.SequenceEqual(new[]{13}),"Difficulty wheel did not move vertically.");
        pointer(180,22,true,0);Check(presses.SequenceEqual(new[]{10}),"Route reroll button did not invoke the original shift action.");
        pointer(40,170,true,0);Check(presses.Count==0,"Route progress strip opened a song.");
        route["at_gate"]=true;
        pointer(100,20,true,0);Check(presses.Count==0,"Fixed-difficulty gate exposed a hidden difficulty control.");
        pointer(100,20,false,-1);Check(presses.Count==0,"Wheel changed a fixed gate difficulty.");
        pointer(180,22,true,0);Check(presses.Count==0,"Unbypassable gate exposed a bypass button.");
        gate["bypass_cost"]=500d;
        pointer(180,22,true,0);Check(presses.SequenceEqual(new[]{10}),"Finite-cost gate bypass could not be clicked.");
        route["selected_path"]=0d;
        pointer(280,70,true,0);Check(presses.SequenceEqual(new[]{4}),"Gate did not use its full-width route panel.");
        var unlock=new Dictionary<string,object>{{"type",2d},{"details",1d}};
        route["unlock_queue"]=new List<object>{unlock};route["unlock_box_alpha"]=route["unlock_box_yscale"]=1d;
        pointer(30,60,true,0);Check(presses.Count==0,"Unlock popup leaked a click into the route panel.");
        pointer(160,90,true,0);Check(presses.SequenceEqual(new[]{4}),"Visible unlock popup could not be confirmed.");
        pointer(160,90,true,0);Check(presses.Count==0,"Closing unlock popup could grant its reward twice.");
        ((List<object>)route["unlock_queue"])[0]=new Dictionary<string,object>{{"type",2d},{"details",2d}};
        pointer(160,90,true,0);Check(presses.SequenceEqual(new[]{4}),"Next unlock message retained the previous message's click lock.");
        route["unlock_queue"]=new List<object>();route["active"]=false;
        pointer(280,70,true,0);Check(presses.Count==0,"Closing route panel confirmed another song.");
        int selects=0,unselects=0;
        runtime.BindNative("pointer_select",args=>{selects++;return null;});
        runtime.BindNative("pointer_unselect",args=>{unselects++;return null;});
        var options=Enumerable.Range(0,5).Select(i=>(object)new Dictionary<string,object>{{"on_select","pointer_select"},
            {"on_unselect","pointer_unselect"}}).ToList();
        var confirm=new GmlObject {type="o_songselect_newconfirm_soundscan",["is_active"]=true,["loaded_options"]=true,
            ["image_alpha"]=1d,["options_panel_alpha"]=1d,["options"]=options,["options_cursor"]=0d,
            ["options_panel_x"]=210d,["options_panel_y"]=18d,["options_panel_height"]=145d,["options_panel_cam_y"]=0d};
        runtime.instances.Add(new GmlObject {type="o_soundscan_arcademap",["active"]=false});
        runtime.instances.Add(confirm);
        pointer(250,64,true,0);Check(GmlRuntime.Number(confirm["options_cursor"])==2 && presses.Count==0 && selects==1 && unselects==1,
            "Confirmation title click lost original selection callbacks or was captured by its Arcade background.");
        pointer(220,79,true,0);Check(presses.SequenceEqual(new[]{11}),"Confirmation value left half did not decrease the setting.");
        pointer(300,79,true,0);Check(presses.SequenceEqual(new[]{12}),"Confirmation value right half did not increase the setting.");
        pointer(300,120,false,-1);Check(GmlRuntime.Number(confirm["options_cursor"])==4 && presses.SequenceEqual(new[]{12}),
            "Confirmation wheel did not change the hovered Boost setting.");
        pointer(250,134,true,-1);Check(presses.SequenceEqual(new[]{4}) && GmlRuntime.Number(confirm["options_cursor"])==5,
            "BEGIN SONG was inaccessible or wheel interfered with starting the song.");
        pointer(50,50,true,0);Check(presses.Count==0,"Clicking confirmation jacket began a song.");
        pointer(50,50,false,-1);Check(presses.SequenceEqual(new[]{14}),"Confirmation wheel could not navigate a cropped option list.");
        pointer(250,160,true,0);Check(presses.Count==0,"Clicking confirmation padding began a song.");
        confirm["options_panel_cam_y"]=22d;
        pointer(250,112,true,0);Check(presses.SequenceEqual(new[]{4}),"Confirmation hit test ignored its option surface scrolling.");
        confirm["image_alpha"]=.5d;
        pointer(250,112,true,0);Check(presses.Count==0,"Opening confirmation accepted an invisible button.");
        confirm["image_alpha"]=1d;confirm["is_active"]=false;
        pointer(250,112,true,0);Check(presses.Count==0,"Closing confirmation leaked a click into Arcade.");
        confirm.destroyed=true;
        runtime.BindNative("sprite_get_width",args=>100d);
        runtime.BindNative("sprite_get_height",args=>24d);
        var challenge0=new GmlObject {type="o_soundscan_voidchallenge",["index"]=0d,["x"]=211d,["y"]=90d};
        var challenge1=new GmlObject {type="o_soundscan_voidchallenge",["index"]=1d,["x"]=215d,["y"]=120d};
        var voidSelector=new GmlObject {type="o_soundscan_voidsongselect",["is_selecting_challenge"]=true,
            ["challenge_cursor_pos"]=0d,["challenge_objects"]=new List<object>{challenge0,challenge1},
            ["unlock_queue"]=new List<object>()};
        runtime.instances.Add(voidSelector);
        pointer(220,125,true,-1);Check(GmlRuntime.Number(voidSelector["challenge_cursor_pos"])==1 && presses.Count==0 &&
            runtime.MouseWheel==0 && GmlRuntime.Truth(challenge0["redraw"]) && GmlRuntime.Truth(challenge1["redraw"]),
            "Void challenge click ignored animated geometry, redraws or simultaneous wheel priority.");
        pointer(220,125,true,0);Check(presses.SequenceEqual(new[]{4}),"Void challenge repeat click did not open its original confirmation.");
        pointer(220,116,true,0);Check(presses.Count==0,"Void challenge gap triggered confirmation.");
        pointer(100,95,true,0);Check(presses.Count==0,"Void song artwork bypassed challenge selection.");
        pointer(220,125,false,1);Check(runtime.MouseWheel==1 && presses.Count==0,"Void wheel lost its original boundary handling.");
        pointer(-1,125,false,-1);Check(runtime.MouseWheel==0 && presses.Count==0,"Outside Void wheel changed the challenge.");
        voidSelector["is_selecting_challenge"]=false;
        pointer(220,125,true,0);Check(presses.Count==0,"Void transition leaked generic confirmation.");
        var voidConfirm=new GmlObject {type="o_songselect_newconfirm",["is_active"]=true,["loaded_options"]=true,
            ["image_alpha"]=1d,["options_panel_alpha"]=1d,["options"]=options,["options_cursor"]=0d,
            ["options_panel_x"]=4d,["options_panel_y"]=18d,["options_panel_height"]=145d,["options_panel_cam_y"]=0d};
        runtime.instances.Add(voidConfirm);
        pointer(50,134,true,0);Check(presses.SequenceEqual(new[]{4}),"Void BEGIN SONG was captured by its dormant background.");
        pointer(220,125,true,0);Check(presses.Count==0,"Void challenge artwork began a song during confirmation.");
        var songObject=new GmlObject {type="o_songobject_main",["position"]=2d,["enabled"]=true,["x"]=4d,["y"]=90d};
        int songChanges=0;
        runtime.BindNative("pointer_change_song",args=>{songChanges++;voidSelector["cursor_pos"]=2d;return null;});
        voidSelector["is_selecting"]=true;voidSelector["cursor_pos"]=0d;
        voidSelector["change_song"]="pointer_change_song";voidSelector["song_objects"]=new List<object>{songObject};
        pointer(20,95,true,0);Check(songChanges==1 && presses.Count==0 && GmlRuntime.Number(voidSelector["cursor_pos"])==2,
            "Void song click did not invoke original change_song.");
        pointer(20,95,true,0);Check(presses.SequenceEqual(new[]{4}),"Void selected song repeat click did not open challenges.");
        songObject["enabled"]=false;
        pointer(20,95,true,0);Check(presses.Count==0,"Hidden Void song accepted a click.");
        voidSelector["unlock_queue"]=new List<object>{unlock};voidSelector["unlock_box_alpha"]=voidSelector["unlock_box_yscale"]=1d;
        pointer(160,90,true,0);Check(presses.SequenceEqual(new[]{4}),"Void reward popup could not be acknowledged.");
        pointer(160,90,true,0);Check(presses.Count==0,"Void closing reward popup granted the same reward twice.");
        runtime.room="scene_story";Check(!pointer(100,105,true,0),"Soundscan input captured narrative input.");
    }
    static void VerifyTamasatchiPointer()
    {
        var runtime=new GmlRuntime(new GmlLibrary {objects=Array.Empty<GmlDefinition>(),globals=Array.Empty<GmlEvent>()});
        runtime.room="scene_tamasatchi";
        runtime.BindHostFunction("play_se",a=>null);
        var tama=new GmlObject {type="o_tamasatchi_master",["active"]=true,["mode"]=0d,
            ["cursor_pos"]=0d,["cursor_pos_2"]=0d,["battle_state"]=1d};
        runtime.instances.Add(tama);
        var presses=new List<int>();var held=new List<int>();
        Func<double,double,bool,bool,int,bool> pointer=(x,y,click,down,wheel)=>{
            presses.Clear();held.Clear();
            return OriginalTamasatchiInput.TryHandle(runtime,x,y,click,down,wheel,presses.Add,held.Add);
        };
        pointer(140,155,true,false,0);
        Check(GmlRuntime.Number(tama["cursor_pos"])==4 && presses.Count==0,"Tamasatchi click did not select Satchapon.");
        pointer(140,155,true,false,1);
        Check(presses.SequenceEqual(new[]{4}),"Tamasatchi repeat click did not confirm or allowed simultaneous wheel.");
        pointer(126,135,true,false,0);Check(presses.Count==0,"Tamasatchi menu gap accepted a click.");
        pointer(10,10,true,false,0);Check(presses.Count==0,"Tamasatchi blank artwork triggered confirmation.");
        pointer(150,100,false,false,-1);Check(presses.SequenceEqual(new[]{12}),"Tamasatchi main-menu wheel used a vertical action.");
        foreach(int mode in new[]{1,2,3,5}) {
            tama["mode"]=(double)mode;tama["cursor_pos_2"]=0d;
            double x=mode==2 ? 210 : mode==5 ? 65 : 160;
            double y=mode==1 ? 113 : mode==2 ? 75 : mode==3 ? 89 : 146;
            int index=mode==1 ? 8 : mode==2 ? 5 : mode==3 ? 4 : 2;
            pointer(x,y,true,false,0);
            Check(GmlRuntime.Number(tama["cursor_pos_2"])==index && presses.Count==0,"Tamasatchi submenu click selected the wrong row: "+mode);
            pointer(x,y,true,false,0);Check(presses.SequenceEqual(new[]{4}),"Tamasatchi submenu repeat click did not confirm: "+mode);
            pointer(x,y,false,false,1);Check(presses.SequenceEqual(new[]{13}),"Tamasatchi submenu wheel did not navigate: "+mode);
        }
        tama["battle_state"]=2d;pointer(65,138,true,false,0);
        Check(presses.Count==0,"Tamasatchi attack animation accepted another action.");
        tama["mode"]=4d;pointer(160,80,false,true,0);
        Check(held.SequenceEqual(new[]{4}) && presses.Count==0,"Satchapon mouse hold did not map to the original held-confirm action.");
        pointer(20,20,false,true,0);Check(held.Count==0,"Satchapon held outside its window continued spending tickets.");
        tama["active"]=false;pointer(160,80,true,true,1);
        Check(held.Count==0 && presses.Count==0,"Inactive Tamasatchi accepted pointer input.");
        runtime.room="scene_story";Check(!pointer(100,100,true,false,0),"Tamasatchi pointer captured story dialogue.");
    }
    public static void Main(string[] args)
    {
        try {
            VerifySongLaunch();
            VerifyParticleIsolation();
            if (args.Contains("--particles-only")) {
                Console.WriteLine("PASS: gameplay particles stay out of narrative; narrative effects remain enabled.");
                return;
            }
            VerifyArcadePointer();
            VerifySoundscanPointer();
            VerifyTamasatchiPointer();
            string folder=Path.Combine(args[0],"Assets/StreamingAssets/Story");
            var entries=json.Deserialize<OriginalRoomEntries>(File.ReadAllText(Path.Combine(folder,"room-entries.json")));
            var library=Library(Path.Combine(folder,"scripts.json"));
            int language=0;
            var translations=json.Deserialize<NarrativeTranslationCatalog>(
                File.ReadAllText(Path.Combine(folder,"localization.json")));
            var localization=new NarrativeLocalization(translations,()=>language);
            foreach(string source in DialogueLiterals(library.globals.Single(entry=>entry.name=="ss_c1_e1_1").ast))
                Check(translations.entries.Any(entry=>entry.source==source),
                    "Episode 1 opening dialogue has no authored translation: "+source);
            foreach(var translation in translations.entries) {
                Check(!string.IsNullOrEmpty(translation.zh) && !string.IsNullOrEmpty(translation.ja),
                    "An authored narrative translation is empty: "+translation.source);
                var tags=System.Text.RegularExpressions.Regex.Matches(translation.source,@"`[a-z]\{[^}]*\}")
                    .Cast<System.Text.RegularExpressions.Match>().Select(match=>match.Value).ToArray();
                foreach(string localized in new[]{translation.zh,translation.ja})
                    Check(tags.SequenceEqual(System.Text.RegularExpressions.Regex.Matches(localized,@"`[a-z]\{[^}]*\}")
                        .Cast<System.Text.RegularExpressions.Match>().Select(match=>match.Value)),
                        "Narrative translation changed original effect tags: "+translation.source);
            }
            translations=NarrativeLocalization.MergeBatches(translations,
                json.Deserialize<NarrativeTranslationSources>(File.ReadAllText(Path.Combine(folder,"translation-source.json"))),
                Directory.GetFiles(Path.Combine(folder,"Translations"),"*.json")
                    .Select(path=>json.Deserialize<NarrativeTranslationBatch>(File.ReadAllText(path))));
            translations=NarrativeLocalization.Supplement(translations,
                json.Deserialize<NarrativeTranslationCatalog>(File.ReadAllText(
                    Path.Combine(folder,"localization-supplement.json"))));
            localization=new NarrativeLocalization(translations,()=>language);
            var chineseGlyphs=json.Deserialize<GlyphLibrary>(File.ReadAllText(Path.Combine(args[0],
                "Assets/StreamingAssets/PixelFonts/zh_hans.json"))).glyphs.ToDictionary(glyph=>glyph.character);
            Func<string,string> plain=text=>System.Text.RegularExpressions.Regex.Replace(text,
                @"`[a-z]\{[^}]*\}|`r","").Replace("``","`");
            Func<string,double> chineseWidth=text=>text.Sum(ch=>chineseGlyphs.TryGetValue(ch,out var glyph) ? glyph.advance : 5d);
            foreach(var translation in translations.entries.Where(entry=>!string.IsNullOrEmpty(entry.zh))) {
                var tags=System.Text.RegularExpressions.Regex.Matches(translation.source,@"`[a-z]\{[^}]*\}|`r")
                    .Cast<System.Text.RegularExpressions.Match>().Select(match=>match.Value);
                Check(tags.SequenceEqual(System.Text.RegularExpressions.Regex.Matches(translation.zh,@"`[a-z]\{[^}]*\}|`r")
                    .Cast<System.Text.RegularExpressions.Match>().Select(match=>match.Value)),
                    "Chinese translation changed effect markers: "+translation.source);
                Check(plain(translation.zh).All(ch=>char.IsControl(ch) || chineseGlyphs.ContainsKey(ch)),
                    "Chinese translation has a missing pixel glyph: "+translation.source);
                foreach(string page in NarrativeTextLayout.Pages(translation.zh,308,10,chineseWidth)) {
                    Check(page.Split('\n').Length<=10,"A Chinese dialogue page exceeds the frame height.");
                    Check(page.Split('\n').All(line=>chineseWidth(plain(line))<=308),
                        "Chinese text exceeds the original dialogue width: "+translation.source);
                }
            }
            var pressed=new HashSet<int>();
            var residentSprites=new HashSet<string>();
            int prefetchedSprites=0;
            var textureCatalog=json.Deserialize<NarrativeTextureCatalog>(
                File.ReadAllText(Path.Combine(folder,"texture-groups.json")));
            var artMetadata=(Dictionary<string,object>)json.DeserializeObject(
                File.ReadAllText(Path.Combine(folder,"Art/sprites.json")));
            var storyArt=((object[])artMetadata["sprites"]).Cast<Dictionary<string,object>>()
                .ToDictionary(sprite=>(string)sprite["name"]);
            var textureLoader=new NarrativeTextureLoader(textureCatalog,residentSprites.Contains,name=>{
                var sprite=storyArt[name];
                for(int frame=0;frame<System.Convert.ToInt32(sprite["count"]);frame++)
                    Check(File.Exists(Path.Combine(folder,"Art",name+"_"+frame+".png")),
                        "An original texture-loading task references missing sprite art: "+name);
                residentSprites.Add(name);prefetchedSprites++;
            });
            var saved=new Dictionary<string,object>();
            var deletedFiles=new List<string>();
            var catalog=json.Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],
                "Assets/StreamingAssets/Library/catalog.json")));
            var selectionData=json.Deserialize<SelectionData>(File.ReadAllText(Path.Combine(args[0],
                "Assets/StreamingAssets/Library/selection.json")));
            var selectionBridge=new OriginalSelectionBridge(catalog,selectionData,
                chart=>Chart.Load(Path.Combine(args[0],"Assets/StreamingAssets/Library",chart.file)));
            var audio=new List<string>();
            string destination="";
            int songId=-1,difficulty=-1;
            object playOptions=null;
            var session=new OriginalRoomSession(library,entries) {
                Input=(id,down)=>pressed.Contains(id),
                Read=(section,key,fallback)=>saved.TryGetValue(section+"."+key,out var stored) ? stored :
                    section=="profile" && key=="story_progress" ? 34d :
                    section=="profile" && key=="alpha_story_progress" ? 17d :
                    section=="neutronhexima" ? 1d : fallback,
                Write=(section,key,value)=>saved[section+"."+key]=value,
                Delete=(section,key)=>saved.Remove(section+"."+key),
                DeleteFile=name=>{deletedFiles.Add(name);return true;},
                RoomRequested=room=>destination=room,
                SongRequested=(id,diff,options)=>{songId=id;difficulty=diff;playOptions=options;},
                Audio=(operation,values)=>{
                    if(operation=="audio_play_sound") {audio.Add(GmlRuntime.String(values[0]));return 1d;}
                    if(operation=="audio_sound_length")
                        return selectionBridge.AudioLength(GmlRuntime.String(values[0])) ?? 0d;
                    return false;
                }
            };
            var flowchart=json.Deserialize<FlowchartDefinition>(File.ReadAllText(
                Path.Combine(args[0],"Assets/StreamingAssets/Flowchart/nodes.json")));
            var episodeNode=flowchart.nodes.Single(node=>node.property=="ss_c1_e1_1");
            var prologueNode=flowchart.nodes.Single(node=>node.property=="scene_opening_story");
            Check(episodeNode.OpensStory(34) && session.Supports(episodeNode.Destination(34)),
                "The Episode 1 flowchart destination has no original room implementation.");
            Check(session.Supports(prologueNode.Destination(34)),
                "The Prologue flowchart destination has no original room implementation.");
            var episodeEntry=episodeNode.RoomEntry(34);
            Check(episodeEntry.destination=="scene_story" && episodeEntry.episode=="ss_c1_e1_1" &&
                episodeEntry.action=="room", "The flowchart lost its Episode 1 room or script argument.");
            var prologueEntry=prologueNode.RoomEntry(34);
            Check(prologueEntry.destination=="scene_opening_story" && prologueEntry.episode=="",
                "The prologue entry must use its original room creation script.");
            foreach(var node in flowchart.nodes.Where(node=>node.OpensStory(34))) {
                var entry=node.RoomEntry(34);
                Check(session.Supports(entry.destination) &&
                    library.nodes.Any(ast=>ast.op=="function" && ast.text==entry.episode),
                    "A story flowchart entry has no imported episode: "+entry.episode);
            }
            session.Configure=runtime=>{
                runtime.LocalizeString=localization.Translate;
                textureLoader.Bind(runtime);
                runtime.BindNative("steam_get_user_steam_id",a=>0d);
                runtime.global["default_font"]=runtime.global["default_font_vec"]="fnt_phosphor";
                runtime.global["op_bgm_volume"]=runtime.global["op_se_volume"]=1d;
                runtime.global["op_textsfx"]=false;runtime.global["op_access_contentwarnings"]=false;
                runtime.global["op_access_unlockallsongs"]=true;
                runtime.global["op_note_hitsounds"]=0d;runtime.global["op_minusscore"]=1d;
                runtime.global["op_note_speed"]=5d;runtime.global["op_mirror"]=0d;
                runtime.global["songselect_difficulty"]=0d;
                if(!runtime.global.ContainsKey("last_soundscan_map")) runtime.global["last_soundscan_map"]=-1d;
                if(!runtime.global.ContainsKey("last_soundscan_arcade_difficulty"))
                    runtime.global["last_soundscan_arcade_difficulty"]=-1d;
                runtime.global["name"]="Player";runtime.global["version_number"]="1.0";
                runtime.BindHostValue("c_fuchsia",16711935d);runtime.BindHostValue("fa_top",0d);
                runtime.BindHostValue("working_directory","");
                foreach(string name in new[]{"keyboard_check","keyboard_check_pressed","keyboard_check_released","mouse_check_button",
                    "mouse_check_button_pressed","alphanumeric_keybinds","steam_set_achievement"})
                    runtime.BindHostFunction(name,a=>false);
                foreach(string name in new[]{"reset_resolution","reset_gui_resolution","maximize_resolution","maximize_gui_resolution",
                    "set_resolution_multiplier","np_setpresence","np_setpresence_more"})
                    runtime.BindHostFunction(name,a=>null);
                runtime.BindNative("file_exists",a=>GmlRuntime.String(a[0])=="44key.vsd" ||
                    File.Exists(Path.Combine(folder,GmlRuntime.String(a[0]))) ||
                    GmlRuntime.String(a[0]).StartsWith("Charts/") &&
                    File.Exists(Path.Combine(args[0],"Assets/StreamingAssets/Library",GmlRuntime.String(a[0]))));
                runtime.BindNative("file_text_open_read",a=>{
                    string name=GmlRuntime.String(a[0]),path=Path.Combine(folder,name);
                    if(name=="blacklist.vsd" && !File.Exists(path))return new Queue<string>();
                    return new Queue<string>(File.ReadAllLines(path));
                });
                runtime.BindNative("file_text_eof",a=>((Queue<string>)a[0]).Count==0);
                runtime.BindNative("file_text_read_real",a=>double.Parse(((Queue<string>)a[0]).Peek()));
                runtime.BindNative("file_text_readln",a=>((Queue<string>)a[0]).Dequeue());
                runtime.UtcNow=()=>new DateTime(2026,10,13,16,0,0,DateTimeKind.Utc);
                var metadata=(Dictionary<string,object>)ConvertData(json.DeserializeObject(File.ReadAllText(Path.Combine(folder,"songs.json"))));
                var songs=(List<object>)metadata["songs"];
                var list=Enumerable.Repeat<object>(null,1+(int)songs.Max(song=>GmlRuntime.Number(GmlRuntime.Member(song,"song_id")))).ToList();
                foreach(Dictionary<string,object> song in songs) {
                    var diffs=(List<object>)song["diffs"];
                    for(int i=0;i<diffs.Count;i++) {
                        song["difficulty_display_"+(i+1)]=GmlRuntime.Member(diffs[i],"level");
                        song["difficulty_constant_"+(i+1)]=GmlRuntime.Member(diffs[i],"constant");
                        song["note_designer_"+(i+1)]=GmlRuntime.Member(diffs[i],"designer");
                    }
                    song["jacket"]="original-jacket";
                    list[(int)GmlRuntime.Number(song["song_id"])]=song;
                }
                runtime.global["song_list"]=list;
                runtime.global["unlocked_songs"]=list.Select(song=>(object)new List<object>{
                    song!=null,song!=null,song!=null,song!=null}).ToList();
                runtime.BindHostFunction("process_song_unlocks",a=>null);
                if(runtime.room=="scene_soundscan" || runtime.room=="scene_tamasatchi") {
                    selectionBridge.Bind(runtime,session.Read);
                    runtime.Invoke("create_soundscan_maps",runtime.global);
                    if(runtime.room=="scene_tamasatchi") runtime.Invoke("process_soundscan_unlocks",runtime.global);
                }
                runtime.BindNative("steam_upload_score",a=>false);
                runtime.SpriteSize=name=>new Vector2(320,180);
                runtime.SpriteOrigin=name=>Vector2.zero;
                runtime.MeasureText=(font,text)=>language==1 ? chineseWidth(text) : text.Length*5;
                runtime.LoadAnimationCurves(json.Deserialize<GmlAnimationLibrary>(
                    File.ReadAllText(Path.Combine(folder,"animation-curves.json"))).curves);
            };
            Action<int> frames=count=>{for(int i=0;i<count;i++){session.Step(1d/60);pressed.Clear();}};
            Action noMissing=()=>Check(session.Runtime.missing.Count==0,
                session.Runtime.room+": missing calls "+string.Join(", ",session.Runtime.missing.OrderBy(name=>name)));
            if(args.Contains("--rpg")) {
                session.Exploration=json.Deserialize<ExplorationCatalog>(
                    File.ReadAllText(Path.Combine(folder,"exploration.json")));
                var maps=json.Deserialize<MapLibrary>(File.ReadAllText(Path.Combine(folder,"rooms.json")));
                var originalConfigure=session.Configure;
                session.Configure=runtime=>{
                    originalConfigure(runtime);
                    ContentVideoFixture.Bind(runtime,args[0]);
                    runtime.BindHostValue("working_directory","");
                    runtime.BindNative("url_open",a=>null);
                    var sprites=session.Exploration.sprites.ToDictionary(s=>s.name);
                    runtime.SpriteSize=name=>sprites.TryGetValue(name,out var sprite)?
                        new Vector2(sprite.width,sprite.height):new Vector2(320,180);
                    runtime.SpriteOrigin=name=>sprites.TryGetValue(name,out var sprite)?
                        new Vector2(sprite.x,sprite.y):Vector2.zero;
                };
                session.LoadLayers=runtime=>{
                    foreach(var layer in maps.rooms.Single(r=>r.name==runtime.room).layers) {
                        var state=new GmlObject {
                            {"x",layer.x},{"y",layer.y},{"depth",layer.depth},{"visible",layer.visible}
                        };
                        runtime.layers[layer.name]=state;
                        runtime.LoadLayerTilemap(layer.name,layer.tilemap,layer.tilemapLayer);
                    }
                };
                if(args.Contains("--rpg-links") || args.Contains("--rpg-interactions")) {
                    var template=session;
                    Func<OriginalRoomSession> fresh=()=>new OriginalRoomSession(library,entries) {
                        Configure=template.Configure,Input=template.Input,Released=template.Released,
                        Read=template.Read,Write=template.Write,Audio=template.Audio,
                        RoomRequested=template.RoomRequested,SongRequested=template.SongRequested,
                        LoadLayers=template.LoadLayers,Exploration=template.Exploration
                    };
                    if(args.Contains("--rpg-interactions")) {
                        var interactions=new List<object>();
                        foreach(var source in entries.rooms.Where(r=>r.name.StartsWith("rpg_"))) {
                            session=fresh();pressed.Clear();session.Open(source.name);frames(2);
                            int count=session.Runtime.instances.Count(o=>GmlRuntime.Member(o,"interact") is GmlFunction);
                            for(int index=0;index<count;index++) {
                                string actor="";
                                try {
                                    session=fresh();pressed.Clear();session.Open(source.name);frames(2);
                                    var candidates=session.Runtime.instances.Where(o=>GmlRuntime.Member(o,"interact") is GmlFunction).ToArray();
                                    if(index>=candidates.Length) continue;
                                    var interactable=candidates[index];actor=interactable.type;
                                    session.Runtime.Invoke(GmlRuntime.Member(interactable,"interact"),interactable);
                                    for(int frame=0;frame<180;frame++) {
                                        if(frame%6==0) pressed.Add(4);
                                        frames(1);
                                    }
                                    session.Runtime.Draw();
                                    Check(session.Runtime.missing.Count==0,string.Join(",",session.Runtime.missing));
                                    interactions.Add(new {room=source.name,index,actor,status="pass"});
                                }
                                catch(Exception error) {
                                    interactions.Add(new {room=source.name,index,actor,status="fail",error=error.ToString()});
                                    Console.WriteLine(source.name+"/"+actor+": "+error.Message);
                                }
                            }
                        }
                        File.WriteAllText(Path.Combine(args[0],"Verification/rpg-interactions.json"),json.Serialize(interactions));
                        Console.WriteLine("RPG interactions: "+interactions.Count+" checked.");
                        return;
                    }
                    var links=new List<object>();
                    string linkFilter=args.FirstOrDefault(a=>a.StartsWith("--only="))?.Substring(7);
                    foreach(var source in entries.rooms.Where(r=>r.name.StartsWith("rpg_") &&
                        (linkFilter==null || linkFilter.Split(',').Contains(r.name)))) {
                        session=fresh();session.Open(source.name);frames(2);
                        int count=session.Runtime.instances.Count(o=>session.Runtime.IsObject(o,"o_trigger_zone_warp"));
                        for(int zone=0;zone<count;zone++) {
                            string target="",tag="";
                            try {
                                session=fresh();pressed.Clear();destination="";session.Open(source.name);frames(2);
                                var runtime=session.Runtime;
                                var trigger=runtime.instances.Where(o=>runtime.IsObject(o,"o_trigger_zone_warp")).ElementAt(zone);
                                target=GmlRuntime.String(GmlRuntime.Member(trigger,"warpRoom"));
                                tag=GmlRuntime.String(GmlRuntime.Member(trigger,"warpTag"));
                                var player=runtime.instances.FirstOrDefault(o=>runtime.IsObject(o,"obj_player_actor"));
                                Check(player!=null,"Warp map has no player.");
                                player["moving"]=false;
                                runtime.Invoke(GmlRuntime.Member(trigger,"trigger"),trigger);
                                frames(1);
                                if(target.Length>0 && target!=source.name) {
                                    Check(destination==target,"Warp did not request its original destination: "+target);
                                    Check(session.Supports(target),"Warp destination is not imported: "+target);
                                    session.Open(target);
                                    var landing=session.Runtime.instances.FirstOrDefault(o=>
                                        session.Runtime.IsObject(o,"o_trigger_warp_tag") &&
                                        GmlRuntime.String(GmlRuntime.Member(o,"name"))==tag);
                                    Check(landing!=null,"Original destination tag is missing: "+target+"/"+tag);
                                    frames(3);
                                    player=session.Runtime.instances.FirstOrDefault(o=>session.Runtime.IsObject(o,"obj_player_actor"));
                                    Check(player!=null && GmlRuntime.Number(player["tx"])==GmlRuntime.Number(landing["tx"]) &&
                                        GmlRuntime.Number(player["ty"])==GmlRuntime.Number(landing["ty"]),
                                        "Warp did not place the player on the original destination tile.");
                                    Check(GmlRuntime.Member(session.Runtime.global,"warp_tag")==null,"Arrival tag was not consumed: "+
                                        GmlRuntime.String(GmlRuntime.Member(landing,"activated"))+"/"+
                                        GmlRuntime.String(GmlRuntime.Member(landing,"name"))+" pending "+
                                        string.Join(",",(GmlRuntime.Member(session.Runtime.global,"warp_tag") as List<object> ??
                                            new List<object>()).Select(GmlRuntime.String)));
                                }
                                Check(session.Runtime.missing.Count==0,"Warp missing calls: "+string.Join(",",session.Runtime.missing));
                                links.Add(new {room=source.name,zone,target,tag,status="pass"});
                            }
                            catch(Exception error) {
                                links.Add(new {room=source.name,zone,target,tag,status="fail",error=error.ToString()});
                                Console.WriteLine(source.name+" -> "+target+"/"+tag+": "+error.Message);
                            }
                        }
                    }
                    File.WriteAllText(Path.Combine(args[0],"Verification/rpg-links.json"),json.Serialize(links));
                    Console.WriteLine("RPG links: "+links.Count+" checked.");
                    return;
                }
                var rows=new List<object>();
                if(args.Contains("--rpg-workflows")) {
                    session.ResetExplorationEntry();session.Open("rpg_hub_1");frames(2);
                    var runtime=session.Runtime;
                    var player=runtime.instances.Single(o=>o.type=="obj_player_actor");
                    double startX=GmlRuntime.Number(player["tx"]),startY=GmlRuntime.Number(player["ty"]);
                    bool moved=false;
                    foreach(var step in new[]{new[]{-1,0,11},new[]{1,0,12},new[]{0,-1,13},new[]{0,1,14}}) {
                        double tx=startX+step[0],ty=startY+step[1];
                        if(!GmlRuntime.Truth(runtime.Invoke("can_move_to_tile",player,tx,ty))) continue;
                        pressed.Add(step[2]);frames(1);frames(12);
                        Check(GmlRuntime.Number(player["tx"])==tx && GmlRuntime.Number(player["ty"])==ty &&
                            !GmlRuntime.Truth(player["moving"]),"Original arrow input did not complete its tile movement.");
                        moved=true;break;
                    }
                    Check(moved,"Original starting tile has no traversable neighbouring tile.");
                    runtime.Draw();
                    Check(runtime.TilemapViewport.Value.y>0,"The exploration camera did not follow the player.");
                    session.Open("rpg_hub_2");frames(2);runtime=session.Runtime;
                    player=runtime.instances.First(o=>o.type=="obj_player_actor");
                    var saver=runtime.instances.First(o=>o.type=="o_ch0_save");
                    runtime.Invoke(GmlRuntime.Member(saver,"interact"),saver);frames(65);
                    var saveMenu=runtime.instances.First(o=>o.type=="o_c0_savemenu");
                    saveMenu["cursor_pos"]=0d;
                    pressed.Add(4);frames(1);frames(65);
                    Check(GmlRuntime.String(saved["betweenspace.last_room"])=="rpg_hub_2" &&
                        GmlRuntime.Number(saved["betweenspace.last_x"])==GmlRuntime.Number(player["tx"]) &&
                        GmlRuntime.Number(saved["betweenspace.last_y"])==GmlRuntime.Number(player["ty"]),
                        "Original save-point interaction did not persist the room and tile.");
                    session.ResetExplorationEntry();session.Open("rpg_misc_sentinel");frames(2);
                    runtime=session.Runtime;
                    var sentinel=runtime.instances.First(o=>runtime.IsObject(o,"o_ch0_sentinelsong"));
                    sentinel["truediff"]=0d;songId=-1;
                    runtime.RunEvent(sentinel,"Other_10");frames(1);
                    int expected=(int)GmlRuntime.Number(GmlRuntime.Member(sentinel["song"],"song_id"));
                    Check(songId==expected && difficulty==0 &&
                        GmlRuntime.Truth(GmlRuntime.Member(playOptions,"betweenspace")) &&
                        GmlRuntime.String(GmlRuntime.Member(playOptions,"clear_room"))=="rpg_misc_sentinel",
                        "Original sentinel could not launch its chart and retain its return room.");
                    var position=GmlRuntime.Member(runtime.global,"c0_position");
                    var result=new PlaySession(new Chart{total=10,notes=Array.Empty<Note>()});
                    result.weight=10;
                    runtime.global["op_autoplay"]=false;
                    var attempt=new OriginalSongAttempt(runtime,(Dictionary<string,object>)playOptions);
                    attempt.Finish("clear",result,expected,"OPENING",100);
                    string gradeKey="betweenspace.sg_"+expected+"_opn";
                    Check(GmlRuntime.Number(saved[gradeKey])==ResultsState.Grade(result.Score),
                        "Exploration completion did not save its original grade.");
                    Check(ReferenceEquals(position,runtime.global["c0_position"]),
                        "Exploration settlement lost the return position.");
                    Check(GmlRuntime.Number(runtime.global["scape_crystals_earned"])>=0,
                        "Exploration settlement lost its crystal reward.");
                    double gain=GmlRuntime.Number(runtime.global["scape_crystals_earned"]);
                    attempt.Finish("clear",result,expected,"OPENING",100);
                    Check(GmlRuntime.Number(runtime.global["scape_crystals_earned"])==gain,
                        "Exploration completion settled twice.");
                    session.Open("rpg_misc_sentinel");frames(2);
                    player=session.Runtime.instances.First(o=>o.type=="obj_player_actor");
                    Check(GmlRuntime.Number(player["tx"])==GmlRuntime.Number(GmlRuntime.Member(position,"x")) &&
                        GmlRuntime.Number(player["ty"])==GmlRuntime.Number(GmlRuntime.Member(position,"y")),
                        "Returning from a chart did not restore the exploration tile.");
                    Check(session.Runtime.missing.Count==0,"Workflow missing calls: "+string.Join(",",session.Runtime.missing));
                    Console.WriteLine("PASS: exploration movement, camera, save point, chart launch, original rewards and return.");
                    return;
                }
                string filter=args.FirstOrDefault(a=>a.StartsWith("--only="))?.Substring(7);
                foreach(var room in entries.rooms.Where(r=>r.name.StartsWith("rpg_") &&
                    (filter==null || filter.Split(',').Contains(r.name)))) {
                    try {
                        pressed.Clear(); destination="";
                        session.Open(room.name);
                        frames(20);
                        session.Runtime.Draw();
                        var player=session.Runtime.instances.FirstOrDefault(o=>o.type=="obj_player_actor");
                        if(player!=null) {
                            foreach(int key in new[]{11,12,13,14}) {
                                pressed.Add(key);session.Step(1d/60);pressed.Clear();frames(10);
                            }
                            pressed.Add(4);frames(1);frames(30);
                            pressed.Add(5);frames(1);frames(65);
                            session.Runtime.Draw();
                        }
                        var missing=session.Runtime.missing.OrderBy(s=>s).ToArray();
                        rows.Add(new {room=room.name,status=missing.Length==0?"pass":"missing",missing,
                            destination,draws=session.Runtime.draws.Count});
                        Console.WriteLine(room.name+": "+(missing.Length==0?"pass":string.Join(", ",missing)));
                    }
                    catch(Exception error) {
                        rows.Add(new {room=room.name,status="error",error=error.ToString()});
                        Console.WriteLine(room.name+": "+error.Message);
                    }
                }
                File.WriteAllText(Path.Combine(args[0],"Verification/rpg-runtime.json"),json.Serialize(rows));
                return;
            }
            if(args.Contains("--all-stories")) {
                var sourceSession=session;
                var rows=new List<object>();
                string[] scripts=library.nodes.Where(node=>node.op=="declare" &&
                    node.text.StartsWith("ss_",StringComparison.Ordinal)).Select(node=>node.text)
                    .Distinct().OrderBy(name=>name,StringComparer.Ordinal).ToArray();
                string only=args.FirstOrDefault(arg=>arg.StartsWith("--only=",StringComparison.Ordinal));
                if(only!=null) {
                    var selected=new HashSet<string>(only.Substring(7).Split(','));
                    scripts=scripts.Where(selected.Contains).ToArray();
                }
                string selectedLanguage=args.FirstOrDefault(arg=>arg.StartsWith("--language=",StringComparison.Ordinal));
                foreach(int currentLanguage in selectedLanguage==null?new[]{0,1,2}:new[]{int.Parse(selectedLanguage.Substring(11))})
                    foreach(string script in scripts) {
                        language=currentLanguage;saved.Clear();destination="";songId=-1;
                        int step=0;
                        var row=new Dictionary<string,object> {{"script",script},{"language",language}};
                        try {
                            session=new OriginalRoomSession(library,entries) {
                                Configure=sourceSession.Configure,Read=sourceSession.Read,Write=sourceSession.Write,
                                Audio=(operation,values)=>operation=="precise_audio_get_time" ||
                                    operation=="audio_sound_get_track_position"?(object)(step/60d):
                                    sourceSession.Audio(operation,values),
                                Delete=sourceSession.Delete,DeleteFile=_=>false,
                                RoomRequested=room=>destination=room,
                                SongRequested=(id,diff,options)=>songId=id,
                                Input=(id,down)=>id==9 && !down || (id==4 || id==20 ||
                                    id==0 && session?.Runtime?.instances.Any(o=>o.type=="o_e26_dualbumper")==true) && step%6==0
                            };
                            var configure=sourceSession.Configure;
                            session.Configure=runtime=> {
                                configure(runtime);
                                ContentVideoFixture.Bind(runtime,args[0]);
                            };
                            session.Open("scene_story",script,script);
                            var seen=new HashSet<string>();
                            for(step=0;step<36000 && destination=="" && songId<0;step++) {
                                ContentVideoFixture.Step(session.Runtime);
                                session.Step(1d/60);
                                if(step%30==0) {
                                    session.Runtime.Draw();
                                    var box=GmlRuntime.Member(session.Runtime.global,"textbox");
                                    string text=GmlRuntime.String(GmlRuntime.Member(box,"feedstr"));
                                    if(text!="")seen.Add(text);
                                }
                                if(step%600==0) File.WriteAllText(Path.Combine(args[0],
                                    "Verification/current-story.json"),json.Serialize(new {
                                        script,language,frame=step,
                                        text=GmlRuntime.String(GmlRuntime.Member(
                                            GmlRuntime.Member(session.Runtime.global,"textbox"),"feedstr")),
                                        objects=session.Runtime.instances.Where(item=>!item.destroyed)
                                            .Select(item=>item.type).ToArray()
                                    }));
                                if(session.Runtime.missing.Count>0) break;
                            }
                            row["frames"]=step;row["dialogue"]=seen.Count;
                            row["destination"]=destination!=""?destination:songId>=0?"song:"+songId:"";
                            row["missing"]=session.Runtime.missing.OrderBy(name=>name).ToArray();
                            row["lastText"]=GmlRuntime.String(GmlRuntime.Member(
                                GmlRuntime.Member(session.Runtime.global,"textbox"),"feedstr"));
                            row["objects"]=session.Runtime.instances.Where(instance=>!instance.destroyed)
                                .Select(instance=>instance.type).Distinct().OrderBy(name=>name).ToArray();
                            row["status"]=session.Runtime.missing.Count>0?"missing":
                                destination=="" && songId<0?"incomplete":"pass";
                        }
                        catch(Exception exception) {row["status"]="fail";row["error"]=exception.ToString();}
                        rows.Add(row);
                        if(rows.Count%10==0 || (string)row["status"]!="pass")
                            Console.WriteLine("STORY "+rows.Count+"/"+(scripts.Length*(selectedLanguage==null?3:1))+" "+script+
                                " lang="+language+" "+row["status"]);
                        File.WriteAllText(Path.Combine(args[0],"Verification/all-story-runtime.json"),json.Serialize(rows));
                    }
                int failures=rows.Cast<Dictionary<string,object>>().Count(row=>(string)row["status"]!="pass");
                Console.WriteLine("STORY AUDIT: "+rows.Count+" cases, "+failures+" require inspection.");
                Environment.ExitCode=failures==0?0:1;
                return;
            }
            session.Open("scene_tamasatchi");
            frames(1);
            var tama=session.Runtime.instances.Single(instance=>instance.type=="o_tamasatchi_master");
            Check(GmlRuntime.Number(tama["mode"])==0 && GmlRuntime.Number(tama["level"])==1,
                "Tamasatchi did not initialize its original main menu and starting level.");
            Check(GmlRuntime.Number(session.Runtime.Invoke("unix_timestamp",session.Runtime.global))==1791907200d,
                "Original unix_timestamp did not use the UTC calendar clock.");
            Check(GmlRuntime.Number(tama["last_shop_datetime"])==1607747597d,
                "An explicit original date was replaced with the current time, locking the initial shop.");
            session.Runtime.Draw();
            Check(session.Runtime.draws.Any(draw=>draw.texture=="sp_tama_window1") &&
                session.Runtime.draws.Any(draw=>draw.texture=="sp_tama_menu"),"Tamasatchi original art was not drawn.");
            var tamaItems=(List<object>)tama["items"];
            Action<int> tamaConfirm=index=>{tama["cursor_pos"]=(double)index;pressed.Add(4);frames(1);};
            Action tamaBack=()=>{pressed.Add(5);frames(1);};
            session.Runtime.global["money"]=1000d;
            tamaConfirm(2);
            Check(GmlRuntime.Number(tama["mode"])==2,"Initial Tamasatchi shop is incorrectly on cooldown.");
            pressed.Add(4);frames(1);
            Check(GmlRuntime.Number(tama["tickets"])==7 && GmlRuntime.Number(saved["profile.money"])==900 &&
                GmlRuntime.Number(tama["purchases_remaining"])==2,"Shop did not persist its original cost and reward.");
            pressed.Add(4);frames(1);pressed.Add(4);frames(1);
            Check(GmlRuntime.Number(tama["mode"])==0 && GmlRuntime.Number(tama["tickets"])==11 &&
                GmlRuntime.Number(tama["last_shop_datetime"])==1791907200d,"Third purchase did not close the shop with its cooldown.");
            tamaConfirm(2);Check(GmlRuntime.Number(tama["mode"])==0,"Closed shop allowed more purchases.");
            tamaConfirm(3);tama["cursor_pos_2"]=4d;pressed.Add(4);frames(1);
            Check(GmlRuntime.Number(tama["level"])==2 && GmlRuntime.Number(saved["tama.level"])==2 &&
                GmlRuntime.Number(GmlRuntime.Member(tamaItems[5],"count"))==0,"Powersave did not consume and save a level.");
            tamaBack();tamaConfirm(1);tama["cursor_pos_2"]=8d;pressed.Add(4);frames(1);
            Check(GmlRuntime.Number(tama["class"])==8 && GmlRuntime.Number(tama["level"])==2,
                "All-content unlock did not expose classes independently of saved progression.");
            tamaConfirm(0);session.Runtime.AppendKeyboardInput(new string('\b',session.Runtime.KeyboardString.Length)+"Test Avatar");
            pressed.Add(4);frames(1);
            frames(300);
            Check(GmlRuntime.String(saved["tama.name"])=="Test Avatar","Renamed avatar was not saved by the original alarm: saved="+
                GmlRuntime.String(saved["tama.name"])+", name="+GmlRuntime.String(tama["name"])+", mode="+
                GmlRuntime.String(tama["mode"])+", keyboard="+session.Runtime.KeyboardString);
            session.Open("scene_tamasatchi");frames(1);
            tama=session.Runtime.instances.Single(instance=>instance.type=="o_tamasatchi_master");
            Check(GmlRuntime.Number(tama["level"])==2 && GmlRuntime.Number(tama["class"])==8 &&
                GmlRuntime.Number(tama["tickets"])==11 && GmlRuntime.String(tama["name"])=="Test Avatar",
                "Tamasatchi failed to restore its original profile state.");
            tamaConfirm(4);
            for(int i=0;i<101;i++) {
                OriginalTamasatchiInput.TryHandle(session.Runtime,160,80,false,true,0,id=>pressed.Add(id),id=>pressed.Add(id));
                frames(1);
            }
            Check(GmlRuntime.Number(tama["tickets"])==10 && GmlRuntime.Number(tama["gacha_state"])==2,
                "Mouse-held Satchapon did not spend one ticket and grant an item.");
            tamaBack();tamaConfirm(5);frames(60);
            Check(GmlRuntime.Number(tama["mode"])==5 && GmlRuntime.Number(tama["battle_state"])==1,
                "Original Tamasatchi trial did not reach action selection.");
            double enemyHp=GmlRuntime.Number(GmlRuntime.Member(tama["enemy"],"hp"));
            pressed.Add(4);frames(61);
            Check(GmlRuntime.Number(GmlRuntime.Member(tama["enemy"],"hp"))<enemyHp,
                "Original Tamasatchi attack did not damage the enemy.");
            tama["battle_state"]=6d;tama["timer"]=1d;frames(1);
            Check(GmlRuntime.Number(tama["mode"])==0 && GmlRuntime.Number(saved["tama.defeated_enemies"])==1,
                "Tamasatchi victory did not save progression and return to its menu.");
            tamaConfirm(5);tama["battle_state"]=7d;tama["timer"]=1d;frames(1);
            Check(GmlRuntime.Number(tama["mode"])==0 && GmlRuntime.Number(tama["defeated_enemies"])==1,
                "Tamasatchi failure changed defeated-enemy progression.");
            tama["defeated_enemies"]=21d;tamaConfirm(5);
            Check(GmlRuntime.Truth(tama["is_final_boss"]),"Final Tamasatchi trial was not recognized as the boss.");
            tama["battle_state"]=14d;tama["timer"]=1d;frames(1);
            Check(GmlRuntime.Number(tama["battle_state"])==15 && audio.Contains("acolyte_finaltama_2"),
                "Final boss phase change did not request original phase-two music.");
            session.Runtime.BindNative("audio_sound_get_track_position",values=>2d);
            frames(1);
            Check(GmlRuntime.Truth(tama["tama_final_phase2"]) && GmlRuntime.Number(tama["battle_state"])==1,
                "Final boss did not wait for and resume at its original musical phase-change cue.");
            tama["cursor_pos_2"]=0d;
            foreach(int drawMode in Enumerable.Range(0,7)) {
                tama["mode"]=(double)drawMode;
                session.Runtime.Draw();
                foreach(var command in session.Runtime.draws.Where(draw=>draw.kind=="sprite" &&
                    draw.texture!=null && draw.texture.StartsWith("sp_tama_")))
                    Check(storyArt.ContainsKey(command.texture),"Tamasatchi drawing references missing art: "+command.texture);
                Check(session.Runtime.draws.Where(draw=>draw.kind=="text").All(draw=>
                    draw.text!=null && draw.text!="null"),"Tamasatchi draw mode contains null UI text: "+drawMode);
            }
            tama["mode"]=5d;
            tama["battle_state"]=13d;tama["timer"]=1d;frames(1);
            Check(GmlRuntime.Truth(saved["tama.finalkey"]) && GmlRuntime.Number(tama["defeated_enemies"])==22,
                "Final Tamasatchi victory did not save the Tama Key.");
            tamaConfirm(5);
            Check(GmlRuntime.Number(tama["ascension"])==1 && GmlRuntime.Number(tama["defeated_enemies"])==0,
                "Tamasatchi ascension did not restart the original enemy ladder.");
            tamaBack();frames(61);
            Check(destination=="scene_mainmenu","Tamasatchi original exit transition did not return to the homepage.");
            foreach(var sprite in storyArt.Where(pair=>pair.Key.StartsWith("sp_tama_")))
                for(int frame=0;frame<Convert.ToInt32(sprite.Value["count"]);frame++)
                    Check(File.Exists(Path.Combine(folder,"Art",sprite.Key+"_"+frame+".png")),
                        "Tamasatchi original sprite frame was not exported: "+sprite.Key+"/"+frame);
            foreach(string asset in audio.Distinct())
                Check(File.Exists(Path.Combine(args[0],"Assets/StreamingAssets/OriginalAudio",asset+".ogg")) ||
                    selectionBridge.AudioPath(asset)!=null,"Tamasatchi original sound was not exported: "+asset);
            noMissing();
            if(args.Contains("--tamasatchi-only")) {
                Console.WriteLine("PASS: Tamasatchi original shop, cooldowns, items, classes, naming, save restore, mouse hold, trial, final boss, key, ascension, exit and assets.");
                return;
            }
            session.Open(episodeEntry.destination,episodeEntry.episode,"Episode 1");
            frames(180);
            var textbox=(GmlObject)session.Runtime.global["textbox"];
            Check(GmlRuntime.String(textbox["feedstr"])=="The Tanegashima Precinct.","Original first dialogue did not appear.");
            Check(audio.Contains("bgs_story_road"),"Original story music was not requested.");
            noMissing();
            pressed.Add(4);frames(2);frames(120);pressed.Add(4);frames(2);
            textbox=(GmlObject)session.Runtime.global["textbox"];
            Check(GmlRuntime.String(textbox["feedstr"]).StartsWith("Not by any means"),
                "Confirm did not advance original dialogue: "+GmlRuntime.String(textbox["feedstr"]));
            pressed.Add(5);frames(1);frames(60);
            var pause=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_story_pause");
            Check(GmlRuntime.Truth(session.Runtime.global["story_paused"]),"Story did not pause.");
            Check(GmlRuntime.Truth(pause["active"]),"Original pause animation did not become interactive.");
            pause["cursor_p"]=1d;pressed.Add(4);frames(1);frames(90);
            Check(destination=="scene_eventline","Original pause exit did not return to the flowchart.");
            noMissing();
            session.Open("scene_story","ss_c1_e1_1","Episode 1");
            frames(180);
            Check(GmlRuntime.String(GmlRuntime.Member(session.Runtime.global["textbox"],"feedstr"))==
                "The Tanegashima Precinct.","Re-entering Episode 1 retained the previous room's coroutine clock.");
            noMissing();
            session.Open("scene_opening_story");
            frames(180);
            noMissing();
            Check(audio.Contains("computerbuzz"),"Prologue did not request original computer audio: "+string.Join(", ",audio));
            Check(session.Runtime.instances.Any(instance=>instance.type=="obj_textboxHandler"),"Prologue original text handler is absent.");
            noMissing();
            session.Open("scene_neutronhexima");
            frames(1);
            var menu=session.Runtime.instances.Single(instance=>instance.type=="o_nh_gatemenu");
            Check(((List<object>)menu["gates"]).Count==5,"Neutron Hexima does not have five original gates.");
            noMissing();
            pressed.Add(12);frames(1);
            Check(GmlRuntime.Number(menu["current_gate"])==1,"Right did not change the selected gate.");
            pressed.Add(14);frames(1);
            Check(GmlRuntime.Number(menu["selected_level"])==3,"Up/down did not follow original tier selection.");
            pressed.Add(4);frames(1);frames(65);
            var confirm=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_songselect_newconfirm");
            Check(!GmlRuntime.Truth(menu["is_active"]),"Gate remains interactive under the original confirmation.");
            var confirmOptions=(List<object>)confirm["options"];
            Check(confirmOptions.Count==6 &&
                confirmOptions.All(option=>GmlRuntime.String(GmlRuntime.Member(option,"name"))!="Gauge Type") &&
                GmlRuntime.String(GmlRuntime.Member(confirmOptions[0],"name"))=="Difficulty",
                "Gate confirmation must include the original difficulty option and remove gauge selection.");
            Check(((List<object>)confirm["difficulties"]).Count==1,
                "Gate confirmation difficulty count="+((List<object>)confirm["difficulties"]).Count+
                ", allowed="+string.Join(",",(List<object>)GmlRuntime.Member(confirm["song"],"allowed_difficulties"))+
                ", encore="+GmlRuntime.String(GmlRuntime.Member(confirm["song"],"has_encore"))+
                ", missing="+string.Join(",",session.Runtime.missing));
            Check(GmlRuntime.Number(GmlRuntime.Member(((List<object>)confirm["difficulties"])[0],"id"))==3,
                "Original gate confirmation did not lock the selected difficulty.");
            noMissing();
            for(int option=0;option<confirmOptions.Count;option++) { pressed.Add(14);frames(1); }
            pressed.Add(4);frames(1);
            Check(songId==204 && difficulty==3,"Neutron gate did not request original song 204 / ENCORE.");
            Check(GmlRuntime.String(GmlRuntime.Member(GmlRuntime.Member(playOptions,"decrypt_style"),"name"))=="HEXIMA",
                "Neutron gate requested the wrong gauge: "+
                GmlRuntime.String(GmlRuntime.Member(GmlRuntime.Member(playOptions,"decrypt_style"),"name"))+
                ", styles="+GmlRuntime.String(session.Runtime.global["decrypt_styles"])+
                ", missing="+string.Join(",",session.Runtime.missing));
            Check(GmlRuntime.Number(GmlRuntime.Member(session.Runtime.global["hexima_gauge_specs"],"heal"))==70,
                "Tier IV healing must match original 70.");
            noMissing();
            foreach(int currentLanguage in new[]{1,2}) {
                language=currentLanguage;
                session.Open("scene_story","ss_c1_e1_1","Episode 1");
                frames(180);
                string expected=language==1 ? "种子岛警署。" : "種子島警察署。";
                Check(GmlRuntime.String(GmlRuntime.Member(session.Runtime.global["textbox"],"feedstr"))==expected,
                    "Episode 1 did not execute translated dialogue in language "+language);
                pressed.Add(5);frames(1);frames(60);
                var buttons=session.Runtime.instances.Where(instance=>!instance.destroyed &&
                    instance.type=="o_story_pausebutton").ToArray();
                Check(buttons.Length==2 && GmlRuntime.String(buttons[0]["txt"])==localization.Translate("Resume Story") &&
                    GmlRuntime.String(buttons[1]["txt"])==localization.Translate("Exit Scene"),
                    "Story pause menu did not follow the narrative language.");
                noMissing();
            }
            language=1;
            session.Open("scene_story","ss_c1_e1_2","Episode 1");
            frames(180);
            Check(GmlRuntime.String(GmlRuntime.Member(session.Runtime.global["textbox"],"feedstr"))==
                "和我刚才从窗外看到的一样，接待区连个人影都没有。",
                "Episode 1 continuation did not load its authored Chinese translation batch.");
            session.Runtime.Draw();
            Check(!session.Runtime.draws.Any(command=>command.owner=="background-particles" ||
                command.owner=="lane-hit-particles"),"Narrative room draws gameplay diamonds.");
            noMissing();
            session.Open("scene_story","ss_c1_e8_2","Episode 8");
            frames(180);
            Check(GmlRuntime.String(GmlRuntime.Member(session.Runtime.global["textbox"],"feedstr"))==
                localization.Translate("Did you seriously fall asleep in the ferry terminal? Hey. Hey! Saturday!"),
                "Episode 8 source-file alias did not load its authored Chinese translation batch.");
            session.Runtime.Draw();
            Check(!session.Runtime.draws.Any(command=>command.owner=="background-particles" ||
                command.owner=="lane-hit-particles"),"Later narrative room draws gameplay diamonds.");
            noMissing();
            foreach (var episode in new[] {
                new[] {"ss_c1_e19_1", "I opened the door that only she and I could see. Light streamed into the room, though it immediately left when I closed the door and disconnected my room from the world."},
                new[] {"ss_c1_e21_7", "The office, like the hallway and lobby, was shrouded in darkness."},
                new[] {"ss_c1_e24_2", "I knocked on Allison's door, and even then, I felt my hands shaking. A slight groan came from inside."},
                new[] {"ss_c1_e25_2", "I felt Allison's head fall on my shoulder. She was probably tired... not that I could blame her. It wasn't a long drive, but it felt simultaneously like an eternity and a nanosecond."}
            }) {
                session.Open("scene_story",episode[0],episode[0]);
                frames(180);
                var localizedTextbox=(GmlObject)session.Runtime.global["textbox"];
                string expected=localization.Translate(episode[1]);
                Check(expected!=episode[1] && GmlRuntime.String(localizedTextbox["feedstr"])==expected,
                    "Later original episode did not execute Chinese dialogue: "+episode[0]);
                var pages=(List<object>)localizedTextbox["unity_pages"];
                Check(pages.Count>0 && pages.All(page=>GmlRuntime.String(page).Split('\n').All(
                    line=>chineseWidth(plain(line))<=308)),
                    "Actual later-episode dialogue exceeds its frame: "+episode[0]);
                if(episode[0]=="ss_c1_e21_7")
                {
                    noMissing();
                    Check(prefetchedSprites>0 && !session.Runtime.instances.Any(instance=>
                        !instance.destroyed && instance.type=="obj_resource_loader"),
                        "Episode 21 did not finish its original texture-loading transition: sprites="+
                        prefetchedSprites+", loaders="+string.Join(",",session.Runtime.instances.Where(instance=>
                            !instance.destroyed && instance.type=="obj_resource_loader").Select(instance=>
                            "finished="+GmlRuntime.String(instance["finished"])+", alpha="+
                            GmlRuntime.String(instance["image_alpha"])+", tween="+
                            GmlRuntime.String(GmlRuntime.Member(instance,"__TweenEasyFade")))));
                }
                session.Runtime.Draw();
                Check(!session.Runtime.draws.Any(command=>command.owner=="background-particles" ||
                    command.owner=="lane-hit-particles"),"Later narrative room draws gameplay diamonds: "+episode[0]);
                noMissing();
            }
            language=0;
            session.Open("scene_soundscan");frames(2);noMissing();
            var scanMenu=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_soundscan_mapselect");
            Check(((List<object>)scanMenu["maps"]).Count>=21,"Original Soundscan map list is incomplete: "+
                ((List<object>)scanMenu["maps"]).Count+", version="+GmlRuntime.String(
                    session.Runtime.Invoke("get_ver_num",scanMenu))+", base="+
                ((List<object>)session.Runtime.global["ss_map_list"]).Count);
            Check(GmlRuntime.Truth(scanMenu["active"]),"Original Soundscan map list is not interactive.");
            Check(((List<object>)session.Runtime.global["soundscan_challenges"]).Count==31,
                "Top-level script initialization did not resolve all original challenge enum indices.");
            Check(GmlRuntime.Truth(scanMenu["void_open"]) && ((List<object>)scanMenu["maps"]).Any(map=>
                GmlRuntime.Number(GmlRuntime.Member(map,"map_id"))==101),
                "The all-content unlock policy did not make the original Void entry available: void="+
                GmlRuntime.String(scanMenu["void_open"])+", unlock="+
                GmlRuntime.String(session.Runtime.global["op_access_unlockallsongs"])+", maps="+
                string.Join(",",((List<object>)scanMenu["maps"]).Select(map=>
                    GmlRuntime.String(GmlRuntime.Member(map,"map_id")))));
            var beforePointerSaved=new Dictionary<string,object>(saved);
            string[] pointerGlobalKeys={"money","money_cap","battery_cap","soundscan_reroll_tickets"};
            var beforePointerGlobals=pointerGlobalKeys.ToDictionary(key=>key,key=>GmlRuntime.Member(session.Runtime.global,key));
            var absentPointerGlobals=pointerGlobalKeys.Where(key=>!session.Runtime.global.ContainsKey(key)).ToArray();
            session.Runtime.global["money"]=8000d;
            session.Runtime.global["money_cap"]=10000d;
            saved["ssv2.medals"]=3d;
            saved["ssv2.progression_points"]=saved["ssv2.currency_points"]=saved["ssv2.ticket_points"]=0d;
            saved["ssv2.respec_count"]=0d;
            int shopIndex=((List<object>)scanMenu["maps"]).FindIndex(map=>GmlRuntime.Number(GmlRuntime.Member(map,"map_id"))==99);
            for(int i=0;i<shopIndex;i++) {
                OriginalSoundscanInput.TryHandle(session.Runtime,20,80,false,-1,id=>pressed.Add(id));frames(1);
            }
            frames(90);noMissing();
            Check(GmlRuntime.Number(scanMenu["selected"])==shopIndex,"Mouse wheel did not reach the original ticket exchange.");
            OriginalSoundscanInput.TryHandle(session.Runtime,20,80,true,0,id=>pressed.Add(id));frames(1);frames(90);noMissing();
            var pointerShop=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_shop");
            double boostTicketsBefore=GmlRuntime.Number(GmlRuntime.Member(saved,"ssv2.boosttickets"));
            OriginalSoundscanInput.TryHandle(session.Runtime,150,57,true,0,id=>pressed.Add(id));
            Check(GmlRuntime.Number(pointerShop["cursor_pos"])==1 && !pressed.Contains(4),"Shop click purchased before selecting its row.");
            OriginalSoundscanInput.TryHandle(session.Runtime,150,57,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(saved["ssv2.boosttickets"])==boostTicketsBefore+3 &&
                GmlRuntime.Number(session.Runtime.global["money"])==6800 && GmlRuntime.Number(saved["profile.money"])==6800,
                "Mouse purchase did not save three original Boost Tickets and their 1200-point cost.");
            OriginalSoundscanInput.TryHandle(session.Runtime,150,85,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(session.Runtime.global["money"])==6800,"Clicking shop artwork spent money.");
            pressed.Add(5);frames(1);frames(90);noMissing();
            Check(pointerShop.destroyed && GmlRuntime.Truth(scanMenu["active"]),"Ticket exchange did not return to the original map list.");
            OriginalSoundscanInput.TryHandle(session.Runtime,20,80,false,-1,id=>pressed.Add(id));frames(1);frames(90);
            OriginalSoundscanInput.TryHandle(session.Runtime,20,80,true,0,id=>pressed.Add(id));frames(1);frames(90);noMissing();
            var pointerSpec=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_spec");
            OriginalSoundscanInput.TryHandle(session.Runtime,100,95,true,0,id=>pressed.Add(id));
            OriginalSoundscanInput.TryHandle(session.Runtime,100,95,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(saved["ssv2.ticket_points"])==1 &&
                GmlRuntime.Number(((List<object>)pointerSpec["upgrade_points"])[2])==1,"Mouse medal allocation did not persist Extra Tickets.");
            OriginalSoundscanInput.TryHandle(session.Runtime,100,122,true,0,id=>pressed.Add(id));
            Check(!pressed.Contains(4),"Selecting respec immediately spent points.");
            OriginalSoundscanInput.TryHandle(session.Runtime,100,122,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(saved["ssv2.ticket_points"])==0 && GmlRuntime.Number(saved["ssv2.respec_count"])==1 &&
                GmlRuntime.Number(session.Runtime.global["money"])==5300,"Mouse respec did not restore medals and save its original 1500-point cost.");
            pressed.Add(5);frames(1);frames(90);noMissing();
            Check(pointerSpec.destroyed && GmlRuntime.Truth(scanMenu["active"]) && GmlRuntime.Number(scanMenu["free_medals"])==3,
                "Medal page did not return its freed medals to the original map list.");
            saved.Clear();foreach(var pair in beforePointerSaved)saved[pair.Key]=pair.Value;
            foreach(var pair in beforePointerGlobals)session.Runtime.global[pair.Key]=pair.Value;
            foreach(string key in absentPointerGlobals)session.Runtime.global.Remove(key);
            scanMenu["selected"]=0d;scanMenu["y"]=0d;
            pressed.Add(13);frames(1);noMissing();
            Check(((List<object>)scanMenu["maps"]).Any(map=>GmlRuntime.Number(GmlRuntime.Member(map,"map_id"))==101),
                "Navigating the original map list removed Void despite all-content unlock.");
            scanMenu["selected"]=0d;
            session.Runtime.Draw();noMissing();
            pressed.Add(4);frames(1);frames(90);noMissing();
            Check(session.Runtime.instances.Any(instance=>!instance.destroyed && instance.type=="o_soundscan_map"),
                "Original Soundscan map selection did not create the route panel.");
            var scanMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_map");
            var scanPaths=(List<object>)scanMap["paths"];
            Check(scanPaths.Count==4 && scanPaths.All(row=>((List<object>)row).Count==4),
                "Original Soundscan did not generate all four difficulties and three paths.");
            string encoded=GmlRuntime.String(session.Runtime.Invoke("pdata_encode",scanMap,scanPaths,0d));
            var decoded=(List<object>)session.Runtime.Invoke("pdata_decode",scanMap,encoded,0d);
            Check(decoded!=null && decoded.Count==4,
                "The original Soundscan route save format did not decode: "+encoded);
            for(int scanDifficulty=0;scanDifficulty<4;scanDifficulty++) {
                var originalRow=(List<object>)scanPaths[scanDifficulty];
                var decodedRow=(List<object>)decoded[scanDifficulty];
                for(int route=0;route<3;route++)
                    Check(GmlRuntime.Number(GmlRuntime.Member(originalRow[route],"song_id"))==
                        GmlRuntime.Number(GmlRuntime.Member(decodedRow[route],"song_id")) &&
                        GmlRuntime.Number(GmlRuntime.Member(originalRow[route],"diff"))==
                        GmlRuntime.Number(GmlRuntime.Member(decodedRow[route],"diff")),
                        "Original Soundscan route save changed a chart.");
                Check(GmlRuntime.Number(originalRow[3])==GmlRuntime.Number(decodedRow[3]),
                    "Original Soundscan route save changed a challenge.");
            }
            Check(session.Runtime.Invoke("pdata_decode",scanMap,encoded,1d)==null,
                "The original Soundscan route checksum accepted a different map progress.");
            double initialRouteDifficulty=GmlRuntime.Number(scanMap["selected_difficulty"]);
            OriginalSoundscanInput.TryHandle(session.Runtime,100,22,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(scanMap["selected_difficulty"])==(initialRouteDifficulty+1)%4,
                "Mouse difficulty change did not execute the original route selection logic.");
            OriginalSoundscanInput.TryHandle(session.Runtime,100,7,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(scanMap["selected_difficulty"])==initialRouteDifficulty,"Route difficulty could not be restored by mouse.");
            OriginalSoundscanInput.TryHandle(session.Runtime,125,60,true,0,id=>pressed.Add(id));
            Check(GmlRuntime.Number(scanMap["selected_path"])==1 && !pressed.Contains(4),"Mouse route selection opened confirmation prematurely.");
            saved["ssv2.boosttickets"]=2d;
            songId=-1;
            OriginalSoundscanInput.TryHandle(session.Runtime,125,60,true,0,id=>pressed.Add(id));frames(1);frames(65);noMissing();
            var scanConfirm=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_songselect_newconfirm_soundscan");
            Check(GmlRuntime.Truth(scanConfirm["allow_boosting"]),"Original Soundscan confirmation does not offer boosts.");
            double confirmX=GmlRuntime.Number(scanConfirm["options_panel_x"])+1,confirmY=GmlRuntime.Number(scanConfirm["options_panel_y"])+1;
            var scanConfirmOptions=(List<object>)scanConfirm["options"];
            int noteOption=scanConfirmOptions.FindIndex(option=>GmlRuntime.String(GmlRuntime.Member(option,"name"))=="Note Sounds");
            int speedOption=scanConfirmOptions.FindIndex(option=>GmlRuntime.String(GmlRuntime.Member(option,"name"))=="Scroll Speed");
            int boostOption=scanConfirmOptions.FindIndex(option=>GmlRuntime.String(GmlRuntime.Member(option,"name"))=="Boost");
            Check(noteOption>=0 && speedOption>=0 && boostOption>=0,"Original confirmation lost its note, speed or boost option.");
            OriginalSoundscanInput.TryHandle(session.Runtime,40,40,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(songId==-1 && !scanConfirm.destroyed,"Clicking original confirmation jacket launched a song.");
            OriginalSoundscanInput.TryHandle(session.Runtime,confirmX+90,confirmY+22*noteOption+15,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(session.Runtime.global["op_note_hitsounds"])==1 && GmlRuntime.Number(saved["config.note_sounds"])==1,
                "Confirmation mouse value change did not save original note sounds.");
            OriginalSoundscanInput.TryHandle(session.Runtime,confirmX+50,confirmY+22*speedOption+3,true,0,id=>pressed.Add(id));
            Check(session.Runtime.instances.Any(instance=>!instance.destroyed && instance.type=="o_heightpreview"),
                "Mouse selection skipped the original scroll-speed preview callback.");
            OriginalSoundscanInput.TryHandle(session.Runtime,confirmX+90,confirmY+22*boostOption+15,false,-1,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(session.Runtime.global["soundscan_boosting"])==1 &&
                !session.Runtime.instances.Any(instance=>!instance.destroyed && instance.type=="o_heightpreview"),
                "Boost wheel change lost its original value or previous option cleanup.");
            OriginalSoundscanInput.TryHandle(session.Runtime,confirmX+50,confirmY+22*scanConfirmOptions.Count+5,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(saved["ssv2.boosttickets"])==1,"Mouse BEGIN SONG did not charge the selected original Boost Ticket.");
            Check(songId>=0 && GmlRuntime.Truth(GmlRuntime.Member(playOptions,"soundscan")) &&
                GmlRuntime.String(GmlRuntime.Member(playOptions,"clear_room"))=="scene_soundscan",
                "Original Soundscan confirmation did not request its song and return room.");
            var routeLaunch=new Dictionary<string,object>();
            OriginalSongLaunch.Apply(routeLaunch,playOptions as Dictionary<string,object>);
            Check(GmlRuntime.Truth(GmlRuntime.Member(routeLaunch,"in_soundscan")),
                "Actual original route confirmation did not activate the Soundscan gameplay adapter.");
            foreach(string outcome in new[]{"clear","fail","quit"})
                Check(OriginalSongLaunch.ReturnRoom(playOptions as Dictionary<string,object>,outcome)=="scene_soundscan",
                    "Actual original route confirmation lost its "+outcome+" return room.");
            var routeAttempt=new OriginalSongAttempt(session.Runtime,playOptions as Dictionary<string,object>);
            double routeProgress=GmlRuntime.Number(scanMap["map_progress"]);
            double routeMapId=GmlRuntime.Number(scanMap["map_id"]);
            double routeCap=GmlRuntime.Number(GmlRuntime.Member(
                ((List<object>)session.Runtime.global["soundscan_maps"])[(int)routeMapId],"max_ep"));
            var routeGates=(List<object>)scanMap["all_gates"];
            int routeGate=(int)GmlRuntime.Number(scanMap["current_gate"]);
            if(routeGate<routeGates.Count) routeCap=GmlRuntime.Number(GmlRuntime.Member(routeGates[routeGate],"ep_req"));
            var routeResultSession=new PlaySession(new Chart{total=10,notes=Array.Empty<Note>()});
            routeResultSession.weight=7; routeResultSession.counts[4]=1;
            routeAttempt.Finish("clear",routeResultSession,songId,"OPENING",100);
            routeAttempt.Finish("clear",routeResultSession,songId,"OPENING",100);
            double routeEarned=GmlRuntime.Number(session.Runtime.global["soundscan_earned_ep"]);
            Check(routeEarned>0,"Actual route launch did not earn original exploration points.");
            session.Open("scene_soundscan");frames(90);noMissing();
            scanMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_map");
            Check(GmlRuntime.Number(scanMap["map_progress"])==Math.Min(routeCap,routeProgress+routeEarned) &&
                GmlRuntime.Number(saved["ssv2.map"+(int)routeMapId+"progress"])==GmlRuntime.Number(scanMap["map_progress"]),
                "Returning from results did not consume earned points into the original route save.");
            Check(GmlRuntime.Number(session.Runtime.global["soundscan_earned_ep"])==0,
                "Returning from results retained exploration points for duplicate rewards.");
            double returnedProgress=GmlRuntime.Number(scanMap["map_progress"]);
            session.Open("scene_soundscan");frames(90);noMissing();
            scanMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_map");
            Check(GmlRuntime.Number(scanMap["map_progress"])==returnedProgress,
                "Reopening the original route granted the previous song reward twice.");
            session.Runtime.global["last_soundscan_map"]=102d;
            session.Runtime.global["last_soundscan_arcade_difficulty"]=-1d;
            session.Open("scene_soundscan");frames(90);noMissing();
            Check(session.Runtime.instances.Any(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademapselect"),
                "The original Arcade difficulty menu did not open.");
            var arcadeSelect=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_soundscan_arcademapselect");
            session.Runtime.Draw();noMissing();
            Check(GmlRuntime.Truth(arcadeSelect["challenge"]) && GmlRuntime.Number(arcadeSelect["max_options"])==5,
                "All-content unlock did not expose the original fifth Arcade difficulty.");
            saved["ssv2.arcadetickets"]=2d;
            arcadeSelect["tickets"]=2d;
            OriginalArcadeInput.TryHandle(session.Runtime,140,145,true,0,id=>pressed.Add(id));
            Check(GmlRuntime.Number(arcadeSelect["cursor_pos"])==4 && !pressed.Contains(4),
                "Mouse selected Arcade difficulty but confirmed it prematurely.");
            pressed.Add(4);frames(1);frames(90);noMissing();
            var arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_soundscan_arcademap");
            var arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
            Check(GmlRuntime.Number(arcadeMap["difficulty"])==4 && GmlRuntime.Number(arcadeData["stage"])==1,
                "The fifth original Arcade difficulty did not start its first stage.");
            Check(((List<object>)arcadeData["paths"]).Count==3 &&
                ((List<object>)arcadeData["challenges"]).Count==3,
                "Original Arcade did not generate all three routes and challenges.");
            Check(GmlRuntime.Number(saved["ssv2.arcadetickets"])==1,
                "Original Arcade did not consume exactly one run ticket.");
            session.Runtime.Draw();noMissing();
            string arcadeRoute=GmlRuntime.String(GmlRuntime.Member(
                ((List<object>)arcadeData["paths"])[0],"song_id"));
            session.Open("scene_soundscan");frames(90);noMissing();
            arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_soundscan_arcademap");
            arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
            Check(GmlRuntime.Number(saved["ssv2.arcadetickets"])==1 &&
                GmlRuntime.Number(arcadeData["stage"])==1 &&
                GmlRuntime.String(GmlRuntime.Member(((List<object>)arcadeData["paths"])[0],"song_id"))==arcadeRoute,
                "Re-entering original Arcade regenerated the saved run or consumed a second ticket.");
            session.Runtime.Draw();noMissing();
            songId=-1;
            OriginalSoundscanInput.TryHandle(session.Runtime,40,60,true,0,id=>pressed.Add(id));frames(1);frames(65);noMissing();
            var arcadeConfirm=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_songselect_newconfirm_soundscan");
            Check(!GmlRuntime.Truth(arcadeConfirm["allow_boosting"]),"Arcade confirmation incorrectly allowed progress Boost Tickets.");
            OriginalSoundscanInput.TryHandle(session.Runtime,GmlRuntime.Number(arcadeConfirm["options_panel_x"])+51,
                GmlRuntime.Number(arcadeConfirm["options_panel_y"])+1+22*((List<object>)arcadeConfirm["options"]).Count+5,
                true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(songId>=0 && GmlRuntime.String(GmlRuntime.Member(playOptions,"results_room"))=="scene_results_2023_arcade" &&
                GmlRuntime.Number(session.Runtime.global["soundscan_boosting"])==0,
                "Arcade's foreground confirmation lost mouse input to the background route or launched incorrect result options.");
            var arcadeAttempt=new OriginalSongAttempt(session.Runtime,playOptions as Dictionary<string,object>);
            session.Runtime.global["soundscan_gate"]=null;
            session.Runtime.global["soundscan_multiplier"]=1d;
            session.Runtime.global["soundscan_boosting"]=0d;
            int arcadeSongId=(int)GmlRuntime.Number(GmlRuntime.Member(((List<object>)arcadeData["paths"])[0],"song_id"));
            var arcadeResultSession=new PlaySession(new Chart{total=10,notes=Array.Empty<Note>()});
            arcadeResultSession.weight=7;arcadeResultSession.counts[4]=1;
            arcadeAttempt.Finish("clear",arcadeResultSession,arcadeSongId,"OPENING",73);
            arcadeAttempt.Finish("clear",arcadeResultSession,arcadeSongId,"OPENING",73);
            session.Open("scene_soundscan");frames(90);noMissing();
            arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademap");
            arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
            Check(GmlRuntime.Number(arcadeData["stage"])==2 && GmlRuntime.Number(arcadeData["hp"])==73,
                "Arcade result return did not advance the original stage or retain gameplay gauge HP.");
            Check(GmlRuntime.Number(arcadeData["ap"])==70 && GmlRuntime.Number(arcadeData["total_ap"])==70 &&
                ((List<object>)arcadeData["stages"]).Count==1,
                "Arcade result return lost original run points or completed-stage history.");
            Check(GmlRuntime.Number(session.Runtime.global["soundscan_earned_ep"])==0 &&
                GmlRuntime.Number(saved["ssv2.arcadetickets"])==1,
                "Arcade result return retained reward points or consumed a second run ticket.");
            session.Open("scene_soundscan");frames(90);noMissing();
            arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademap");
            arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
            Check(GmlRuntime.Number(arcadeData["stage"])==2 && GmlRuntime.Number(arcadeData["total_ap"])==70 &&
                ((List<object>)arcadeData["stages"]).Count==1,
                "Re-entering Arcade advanced the stage or duplicated the previous result.");
            var restoredStage=(List<object>)((List<object>)arcadeData["stages"])[0];
            Check(GmlRuntime.Number(restoredStage[0])==GmlRuntime.Number(session.Runtime.global["song_id_last"]) &&
                GmlRuntime.String(restoredStage[1])=="OPENING" && GmlRuntime.Number(restoredStage[2])==700000,
                "Original Arcade save round trip lost completed-stage song, difficulty or score.");
            double expectedArcadeAp=70;
            for(int stage=2;stage<=10;stage++) {
                var path=(Dictionary<string,object>)((List<object>)arcadeData["paths"])[0];
                var stageAttempt=new OriginalSongAttempt(session.Runtime,new Dictionary<string,object> {
                    {"soundscan",true},{"clear_room","scene_soundscan"},{"results_room","scene_results_2023_arcade"}
                });
                stageAttempt.Finish("clear",arcadeResultSession,(int)GmlRuntime.Number(path["song_id"]),
                    new[]{"OPENING","MIDDLE","FINALE","ENCORE"}[(int)GmlRuntime.Number(path["diff"])],100-stage*3);
                stageAttempt.Finish("clear",arcadeResultSession,0,"OPENING",0);
                session.Open("scene_soundscan");frames(100);noMissing();
                arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademap");
                arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
                expectedArcadeAp+=70;
                Check(GmlRuntime.Number(arcadeData["stage"])==stage+1 &&
                    GmlRuntime.Number(arcadeData["hp"])==100-stage*3 &&
                    GmlRuntime.Number(arcadeData["ap"])==expectedArcadeAp &&
                    GmlRuntime.Number(arcadeData["total_ap"])==stage*70 &&
                    ((List<object>)arcadeData["stages"]).Count==stage,
                    "Original Arcade run lost stage, score history, health or AP at stage "+stage);
                if(stage==2) {
                    double cost=GmlRuntime.Number(arcadeMap["heal_cost"]);
                    double healed=Math.Min(100,GmlRuntime.Number(arcadeData["hp"])+GmlRuntime.Number(arcadeMap["heal_amount"]));
                    OriginalArcadeInput.TryHandle(session.Runtime,200,173,true,0,id=>pressed.Add(id));
                    frames(1);noMissing();expectedArcadeAp-=cost;
                    Check(GmlRuntime.Number(arcadeData["hp"])==healed && GmlRuntime.Number(arcadeData["ap"])==expectedArcadeAp &&
                        GmlRuntime.Number(arcadeData["heal_count"])==1,"Original Arcade heal did not charge AP and restore HP.");
                }
                if(stage==5) {
                    double cost=GmlRuntime.Number(arcadeMap["reroll_cost"]);
                    OriginalArcadeInput.TryHandle(session.Runtime,200,12,true,0,id=>pressed.Add(id));
                    frames(1);noMissing();expectedArcadeAp-=cost;
                    Check(GmlRuntime.Number(arcadeData["ap"])==expectedArcadeAp && GmlRuntime.Number(arcadeData["reroll_count"])==1,
                        "Original Arcade reroll did not charge AP and increment the saved reroll count.");
                }
            }
            Check(GmlRuntime.Truth(arcadeMap["run_over"]) && ((List<object>)arcadeMap["unlock_queue"]).Count==1,
                "Ten cleared Arcade stages did not reach the original run-clear prompt.");
            pressed.Add(4);frames(1);frames(65);noMissing();
            var arcadeReward=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcadereward");
            Check(deletedFiles.Contains("adata_4.json") && !saved.ContainsKey("ssv2.adata_4"),
                "Completed Arcade run retained its legacy file or current progress record.");
            var arcadeRewards=(List<object>)arcadeReward["rewards"];
            double arcadeRewardBase=((700-expectedArcadeAp)*.25)+expectedArcadeAp+400;
            Check(arcadeRewards.Count==5 && GmlRuntime.Number(arcadeRewards[2])==Math.Round(arcadeRewardBase/300,MidpointRounding.AwayFromZero),
                "Original Arcade run-clear reward calculation lost spent AP, difficulty or medal conversion.");
            double oldArcadeMedals=GmlRuntime.Number(GmlRuntime.Member(saved,"ssv2.medals"));
            OriginalArcadeInput.TryHandle(session.Runtime,237,134,true,0,id=>pressed.Add(id));
            Check(GmlRuntime.Number(arcadeReward["cursor_pos"])==2 && !pressed.Contains(4),
                "Mouse selected medals but claimed them prematurely.");
            OriginalArcadeInput.TryHandle(session.Runtime,237,134,true,0,id=>pressed.Add(id));
            frames(1);frames(90);noMissing();
            Check(arcadeReward.destroyed && GmlRuntime.Number(saved["ssv2.medals"])==oldArcadeMedals+GmlRuntime.Number(arcadeRewards[2]),
                "Original Arcade reward confirmation did not award the selected medals exactly once.");
            frames(20);noMissing();
            Check(GmlRuntime.Number(saved["ssv2.medals"])==oldArcadeMedals+GmlRuntime.Number(arcadeRewards[2]),
                "Original Arcade reward was applied again after its object was destroyed.");
            var rewardsSaved=new Dictionary<string,object>(saved);
            var rewardGlobals=new[]{"money","battery","money_cap","battery_cap","soundscan_arcade_vice_level"}
                .ToDictionary(key=>key,key=>GmlRuntime.Member(session.Runtime.global,key));
            var absentRewardGlobals=rewardGlobals.Keys.Where(key=>!session.Runtime.global.ContainsKey(key)).ToArray();
            session.Runtime.global["money"]=GmlRuntime.Number(rewardGlobals["money"]);
            session.Runtime.global["battery"]=GmlRuntime.Number(rewardGlobals["battery"]);
            var rewardKeys=new[]{"profile.money","profile.battery","ssv2.medals","ssv2.point_boost","ssv2.battery_boost"};
            var viceMultipliers=new[]{1d,1.1d,1.2d,1.35d,1.5d,1.75d,2d,2.5d};
            for(int viceLevel=0;viceLevel<8;viceLevel++) for(int choice=0;choice<5;choice++) {
                foreach(var backgroundMenu in session.Runtime.instances.Where(instance=>!instance.destroyed &&
                    instance.type=="o_soundscan_arcademapselect")) backgroundMenu["active"]=false;
                session.Runtime.global["soundscan_arcade_vice_level"]=(double)viceLevel;
                var rewardObject=session.Runtime.Create("o_soundscan_arcadereward",0,0,-100,
                    new Dictionary<string,object>{{"arcade_data",arcadeData}});
                var choices=(List<object>)rewardObject["rewards"];
                double expectedBase=arcadeRewardBase*viceMultipliers[viceLevel];
                var expectedRewards=new[]{expectedBase*5,expectedBase/1.5,expectedBase/300,expectedBase/3,expectedBase/15};
                Check(choices.Select(GmlRuntime.Number).SequenceEqual(expectedRewards.Select(value=>Math.Round(value,MidpointRounding.AwayFromZero))),
                    "Arcade reward conversions differ from original at Vice "+viceLevel);
                string key=rewardKeys[choice];
                double before=choice<2 ? GmlRuntime.Number(session.Runtime.global[choice==0 ? "money" : "battery"]) :
                    GmlRuntime.Number(GmlRuntime.Member(saved,key));
                double expected=before+GmlRuntime.Number(choices[choice]);
                if(choice<2) expected=Math.Min(expected,GmlRuntime.Number(session.Runtime.global[choice==0 ? "money_cap" : "battery_cap"]));
                double targetX=189+24*choice,targetY=134+(viceLevel>0 ? 9 : 0);
                OriginalArcadeInput.TryHandle(session.Runtime,targetX,targetY,true,0,id=>pressed.Add(id));
                if(!pressed.Contains(4)) OriginalArcadeInput.TryHandle(session.Runtime,targetX,targetY,true,0,id=>pressed.Add(id));
                frames(1);noMissing();
                Check(rewardObject.destroyed && GmlRuntime.Number(saved[key])==expected,
                    "Mouse reward claim did not persist choice "+choice+" at Vice "+viceLevel);
                if(choice<2) Check(GmlRuntime.Number(session.Runtime.global[choice==0 ? "money" : "battery"])==expected,
                    "Arcade currency reward ignored its original capacity at Vice "+viceLevel);
                frames(3);noMissing();
                Check(GmlRuntime.Number(saved[key])==expected,
                    "Arcade reward claim repeated choice "+choice+" at Vice "+viceLevel);
                Check(GmlRuntime.Number(saved["ssv2.4_vice_unlock"])>=Math.Min(8,viceLevel+1),
                    "Arcade claim lost the next Vice unlock at Vice "+viceLevel);
            }
            saved.Clear();foreach(var pair in rewardsSaved)saved[pair.Key]=pair.Value;
            foreach(var pair in rewardGlobals)session.Runtime.global[pair.Key]=pair.Value;
            foreach(string key in absentRewardGlobals)session.Runtime.global.Remove(key);
            session.Runtime.global["last_soundscan_map"]=102d;
            session.Runtime.global["last_soundscan_arcade_difficulty"]=-1d;
            session.Open("scene_soundscan");frames(90);noMissing();
            arcadeSelect=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademapselect");
            arcadeSelect["cursor_pos"]=4d;pressed.Add(4);frames(1);frames(90);noMissing();
            var viceSelect=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcadeviceselect");
            Check(GmlRuntime.Number(viceSelect["unlocked_level"])>=1,
                "Cleared Arcade run did not unlock its original Vice selection.");
            viceSelect["cursor_pos"]=0d;pressed.Add(4);frames(1);frames(90);noMissing();
            arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademap");
            Check(GmlRuntime.Number(saved["ssv2.arcadetickets"])==0,
                "A new Arcade run did not consume its own ticket after the previous run was cleared.");
            var failedArcadeAttempt=new OriginalSongAttempt(session.Runtime,new Dictionary<string,object>{{"soundscan",true}});
            failedArcadeAttempt.Finish("fail",arcadeResultSession,arcadeSongId,"OPENING",0);
            failedArcadeAttempt.Finish("clear",arcadeResultSession,arcadeSongId,"OPENING",100);
            session.Open("scene_soundscan");frames(100);noMissing();
            arcadeMap=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_soundscan_arcademap");
            arcadeData=(Dictionary<string,object>)arcadeMap["arcade_data"];
            Check(GmlRuntime.Truth(arcadeMap["run_over"]) && GmlRuntime.Number(arcadeData["stage"])==1 &&
                GmlRuntime.Number(arcadeData["total_ap"])==0 && ((List<object>)arcadeData["stages"]).Count==0,
                "Failed Arcade run advanced its stage or granted clear AP/history.");
            Check(GmlRuntime.Number(session.Runtime.global["soundscan_earned_ep"])==0,
                "Failed Arcade result left a failure sentinel to apply twice.");
            pressed.Add(4);frames(1);frames(100);noMissing();
            Check(!saved.ContainsKey("ssv2.adata_4") && deletedFiles.Count(name=>name=="adata_4.json")==2 &&
                !session.Runtime.instances.Any(instance=>!instance.destroyed && instance.type=="o_soundscan_arcadereward"),
                "Failed Arcade run retained its progress or opened the clear reward selector.");
            session.Runtime.global["last_soundscan_map"]=101d;
            session.Open("scene_soundscan");frames(90);noMissing();
            session.Runtime.SpriteSize=name=>storyArt.TryGetValue(name,out var sprite) ?
                new Vector2(Convert.ToSingle(sprite["width"]),Convert.ToSingle(sprite["height"])) : new Vector2(320,180);
            var voidSelect=session.Runtime.instances.Single(instance=>!instance.destroyed &&
                instance.type=="o_soundscan_voidsongselect");
            Check(((List<object>)voidSelect["songs"]).Count>20,
                "The original Void song list is empty or missing its chapter songs.");
            Check(GmlRuntime.Number(voidSelect["selected_song_notes"])>0,
                "The original Void song panel is missing its chart's note count.");
            session.Runtime.Draw();noMissing();
            var voidSong=(Dictionary<string,object>)voidSelect["selected_song"];
            var voidMetadata=selectionData.songs.Single(song=>song.originalId==(int)GmlRuntime.Number(voidSong["song_id"]));
            var voidCatalogSong=catalog.songs.Single(song=>song.id==voidMetadata.id);
            var voidChart=voidCatalogSong.charts.Single(chart=>chart.difficulty=="OPENING");
            var voidStats=selectionData.stats.Single(stat=>stat.file==voidChart.file);
            var displayed=voidStats.Display(voidCatalogSong,voidChart);
            string[] statNames={"note_stat","tech_stat","speed_stat","multi_stat","fill_stat","gimmick_stat"};
            for(int i=0;i<statNames.Length;i++)
                Check(Math.Abs(GmlRuntime.Number(session.Runtime.global[statNames[i]])-displayed[i])<.00001,
                    "Original Void chart stat differs from verified source data: "+statNames[i]);
            Check(selectionBridge.AudioPath(GmlRuntime.String(voidSelect["preview_audio_source"]))==
                voidCatalogSong.ForChart(voidChart).preview,"Void requested the wrong chart's audio preview.");
            var immutableData=(Dictionary<string,object>)session.Runtime.Invoke("parseSongData",voidSelect,
                voidCatalogSong.id,"OPENING",false,false);
            immutableData["averageDensity"]=123456d;
            var freshData=(Dictionary<string,object>)session.Runtime.Invoke("parseSongData",voidSelect,
                voidCatalogSong.id,"OPENING",false,false);
            Check(GmlRuntime.Number(freshData["averageDensity"])==voidStats.values[6],
                "Original stat calculations modified the bridge's cached chart data.");
            double originalVoidSong=GmlRuntime.Number(voidSong["song_id"]);
            pressed.Add(14);frames(1);noMissing();
            Check(GmlRuntime.Number(GmlRuntime.Member(voidSelect["selected_song"],"song_id"))!=originalVoidSong,
                "Void down input did not change the selected song.");
            int previousCursor=(int)GmlRuntime.Number(voidSelect["cursor_pos"]);
            session.Runtime.MouseWheel=-1;frames(1);session.Runtime.MouseWheel=0;noMissing();
            Check(GmlRuntime.Number(voidSelect["cursor_pos"])==previousCursor+1,
                "Void wheel input did not advance the original song list.");
            session.Runtime.Invoke(voidSelect["change_diff"],voidSelect,1d,false);
            noMissing();
            Check(GmlRuntime.Number(voidSelect["primary_difficulty"])==1,
                "Void difficulty input did not follow the original difficulty range control.");
            frames(30);
            session.Runtime.Draw();
            var selectedVoidObject=(GmlObject)((List<object>)voidSelect["song_objects"])[(int)GmlRuntime.Number(voidSelect["cursor_pos"])];
            OriginalSoundscanInput.TryHandle(session.Runtime,GmlRuntime.Number(selectedVoidObject["x"])+10,
                GmlRuntime.Number(selectedVoidObject["y"])+5,true,0,id=>pressed.Add(id));frames(1);frames(90);noMissing();
            Check(GmlRuntime.Truth(voidSelect["is_selecting_challenge"]),
                "Selecting a Void song did not open the original challenge list.");
            Check(((List<object>)voidSelect["challenge_objects"]).Count==31,
                "The original Void challenge list does not contain all challenges.");
            session.Runtime.Draw();noMissing();
            var voidChallenges=(List<object>)voidSelect["challenge_objects"];
            var secondChallenge=(GmlObject)voidChallenges[1];
            OriginalSoundscanInput.TryHandle(session.Runtime,GmlRuntime.Number(secondChallenge["x"])+10,
                GmlRuntime.Number(secondChallenge["y"])+5,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(GmlRuntime.Number(voidSelect["challenge_cursor_pos"])==1,
                "Void mouse input did not change the selected challenge.");
            session.Runtime.Draw();
            OriginalSoundscanInput.TryHandle(session.Runtime,GmlRuntime.Number(secondChallenge["x"])+10,
                GmlRuntime.Number(secondChallenge["y"])+5,true,0,id=>pressed.Add(id));frames(1);frames(90);noMissing();
            var voidConfirmation=session.Runtime.instances.Single(instance=>!instance.destroyed && instance.type=="o_songselect_newconfirm");
            songId=-1;
            OriginalSoundscanInput.TryHandle(session.Runtime,250,175,true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(songId<0,"Blank Void confirmation area launched a song.");
            for(int option=0;option<((List<object>)voidConfirmation["options"]).Count;option++) {
                OriginalSoundscanInput.TryHandle(session.Runtime,250,100,false,-1,id=>pressed.Add(id));frames(1);
            }
            frames(40);noMissing();
            Check(GmlRuntime.Number(voidConfirmation["options_panel_cam_y"])>0,"Void wheel did not expose the cropped BEGIN SONG row.");
            OriginalSoundscanInput.TryHandle(session.Runtime,GmlRuntime.Number(voidConfirmation["options_panel_x"])+50,
                GmlRuntime.Number(voidConfirmation["options_panel_y"])+1+22*((List<object>)voidConfirmation["options"]).Count+5-
                    GmlRuntime.Number(voidConfirmation["options_panel_cam_y"]),
                true,0,id=>pressed.Add(id));frames(1);noMissing();
            Check(songId>=0 && GmlRuntime.Truth(GmlRuntime.Member(playOptions,"soundscan")) &&
                GmlRuntime.Number(session.Runtime.global["soundscan_challenge"])==1,
                "Void original confirmation did not send the selected song and challenge: song="+songId+
                ", challenge="+GmlRuntime.String(session.Runtime.global["soundscan_challenge"])+
                ", selecting="+GmlRuntime.String(voidSelect["is_selecting_challenge"])+
                ", active="+GmlRuntime.String(voidConfirmation["is_active"])+
                ", x="+GmlRuntime.String(voidConfirmation["options_panel_x"])+
                ", y="+GmlRuntime.String(voidConfirmation["options_panel_y"])+
                ", height="+GmlRuntime.String(voidConfirmation["options_panel_height"])+
                ", camera="+GmlRuntime.String(voidConfirmation["options_panel_cam_y"]));
            var scanRuntime=session.Runtime;
            VerifySoundscanResults(scanRuntime,saved);
            noMissing();
            for(int challengeId=0;challengeId<31;challengeId++) {
                scanRuntime.global["soundscan_challenge"]=(double)challengeId;
                scanRuntime.global["soundscan_arcade_vice_level"]=0d;
                scanRuntime.global["decrypt_mode"]=((List<object>)scanRuntime.global["decrypt_styles"])[7];
                scanRuntime.cc["song_speed"]=1d;
                scanRuntime.cc["mod_scrollspeed"]=2d;scanRuntime.cc["mod_wave"]=0d;
                scanRuntime.cc["cpos"]=-1.5d;
                for(int lane=0;lane<7;lane++)scanRuntime.cc["mod_scrollind"+lane]=1d;
                var challengeChart = new Chart {total=1, notes=new[] {
                    new Note {index=0, kind=0, lane=0, time=1, end=1}
                }};
                var challengeSession = new PlaySession(challengeChart);
                OriginalSongLaunch.Apply(scanRuntime.global,playOptions as Dictionary<string,object>);
                SoundscanGameplay.Initialize(scanRuntime,challengeSession);
                for (int lane=0; lane<4; lane++)
                    foreach (bool mirror in new[] {false,true})
                        Check(SoundscanGameplay.InputLane(scanRuntime,lane,mirror)==
                            (mirror != (challengeId==24) ? 3-lane : lane),
                            "Soundscan input reversal changed the wrong lane for challenge " + challengeId);
                double expectedRate=challengeId==3 ? 1.1 : challengeId==6 ? 1.25 :
                    challengeId==12 ? 1.5 : challengeId==29 ? 1.75 : 1;
                Check(Math.Abs(GmlRuntime.Number(scanRuntime.cc["song_speed"])-expectedRate)<.00001,
                    "Original Soundscan song rate is incorrect for challenge "+challengeId);
                Check(Math.Abs(GmlRuntime.Number(scanRuntime.cc["cpos"])-(-.5-1.5*expectedRate))<.00001,
                    "Soundscan original count-in position is incorrect for challenge "+challengeId);
                double timingScale=challengeId==4 ? .9 : challengeId==11 ? .75 :
                    challengeId==17 ? .5 : challengeId==22 ? .25 : 1;
                Check(Math.Abs(GmlRuntime.Number(((List<object>)scanRuntime.cc["timings"])[0])-35*timingScale)<.00001,
                    "Original Soundscan timing windows are incorrect for challenge "+challengeId);
                challengeSession.Update(1 + .04 * timingScale, 1, 1, false);
                Check(challengeSession.counts[(int)Judge.Critical]==1,
                    "Original Soundscan windows did not reach actual input judgment for challenge "+challengeId);
                challengeSession = new PlaySession(challengeChart);
                challengeSession.SetTimingWindows(((List<object>)scanRuntime.cc["timings"])
                    .Select(GmlRuntime.Number).ToArray());
                challengeSession.Update(1 - .201 * timingScale, 1, 1, false);
                Check(challengeSession.resolved==0,
                    "Soundscan accepted an early press outside its scaled window for challenge "+challengeId);
                challengeSession.Update(1 + .201 * timingScale, 0, 0, false);
                Check(challengeSession.counts[(int)Judge.Failed]==1,
                    "Soundscan expiry ignored its scaled timing for challenge "+challengeId);
                var scaledWindows = ((List<object>)scanRuntime.cc["timings"])
                    .Select(GmlRuntime.Number).ToArray();
                var holdSession = new PlaySession(new Chart {total=3, notes=new[] {
                    new Note {index=0, kind=2, lane=0, time=1, end=1.5, tick=.25, parts=1}
                }});
                holdSession.SetTimingWindows(scaledWindows);
                holdSession.Update(1,1,1,false);
                holdSession.Update(1.25 + .201 * timingScale,0,0,false);
                Check(holdSession.counts[(int)Judge.Failed]==1,
                    "Soundscan hold ticks ignored the scaled miss window for challenge "+challengeId);
                var mineSession = new PlaySession(new Chart {total=1, notes=new[] {
                    new Note {index=0, kind=6, lane=0, time=1, end=1}
                }});
                mineSession.SetTimingWindows(scaledWindows);
                mineSession.Update(1 + .034 * timingScale,0,0,false);
                Check(mineSession.resolved==0,
                    "Soundscan mine expired before its scaled window for challenge "+challengeId);
                mineSession.Update(1 + .036 * timingScale,0,0,false);
                Check(mineSession.counts[(int)Judge.ACritical]==1,
                    "Soundscan mine expiry ignored its scaled window for challenge "+challengeId);
                if(new[]{7,8,13,14,16,23,25}.Contains(challengeId)) {
                    double speed=challengeId==7 ? 1 : challengeId==8 ? 3 : challengeId==13 ? 1 :
                        challengeId==14 ? 5 : challengeId==25 ? -1 : 1.4;
                    Check(Math.Abs(GmlRuntime.Number(scanRuntime.cc["mod_scrollspeed"])-speed)<.00001,
                        "Original Soundscan scroll modifier is incorrect for challenge "+challengeId);
                }
                if(new[]{15,18,30}.Contains(challengeId))
                    Check(GmlRuntime.Number(GmlRuntime.Member(scanRuntime.global["decrypt_mode"],"index"))==
                        (challengeId==15 ? 4 : challengeId==18 ? 8 : 9),"Original forced gauge is incorrect.");
                if(challengeId==21)
                    for(int lane=0;lane<7;lane++)
                        Check(GmlRuntime.Number(scanRuntime.cc["mod_scrollind"+lane])>=.8 &&
                            GmlRuntime.Number(scanRuntime.cc["mod_scrollind"+lane])<=1.2,
                            "Original independent lane speed is out of range.");
                challengeSession.combo = 1;
                double steppedRate = SoundscanGameplay.Step(scanRuntime, challengeSession, 20, 100);
                double expectedSteppedRate = challengeId == 27 ? 2 : challengeId == 28 ? 1.2 : expectedRate;
                Check(Math.Abs(steppedRate - expectedSteppedRate) < .00001,
                    "Dynamic Soundscan rate did not follow combo/progress for challenge " + challengeId);
                if (challengeId == 20 || challengeId == 23) {
                    double deadline = GmlRuntime.Number(scanRuntime.cc["soundscan_challenge_change"]);
                    Check(deadline >= 25 && deadline <= 30,
                        "Random Soundscan challenge did not schedule its original 5-10 second interval.");
                    SoundscanGameplay.Step(scanRuntime, challengeSession, 21, 100);
                    Check(GmlRuntime.Number(scanRuntime.cc["soundscan_challenge_change"]) == deadline,
                        "Random Soundscan challenge retriggered before its original interval.");
                }
                if (challengeId == 27) {
                    challengeSession.combo = 0;
                    Check(SoundscanGameplay.Step(scanRuntime, challengeSession, 20, 100) == 1,
                        "Combo-based acceleration did not reset after breaking combo.");
                }
                if (challengeId == 28)
                    Check(SoundscanGameplay.Step(scanRuntime, challengeSession, -1, 100) == 1,
                        "Progress acceleration must not run backwards during count-in.");
                noMissing();
            }
            scanRuntime.global["in_soundscan"] = false;
            scanRuntime.global["soundscan_challenge"] = 24d;
            Check(SoundscanGameplay.InputLane(scanRuntime,0,false)==0 &&
                SoundscanGameplay.InputLane(scanRuntime,0,true)==3,
                "A retained Soundscan challenge reversed ordinary gameplay input.");
            Console.WriteLine("PASS: "+assertions+" original room, narrative, Neutron Hexima, Soundscan and Tamasatchi assertions.");
        }
        catch(Exception error){Console.WriteLine("FAIL: "+error);Environment.ExitCode=1;}
    }
}
