"""Restore original layer motion without regenerating shaders or other effect metadata."""
import json
import pathlib


def restore(project):
    root = project / "Assets/StreamingAssets"
    originals = {room["name"]: room for room in json.loads(
        (root / "OriginalScenes/rooms.json").read_text(encoding="utf-8"))["rooms"]}
    count = 0
    for relative in ("Effects/rooms.json", "Story/rooms.json"):
        path = root / relative
        data = json.loads(path.read_text(encoding="utf-8"))
        for room in data["rooms"]:
            layers = {layer["LayerName"]: layer for layer in originals[room["name"]]["layers"]}
            for layer in room["layers"]:
                original = layers[layer["name"]]
                layer["hspeed"] = original.get("HSpeed", 0)
                layer["vspeed"] = original.get("VSpeed", 0)
                background = original.get("BackgroundData") or {}
                sprites = {item["Name"]: item for item in
                           (original.get("AssetsData") or {}).get("Sprites", [])}
                for asset in layer["assets"]:
                    record = background if asset["name"] == "" else sprites.get(asset["name"], {})
                    if "AnimationSpeed" in record:
                        asset.update(hasSpeed=True, speed=record["AnimationSpeed"],
                                     speedType=record.get("AnimationSpeedType", 0))
                        count += 1
        path.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")
    print("Restored animation speed on", count, "original layer assets.")


if __name__ == "__main__":
    restore(pathlib.Path(__file__).resolve().parents[1])
