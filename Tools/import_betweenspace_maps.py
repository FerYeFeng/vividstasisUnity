"""Import every original exploration tilemap; does not imply room-script integration."""
import hashlib
import json
import pathlib

from gml_compile import Parser
from import_room_layers import convert_layers


def main():
    project = pathlib.Path(__file__).resolve().parents[1]
    source = project / "Assets/StreamingAssets/OriginalScenes/rooms.json"
    original = json.loads(source.read_text(encoding="utf-8"))
    rooms = [dict(name=room["name"], width=room["width"], height=room["height"],
                  layers=convert_layers(room))
             for room in original["rooms"] if room["name"].startswith("rpg_")]
    maps = [layer["tilemap"] for room in rooms for layer in room["layers"] if "tilemap" in layer]
    target = project / "Assets/StreamingAssets/Betweenspace"
    target.mkdir(parents=True, exist_ok=True)
    (target / "rooms.json").write_text(json.dumps(dict(rooms=rooms), separators=(",", ":")), encoding="utf-8")
    sprites = sorted({item["sprite"] for item in maps})
    (target / "tilesets.json").write_text(json.dumps(dict(sprites=sprites), indent=2), encoding="utf-8")
    original_script = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries\gml_GlobalScript_can_move_to_tile.gml")
    ast = Parser(original_script.read_text(encoding="utf-8"), instance_statics=True).program()
    (project / "Verification/betweenspace-movement-fixture.json").write_text(
        json.dumps(ast, separators=(",", ":")), encoding="utf-8")
    report = dict(rooms=len(rooms), tilemaps=len(maps), cells=sum(len(item["cells"]) for item in maps),
                  sprites=sprites, sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),
                  movementSourceSha256=hashlib.sha256(original_script.read_bytes()).hexdigest(),
                  roomScriptsIntegrated=False)
    (project / "Verification/betweenspace-maps.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"Betweenspace maps: {len(rooms)} rooms, {len(maps)} tilemaps, {report['cells']} cells.")


if __name__ == "__main__":
    main()
