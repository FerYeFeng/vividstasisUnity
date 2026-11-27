"""Inspect actual serialized graph UI, all local references and original shader values."""
import json
import re
from author_flowchart import CONTROLLER, layout
from author_worldcross import PROJECT, parse_blocks, yaml


def main():
    spec, edges = layout()
    data = json.loads((PROJECT / "Assets/StreamingAssets/Flowchart/nodes.json").read_text(encoding="utf-8"))
    catalog = json.loads((PROJECT / "Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
    ids = {song["id"] for song in catalog}
    assert all(node["property"] in ids for node in data["nodes"] if node["type"] == 2)
    controller_source = (PROJECT / "Assets/Scripts/OriginalFlowchart.cs").read_text(encoding="utf-8")
    assert "OnGUI(" not in controller_source
    room = json.loads((PROJECT / "Assets/StreamingAssets/Flowchart/room.json").read_text(encoding="utf-8"))
    heat = next(layer for layer in room["layers"] if layer["EffectType"] == "_filter_heathaze")
    properties = {entry["Name"]: entry["Value"] for entry in heat["EffectProperties"]}
    for name in ("g_Distort1Amount", "g_Distort2Amount", "g_ChromaSpreadAmount", "g_CamOffsetScale"):
        match = re.search(r'heat.SetFloat\("'+name+r'",([\d.]+)f?\)', controller_source)
        assert match and float(match[1]) == float(properties[name]), name
    assert heat["HSpeed"] == heat["VSpeed"] == -2
    assert "(camera.x+120*time)" in controller_source and "-(camera.y+120*time)" in controller_source
    graph_nodes = {node["name"]: node for node in spec["nodes"]}
    assert graph_nodes["Flowchart"]["kind"] == "mask"
    assert len([node for node in graph_nodes if re.fullmatch(r"FlowNode\d+", node)]) == 276
    assert graph_nodes["FlowInfo"]["width"] == 300 and graph_nodes["FlowInfo"]["height"] == 64
    assert graph_nodes["FlowWarningSprite"]["y"] == 14 and graph_nodes["FlowWarningSprite"]["height"] == 166
    reports = []
    for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity")):
        blocks = parse_blocks(path.read_text(encoding="utf-8"))
        all_ids = {ident for _, ident, _ in blocks}
        assert len(all_ids) == len(blocks), path.name
        generated = {ident: next(iter(yaml.safe_load(body).values())) for _, ident, body in blocks
                     if 9700000000 <= ident < 9701000000}
        controller_id, controller = next((ident, value) for ident, value in generated.items()
                                        if value.get("m_Script", {}).get("guid") == CONTROLLER)
        for binding in spec["bindings"]:
            values = controller[binding["field"]]
            if not binding["array"]:
                values = [values]
            assert len(values) == len(binding["names"]), binding["field"]
            assert all(value["fileID"] in generated for value in values), (path.name, binding["field"])
        assert list(zip(controller["edgeFrom"], controller["edgeTo"])) == edges

        def references(value):
            if isinstance(value, dict):
                if value.get("fileID", 0) and "guid" not in value:
                    assert value["fileID"] in all_ids, (path.name, value)
                for child in value.values():
                    references(child)
            elif isinstance(value, list):
                for child in value:
                    references(child)

        references(generated)
        bindings = next(yaml.safe_load(body)["MonoBehaviour"] for kind, _, body in blocks
                        if kind == 114 and "  mainMenu:" in body)
        assert bindings["flowchart"]["fileID"] == controller_id
        bodies = {ident: body for _, ident, body in blocks}

        def object_data(ident):
            return next(iter(yaml.safe_load(bodies[ident]).values()))

        root_go = generated[controller["view"]["fileID"]]
        root_rect_id = root_go["m_Component"][0]["component"]["fileID"]
        root_rect = generated[root_rect_id]
        siblings = [entry["fileID"] for entry in object_data(root_rect["m_Father"]["fileID"])["m_Children"]]
        for field in ("songTransition", "roomTransition", "menuTransition"):
            transition = object_data(bindings[field]["fileID"])
            transition_go = object_data(transition["m_GameObject"]["fileID"])
            transition_rect = transition_go["m_Component"][0]["component"]["fileID"]
            assert siblings.index(root_rect_id) < siblings.index(transition_rect), (path.name, field)
        reports.append(dict(scene=path.name, generatedObjects=len(generated), allBindingsAssigned=True))
    report = dict(scenes=reports, nodes=276, edges=len(edges), allSongNodesAvailable=True,
                  backgroundPropertiesMatchOriginal=True, editableUGUI=True,
                  runtimeInputVerified=False, launchedGame=False, storyPlaybackImplemented=False)
    (PROJECT / "Verification/flowchart-scenes.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
