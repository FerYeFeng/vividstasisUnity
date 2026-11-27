"""Import the original node table without flattening progress-dependent variants."""
import csv
import hashlib
import json
from pathlib import Path

PROJECT = Path(r"E:\UnityDLProject\vividstasisUnity")
TABLE = Path(r"E:\SteamLibrary\steamapps\common\vividstasis\node.vsd")
FIELDS = ("id", "chapter", "gridX", "gridY", "type", "property", "cost",
          "storyFlag", "storyCost", "storyHint", "navigation", "req1", "req2",
          "req3", "storyCheck", "alphaCheck", "cameraX", "cameraY",
          "infoAbove", "warning")
BASES = ((160, 610), (930, 610), (1820, 610), (2670, 610),
         (3470, 610), (1730, 370), (3470, 610))


def navigation(value):
    result = []
    offset = 0
    while offset < len(value):
        direction = value[offset]
        if direction not in "UDLR":
            raise ValueError(f"Invalid node direction: {value}")
        end = offset + 1
        while end < len(value) and value[end] not in "UDLR":
            end += 1
        result.append(dict(direction=direction, target=int(value[offset + 1:end])))
        offset = end
    return result


def read_nodes(table=TABLE):
    nodes = []
    with table.open(encoding="utf-8-sig", newline="") as stream:
        for line, row in enumerate(csv.reader(stream, delimiter="\t"), 1):
            if not row:
                continue
            if len(row) != len(FIELDS):
                raise ValueError(f"Node row {line} has {len(row)} fields")
            entry = dict(zip(FIELDS, row))
            chapter = int(entry["chapter"])
            base_x, base_y = BASES[chapter - 1]
            nodes.append(dict(
                id=int(entry["id"]), chapter=chapter, type=int(entry["type"]),
                x=base_x + 30 * float(entry["gridX"]),
                y=base_y + 30 * float(entry["gridY"]),
                property=entry["property"], cost=float(entry["cost"]),
                storyFlag=entry["storyFlag"], storyCost=bool(entry["storyCost"]),
                storyHint=entry["storyHint"], navigation=navigation(entry["navigation"]),
                prerequisites=[int(entry[key]) for key in ("req1", "req2", "req3") if entry[key]],
                storyCheck=float(entry["storyCheck"] or 0),
                alphaCheck=float(entry["alphaCheck"] or 0),
                cameraX=float(entry["cameraX"] or 0), cameraY=float(entry["cameraY"] or 0),
                infoAbove=bool(entry["infoAbove"]), warning=int(entry["warning"] or -1),
            ))
    ids = {node["id"] for node in nodes}
    if ids != set(range(max(ids) + 1)):
        raise ValueError("Original node table has missing node indices")
    for node in nodes:
        targets = node["prerequisites"] + [nav["target"] for nav in node["navigation"]]
        if any(target != -1 and target not in ids for target in targets):
            raise ValueError(f"Unknown target at node {node['id']}")
    return nodes


def resolve(nodes, story=34, alpha=17):
    selected = {}
    for node in nodes:
        if (story >= node["storyCheck"] and alpha >= node["alphaCheck"]) or node["id"] not in selected:
            selected[node["id"]] = node
    return [selected[index] for index in sorted(selected)]


def story_events():
    from gml_compile import Parser
    from import_courses import SOURCE, walk, literal
    tree = Parser((SOURCE / "gml_GlobalScript_create_story_events.gml").read_text(encoding="utf-8")).program()
    array = next(node["nodes"][1] for node in walk(tree) if node["op"] == "assign"
                 and node["nodes"][0].get("text") == "story_events")
    result = []
    def value(node):
        if node["op"] == "template":
            text = node["text"]
            if "{" in text.replace("{global.name}", ""):
                raise ValueError(f"Unsupported story description expression: {text}")
            return text.replace("{global.name}", "{player_name}")
        return literal(node)
    for entry in array["nodes"]:
        fields = {field["text"]: field["nodes"][0] for field in entry["nodes"]}
        result.append(dict(
            property=fields["story_id"]["text"],
            episode=literal(fields["ep_name"]), title=literal(fields["ep_title"]),
            description1=value(fields["desc_1"]), description2=value(fields["desc_2"]),
            contentAlert=literal(fields["content_alert"]),
            content1=literal(fields["content_1"]), content2=literal(fields["content_2"]),
        ))
    return result


def main():
    nodes = read_nodes()
    target = PROJECT / "Assets/StreamingAssets/Flowchart"
    target.mkdir(parents=True, exist_ok=True)
    episodes = story_events()
    result = dict(nodes=nodes, episodes=episodes, sourceSha256=hashlib.sha256(TABLE.read_bytes()).hexdigest())
    (target / "nodes.json").write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
    rooms = json.loads((PROJECT / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))
    room = next(room for room in rooms["rooms"] if room["name"] == "scene_eventline")
    (target / "room.json").write_text(json.dumps(room, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(dict(rows=len(nodes), nodes=len(resolve(nodes)),
                         variants=len(nodes) - len(resolve(nodes)), episodes=len(episodes))))


if __name__ == "__main__":
    main()
