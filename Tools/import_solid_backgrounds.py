"""Restore sprite-less colour layers omitted by the earlier room export."""
import json
import pathlib

project = pathlib.Path(__file__).resolve().parents[1]
source = json.loads((project / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))
original = {room["name"]: room for room in source["rooms"]}
target = project / "Assets/StreamingAssets/Effects/rooms.json"
data = json.loads(target.read_text(encoding="utf-8"))
count = 0
for room in data["rooms"]:
    layers = {layer["LayerName"]: layer for layer in original[room["name"]]["layers"]}
    for layer in room["layers"]:
        background = layers[layer["name"]].get("BackgroundData")
        if background and not background.get("Sprite"):
            layer["solid"] = bool(background["Visible"])
            layer["color"] = background["Color"]
            count += 1
target.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
print("Restored", count, "original solid background layers")
