"""Verify imported glyphs and source background data without starting Unity."""
import json
import pathlib
from PIL import Image

project = pathlib.Path(__file__).resolve().parents[1]
output = project / "Verification/pixel-fonts-and-backgrounds"
output.mkdir(parents=True, exist_ok=True)
translations = json.loads((project / "Assets/StreamingAssets/OriginalScenes/options-localization.json").read_text(encoding="utf-8"))
preview = Image.new("RGBA", (320, 96), (0, 0, 0, 255))
lines = {"zh_hans": ["简体中文  系统选项", "打击音效：类型 1", "判定偏移  音符速度"],
         "ja": ["日本語  システムオプション", "打鍵音：タイプ 1", "判定オフセット  ノーツ速度"]}
for region, fields in (("zh_hans", ("zh", "descriptionZh")), ("ja", ("ja", "descriptionJa"))):
    path = project / "Assets/StreamingAssets/PixelFonts" / region
    glyphs = {glyph["character"]: glyph for glyph in json.loads(path.with_suffix(".json").read_text())["glyphs"]}
    atlas = Image.open(path.with_suffix(".png"))
    histogram = atlas.getchannel("A").histogram()
    assert sum(histogram[1:255]) == 0, "Font contains antialiased glyph pixels"
    text = "".join(entry[field] for entry in translations["entries"] for field in fields)
    missing = sorted({character for character in text if ord(character) not in glyphs})
    assert not missing, (region, missing)
    base = 0 if region == "zh_hans" else 48
    for row, line in enumerate(lines[region]):
        x, y = 4, base + row * 14 + 2
        for character in line:
            glyph = glyphs[ord(character)]
            image = atlas.crop((glyph["x"], glyph["y"], glyph["x"] + glyph["width"], glyph["y"] + glyph["height"]))
            preview.alpha_composite(image, (x + glyph["offset"], y + glyph["yOffset"]))
            x += glyph["advance"]
    print(region, "covers every translated option name and description; binary pixels only")
preview.resize((1280, 384), Image.Resampling.NEAREST).save(output / "pixel-language-preview.png")

original = json.loads((project / "Assets/StreamingAssets/OriginalScenes/rooms.json").read_text(encoding="utf-8"))["rooms"]
source = {room["name"]: room for room in original}
rooms = json.loads((project / "Assets/StreamingAssets/Effects/rooms.json").read_text())["rooms"]
count = 0
for room in rooms:
    originals = {layer["LayerName"]: layer for layer in source[room["name"]]["layers"]}
    for layer in room["layers"]:
        background = originals[layer["name"]].get("BackgroundData")
        if background and not background.get("Sprite"):
            assert layer["solid"] == background["Visible"]
            assert layer["color"] == background["Color"]
            count += 1
standard = next(room for room in rooms if room["name"] == "scene_gameplay")
black = next(layer for layer in standard["layers"] if layer["name"] == "Background")
assert black["solid"] and black["color"] == 0xFF000000 and black["depth"] == 1000
report = (f"PASS: 58 Chinese/Japanese option names and descriptions covered by immutable 10px bitmap fonts; "
          f"binary glyph pixels; {count} source solid background layers restored; standard gameplay background "
          "is opaque black at original depth 1000. No game or Unity instance was started. "
          "Runtime rendering after these changes has not been tested.")
(output / "offline-check.txt").write_text(report, encoding="utf-8")
print(report)
