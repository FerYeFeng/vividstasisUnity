"""Verify original course references and serialized bindings without loading Unity."""
import json
from author_worldcross import PROJECT, parse_blocks, yaml
from gml_compile import Parser
from import_courses import SOURCE, walk, literal


def main():
    data = json.loads((PROJECT/"Assets/StreamingAssets/Courses/courses.json").read_text())
    source = Parser((SOURCE/"gml_GlobalScript_create_song_courses.gml").read_text()).program()
    courses = next(node["nodes"][1] for node in walk(source) if node["op"] == "assign" and
                   node["nodes"][0].get("op") == "member" and node["nodes"][0].get("text") == "song_courses")
    original = {entry["text"]:{field["text"]:field["nodes"][0] for field in entry["nodes"][0]["nodes"]}
                for entry in courses["nodes"]}
    assert data["regular"] == [f"class{i}v" for i in range(1,14)]
    assert data["horizon"] == [f"horizon{i}v" for i in range(1,10)] + ["scarlettrial1","scarlettrial2"]
    selection = json.loads((PROJECT/"Assets/StreamingAssets/Library/selection.json").read_text(encoding="utf-8"))
    catalog = json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))
    lookup = {song["originalId"]:song["id"] for song in selection["songs"]}
    songs = {song["id"]:song for song in catalog["songs"]}
    difficulties = ["OPENING","MIDDLE","FINALE","ENCORE"]
    tracks = 0
    for course in data["courses"]:
        source_course = original[course["id"]]
        assert course["name"] == literal(source_course["name"])
        assert [[track["id"],track["difficulty"]] for track in course["songs"]] == literal(source_course["songs"])
        for key,dest in [("life","life"),("regen","regen"),("gauge_amts","losses")]:
            if key in source_course:
                assert course[dest] == literal(source_course[key])
        for track in course["songs"]:
            song = songs[lookup[track["id"]]]
            chart = next(chart for chart in song["charts"] if chart["difficulty"] == difficulties[track["difficulty"]])
            assert (PROJECT/"Assets/StreamingAssets/Library"/chart["file"]).is_file()
            assert (PROJECT/"Assets/StreamingAssets/Library"/chart.get("audio",song["audio"])).is_file()
            assert (PROJECT/"Assets/StreamingAssets/Library"/chart.get("art",song["art"])).is_file()
            tracks += 1
    layout = json.loads((PROJECT/"Assets/StreamingAssets/Courses/layout.json").read_text())
    reports = []
    for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        blocks = parse_blocks(path.read_text(encoding="utf-8"))
        ids = {ident for _,ident,_ in blocks}
        assert len(ids) == len(blocks), path.name
        generated = {ident:next(iter(yaml.safe_load(body).values())) for _,ident,body in blocks if 9200000000 <= ident < 9201000000}
        assert len(generated) > 1000, path.name
        controller = next(value for value in generated.values()
                          if value.get("m_Script",{}).get("guid") == "71fcb4bd914b475ba57d65b9122bd102")
        for binding in layout["bindings"]:
            values = controller[binding["field"]]
            if not binding["array"]:
                values = [values]
            assert len(values) == len(binding["names"]), (path.name,binding["field"])
            for value in values:
                assert value["fileID"] in generated, (path.name,binding["field"])
        def references(value):
            if isinstance(value,dict):
                if value.get("fileID",0) != 0 and "guid" not in value:
                    assert value["fileID"] in ids, (path.name,value)
                for child in value.values(): references(child)
            elif isinstance(value,list):
                for child in value: references(child)
        references(generated)
        scene_bindings = next(yaml.safe_load(body)["MonoBehaviour"] for kind,_,body in blocks
                              if kind == 114 and "  mainMenu:" in body)
        assert scene_bindings["courses"]["fileID"] in generated
        transition = next(yaml.safe_load(body)["MonoBehaviour"] for kind,key,body in blocks
                          if key == scene_bindings["songTransition"]["fileID"])
        assert transition["courseProgress"]["fileID"] in generated
        assert len(controller["cards"]) == len(data["courses"]) == 24
        assert len(controller["jackets"]) == 96
        assert len(controller["optionLabels"]) == 5
        # The original selected card starts at world (58,70), in a viewport beginning at y=19.
        card = generated[controller["cards"][0]["fileID"]]
        assert card["m_AnchoredPosition"] == {"x":58,"y":-51}
        assert card["m_SizeDelta"] == {"x":200,"y":47}
        assert generated[card["m_Father"]["fileID"]]["m_AnchoredPosition"]["y"] == -19
        gauge = generated[controller["gaugeInner"]["fileID"]]
        gauge_rect = generated[generated[gauge["m_GameObject"]["fileID"]]["m_Component"][0]["component"]["fileID"]]
        assert gauge_rect["m_Pivot"] == {"x":0,"y":0}
        assert gauge_rect["m_AnchoredPosition"] == {"x":211,"y":-160}
        reports.append(dict(scene=path.name,objects=len(generated),bindingsAssigned=True))
    report = dict(regular=13,horizon=11,tracks=tracks,scenes=reports,launchedGame=False)
    (PROJECT/"Verification/course-scenes.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
