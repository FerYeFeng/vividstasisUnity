"""Check original shop data, exported assets and serialized scene bindings offline."""
import json
import re
from author_worldcross import PROJECT, parse_blocks, yaml
from author_shop import CONTROLLER
from import_courses import SOURCE, walk, literal
from gml_compile import Parser


def main():
    data = json.loads((PROJECT/"Assets/StreamingAssets/Shop/shop.json").read_text())
    assert len(data["songs"]) == 55 and len(data["outfits"]) == 25
    source = Parser((SOURCE/"gml_GlobalScript_create_store_objects.gml").read_text()).program()
    arrays = {node["nodes"][0]["text"]:node["nodes"][1]["nodes"] for node in walk(source)
              if node["op"] == "assign" and node["nodes"][0]["op"] == "member"
              and node["nodes"][0]["nodes"][0].get("text") == "global" and node["nodes"][1]["op"] == "array"}
    catalog = {song["id"]:song for song in json.loads(
        (PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]}
    for actual,original in zip(data["songs"],arrays["store_songs"]):
        fields = {field["text"]:field["nodes"][0] for field in original["nodes"]}
        assert actual["title"] == literal(fields["song_name"])
        assert actual["cost"] == literal(fields["cost"])
        song = catalog[actual["id"]]
        for key in ["preview","audio","art"]:
            assert (PROJECT/"Assets/StreamingAssets/Library"/song[key]).is_file(), (actual["id"],key)
        assert song["charts"]
    for actual,original in zip(data["outfits"],arrays["store_outfits"]):
        fields = {field["text"]:field["nodes"][0] for field in original["nodes"]}
        assert all(actual[key] == literal(fields[key]) for key in ("title","key","cost","unlock_hint"))
        assert (PROJECT/f"Assets/StreamingAssets/Shop/sp_cs_{actual['key']}_0.png").is_file()
    sprites = json.loads((PROJECT/"Assets/StreamingAssets/Shop/sprites.json").read_text())["sprites"]
    for sprite in sprites:
        for frame in range(sprite["count"]):
            assert (PROJECT/f"Assets/StreamingAssets/Shop/{sprite['name']}_{frame}.png").is_file()
    layout = json.loads((PROJECT/"Assets/StreamingAssets/Shop/layout.json").read_text())
    for node in layout["nodes"]:
        if node.get("texture"):
            texture = PROJECT/"Assets/Original"/node.get("assetFolder","Shop")/(node["texture"]+"_"+str(node.get("frame",0))+".png")
            assert texture.is_file() and texture.with_suffix(".png.meta").is_file(), texture
    reports = []
    guid_paths = {}
    for meta in (PROJECT/"Assets").rglob("*.meta"):
        if "Plugins" in meta.parts:
            continue
        match = re.search(r"^guid: ([0-9a-f]+)",meta.read_text(encoding="utf-8"),re.M)
        if match:
            guid_paths[match[1]] = meta
    package_guids = set()
    for package in (PROJECT/"Library/PackageCache").glob("com.unity.ugui*"):
        for meta in package.rglob("*.cs.meta"):
            match = re.search(r"^guid: ([0-9a-f]+)",meta.read_text(encoding="utf-8"),re.M)
            if match:
                package_guids.add(match[1])
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        blocks = parse_blocks(path.read_text(encoding="utf-8"))
        ids = {ident for _,ident,_ in blocks}
        assert len(ids) == len(blocks), path.name
        generated = {ident:next(iter(yaml.safe_load(body).values())) for _,ident,body in blocks
                     if 9300000000 <= ident < 9301000000}
        controller = next(value for value in generated.values() if value.get("m_Script",{}).get("guid") == CONTROLLER)
        for binding in layout["bindings"]:
            values = controller[binding["field"]]
            if not binding["array"]:
                values = [values]
            assert len(values) == len(binding["names"]), (path.name,binding["field"])
            assert all(value["fileID"] in generated for value in values), (path.name,binding["field"])
        def check_refs(value):
            if isinstance(value,dict):
                if value.get("fileID",0) and "guid" not in value:
                    assert value["fileID"] in ids, (path.name,value)
                if value.get("guid") and value["guid"] not in guid_paths:
                    # Unity package script GUIDs are owned by the installed uGUI package.
                    assert value["guid"] in package_guids, (path.name,value)
                for child in value.values():
                    check_refs(child)
            elif isinstance(value,list):
                for child in value:
                    check_refs(child)
        check_refs(generated)
        bindings = next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks if kind == 114 and "  mainMenu:" in body)
        assert bindings["shop"]["fileID"] in generated
        assert len(controller["cards"]) == 80 and len(controller["optionValues"]) == 6
        assert len(controller["tabs"]) == 2
        app = next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks if kind == 114 and "  startAtMainMenu:" in body)
        if path.stem == "SongShop":
            assert app["startAtShop"] == 1 and app["startAtMainMenu"] == 0
        reports.append(dict(scene=path.name,objects=len(generated),bindingsAssigned=True))
    assert "OnGUI(" not in (PROJECT/"Assets/Scripts/OriginalShop.cs").read_text()
    report = dict(songs=55,outfits=25,spriteSets=len(sprites),scenes=reports,launchedGame=False)
    (PROJECT/"Verification/shop-scenes.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
