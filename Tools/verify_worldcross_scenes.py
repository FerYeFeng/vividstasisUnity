"""Verify serialized scene references; does not load Unity or initialize Steam."""
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from author_worldcross import PROJECT, parse_blocks, yaml, GUIDS
if hasattr(yaml,"CSafeLoader"):
    yaml.safe_load=lambda value: yaml.load(value,Loader=yaml.CSafeLoader)


def check(path):
    blocks = parse_blocks(path.read_text(encoding="utf-8"))
    ids = {ident for _, ident, _ in blocks}
    assert len(ids) == len(blocks), f"duplicate file IDs in {path.name}"
    generated = {ident: next(iter(yaml.safe_load(body).values())) for _, ident, body in blocks if 9100000000 <= ident < 9101000000}
    assert len(generated) >= 594, f"missing authored objects: {path.name}"
    def references(value):
        if isinstance(value,dict):
            if "fileID" in value and value["fileID"] != 0 and "guid" not in value:
                assert value["fileID"] in ids, f"missing fileID {value['fileID']} in {path.name}"
            for child in value.values(): references(child)
        elif isinstance(value,list):
            for child in value: references(child)
    references(generated)
    worldcross = next(data for data in generated.values() if data.get("m_Script",{}).get("guid") == GUIDS["worldcross"])
    bindings_block = next(body for kind, _, body in blocks if kind == 114 and "  mainMenu:" in body)
    bindings = yaml.safe_load(bindings_block)["MonoBehaviour"]
    assert bindings["worldcross"]["fileID"] in generated
    scalar_fields = ["view","landing","lobby","waiting","steamPrefix","steamStatus","error","codeInput","codeLabel","previousTitle","nextTitle",
                     "winner","countdown","waitingText","stickerHint","codeBox","membersRoot","stickers","stickerCursor",
                     "back","emotes","codeSubmit","realMusic","mutedMusic","effects","readyOverlay","readyOpacity","readyTitle","readyArtist",
                     "readyDesigner","readyBegin","readyJacket","readyDifficultyFrame","readyCursor","readyContent","readyConfirm","readyCancel","scoreHud"]
    for field in scalar_fields:
        assert worldcross[field]["fileID"] != 0, (path.name,field)
    for field,count in [("landingButtons",3),("landingFills",3),("landingLabels",3),("menuButtons",5),("menuLabels",5),
                        ("stickerButtons",12),("memberRows",8),("avatars",8),("memberStickers",8),("memberNames",8),
                        ("memberClasses",8),("memberRatings",8),("memberScores",8),("memberFlags",8),
                        ("readyLabels",6),("readyValues",6),("readyButtons",6),("readyDecrease",6),("readyIncrease",6),
                        ("readyDifficulties",4),("readyLevels",4),("readyScores",4),("readyGrades",4),("liveNames",8),("liveScores",8)]:
        assert len(worldcross[field]) == count, (path.name,field)
        assert all(v["fileID"] in generated for v in worldcross[field])
    view_go = generated[worldcross["view"]["fileID"]]
    view_rect = generated[view_go["m_Component"][0]["component"]["fileID"]]
    assert view_rect["m_SizeDelta"] == {"x":320,"y":180}
    assert view_rect["m_Father"]["fileID"] in ids
    for field in ["landingButtons","menuButtons","stickerButtons"]:
        for value in worldcross[field]:
            button = generated[value["fileID"]]
            assert button["m_TargetGraphic"]["fileID"] in generated
            assert button["m_Navigation"]["m_Mode"] == 0
            assert button["m_Interactable"] == 1
    for i,value in enumerate(worldcross["memberRows"]):
        rect = generated[value["fileID"]]
        assert rect["m_AnchoredPosition"] == {"x":15,"y":-(25+35*i)}
        assert rect["m_SizeDelta"] == {"x":148,"y":33}
    scroll=generated[worldcross["membersRoot"]["fileID"]]
    assert scroll["m_AnchoredPosition"]==dict(x=0,y=25),(path.name,"initial member scroll offset")
    submit=generated[worldcross["codeSubmit"]["fileID"]]
    submit_go=generated[submit["m_GameObject"]["fileID"]]
    submit_rect=generated[submit_go["m_Component"][0]["component"]["fileID"]]
    code_go=generated[worldcross["codeBox"]["fileID"]]
    assert submit_rect["m_Father"]["fileID"]==code_go["m_Component"][0]["component"]["fileID"]
    assert submit["m_Navigation"]["m_Mode"]==0 and submit["m_TargetGraphic"]["fileID"] in generated
    for field,y in [("memberNames",3),("memberClasses",12),("memberRatings",21),("memberScores",21),("memberFlags",12)]:
        for reference in worldcross[field]:
            graphic=generated[reference["fileID"]]
            go=generated[graphic["m_GameObject"]["fileID"]]
            rect=generated[go["m_Component"][0]["component"]["fileID"]]
            assert rect["m_AnchoredPosition"]["y"]==-y,(path.name,field,"source text baseline")
            assert graphic["m_RaycastTarget"]==0,(path.name,field,"blocks input")
    background = next(data for data in generated.values() if data.get("m_Script",{}).get("guid") == GUIDS["background"])
    assert len(background["layers"]) == 5
    for value in background["layers"]:
        raw = generated[value["fileID"]]
        assert raw["m_RaycastTarget"] == 0
    return dict(scene=path.name,generatedObjects=len(generated),allBindingsAssigned=True)


def main():
    reports = [check(path) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    source = (PROJECT/"Assets/Scripts/OriginalWorldcross.cs").read_text(encoding="utf-8")
    assert "OnGUI(" not in source
    original = json.loads((PROJECT/"Assets/StreamingAssets/Worldcross/sprites.json").read_text())["sprites"]
    for sprite in original:
        for frame in range(sprite["count"]):
            assert (PROJECT/f"Assets/StreamingAssets/Worldcross/{sprite['name']}_{frame}.png").is_file()
    report = dict(scenes=reports,spriteSets=len(original),ui="serialized uGUI",launchedGame=False,initializedSteam=False)
    (PROJECT/"Verification/worldcross-scenes.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
