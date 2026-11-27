"""Offline original-asset composition with a CPU heat filter; never a runtime capture."""
import json
import math
from functools import lru_cache
from PIL import Image, ImageDraw
from author_worldcross import PROJECT
from import_flowchart import read_nodes, resolve
from render_rating_preview import label

FOLDER = PROJECT / "Assets/StreamingAssets/Flowchart"
DATA = resolve(read_nodes())
EPISODES = json.loads((FOLDER / "nodes.json").read_text(encoding="utf-8"))["episodes"]


@lru_cache(maxsize=None)
def sprite(name, frame=0):
    return Image.open(FOLDER / f"{name}_{frame}.png").convert("RGBA")


def filtered_background(cx, cy, time):
    source = sprite("bg_eventline")
    noise = sprite("_filter_heathaze_noise_sprite")
    pixels, noise_pixels = source.load(), noise.load()
    base = Image.new("RGBA", (320, 180))
    packed_color = 4282908637
    tint = [(packed_color >> (8*channel) & 255)/255 for channel in range(3)]
    for y in range(180):
        for x in range(320):
            pixel = pixels[int(cx+120*time+x) % source.width, int(cy+120*time+y) % source.height]
            base.putpixel((x, y), tuple(round(pixel[channel]*tint[channel]) for channel in range(3))+(pixel[3],))
    output = base.copy()
    sampled = base.load()
    for y in range(180):
        for x in range(320):
            # Match the original repeat/filter noise sampler in bottom-left UV coordinates.
            nx = (x+.5)/15-.5
            ny = noise.height-1-((180-y-.5)/15 + .1*time*noise.height - .5)
            ix, iy = math.floor(nx), math.floor(ny)
            fx, fy = nx-ix, ny-iy
            values = []
            for channel in range(2):
                top = noise_pixels[ix % noise.width, iy % noise.height][channel]*(1-fx) + \
                    noise_pixels[(ix+1) % noise.width, iy % noise.height][channel]*fx
                bottom = noise_pixels[ix % noise.width, (iy+1) % noise.height][channel]*(1-fx) + \
                    noise_pixels[(ix+1) % noise.width, (iy+1) % noise.height][channel]*fx
                values.append(((top*(1-fy)+bottom*fy)/255-.5)*9)
            color = []
            for channel, spread in enumerate((2.25, 1.625, 1, 2.25)):
                sx = max(0, min(319, math.floor(x+.5+values[0]*spread)))
                sy = max(0, min(179, math.floor(y+.5-values[1]*spread)))
                color.append(sampled[sx, sy][channel])
            output.putpixel((x, y), tuple(color))
    return output


def render(selected, time=1):
    node = DATA[selected]
    cx, cy = node["x"]-160+node["cameraX"], node["y"]-80+node["cameraY"]
    canvas = filtered_background(cx, cy, time)
    for name, x, y in [("flow1", 136, 594), ("flow2", 870, 594), ("flow3", 1790, 594),
                       ("flow5", 2656, 594), ("flow6a", 3455, 594), ("flow6", 3455, 594), ("flowa", 1716, 356)]:
        canvas.alpha_composite(sprite(name), (round(x-cx), round(y-cy)))
    lines = Image.new("RGBA", canvas.size)
    for item in DATA:
        for prerequisite in item["prerequisites"]:
            other = DATA[prerequisite]
            color = (255, 0, 0, 128) if item["type"] == 3 or other["type"] == 3 else (0, 0, 0, 128)
            ImageDraw.Draw(lines).line((other["x"]-1-cx, other["y"]-cy, item["x"]-1-cx, item["y"]-cy),
                                      fill=color, width=2)
    canvas.alpha_composite(lines)
    for item in DATA:
        canvas.alpha_composite(sprite("sp_eventnode", item["type"]*3+1), (round(item["x"]-12-cx), round(item["y"]-11-cy)))
    normal = node["type"] == 0
    canvas.alpha_composite(sprite("sp_n_nodecursor" if normal else "sp_s_nodecursor", int(time*3) % 2),
                           (round(node["x"]-(12 if normal else 16)-cx), round(node["y"]+1-(12 if normal else 15)-cy)))
    if not normal:
        frame = 5 if node["type"] == 2 else 3 if node["type"] in (1, 4, 5, 7) else 0
        bubble = sprite("sp_nodeinfo", frame).copy()
        offsets = [8, 17, 29, 42, 52]
        if node["infoAbove"]:
            bubble = bubble.transpose(Image.Transpose.ROTATE_180)
            offsets[0], offsets[1] = offsets[1], offsets[0]
            offsets[3], offsets[4] = offsets[4], offsets[3]
            offsets = [64-y-7 for y in offsets]
        episode = next((entry for entry in EPISODES if entry["property"] == node["property"]), None)
        if episode:
            for i, text in enumerate(["STORY", episode["episode"], episode["title"],
                                      episode["description1"].replace("{player_name}", "A"),
                                      episode["description2"].replace("{player_name}", "A")]):
                label(bubble, text, 47 if i >= 3 else 0, offsets[i], 253 if i >= 3 else 300, 0 if i >= 3 else 1,
                      color=(255, 0, 255, 255) if i == 1 else (255, 255, 255, 255))
        if node["type"] == 2:
            catalog = json.loads((PROJECT / "Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
            title = next(song["title"] for song in catalog if song["id"] == node["property"])
            label(bubble, "SONG", 0, (offsets[0]+offsets[1])/2, 300, 1)
            label(bubble, title, 0, offsets[2], 300, 1, color=(0, 255, 255, 255))
        if node["type"] == 6:
            label(bubble, "Prologue", 0, offsets[1 if node["infoAbove"] else 0], 300, 1, color=(146, 146, 146, 255))
        canvas.alpha_composite(bubble, (round(node["x"]-150-cx), round(node["y"]+(-79 if node["infoAbove"] else 15)-cy)))
    chapter = node["chapter"]
    hud = {1: 1, 2: 2, 3: 3+int(118 <= selected <= 120), 4: 5,
           5: 6+int(selected in (202, 233, 235, 236, 237, 238, 239, 269)), 6: 8, 7: 9}[chapter]
    canvas.alpha_composite(sprite("sp_eventline_hud", hud))
    label(canvas, "0", 230, 2, 82, 2, color=(119, 255, 255, 255))
    label(canvas, "<", 1, 166, 16, 1)
    path = PROJECT / f"Verification/flowchart-preview/node-{selected}-t{time}.png"
    path.parent.mkdir(exist_ok=True)
    canvas.resize((1280, 720), Image.Resampling.NEAREST).save(path)
    return str(path)


if __name__ == "__main__":
    selections = [0, 1, 40, 81, 118, 156, 202, 241]
    selections.append(next(node["id"] for node in DATA if node["type"] == 2))
    print(json.dumps(dict(previews=[render(index) for index in selections]+[render(1, 2)],
                         runtimeCapture=False)))
