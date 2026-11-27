"""Read profile definitions and completion/cap rules from original GML literals."""
import json
from import_flowchart import read_nodes, resolve
from import_courses import PROJECT, SOURCE, walk, literal
from gml_compile import Parser


def assignments(filename):
    tree=Parser((SOURCE/filename).read_text(encoding="utf-8")).program()
    return {node["nodes"][0]["text"]:node["nodes"][1] for node in walk(tree)
            if node["op"] == "assign" and node["nodes"][0]["op"] == "member"
            and node["nodes"][0]["nodes"][0].get("text") == "global"}


def fields(node):
    return {field["text"]:field["nodes"][0] for field in node["nodes"]}


def maps(node,section):
    result=[]
    for index,entry in enumerate(node["nodes"]):
        assert entry["op"] == "new"
        call=entry["nodes"][0]
        assert call["op"] == "call" and call["nodes"][0]["text"] in ("ss_map","ss_legacy_map")
        arguments=call["nodes"][1:]
        rewards=arguments[1].get("nodes",[])
        extracted=[]
        for reward in rewards:
            assert reward["op"] == "new"
            values=reward["nodes"][0]["nodes"][1:]
            reward_type=int(values[1]["text"].split("_")[-1])
            extracted.append(dict(requirement=int(literal(values[0])),type=reward_type,
                amount=literal(values[2]) if values[2]["op"] == "number" else 0))
        result.append(dict(id=index,name=literal(arguments[0]),maximum=extracted[-1]["requirement"] if extracted else 0,
                           section=section,rewards=extracted))
    return result


def main():
    achievement_nodes=assignments("gml_GlobalScript_create_achievements.gml")["achievements"]["nodes"]
    achievements=[]
    for entry in achievement_nodes:
        values=fields(entry)
        achievements.append(dict(name=literal(values["name"]),description=literal(values["description"]),
            key=literal(values["internal"]),overlay=int(literal(values["overlay"])),
            hidden=literal(values["hidden"])))
    rpg=assignments("gml_GlobalScript_create_rpg_collectibles.gml")
    tablets=[]
    for key,node in fields(rpg["c0_tablets"]).items():
        values=fields(node)
        if literal(values["cost"]) > 0 and key != "storyteller_f":
            tablets.append(key)
    rpg_songs=[int(literal(fields(node)["song_id"])) for node in fields(rpg["c0_songs"]).values()]
    crystals=len(literal(rpg["c0_crystals"]))
    soundscan=assignments("gml_GlobalScript_create_soundscan_maps.gml")
    soundscan_maps=maps(soundscan["soundscan_maps"],"ssv2")
    legacy_file=next(path for path in SOURCE.glob("*soundscan*.gml")
                     if "global.soundscan_legacy_maps =" in path.read_text(encoding="utf-8"))
    legacy=assignments(legacy_file.name)
    legacy_maps=maps(legacy["soundscan_legacy_maps"],"soundscan")
    tree=Parser((SOURCE/"gml_GlobalScript_process_completion.gml").read_text(encoding="utf-8")).program()
    misc=next(literal(node["nodes"][1]) for node in walk(tree) if node["op"] == "assign"
              and node["nodes"][0].get("text") == "miscflags")
    event_nodes=resolve(read_nodes())
    shop=json.loads((PROJECT/"Assets/StreamingAssets/Shop/shop.json").read_text(encoding="utf-8"))
    result=dict(achievements=achievements,tablets=tablets,rpgSongs=rpg_songs,
        crystalCount=crystals,eventNodeCount=len(event_nodes),
        freeEventNodes=[node["id"] for node in event_nodes if node["cost"] == 0],
        miscFlags=[dict(section=section,key=key) for section,key in misc],
        soundscanMaps=soundscan_maps,legacyMaps=legacy_maps,soundscanOrder=literal(soundscan["ss_map_list"]),
        storeSongs=[song["originalId"] for song in shop["songs"]],storeOutfits=[outfit["key"] for outfit in shop["outfits"]])
    target=PROJECT/"Assets/StreamingAssets/Profile/profile.json"
    target.write_text(json.dumps(result,indent=2,ensure_ascii=False),encoding="utf-8")
    print(json.dumps(dict(achievements=len(achievements),tablets=len(tablets),rpgSongs=len(rpg_songs),
        crystals=crystals,eventNodes=len(event_nodes),soundscanMaps=len(soundscan_maps),legacyMaps=len(legacy_maps))))


if __name__ == "__main__":
    main()
