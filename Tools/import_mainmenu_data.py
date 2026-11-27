"""Extract ordered main-menu definitions and their visibility conditions from GML."""
import json
import pathlib
from gml_compile import Parser
from import_selection_data import declaration, literal, walk

project = pathlib.Path(__file__).resolve().parents[1]
source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
records = []
nodes = []


def flatten(node):
    index = len(nodes)
    item = {key: value for key, value in node.items() if key != "nodes"}
    nodes.append(item)
    item["children"] = [flatten(child) for child in node.get("nodes", [])]
    return index


def visit(node, conditions):
    children = node.get("nodes", [])
    if node["op"] == "if":
        visit(children[1], conditions + [children[0]])
        return
    if node["op"] == "call" and children[0].get("text") == "createButton":
        fields = {field["text"]: field["nodes"][0] for field in children[1]["nodes"]}
        record = dict(title=literal(fields["button_text"]), icon=literal(fields["icon_sprite"]),
                      conditions=[flatten(condition) for condition in conditions], unlockProgress=int(literal(fields["unlock_check"])) if "unlock_check" in fields else 0,
                      unlockText=literal(fields["unlock_text"]) if "unlock_text" in fields else "",
                      obfuscate=int(literal(fields["alpha_obfuscate"])) if "alpha_obfuscate" in fields else 0)
        record.update(destination="", graphic=8, menuTransition=False, episode="")
        for item in walk(fields["activate"]):
            if item["op"] == "call" and item["nodes"][0].get("text") == "transitionToScene":
                args = item["nodes"][1:]
                record.update(destination=literal(args[0]),
                    menuTransition=len(args) > 1 and literal(args[1]) == "true",
                    graphic=int(literal(args[2])) if len(args) > 2 else 8)
                break
        for item in walk(fields["activate"]):
            if item["op"] == "assign" and item["nodes"][0].get("text") == "load_scene":
                record["episode"] = literal(item["nodes"][1])
        if not record["destination"]:
            record["action"] = {"Profile": "profile", "Rating List": "rating",
                "Character Change": "characters", "Betweenspace": "betweenspace"}[record["title"]]
        else:
            record["action"] = "room"
        records.append(record)
        return
    for child in children:
        visit(child, conditions)


visit(Parser((source / "gml_Object_o_newmenu_main_Create_0.gml").read_text(encoding="utf-8")).program(), [])
target = project / "Assets/StreamingAssets/OriginalScenes/main-menu.json"
classes = declaration(source / "gml_GlobalScript_get_rating_class_info.gml", "class_ranges")
rating = [dict(threshold=row[0], name=row[1], font=int(row[2]), plus=int(row[3])) for row in classes]
target.write_text(json.dumps(dict(buttons=records, ratingClasses=rating, nodes=nodes), ensure_ascii=False, indent=2), encoding="utf-8")
print(f"Imported {len(records)} original menu definitions in source order.")
