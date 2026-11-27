"""Compare imported profile definitions with original literals and scene bindings."""
import json
import re
from PIL import Image
from author_profile import CONTROLLER
from author_worldcross import PROJECT, parse_blocks, yaml
from import_courses import SOURCE, literal
from import_profile import assignments, fields


def main():
    data=json.loads((PROJECT/"Assets/StreamingAssets/Profile/profile.json").read_text(encoding="utf-8"))
    original=assignments("gml_GlobalScript_create_achievements.gml")["achievements"]["nodes"]
    assert len(data["achievements"]) == len(original) == 53
    for imported,node in zip(data["achievements"],original):
        values=fields(node)
        assert imported == dict(name=literal(values["name"]),description=literal(values["description"]),
            key=literal(values["internal"]),overlay=int(literal(values["overlay"])),hidden=literal(values["hidden"]))
    from import_flowchart import read_nodes, resolve
    original_nodes=resolve(read_nodes())
    assert data["eventNodeCount"] == len(original_nodes) == 276
    assert data["freeEventNodes"] == [node["id"] for node in original_nodes if node["cost"] == 0]
    assert len(data["tablets"]) == 38 and len(data["rpgSongs"]) == 21
    assert data["crystalCount"] == 94 and len(data["soundscanMaps"]) == 21 and len(data["legacyMaps"]) == 14
    assert all(isinstance(reward["amount"],(int,float)) for entry in data["soundscanMaps"]+data["legacyMaps"]
               for reward in entry["rewards"])
    spec=json.loads((PROJECT/"Assets/StreamingAssets/Profile/layout.json").read_text(encoding="utf-8"))
    nodes={node["name"]:node for node in spec["nodes"]}
    assert tuple(nodes["ProfileWindow"][key] for key in ("x","y","width","height")) == (-280,44,280,127)
    assert tuple(nodes["ProfileAchievements"][key] for key in ("x","y","width","height")) == (0,3,280,121)
    assert tuple(nodes["ProfileTitleClip"][key] for key in ("x","width")) == (3,274)
    titles=json.loads((PROJECT/"Assets/StreamingAssets/Rating/titles.json").read_text(encoding="utf-8"))["titles"]
    assert len(titles) == 162
    for i in range(162):
        assert nodes[f"ProfileTitle{i}"]["x"] == 62+160*i
        assert nodes[f"ProfileTitle{i}"]["y"] == 13
        assert nodes[f"ProfileTitle{i}"]["kind"] == "mask"
    for i in range(53):
        assert nodes[f"ProfileAchievement{i}"]["y"] == 25*i
    for i in range(3):
        with Image.open(PROJECT/f"Assets/StreamingAssets/Profile/sp_statprofile_{i}.png") as image:
            assert image.size == (280,127)
    reports=[]
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        blocks=parse_blocks(path.read_text(encoding="utf-8"))
        ids={ident for _,ident,_ in blocks}
        assert len(ids) == len(blocks),path.name
        generated={ident:next(iter(yaml.safe_load(body).values())) for _,ident,body in blocks
            if 9600000000 <= ident < 9601000000}
        controller=next(value for value in generated.values() if value.get("m_Script",{}).get("guid") == CONTROLLER)
        for binding in spec["bindings"]:
            values=controller[binding["field"]]
            if not binding["array"]: values=[values]
            assert len(values) == len(binding["names"])
            assert all(value["fileID"] in generated for value in values),(path.name,binding["field"])
        def references(value):
            if isinstance(value,dict):
                if value.get("fileID",0) and "guid" not in value: assert value["fileID"] in ids,(path.name,value)
                for child in value.values(): references(child)
            elif isinstance(value,list):
                for child in value: references(child)
        references(generated)
        assert len(controller["backgrounds"]) == 3 and len(controller["ratingFonts"]) == 13
        bindings=next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks if kind == 114 and "  mainMenu:" in body)
        assert bindings["profile"]["fileID"] in generated
        reports.append(dict(scene=path.name,objects=len(generated),allBindingsAssigned=True))
    for name in ("OriginalProfile","ProfileState"):
        assert not re.search(r"\bOnGUI\s*\(",(PROJECT/f"Assets/Scripts/{name}.cs").read_text())
    result=dict(scenes=reports,achievements=53,titles=162,sourceDefinitionFieldsVerified=True,
        originalGeometryVerified=True,launchedGame=False,runtimeInputVerified=False)
    (PROJECT/"Verification/profile-scenes.json").write_text(json.dumps(result,indent=2),encoding="utf-8")
    print(json.dumps(result))


if __name__ == "__main__":
    main()
