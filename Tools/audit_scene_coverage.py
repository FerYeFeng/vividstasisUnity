"""Track every exported source room without claiming unimplemented Unity scenes."""
import collections
import json
import pathlib
import re

project = pathlib.Path(__file__).resolve().parents[1]
gml = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
rooms = json.loads((project / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))["rooms"]


def category(name):
    if "gameplay" in name:
        return "gameplay"
    if name.startswith(("rpg_", "room_rpg")):
        return "rpg"
    if any(word in name for word in ("story", "credits", "unlock", "postclear", "boot", "movie")):
        return "story-and-cinematics"
    if any(word in name for word in ("debug", "test", "editor", "template")):
        return "tools-and-legacy"
    return "menus-and-other-modes"


records = []
for room in rooms:
    names = set(instance["obj"] for instance in room["instances"])
    scripts = []
    for name in names:
        scripts.extend(gml.glob("gml_Object_" + name + "_*.gml"))
    if room.get("creationCode"):
        scripts.append(gml / (room["creationCode"] + ".gml"))
    destinations = set()
    for path in scripts:
        if path.exists():
            destinations.update(re.findall(r"\b(?:scene_|rpg_|room_rpg)\w+", path.read_text(encoding="utf-8")))
    records.append(dict(name=room["name"], category=category(room["name"]),
        status="partial" if room["name"] in ("scene_songselect_old", "scene_results_2023",
            "scene_mainmenu", "scene_credits", "scene_multiplayer_lobby", "scene_multiplayer_waiting_room",
            "scene_courseselect", "scene_newstore") or
        room["name"].startswith("scene_gameplay") else "not-ported",
        objects=sorted(names), sourceScripts=[path.name for path in scripts if path.exists()],
        referencedRooms=sorted(destinations)))
report = dict(total=len(records), categories=dict(collections.Counter(item["category"] for item in records)),
    statuses=dict(collections.Counter(item["status"] for item in records)), rooms=records)
(project / "Verification/scene-coverage.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
lines = ["# Original Room Coverage", "", "This is an inventory, not a completed port.", "",
         "| Source room | Category | Status |", "| --- | --- | --- |"]
lines.extend(f'| {item["name"]} | {item["category"]} | {item["status"]} |' for item in records)
(project / "Verification/scene-coverage.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
print(json.dumps({key: value for key, value in report.items() if key != "rooms"}))
