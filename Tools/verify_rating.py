"""Check original rating geometry, all serialized references and export assets."""
import json
import re
from PIL import Image
from author_rating import CONTROLLER
from author_worldcross import PROJECT, parse_blocks, yaml


def main():
    spec=json.loads((PROJECT/"Assets/StreamingAssets/Rating/layout.json").read_text(encoding="utf-8"))
    nodes={node["name"]:node for node in spec["nodes"]}
    assert (nodes["RatingWindow"]["x"],nodes["RatingWindow"]["y"],
            nodes["RatingWindow"]["width"],nodes["RatingWindow"]["height"]) == (0,180,320,118)
    assert nodes["RatingTitle0"]["x"]+nodes["RatingTitle0"]["width"]/2 == 95
    assert nodes["RatingConstant0"]["x"]+nodes["RatingConstant0"]["width"]/2 == 185
    assert nodes["RatingScore0"]["x"]+nodes["RatingScore0"]["width"]/2 == 219
    assert nodes["RatingValue0"]["x"]+nodes["RatingValue0"]["width"]/2 == 292
    for i in range(10):
        assert nodes[f"RatingTitle{i}"]["y"] == 25+9*i
        assert nodes[f"RatingValue{i}"]["y"] == 26+9*i
    for i in range(16):
        assert nodes[f"RatingLeaderName{i}"]["y"] == 32+10*(i%8)
        assert nodes[f"RatingLeaderName{i}"]["x"] == 24+160*(i//8)
    assert len([node for node in spec["nodes"] if node["name"].startswith("RatingExportButton")]) == 4
    for i in range(6):
        with Image.open(PROJECT/f"Assets/StreamingAssets/Rating/ratingimage_bg{i+1}_0.png") as image:
            assert image.size == (1081,1332)
    titles=json.loads((PROJECT/"Assets/StreamingAssets/Rating/titles.json").read_text(encoding="utf-8"))["titles"]
    for title in titles:
        assert (PROJECT/f"Assets/StreamingAssets/Rating/{title['sprite']}_0.png").is_file(),title
    for i in range(13):
        assert (PROJECT/f"Assets/StreamingAssets/Rating/sp_rate1225_{i}_font.png").is_file()
    catalog=json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
    selection=json.loads((PROJECT/"Assets/StreamingAssets/Library/selection.json").read_text(encoding="utf-8"))["songs"]
    metadata={song["id"]:song for song in selection}
    assert all(song["id"] in metadata for song in catalog)
    assert all(chart["difficulty"] in {"OPENING","MIDDLE","FINALE","ENCORE"}
               for song in catalog for chart in song["charts"])
    reports=[]
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        blocks=parse_blocks(path.read_text(encoding="utf-8"))
        ids={ident for _,ident,_ in blocks}
        assert len(ids) == len(blocks),path.name
        generated={ident:next(iter(yaml.safe_load(body).values())) for _,ident,body in blocks
                   if 9500000000 <= ident < 9501000000}
        controller=next(value for value in generated.values() if value.get("m_Script",{}).get("guid") == CONTROLLER)
        def references(value):
            if isinstance(value,dict):
                if value.get("fileID",0) != 0 and "guid" not in value:
                    assert value["fileID"] in ids,(path.name,value)
                for child in value.values():
                    references(child)
            elif isinstance(value,list):
                for child in value:
                    references(child)
        references(generated)
        for binding in spec["bindings"]:
            values=controller[binding["field"]]
            if not binding["array"]:
                values=[values]
            assert len(values) == len(binding["names"])
            assert all(value["fileID"] in generated for value in values),(path.name,binding["field"])
        for field,count in [("backgrounds",4),("exStars",8),("ratingFonts",13),("checkTextures",2),("saveTextures",2)]:
            assert len(controller[field]) == count,(path.name,field)
            assert all(value["fileID"] != 0 and len(value["guid"]) == 32 for value in controller[field])
        bindings=next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks
                      if kind == 114 and "  mainMenu:" in body)
        assert bindings["ratingWindow"]["fileID"] in generated
        reports.append(dict(scene=path.name,objects=len(generated),allBindingsAssigned=True))
    for name in ["OriginalRatingWindow","RatingImage","RatingProfile","RatingLeaderboard"]:
        assert not re.search(r"\bOnGUI\s*\(",(PROJECT/f"Assets/Scripts/{name}.cs").read_text())
    result=dict(scenes=reports,titles=len(titles),catalogSongs=len(catalog),
        recordedChartKeys=sum(len(song["charts"]) for song in catalog),backgrounds=6,launchedGame=False,
        liveSteamVerified=False,runtimeImageExportVerified=False)
    (PROJECT/"Verification/rating-scenes.json").write_text(json.dumps(result,indent=2),encoding="utf-8")
    print(json.dumps(result))


if __name__ == "__main__":
    main()
