"""Restore extended SUPERNOVA layer effects from the complete original room export."""
import json
import pathlib


def restore(project):
    source = json.loads((project / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))
    original = next(room for room in source["rooms"] if room["name"] == "scene_gameplay_extendnova")
    target = project / "Assets/StreamingAssets/Effects/rooms.json"
    data = json.loads(target.read_text(encoding="utf-8"))
    room = next(room for room in data["rooms"] if room["name"] == original["name"])
    layers = {layer["LayerName"]: layer for layer in original["layers"]}
    restored = 0
    for layer in room["layers"]:
        metadata = layers[layer["name"]]
        effect = metadata.get("EffectData") or {}
        name = metadata.get("EffectType") or effect.get("EffectType")
        if not name:
            continue
        properties = metadata.get("EffectProperties") or effect.get("Properties", [])
        layer["effect"] = name
        layer["parameters"] = [dict(name=item["Name"], value=item["Value"]) for item in properties]
        restored += 1
    target.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
    print("Restored", restored, "extended SUPERNOVA layer effects.")


if __name__ == "__main__":
    restore(pathlib.Path(__file__).resolve().parents[1])
