"""Convert licensed 10px BDF glyphs to immutable bitmap atlases."""
import json
import pathlib
import zipfile
from PIL import Image

project = pathlib.Path(__file__).resolve().parents[1]
archive = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\pixel-font"
                       r"\fusion-pixel-font-10px-proportional-bdf-v2026.09.25.zip")
output = project / "Assets/StreamingAssets/PixelFonts"
output.mkdir(parents=True, exist_ok=True)


def glyphs(text):
    current = None
    bitmap = False
    for line in text.splitlines():
        fields = line.split()
        if not fields:
            continue
        if fields[0] == "STARTCHAR":
            current = {"rows": []}
            bitmap = False
        elif fields[0] == "ENCODING":
            current["character"] = int(fields[1])
        elif fields[0] == "DWIDTH":
            current["advance"] = int(fields[1])
        elif fields[0] == "BBX":
            current["width"], current["height"], current["offset"], current["bottom"] = map(int, fields[1:])
        elif fields[0] == "BITMAP":
            bitmap = True
        elif fields[0] == "ENDCHAR":
            if 0 <= current["character"] <= 65535:
                yield current
            current = None
            bitmap = False
        elif bitmap:
            current["rows"].append(line)


with zipfile.ZipFile(archive) as bundle:
    for name in ("zh_hans", "ja"):
        records = list(glyphs(bundle.read(f"fusion-pixel-10px-proportional-{name}.bdf").decode("utf-8")))
        positions = []
        row_height = max(glyph["height"] for glyph in records) + 2
        x = y = 0
        for glyph in records:
            if x + glyph["width"] + 2 > 2048:
                x = 0
                y += row_height
            positions.append((x, y))
            x += max(1, glyph["width"]) + 2
        atlas = Image.new("RGBA", (2048, y + row_height), (255, 255, 255, 0))
        metadata = []
        for index, glyph in enumerate(records):
            x, y = positions[index]
            for row, bits in enumerate(glyph["rows"]):
                value = int(bits, 16)
                for column in range(glyph["width"]):
                    if value & (1 << (len(bits) * 4 - 1 - column)):
                        atlas.putpixel((x + column, y + row), (255, 255, 255, 255))
            metadata.append({key: glyph[key] for key in ("character", "width", "height", "advance", "offset")})
            metadata[-1].update(x=x, y=y, yOffset=9 - glyph["bottom"] - glyph["height"])
        atlas.save(output / (name + ".png"))
        (output / (name + ".json")).write_text(json.dumps({"glyphs": metadata}, separators=(",", ":")), encoding="utf-8")
        print(name, len(records), "glyphs", atlas.size, "strictly binary pixel coverage")
    for entry in bundle.namelist():
        if entry.endswith(".txt"):
            target = output / entry
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(bundle.read(entry))
