"""Compile the original flowchart narrative and its transitive source dependencies."""
import argparse
import hashlib
import json
import pathlib
import re

from gml_compile import Parser
from import_library import read_catalog
from story_layout_patch import apply_layout
from import_room_layers import convert_layers


def compile_story(source, project):
    scripts = {p.stem: p.read_text(encoding="utf-8") for p in sorted(source.glob("*.gml"))}
    records = {o["name"]: o for o in json.loads(
        (source.parent.parent / "fidelity/objects.json").read_text(encoding="utf-8"))}
    globals_by_name = {}
    for stem, text in scripts.items():
        if stem.startswith("gml_GlobalScript_"):
            globals_by_name[stem.removeprefix("gml_GlobalScript_")] = stem
            for name in re.findall(r"^function\s+(\w+)\s*\(", text, re.MULTILINE):
                globals_by_name[name] = stem

    graph = json.loads((project / "Assets/StreamingAssets/Flowchart/nodes.json").read_text(encoding="utf-8"))
    entries = sorted({node["property"] for node in graph["nodes"]
                      if node["property"].startswith("ss_")})
    pending = {globals_by_name[name] for name in entries if name in globals_by_name}
    room_names = {"scene_story", "scene_opening_story", "scene_neutronhexima",
                  "scene_nh_opening_story", "scene_nh_postclear", "scene_story_ch4_intro",
                  "scene_story_supernova", "scene_ast_u_story", "scene_encore_story", "scene_soundscan",
                  "scene_tamasatchi", "rpg_finallanding", "rpg_unitynexus", "scene_self_unlock",
                  "scene_convergence_postclear"}
    room_catalog = json.loads((project / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))
    room_names.update(room["name"] for room in room_catalog["rooms"] if room["name"].startswith("rpg_"))
    rooms = [room for room in room_catalog["rooms"] if room["name"] in room_names]
    room_code = set()
    for room in rooms:
        for entry in [room, *room["instances"]]:
            for key in ("creationCode", "preCreateCode"):
                if entry.get(key):
                    pending.add(entry[key])
                    room_code.add(entry[key])
    for name in ("TextDrawer", "TextDrawerVariables", "Dialogue_Box_Handling",
                 "Portrait_Handling", "Tint_Handling", "DecryptionStyles",
                 "create_soundscan_maps", "create_soundscan_challenges"):
        pending.add(globals_by_name[name])
    pending.add(globals_by_name["create_rpg_collectibles"])
    pending.add(globals_by_name["load_rpg_progress"])
    pending.add(globals_by_name["get_score_grade"])
    object_names = set()

    def add_object(name):
        if name in object_names or name not in records:
            return
        object_names.add(name)
        pending.update(stem for stem in scripts if stem.startswith("gml_Object_" + name + "_"))
        parent = records[name]["parent"]
        if parent:
            add_object(parent)

    for name in ("o_cutsceneConductor", "o_bg", "o_story_tint", "o_textbox", "oCoroutineManager",
                 "obj_textboxHandler", "obj_storyportrait", "o_story_pause", "o_story_pausebutton", "o_bsintro"):
        add_object(name)
    for room in rooms:
        for instance in room["instances"]:
            add_object(instance["obj"])
    compiled, failures, hashes = {}, {}, {}
    while pending:
        stem = min(pending)
        pending.remove(stem)
        if stem in hashes:
            continue
        text = scripts[stem]
        hashes[stem] = hashlib.sha256(text.encode("utf-8")).hexdigest()
        try:
            compiled[stem] = apply_layout(stem, Parser(
                "function unity_" + stem + "() {\n" + text + "\n}" if stem in room_code else text,
                instance_statics=True).program())
        except (ValueError, IndexError, json.JSONDecodeError) as error:
            failures[stem] = str(error)
        for name in set(re.findall(r"\b[A-Za-z_]\w*\b", text)):
            if name in globals_by_name and globals_by_name[name] not in hashes:
                pending.add(globals_by_name[name])
            if name in records:
                add_object(name)

    def walk(node):
        yield node
        for child in node.get("nodes", []):
            yield from walk(child)

    def mentions(node, name):
        return any(child.get("text") == name for child in walk(node))

    # The port's explicit all-content unlock also opens these original hidden menus.
    unlock_overrides = []
    for stem in ("gml_Object_o_tamasatchi_master_Step_0", "gml_Object_o_tamasatchi_master_Draw_0"):
        matches = [node for node in walk(compiled[stem]) if node["op"] == "if" and
                   node["nodes"][0]["op"] == "binary" and node["nodes"][0].get("text") == ">=" and
                   node["nodes"][0]["nodes"][0].get("text") == "level" and
                   mentions(node["nodes"][0], "classes")]
        assert len(matches) == (1 if "Step" in stem else 2), (stem, len(matches))
        for node in matches:
            flag = dict(op="member", text="op_access_unlockallsongs", nodes=[dict(op="name", text="global")])
            node["nodes"][0] = dict(op="binary", text="||", nodes=[node["nodes"][0], flag])
        unlock_overrides.append(dict(source=stem, condition="all classes available without changing saved level",
                                     sha256=hashes[stem]))
    for stem, variable, target in (
        ("gml_Object_o_soundscan_mapselect_Create_0", "last_soundscan_map", "void_open"),
        ("gml_Object_o_soundscan_arcademapselect_Create_0", "ch1", "challenge"),
    ):
        matches = [node for node in walk(compiled[stem]) if node["op"] == "if" and
                   mentions(node["nodes"][0], variable) and
                   any(child["op"] == "assign" and child["nodes"][0].get("text") == target
                       for child in walk(node["nodes"][1]))]
        assert len(matches) == 1, (stem, len(matches))
        flag = dict(op="member", text="op_access_unlockallsongs", nodes=[dict(op="name", text="global")])
        matches[0]["nodes"][0] = dict(op="binary", text="||", nodes=[matches[0]["nodes"][0], flag])
        unlock_overrides.append(dict(source=stem, condition=variable, sha256=hashes[stem]))

    stem = "gml_Object_o_soundscan_mapselect_Other_10"
    guard = Parser("if (global.op_access_unlockallsongs) exit;").program()["nodes"][0]
    compiled[stem]["nodes"].insert(0, guard)
    unlock_overrides.append(dict(source=stem, condition="keep Void available", sha256=hashes[stem]))
    stem = "gml_Object_o_soundscan_mapselect_Draw_0"
    matches = [node for node in walk(compiled[stem]) if node["op"] == "assign" and
               node["nodes"][0].get("text") == "surf_alpha" and mentions(node["nodes"][1], "void_clears")]
    assert len(matches) == 1
    original_alpha = matches[0]["nodes"][1]
    matches[0]["nodes"][1] = Parser(
        "global.op_access_unlockallsongs ? 1 : 0;").program()["nodes"][0]["nodes"][0]
    matches[0]["nodes"][1]["nodes"][2] = original_alpha
    unlock_overrides.append(dict(source=stem, condition="show unlocked Void card", sha256=hashes[stem]))

    # Preserve the original challenge statements without running cc's chart loader.
    extracted = {}
    for event, wrapper in (("Create_0", "unity_soundscan_init"), ("Step_1", "unity_soundscan_step")):
        stem = "gml_Object_cc_" + event
        ast = Parser(scripts[stem], instance_statics=True).program()
        hashes[stem] = hashlib.sha256(scripts[stem].encode("utf-8")).hexdigest()
        enum = next(node for node in ast["nodes"] if node["op"] == "declare" and node["text"] == "UnknownEnum")
        statements = [node for node in ast["nodes"] if node["op"] == "if" and
                      mentions(node["nodes"][0], "soundscan_challenge") and
                      (mentions(node, "mod_scrollspeed") or mentions(node, "song_speed") or mentions(node, "mod_wave"))]
        if event == "Create_0":
            assert len(statements) == 2
            def assignment(name):
                return next(node for node in ast["nodes"] if node["op"] == "eval" and
                            node["nodes"][0]["op"] == "assign" and
                            node["nodes"][0]["nodes"][0] == dict(op="name", text=name))
            statements[1:1] = [assignment("cpos"), assignment("currentms")]
            statements += [node for node in ast["nodes"] if node["op"] == "if" and
                           mentions(node["nodes"][0], "soundscan_arcade_vice_level") and mentions(node, "timings")]
        else:
            assert len(statements) == 1
            rates = [node for node in walk(ast) if node["op"] == "if" and
                     mentions(node["nodes"][0], "soundscan_challenge") and
                     mentions(node, "precise_audio_get_length")]
            assert len(rates) == 1
            statements[0:0] = rates
        program = Parser("function " + wrapper + "() {}").program()
        program["nodes"][0]["nodes"][0]["nodes"][1]["nodes"] = [enum, *statements]
        compiled["gml_GlobalScript_" + wrapper] = program
        extracted[wrapper] = dict(source=stem, statements=len(statements), sha256=hashes[stem])

    stem = "gml_Object_o_2023results_Create_0"
    ast = Parser(scripts[stem], instance_statics=True).program()
    hashes[stem] = hashlib.sha256(scripts[stem].encode("utf-8")).hexdigest()
    rewards = [node for node in ast["nodes"] if node["op"] == "if" and
               node["nodes"][0] == dict(op="member", text="in_soundscan", nodes=[dict(op="name", text="global")])]
    assert len(rewards) == 1
    wrapper = "unity_soundscan_results"
    program = Parser("function " + wrapper + "() {}").program()
    # Only Soundscan's branch; the ordinary currency branch is owned by ResultsState.
    program["nodes"][0]["nodes"][0]["nodes"][1]["nodes"] = [rewards[0]["nodes"][1]]
    compiled["gml_GlobalScript_" + wrapper] = program
    extracted[wrapper] = dict(source=stem, statements=1, sha256=hashes[stem])
    rewards = [node for node in ast["nodes"] if node["op"] == "if" and
               mentions(node["nodes"][0], "in_betweenspace")]
    assert len(rewards) == 1
    wrapper = "unity_betweenspace_results"
    program = Parser("function " + wrapper + "() {}").program()
    program["nodes"][0]["nodes"][0]["nodes"][1]["nodes"] = [
        *Parser("global.scape_crystals_earned = 0;").program()["nodes"], rewards[0]]
    compiled["gml_GlobalScript_" + wrapper] = program
    extracted[wrapper] = dict(source=stem, statements=2, sha256=hashes[stem])

    flat = []

    def flatten(node):
        index = len(flat)
        item = {key: value for key, value in node.items() if key != "nodes"}
        flat.append(item)
        item["children"] = [flatten(child) for child in node.get("nodes", [])]
        return index

    objects = []
    for name in sorted(object_names):
        prefix = "gml_Object_" + name + "_"
        events = [{"name": stem[len(prefix):], "root": flatten(ast)}
                  for stem, ast in sorted(compiled.items()) if stem.startswith(prefix)]
        objects.append(dict(records[name], events=events))
    globals_data = [{"name": stem.removeprefix("gml_GlobalScript_"), "root": flatten(ast)}
                    for stem, ast in sorted(compiled.items())
                    if stem.startswith("gml_GlobalScript_") or stem in room_code]
    target = project / "Assets/StreamingAssets/Story"
    target.mkdir(parents=True, exist_ok=True)
    (target / "scripts.json").write_text(json.dumps(
        dict(objects=objects, nodes=flat, globals=globals_data), separators=(",", ":")), encoding="utf-8")
    (target / "room-entries.json").write_text(json.dumps(dict(rooms=[
        dict(name=room["name"], width=room["width"], height=room["height"], creationCode=room["creationCode"], instances=[
            dict(instance, depth=next((layer["LayerDepth"] for layer in room["layers"]
                if any(item["InstanceID"] == instance["id"]
                       for item in (layer.get("InstancesData") or {}).get("Instances", []))), 0))
            for instance in room["instances"]])
        for room in rooms]), separators=(",", ":")), encoding="utf-8")
    layers = []
    for room in rooms:
        layers.append(dict(name=room["name"], layers=convert_layers(room)))
    (target / "rooms.json").write_text(json.dumps(dict(rooms=layers), separators=(",", ":")), encoding="utf-8")
    songs = read_catalog(pathlib.Path(r"E:\SteamLibrary\steamapps\common\vividstasis/song_information.bin"))
    (target / "songs.json").write_text(json.dumps(dict(songs=songs), separators=(",", ":")), encoding="utf-8")
    for filename in ("blacklist.vsd", "node.vsd", "ver", "loadingtips.txt"):
        original = pathlib.Path(r"E:\SteamLibrary\steamapps\common\vividstasis") / filename
        if original.exists():
            (target / filename).write_bytes(original.read_bytes())

    calls, names = set(), set()

    def visit(node):
        if node["op"] == "call" and node["nodes"][0]["op"] in ("name", "member"):
            calls.add(node["nodes"][0]["text"])
        if node["op"] == "name":
            names.add(node["text"])
        for child in node.get("nodes", []):
            visit(child)

    for ast in compiled.values():
        visit(ast)
    report = dict(entries=entries, missingEntries=[name for name in entries if name not in globals_by_name],
                  extractedChallengePrograms=extracted,
                  allContentUnlockOverrides=unlock_overrides,
                  objects=len(objects), globals=len(globals_data), nodes=len(flat),
                  sourceHashes=hashes, failures=failures, calls=sorted(calls),
                  referencedNames=sorted(names | {record["sprite"] for record in objects if record["sprite"]} |
                                         {asset["sprite"] for room in layers for layer in room["layers"] for asset in layer["assets"]}),
                  assetNames=sorted(name for name in names if name.startswith(
                      ("sp_", "spr_", "bg_", "bgs_", "bgm_", "sfx_", "sat_", "alli_", "eri_"))))
    (project / "Verification/story-source.json").write_text(
        json.dumps(report, indent=2), encoding="utf-8")
    print(f"Story: {len(entries)} entries, {len(objects)} objects, {len(globals_data)} globals, "
          f"{len(flat)} AST nodes; {len(failures)} compilation failures.")
    for stem, error in failures.items():
        print(stem, error[:220])
    return report


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", type=pathlib.Path, default=pathlib.Path(
        r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries"))
    args = ap.parse_args()
    report = compile_story(args.source, pathlib.Path(__file__).resolve().parents[1])
    if report["failures"] or report["missingEntries"]:
        raise SystemExit(1)
