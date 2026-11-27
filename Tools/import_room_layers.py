"""Convert original room layers without expanding atlas or texture-page metadata."""


def convert_layers(room):
    result = []
    for layer in room["layers"]:
        assets = []
        background = layer.get("BackgroundData") or {}
        if background.get("Sprite"):
            assets.append(dict(name="", sprite=background["Sprite"],
                               x=background.get("XOffset", 0), y=background.get("YOffset", 0), sx=1, sy=1,
                               color=background.get("Color", 4294967295), frame=background.get("FirstFrame", 0), angle=0,
                               hasSpeed=True, speed=background.get("AnimationSpeed", 0),
                               speedType=background.get("AnimationSpeedType", 0),
                               stretch=background.get("Stretch", False), tiled=background.get("TiledHorizontally", False) or
                               background.get("TiledVertically", False)))
        for item in (layer.get("AssetsData") or {}).get("Sprites", []):
            assets.append(dict(name=item["Name"], sprite=item["Sprite"], x=item["X"], y=item["Y"],
                               sx=item["ScaleX"], sy=item["ScaleY"], color=item["Color"],
                               frame=item.get("FrameIndex", 0), angle=item.get("Rotation", 0),
                               stretch=False, tiled=False))
        entry = dict(name=layer["LayerName"], depth=layer["LayerDepth"],
                     x=layer["XOffset"], y=layer["YOffset"], visible=layer["IsVisible"],
                     hspeed=layer.get("HSpeed", 0), vspeed=layer.get("VSpeed", 0),
                     effect=(layer.get("EffectData") or {}).get("EffectType", ""),
                     parameters=[dict(name=item["Name"], value=item["Value"])
                                 for item in (layer.get("EffectData") or {}).get("Properties", [])],
                     assets=assets, instances=[],
                     solid=background.get("Sprite") is None and background.get("Visible", False),
                     color=background.get("Color", 4294967295))
        if layer["LayerType"] == 4:
            entry["tilemapLayer"] = True
            data = layer["Data"]
            tileset = data["Background"]
            rows = data["TileData"]
            assert len(rows) == data["TilesY"] and all(len(row) == data["TilesX"] for row in rows)
            entry["tilemap"] = dict(tileset=tileset["Name"], sprite=tileset["GMS2ExportedSprite"],
                width=data["TilesX"], height=data["TilesY"],
                tileWidth=tileset["GMS2TileWidth"], tileHeight=tileset["GMS2TileHeight"],
                columns=tileset["GMS2TileColumns"], frames=tileset["GMS2ItemsPerTileCount"],
                frameMicroseconds=tileset["GMS2FrameLength"],
                frameIds=[item["ID"] for item in tileset["GMS2TileIds"]],
                cells=[cell for row in rows for cell in row])
        result.append(entry)
    return result
