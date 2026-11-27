"""Verify character definitions, original art and editable scene references offline."""
import csv
import json
from PIL import Image
from author_worldcross import PROJECT, parse_blocks, yaml
from author_characters import CONTROLLER
from import_characters import SOURCE


def main():
    data = json.loads((PROJECT/"Assets/StreamingAssets/Characters/characters.json").read_text())
    with open(SOURCE,encoding="utf-8-sig",newline="") as stream:
        original = list(csv.reader(stream,delimiter="\t"))
    assert len(data["portraits"]) == len(original) == 26
    for entry,row in zip(data["portraits"],original):
        assert [entry["name"],entry["subtype"],str(entry["border"]),entry["description"],entry["sprite"],entry["key"]] == row
        with Image.open(PROJECT/f"Assets/StreamingAssets/Shop/sp_cs_{entry['sprite']}_0.png") as image:
            assert image.size == (1920,1080)
    with Image.open(PROJECT/"Assets/StreamingAssets/Characters/sp_set_0.png") as image:
        marker_size = image.size
    spec = json.loads((PROJECT/"Assets/StreamingAssets/Characters/layout.json").read_text())
    nodes = {node["name"]:node for node in spec["nodes"]}
    reports = []
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        blocks = parse_blocks(path.read_text(encoding="utf-8"))
        ids = {ident for _,ident,_ in blocks}
        assert len(ids) == len(blocks), path.name
        generated = {ident:next(iter(yaml.safe_load(body).values())) for _,ident,body in blocks
                     if 9400000000 <= ident < 9401000000}
        controller = next(value for value in generated.values() if value.get("m_Script",{}).get("guid") == CONTROLLER)
        for binding in spec["bindings"]:
            values = controller[binding["field"]]
            if not binding["array"]:
                values = [values]
            assert len(values) == len(binding["names"]), (path.name,binding["field"])
            assert all(value["fileID"] in generated for value in values), (path.name,binding["field"])
        def references(value):
            if isinstance(value,dict):
                if value.get("fileID",0) != 0 and "guid" not in value:
                    assert value["fileID"] in ids, (path.name,value)
                for child in value.values():
                    references(child)
            elif isinstance(value,list):
                for child in value:
                    references(child)
        references(generated)
        bindings = next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks if kind == 114 and "  mainMenu:" in body)
        assert bindings["characters"]["fileID"] in generated
        menu = next(yaml.safe_load(body)["MonoBehaviour"] for _,key,body in blocks if key == bindings["mainMenu"]["fileID"])
        menu_go = next(yaml.safe_load(body)["GameObject"] for _,key,body in blocks if key == menu["m_GameObject"]["fileID"])
        view = generated[controller["view"]["fileID"]]
        view_rect = generated[view["m_Component"][0]["component"]["fileID"]]
        assert view_rect["m_Father"] == menu_go["m_Component"][0]["component"]
        assert len(controller["rows"]) == 26
        for i,reference in enumerate(controller["rows"]):
            rect = generated[reference["fileID"]]
            assert rect["m_AnchoredPosition"] == {"x":14,"y":-(77+30*i)}
            assert rect["m_SizeDelta"] == {"x":120,"y":25}
        reports.append(dict(scene=path.name,objects=len(generated),bindingsAssigned=True,overlayParentIsMainMenu=True))
    assert "OnGUI(" not in (PROJECT/"Assets/Scripts/OriginalCharacters.cs").read_text()
    assert marker_size == (nodes["CharacterEquipped0"]["width"],nodes["CharacterEquipped0"]["height"]), marker_size
    report = dict(portraits=26,borders=13,equippedMarkerSize=marker_size,scenes=reports,launchedGame=False)
    (PROJECT/"Verification/characters-scenes.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
