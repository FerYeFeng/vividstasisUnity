"""Replace obsolete result graphics and serialize the original controller HUD alpha."""
import copy
import hashlib
import json
import pathlib
import re
import shutil
from author_worldcross import PROJECT, author, guid, ref, parse_blocks, yaml
from normalize_empty_ui_text import normalize_empty_ui_text
if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)
    yaml.safe_dump = lambda value, **kw: yaml.dump(value, Dumper=yaml.CSafeDumper, **kw)

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd700"
FIRST = 9900000000


def layout():
    nodes, bindings = [], []
    def node(name, parent, kind="node", rect=(0,0,320,180), **kw):
        nodes.append(dict(name=name,parent=parent,kind=kind,x=rect[0],y=rect[1],
                          width=rect[2],height=rect[3],**kw))
        return name
    def bind(field,names,component):
        bindings.append(dict(field=field,names=names if isinstance(names,list) else [names],
                             component=component,array=isinstance(names,list)))
    def text(name,parent,rect,value="",**kw):
        return node(name,parent,"text",rect,text=value,font=kw.pop("font","fnt_phosphor"),**kw)
    def raw(name,parent,rect,sprite,**kw):
        return node(name,parent,"raw",rect,texture=sprite,**kw)
    root=node("OriginalResults","@results")
    bind("view",root,"go")
    raw("ResultsBackdrop",root,(0,0,320,992),"sp_v3bg_mainmenu")
    bind("background","ResultsBackdrop","raw")
    node("ResultsEventline",root,"raw")
    bind("backgroundLines","ResultsEventline","raw")
    node("ResultContinue",root,"button",color=[0,0,0,0])
    node("ResultRetry",root,"button",(0,0,0,0),color=[0,0,0,0],active=False)
    raw("PlayerWindow",root,(4,4,312,41),"sp_2023res_playerwindow")
    raw("PlayerClass",root,(222,4,47,17),"sp_classes")
    bind("playerClass","PlayerClass","raw")
    node("PlayerTitleIcon",root,"raw",(76,7,145,11))
    bind("titleIcon","PlayerTitleIcon","raw")
    for field,name,rect,value,align in [
        ("playerName","PlayerName",(4,9,72,10),"A",1),
        ("playerTitle","PlayerTitle",(76,13,145,12),"",1),
        ("artist","ResultArtist",(4,33,312,10),"",1),
        ("rating","ResultRating",(271,10,43,10),"0.000",2)]:
        text(name,root,rect,value,align=align); bind(field,name,"text")
    text("ResultTitle",root,(4,23,312,10),"",align=1); bind("title","ResultTitle","text")
    raw("ResultsRateBacking",root,(269,6,45,13),"sp_rate1225_star",frame=5)
    raw("ResultsRateStar",root,(271,9,7,7),"sp_rate1225_star")
    # Original rating text appears above its sprite backing.
    rating_node=next(n for n in nodes if n["name"]=="ResultRating")
    nodes.remove(rating_node); nodes.append(rating_node)
    bind("rateBacking","ResultsRateBacking","raw"); bind("rateStar","ResultsRateStar","raw")
    raw("ResultSongWindow",root,(4,49,104,127),"sp_2023res_songwindow")
    bind("songWindow","ResultSongWindow","raw")
    node("ResultJacket",root,"raw",(6,51,100,100))
    bind("jacket","ResultJacket","raw")
    for field,name,rect,align in [
        ("difficulty","ResultDifficulty",(13,165,87,10),0),
        ("level","ResultLevel",(13,165,87,10),2)]:
        text(name,root,rect,font="fnt_2026results",align=align,outline=1,shadow=0); bind(field,name,"text")
    node("ResultMultiplayer",root,rect=(4,49,104,127),active=False)
    bind("multiplayerView","ResultMultiplayer","go")
    node("ResultMemberClip","ResultMultiplayer","mask",(2,2,100,100))
    node("ResultMemberRows","ResultMemberClip",rect=(0,0,100,168))
    bind("multiplayerRows","ResultMemberRows","rect")
    for i in range(8):
        row=node("ResultMember"+str(i),"ResultMemberRows",rect=(0,i*21,100,21))
        text("ResultMemberName"+str(i),row,(1,0,96,10),"",plain=True)
        text("ResultMemberScore"+str(i),row,(0,11,100,10),"0",align=2,plain=True)
        node("ResultMemberLine"+str(i),row,"image",(0,20,100,1))
    bind("multiplayerNames",["ResultMemberName"+str(i) for i in range(8)],"text")
    bind("multiplayerScores",["ResultMemberScore"+str(i) for i in range(8)],"text")
    text("ResultWinner","ResultMultiplayer",(2,105,100,10),"",align=1,plain=True)
    text("ResultWins","ResultMultiplayer",(2,116,100,10),"wins!",align=1,plain=True)
    bind("multiplayerWinner","ResultWinner","text"); bind("multiplayerWins","ResultWins","text")
    node("ToggleResultSong",root,"button",(4,49,104,127),color=[0,0,0,0],active=False)
    bind("toggleSong","ToggleResultSong","button")
    raw("ResultJudgeWindow",root,(112,49,111,75),"sp_resultJudgementsNew")
    bind("judgeWindow","ResultJudgeWindow","raw")
    simple=node("ResultSimpleJudges",root); detail=node("ResultDetailedJudges",root,active=False)
    bind("simpleJudges",simple,"go"); bind("detailedJudges",detail,"go")
    colors=[[1,233/255,127/255,1],[127/255,1,142/255,1],[127/255,1,1,1],
            [1,127/255,127/255,1],[1,127/255,237/255,1],[1,178/255,127/255,1]]
    for i in range(6):
        rect=(190,55+i*14,32,10) if i<4 else (146,111,44,10)
        text("ResultJudge"+str(i),simple,rect,"0",align=1 if i<4 else 0 if i==4 else 2,color=colors[i])
    bind("judges",["ResultJudge"+str(i) for i in range(6)],"text")
    for i,color in enumerate([colors[2],colors[1],colors[0],[1,193/255,127/255,1],colors[0],colors[1],colors[2]]):
        text("ResultDetail"+str(i),detail,(192,53+i*10,32,10),"0",align=1,color=color)
    bind("details",["ResultDetail"+str(i) for i in range(7)],"text")
    node("ToggleJudges",root,"button",(112,49,111,75),color=[0,0,0,0])
    bind("toggleJudges","ToggleJudges","button")
    raw("ResultAdvancedWindow",root,(112,128,111,48),"sp_2023res_advancedwindow")
    bind("advancedWindow","ResultAdvancedWindow","raw")
    for i,label in enumerate(["EX Score","EX Grade","Max Combo",""]):
        text("ResultStatLabel"+str(i),root,(117,133+i*10,66,10),label)
        text("ResultStat"+str(i),root,(179,133+i*10,40,10),"0",align=2)
    bind("statLabels",["ResultStatLabel"+str(i) for i in range(4)],"text")
    bind("stats",["ResultStat"+str(i) for i in range(4)],"text")
    text("ResultExtraKey",root,(117,163,40,10),"TAB"); bind("extraKey","ResultExtraKey","text")
    node("ToggleStats",root,"button",(112,128,111,48),color=[0,0,0,0]); bind("toggleStats","ToggleStats","button")
    raw("ResultEarningWindow",root,(227,49,89,75),"sp_2023res_earningwindow")
    bind("earningWindow","ResultEarningWindow","raw")
    for i,(x,y,align,color) in enumerate([(231,64,0,[127/255,0,55/255,1]),
        (269,64,2,[1,0,110/255,1]),(231,75,0,[0,74/255,127/255,1]),(269,75,2,[0,148/255,1,1])]):
        text("ResultEarning"+str(i),root,(x,y,44,10),"0",align=align,color=color)
    bind("earnings",["ResultEarning"+str(i) for i in range(4)],"text")
    for field,name,y,frame in [("pointsBoost","ResultPointsBoost",63,1),("batteryBoost","ResultBatteryBoost",74,3)]:
        raw(name,root,(262,y,7,9),"sp_2023res_boost",frame=frame); bind(field,name,"raw")
    text("ResultGauge",root,(227,103,89,10),"BASIC",align=1,color=colors[3]); bind("gauge","ResultGauge","text")
    raw("ResultScoreWindow",root,(227,128,89,48),"sp_2023res_scorewindow")
    text("ResultScore",root,(227,137,90,18),"000000",align=1,font="fnt_resultsscore",outline=2,shadow=1)
    text("ResultGrade",root,(233,158,38,18),"E",font="fnt_resultsscore",outline=2,shadow=1)
    text("ResultRecordLabel",root,(276,158,35,10),"Record",align=2,outline=1,shadow=1)
    bind("recordLabel","ResultRecordLabel","text")
    text("ResultRecord",root,(254,167,57,10),"0",align=2,outline=1,shadow=1)
    for field,name in [("score","ResultScore"),("grade","ResultGrade"),("record","ResultRecord")]: bind(field,name,"text")
    node("ResultsFlash",root,"image",color=[1,1,1,0]); bind("flash","ResultsFlash","image")
    for field,name in [("music","ResultsMusic"),("sounds","ResultsSounds")]:
        node(name,"@controller","audio",(0,0,0,0)); bind(field,name,82)
    for n in nodes:
        if n["kind"]!="text": continue
        # Original draw_text_o subtracts one pixel; draw_text_outlined subtracts five.
        n["y"]-=0 if n.get("plain") else 5 if n.get("outline") or n["name"]=="PlayerTitle" else 1
    return dict(nodes=nodes,bindings=bindings,sceneBindings={
        "resultTitle":"ResultTitle","resultScore":"ResultScore","resultStatus":"ResultGauge",
        "resultJudgements":["ResultJudge"+str(i) for i in range(6)],
        "resultMetrics":["ResultStat2","ResultStat0","ResultStat1","ResultStat3",
                         "ResultStat3","ResultStat3","ResultRecord"],
        "resultRetry":"ResultRetry","resultBack":"ResultContinue"})


def import_assets():
    target=PROJECT/"Assets/Original/Results"; target.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Results").glob("*.png"):
        dst=target/image.name
        shutil.copyfile(image,dst)
        pathlib.Path(str(dst)+".meta").write_text("fileFormatVersion: 2\nguid: "+
            hashlib.md5(("vivid-results/"+image.name).encode()).hexdigest()+
            "\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n    wrapU: 0\n    wrapV: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  alphaIsTransparency: 1\n  textureType: 0\n")
    for name in ["fnt_resultsscore","fnt_2026results"]:
        for extension in [".png",".csv"]:
            shutil.copyfile(PROJECT/f"Assets/StreamingAssets/Results/{name}{extension}",PROJECT/f"Assets/Original/{name}{extension}")
        atlas=PROJECT/f"Assets/Original/{name}.png"
        atlas_meta=pathlib.Path(str(target/(name+".png"))+".meta").read_text()
        atlas_meta=atlas_meta.replace(guid(target/(name+".png")),
            hashlib.md5(("vivid-results/font-atlas/"+name).encode()).hexdigest())
        pathlib.Path(str(atlas)+".meta").write_text(atlas_meta)
        fields=["character","x","y","width","height","advance","offset"]
        lines=(PROJECT/f"Assets/Original/{name}.csv").read_text().splitlines()
        template=yaml.safe_load(parse_blocks((PROJECT/"Assets/Original/fnt_credits.asset").read_text())[0][2])["MonoBehaviour"]
        data=copy.deepcopy(template)
        data.update(m_Name=name,atlas=ref(2800000,guid(atlas)),verticalOffset=0,lineHeight=10,
                    glyphs=[dict(zip(fields,map(int,line.split(";")))) for line in lines[1:]])
        path=PROJECT/f"Assets/Original/{name}.asset"
        path.write_text("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\n"+
                        yaml.safe_dump(dict(MonoBehaviour=data),sort_keys=False))
        pathlib.Path(str(path)+".meta").write_text("fileFormatVersion: 2\nguid: "+
            hashlib.md5(("vivid-results/font/"+name).encode()).hexdigest()+"\nNativeFormatImporter:\n  mainObjectFileID: 11400000\n")


def patch_scene(path,spec):
    original=path.read_text(encoding="utf-8")
    blocks=parse_blocks(original)
    bodies={ident:(kind,body) for kind,ident,body in blocks}
    originals={}
    class Documents(dict):
        def __missing__(self,ident):
            kind,body=bodies[ident]
            value=(kind,yaml.safe_load(body))
            self[ident]=value
            originals[ident]=copy.deepcopy(value[1])
            return value
        def __contains__(self,ident):
            return dict.__contains__(self,ident) or ident in bodies
    docs=Documents()
    def script(script_guid):
        ident=next(ident for kind,ident,body in blocks if kind==114 and script_guid in body)
        return ident,docs[ident][1]["MonoBehaviour"]
    _,binding=script(guid(PROJECT/"Assets/Scripts/SceneBindings.cs"))
    wanted={n["name"] for n in spec["nodes"]}|{"ControllerHud"}
    names={}
    for kind,ident,body in blocks:
        if kind!=1: continue
        match=re.search(r"^  m_Name: (.+)$",body,re.M)
        if match and match[1] in wanted:
            names[match[1]]=(ident,docs[ident][1]["GameObject"])
    def component(name,script=None,kind=None):
        go=names[name][1]
        for c in go["m_Component"]:
            ident=c["component"]["fileID"]
            if ident not in docs: continue
            k,d=docs[ident]
            value=next(iter(d.values()))
            if (kind is not None and k==kind) or (script is not None and value.get("m_Script",{}).get("guid")==script):
                return ident,value
        raise ValueError(name)
    _,controller=script(CONTROLLER)
    result_go=binding["results"]["fileID"]
    old_root=docs[result_go][1]["GameObject"]["m_Component"][0]["component"]["fileID"]
    result_children=docs[old_root][1]["RectTransform"]["m_Children"]
    for child in result_children:
        ident=child["fileID"]
        if FIRST<=ident<FIRST+1000000: continue
        game=docs[docs[ident][1]["RectTransform"]["m_GameObject"]["fileID"]][1]["GameObject"]
        if game["m_Name"] != "CourseResultControls": game["m_IsActive"]=0
    # Keep course arrows and the overall-summary window above the result panels.
    result_children.sort(key=lambda c: docs[docs[c["fileID"]][1]["RectTransform"]["m_GameObject"]["fileID"]][1]["GameObject"]["m_Name"]=="CourseResultControls")
    for field,name in spec["sceneBindings"].items():
        component_guid=guid(PROJECT/"Assets/Scripts/BitmapText.cs") if not field in ("resultRetry","resultBack") else None
        def get(n):
            if component_guid: return ref(component(n,script=component_guid)[0])
            return ref(next(c["component"]["fileID"] for c in names[n][1]["m_Component"]
                            if c["component"]["fileID"] in docs and
                            docs[c["component"]["fileID"]][1].get("MonoBehaviour",{}).get("m_OnClick") is not None))
        binding[field]=[get(n) for n in name] if isinstance(name,list) else get(name)
    for n in spec["nodes"]:
        if n["kind"]!="text": continue
        _,label=component(n["name"],script=guid(PROJECT/"Assets/Scripts/BitmapText.cs"))
        label["fit"]=1 if n["name"] in ("ResultTitle","ResultArtist","PlayerName","PlayerTitle") else 0
    # One serialized CanvasGroup controls all controller UI, including gradient song labels.
    director_id,director=script(guid(PROJECT/"Assets/Scripts/EffectDirector.cs"))
    source=binding["gameplaySource"]["fileID"]
    source_rect=docs[source][1]["GameObject"]["m_Component"][0]["component"]["fileID"]
    children=docs[source_rect][1]["RectTransform"]["m_Children"]
    if "ControllerHud" not in names:
        base=9880000000
        group_go=copy.deepcopy(names["OriginalResults"][1])
        group_go.update(m_Name="ControllerHud",m_Component=[dict(component=ref(base+1)),dict(component=ref(base+2))],m_IsActive=1)
        rect=copy.deepcopy(docs[names["OriginalResults"][1]["m_Component"][0]["component"]["fileID"]][1]["RectTransform"])
        rect.update(m_GameObject=ref(base),m_Father=ref(source_rect),m_Children=[])
        group=dict(m_ObjectHideFlags=0,m_CorrespondingSourceObject=ref(),m_PrefabInstance=ref(),m_PrefabAsset=ref(),
            m_GameObject=ref(base),m_Enabled=1,m_Alpha=1,m_Interactable=1,m_BlocksRaycasts=1,m_IgnoreParentGroups=0)
        hud_start=False; kept=[]
        for child in children:
            t=docs[child["fileID"]][1]["RectTransform"]
            game=docs[t["m_GameObject"]["fileID"]][1]["GameObject"]
            if game["m_Name"]=="sp_gameplayoverlay2024": hud_start=True
            if hud_start: rect["m_Children"].append(child); t["m_Father"]=ref(base+1)
            else: kept.append(child)
        assert rect["m_Children"],"HUD start not found"
        docs[source_rect][1]["RectTransform"]["m_Children"]=kept+[ref(base+1)]
        docs[base]=(1,dict(GameObject=group_go)); docs[base+1]=(224,dict(RectTransform=rect)); docs[base+2]=(225,dict(CanvasGroup=group))
        director["controllerHud"]=ref(base+2)
    else:
        director["controllerHud"]=ref(component("ControllerHud",kind=225)[0])
    # Outline and shadow are serialized, preserving original double-pass text.
    next_id=FIRST+800000
    outline_guid=guid(next((PROJECT/"Library/PackageCache").glob("com.unity.ugui@*"))/"Runtime/UGUI/UI/Core/VertexModifiers/Outline.cs")
    shadow_guid=guid(next((PROJECT/"Library/PackageCache").glob("com.unity.ugui@*"))/"Runtime/UGUI/UI/Core/VertexModifiers/Shadow.cs")
    for n in spec["nodes"]:
        if not n.get("outline"): continue
        go_id,go=names[n["name"]]
        for script,distance in [(shadow_guid,n["shadow"]),(outline_guid,n["outline"])]:
            ident=next_id; next_id+=1
            go["m_Component"].append(dict(component=ref(ident)))
            docs[ident]=(114,dict(MonoBehaviour=dict(m_ObjectHideFlags=0,m_CorrespondingSourceObject=ref(),
                m_PrefabInstance=ref(),m_PrefabAsset=ref(),m_GameObject=ref(go_id),m_Enabled=1,m_EditorHideFlags=0,
                m_Script=ref(11500000,script),m_Name="",m_EditorClassIdentifier="",
                m_EffectColor=dict(r=0,g=0,b=0,a=1),m_EffectDistance=dict(x=distance,y=-distance),m_UseGraphicAlpha=1)))
    output=[original[:original.index("--- !u!")]]
    emitted=set()
    for kind,ident,body in blocks:
        changed=dict.__contains__(docs,ident) and docs[ident][1]!=originals.get(ident)
        output.append(f"--- !u!{kind} &{ident}\n"+(yaml.safe_dump(docs[ident][1],sort_keys=False,allow_unicode=True,width=200) if changed else body))
        emitted.add(ident)
    for ident,(kind,data) in docs.items():
        if ident not in emitted: output.append(f"--- !u!{kind} &{ident}\n"+yaml.safe_dump(data,sort_keys=False,width=200))
    path.write_text(normalize_empty_ui_text("".join(output)),encoding="utf-8")


def main():
    import sys
    if "--refresh-bindings" in sys.argv:
        import_assets()
        spec=layout()
        generated_names={n["name"]:n for n in spec["nodes"]}
        (PROJECT/"Assets/StreamingAssets/Results/layout.json").write_text(json.dumps(spec,indent=2))
        for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
            original=path.read_text(encoding="utf-8"); blocks=parse_blocks(original)
            text_ids={}; game_ids={}; rect_ids={}; changes={}
            for kind,ident,body in blocks:
                if kind==1 and FIRST<=ident<FIRST+800000:
                    go=yaml.safe_load(body)["GameObject"]
                    name=go["m_Name"]
                    if name not in generated_names: continue
                    game_ids[name]=(ident,go)
                    rect_ids[go["m_Component"][0]["component"]["fileID"]]=name
                    if name in ("ResultRecordLabel","ResultExtraKey"):
                        text_ids[name]=[c["component"]["fileID"] for c in go["m_Component"]]
                elif kind==1 and any("m_Name: "+name+"\n" in body for name in
                    ("CourseResultPage","CoursePreviousResultLabel","CourseNextResultLabel")):
                    data=yaml.safe_load(body); data["GameObject"]["m_IsActive"]=0
                    changes[ident]=yaml.safe_dump(data,sort_keys=False,width=200)
            fields={}
            changed=dict(changes)
            for kind,ident,body in blocks:
                if ident in rect_ids:
                    name=rect_ids[ident]; n=generated_names[name]
                    data=yaml.safe_load(body)
                    data["RectTransform"]["m_AnchoredPosition"]=dict(x=n["x"],y=-n["y"])
                    changed[ident]=yaml.safe_dump(data,sort_keys=False,width=200)
                if kind != 114: continue
                for name,ids in text_ids.items():
                    if ident in ids and guid(PROJECT/"Assets/Scripts/BitmapText.cs") in body:
                        fields["recordLabel" if name=="ResultRecordLabel" else "extraKey"]=ref(ident)
                        if name=="ResultExtraKey":
                            data=yaml.safe_load(body); data["MonoBehaviour"]["value"]="TAB"
                            changed[ident]=yaml.safe_dump(data,sort_keys=False,width=200)
            assert len(fields)==2,path
            for kind,ident,body in blocks:
                if kind==114 and CONTROLLER in body:
                    data=yaml.safe_load(body); data["MonoBehaviour"].update(fields)
                    changed[ident]=yaml.safe_dump(data,sort_keys=False,width=200)
            added=[]
            for i,n in enumerate(n for n in spec["nodes"] if n.get("outline")):
                go_id,go=game_ids[n["name"]]
                go["m_Component"]=[c for c in go["m_Component"] if not FIRST+800000<=c["component"]["fileID"]<FIRST+900000]
                effect_id=FIRST+810000+i
                go["m_Component"].append(dict(component=ref(effect_id)))
                changed[go_id]=yaml.safe_dump(dict(GameObject=go),sort_keys=False,width=200)
                data=dict(m_ObjectHideFlags=0,m_CorrespondingSourceObject=ref(),m_PrefabInstance=ref(),
                    m_PrefabAsset=ref(),m_GameObject=ref(go_id),m_Enabled=1,m_EditorHideFlags=0,
                    m_Script=ref(11500000,"71fcb4bd914b475ba57d65b9122bd703"),m_Name="",m_EditorClassIdentifier="",
                    outlineColor=dict(r=0,g=0,b=0,a=1) if n["name"] in ("ResultDifficulty","ResultLevel") else dict(r=.5,g=.5,b=.5,a=1),
                    shadowColor=dict(r=.25,g=.25,b=.25,a=1),width=n["outline"],drawShadow=int(bool(n.get("shadow",1))))
                added.append(f"--- !u!114 &{effect_id}\n"+yaml.safe_dump(dict(MonoBehaviour=data),sort_keys=False,width=200))
            path.write_text(normalize_empty_ui_text(original[:original.index("--- !u!")]+"".join(
                f"--- !u!{kind} &{ident}\n"+changed.get(ident,body) for kind,ident,body in blocks
                if not FIRST+800000<=ident<FIRST+900000)+"".join(added)),encoding="utf-8")
        print("Refreshed original Tab / Shift controls and result label bindings in eight scenes.")
        from augment_results_gauge import augment
        augment()
        return
    import_assets()
    spec=layout()
    folder=PROJECT/"Assets/StreamingAssets/Results"
    (folder/"layout.json").write_text(json.dumps(spec,indent=2))
    target=PROJECT/"Assets/Original/Results"
    fields={}
    for field,name,count in [("songFrames","sp_2023res_songwindow",8),("judgeFrames","sp_resultJudgementsNew",2),
        ("advancedFrames","sp_2023res_advancedwindow",2),("boostFrames","sp_2023res_boost",6),
        ("earningFrames","sp_2023res_earningwindow",3),
        ("classFrames","sp_classes",14),("starFrames","sp_rate1225_star",72)]:
        fields[field]=[ref(2800000,guid(target/f"{name}_{i}.png")) for i in range(count)]
    fields.update(lineTexture=ref(2800000,guid(target/"bg_eventline_0.png")),
        noise=ref(2800000,guid(target/"_filter_heathaze_noise_sprite_0.png")),
        heatShader=ref(4800000,guid(PROJECT/"Assets/Shaders/Original/_filter_heathaze_shader.shader")),
        ratingFonts=[ref(11400000,guid(PROJECT/f"Assets/Original/sp_rate1225_{i}.asset"),2) for i in range(13)])
    config=dict(firstId=FIRST,assetFolder="Results",script=CONTROLLER,binding="originalResults",
                standalone="UnusedResults",root="OriginalResults",parents={"@results":"results"},fields=fields)
    report=[]
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        report.append(author(path,spec,config))
        patch_scene(path,spec)
    (PROJECT/"Verification/results-authoring.json").write_text(json.dumps(report,indent=2))
    print(json.dumps(report))
    sys.argv.append("--refresh-bindings")
    main()
    sys.argv.pop()


if __name__=="__main__":
    main()
