"""Pack original sprite-font frames for the Unity bitmap text renderer."""
from pathlib import Path
from PIL import Image

folder = Path(__file__).resolve().parents[1] / "Assets/Original"
atlas = Image.new("RGBA", (512, 192))
rows = ["12;1;1"]
for i in range(95):
    glyph = Image.open(folder / f"sp_combofont_newer_{i}.png").convert("RGBA")
    bounds = glyph.getchannel("A").getbbox()
    x, y = (i % 16) * 32, (i // 16) * 32
    atlas.paste(glyph, (x, y))
    if bounds:
        left, top, right, bottom = bounds
        # Proportional sprite font with original -7 character spacing.
        rows.append(f"{i + 32};{x + left};{y + top};{right - left};{bottom - top};{max(2, right - left - 7)};0")
    else:
        rows.append(f"{i + 32};{x};{y};0;0;4;0")
atlas.save(folder / "fnt_combo.png")
(folder / "fnt_combo.csv").write_text("\n".join(rows), encoding="utf-8")
print("Original combo font packed")
