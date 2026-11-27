"""Import the literal option definitions and viewports from original GML."""
import json
import pathlib
from gml_compile import Parser
from import_selection_data import walk, literal

project = pathlib.Path(__file__).resolve().parents[1]
source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
tree = Parser((source / "gml_GlobalScript_define_options.gml").read_text(encoding="utf-8")).program()


def assignment(name):
    return next(node["nodes"][1] for node in walk(tree)
                if node["op"] == "assign" and node["nodes"][0].get("text") == name)


categories = literal(assignment("options_categories"))
categories[0]["options"].append(38)
categories[4]["options"].append(42)
options = []
for index, node in enumerate(assignment("system_options")["nodes"]):
    fields = {field["text"]: field["nodes"][0] for field in node["nodes"]}
    item = {"id": index, "name": literal(fields["name"]), "type": literal(fields["type"]),
            "description": literal(fields["description"]) if "description" in fields else "",
            "values": [], "key": "", "scene": "", "minimum": 0, "maximum": 0,
            "defaultValue": 0, "increments": [1, 5], "decimals": 0, "enforceRange": False}
    for key, target in (("values", "values"), ("scene", "scene"), ("default_value", "defaultValue"),
                        ("increments", "increments"), ("decimals", "decimals"), ("enforce_range", "enforceRange")):
        if key in fields:
            value = literal(fields[key])
            item[target] = value == "true" if key == "enforce_range" else value
    if "slider_range" in fields:
        limits = literal(fields["slider_range"])
        item["minimum"], item["maximum"] = limits
        if item["maximum"] == "infinity":
            item["maximum"] = 1000000
    if "key" in fields:
        key = literal(fields["key"])
        item["key"] = key[-1] if isinstance(key, list) else key
    if "do_function" in fields:
        for action in walk(fields["do_function"]):
            if action["op"] == "assign" and action["nodes"][0].get("text") == "next_room":
                item["scene"] = literal(action["nodes"][1])
    if not item["key"]:
        item["key"] = {5: "music_volume", 6: "bgm_volume", 7: "se_volume", 16: "lanebeamopacity",
                       19: "hitsound_volume", 43: "separate_highscores"}.get(index, "option_" + str(index))
    if index == 14:
        item["description"] = "When enabled, pressing R restarts the song immediately."
    options.append(item)
assert len(options) == 58
assert all(0 <= index < len(options) for category in categories for index in category["options"])
target = project / "Assets/StreamingAssets/OriginalScenes/options.json"
target.write_text(json.dumps({"categories": categories, "options": options}, indent=2), encoding="utf-8")
print("Imported", len(options), "options in", len(categories), "source categories")
for item in options:
    print(item["id"], item["name"], item["key"])
