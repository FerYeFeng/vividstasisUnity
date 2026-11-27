"""Check actual serialized scene references and controller-HUD ancestry."""
import hashlib
import json
import pathlib
from author_results import PROJECT, CONTROLLER, layout
from author_worldcross import parse_blocks, yaml, guid

if hasattr(yaml,"CSafeLoader"):
    yaml.safe_load=lambda value: yaml.load(value,Loader=yaml.CSafeLoader)


def verify(path):
    blocks=parse_blocks(path.read_text(encoding="utf-8"))
    assert len({ident for _,ident,_ in blocks})==len(blocks),"Duplicate scene IDs"
    bodies={ident:(kind,body) for kind,ident,body in blocks}
    cache={}
    def data(ident):
        if ident not in cache: cache[ident]=next(iter(yaml.safe_load(bodies[ident][1]).values()))
        return cache[ident]
    def script(script_guid):
        return next((ident,data(ident)) for kind,ident,body in blocks if kind==114 and script_guid in body)
    _,bindings=script(guid(PROJECT/"Assets/Scripts/SceneBindings.cs"))
    component_id,controller=script(CONTROLLER)
    assert bindings["originalResults"]["fileID"]==component_id
    for binding in layout()["bindings"]:
        field=binding["field"]; value=controller[field]
        for reference in value if isinstance(value,list) else [value]:
            assert reference["fileID"] in bodies,(path.name,field)
    for field in ["gaugeBar","gaugeValue"]:
        assert controller[field]["fileID"] in bodies,(path.name,field)
    assert len(controller["particles"])==128 and len(controller["particleFrames"])==4
    assert len(controller["earningFrames"]) == 3
    for frame, reference in enumerate(controller["earningFrames"]):
        assert reference["guid"] == guid(PROJECT/f"Assets/Original/Results/sp_2023res_earningwindow_{frame}.png")
    for field in ["songFrames","judgeFrames","advancedFrames","boostFrames","earningFrames","classFrames","starFrames","ratingFonts"]:
        assert all(reference["fileID"] and reference.get("guid") for reference in controller[field]),field
    _,director=script(guid(PROJECT/"Assets/Scripts/EffectDirector.cs"))
    group=data(director["controllerHud"]["fileID"])
    group_go=group["m_GameObject"]["fileID"]
    group_rect=data(group_go)["m_Component"][0]["component"]["fileID"]
    assert group["m_Alpha"]==1 and group["m_IgnoreParentGroups"]==0
    for field in ["score","exScore","songLabel","songArtistLabel","songSlashLabel","gameDifficulty","gameLevel","time"]:
        graphic=data(bindings[field]["fileID"])
        go=data(graphic["m_GameObject"]["fileID"])
        rect=data(go["m_Component"][0]["component"]["fileID"])
        assert rect["m_Father"]["fileID"]==group_rect,(path.name,field,"not under HUD alpha")
    for field in ["score","grade","record","recordLabel"]:
        go=data(data(controller[field]["fileID"])["m_GameObject"]["fileID"])
        effects=[data(c["component"]["fileID"]) for c in go["m_Component"] if bodies[c["component"]["fileID"]][0]==114]
        assert sum(c.get("m_Script",{}).get("guid")=="71fcb4bd914b475ba57d65b9122bd703" for c in effects)==1,field
    nodes={n["name"]:n for n in layout()["nodes"]}
    for field in ["title","artist","difficulty","level","record","recordLabel","score","gauge","extraKey"]:
        graphic=data(controller[field]["fileID"])
        go=data(graphic["m_GameObject"]["fileID"])
        spec=nodes[go["m_Name"]]
        rect=data(go["m_Component"][0]["component"]["fileID"])
        assert rect["m_AnchoredPosition"]==dict(x=spec["x"],y=-spec["y"]),(path.name,field,"position")
        assert rect["m_SizeDelta"]==dict(x=spec["width"],y=spec["height"]),(path.name,field,"size")
        assert graphic["m_RaycastTarget"]==0,(path.name,field,"obstructs buttons")
    for field in ["difficulty","level"]:
        go=data(data(controller[field]["fileID"])["m_GameObject"]["fileID"])
        outline=next(data(c["component"]["fileID"]) for c in go["m_Component"] if
            bodies[c["component"]["fileID"]][0]==114 and data(c["component"]["fileID"]).get("m_Script",{}).get("guid")=="71fcb4bd914b475ba57d65b9122bd703")
        assert outline["drawShadow"]==0 and outline["outlineColor"]==dict(r=0,g=0,b=0,a=1)
    assert len(controller["multiplayerNames"])==len(controller["multiplayerScores"])==8
    results_root=data(data(bindings["results"]["fileID"])["m_Component"][0]["component"]["fileID"])
    children=[data(data(c["fileID"])["m_GameObject"]["fileID"]) for c in results_root["m_Children"]]
    assert not any(go["m_IsActive"] and go["m_Name"] in ("Heading","Retry","SongSelect","sp_resultsNewObjects") for go in children)
    return dict(scene=path.name,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),hudFields=8,bindings=len(layout()["bindings"]))


if __name__=="__main__":
    report=[verify(p) for p in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/results-scene-checks.json").write_text(json.dumps(report,indent=2))
    print(json.dumps(report))
