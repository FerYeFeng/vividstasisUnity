"""Compare the entire map import against original room metadata, not golden counts alone."""
import json
import pathlib
import unittest

from import_room_layers import convert_layers

PROJECT = pathlib.Path(__file__).resolve().parents[1]


class BetweenspaceMapTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = json.loads((PROJECT / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))["rooms"]
        cls.maps = json.loads((PROJECT / "Assets/StreamingAssets/Betweenspace/rooms.json").read_text(encoding="utf-8"))["rooms"]

    def test_all_original_rooms_layers_and_cells(self):
        source = {room["name"]: room for room in self.source if room["name"].startswith("rpg_")}
        self.assertEqual(set(source), {room["name"] for room in self.maps})
        for room in self.maps:
            original = source[room["name"]]
            self.assertEqual((room["width"], room["height"]), (original["width"], original["height"]))
            self.assertEqual(len(room["layers"]), len(original["layers"]))
            for layer, old in zip(room["layers"], original["layers"]):
                self.assertEqual((layer["name"], layer["depth"], layer["visible"], layer["x"], layer["y"]),
                                 (old["LayerName"], old["LayerDepth"], old["IsVisible"], old["XOffset"], old["YOffset"]))
                if old["LayerType"] != 4:
                    self.assertNotIn("tilemap", layer)
                    self.assertFalse(layer.get("tilemapLayer", False))
                    continue
                self.assertTrue(layer["tilemapLayer"])
                data = old["Data"]
                tile = layer["tilemap"]
                self.assertEqual(tile["cells"], [cell for row in data["TileData"] for cell in row])
                self.assertEqual((tile["width"], tile["height"]), (data["TilesX"], data["TilesY"]))
                for new, key in (("tileWidth", "GMS2TileWidth"), ("tileHeight", "GMS2TileHeight"),
                                 ("columns", "GMS2TileColumns"), ("frames", "GMS2ItemsPerTileCount"),
                                 ("frameMicroseconds", "GMS2FrameLength"), ("sprite", "GMS2ExportedSprite")):
                    self.assertEqual(tile[new], data["Background"][key])
                self.assertEqual(tile["frameIds"], [item["ID"] for item in data["Background"]["GMS2TileIds"]])
                self.assertTrue(all(0 <= cell < len(tile["frameIds"]) // tile["frames"] for cell in tile["cells"]),
                                f"Transformed/unsupported tile in {room['name']}/{layer['name']}")

    def test_shared_converter_does_not_change_existing_story_layers(self):
        generated = json.loads((PROJECT / "Assets/StreamingAssets/Story/rooms.json").read_text(encoding="utf-8"))["rooms"]
        source = {room["name"]: room for room in self.source}
        for room in generated:
            self.assertEqual(room["layers"], convert_layers(source[room["name"]]))

    def test_tileset_export_manifest_complete(self):
        manifest = json.loads((PROJECT / "Assets/StreamingAssets/Betweenspace/tilesets.json").read_text(encoding="utf-8"))
        expected = {layer["tilemap"]["sprite"] for room in self.maps for layer in room["layers"] if "tilemap" in layer}
        self.assertEqual(set(manifest["sprites"]), expected)


if __name__ == "__main__":
    unittest.main()
