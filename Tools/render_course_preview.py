"""Raster preview of authored course layout and original assets; not a Unity capture."""
import json
import math
from PIL import Image, ImageDraw
from author_courses import layout, PROJECT

ROOT = PROJECT/"Assets/Original"
DATA = json.loads((PROJECT/"Assets/StreamingAssets/Courses/courses.json").read_text())
SONGS = {song["id"]:song for song in json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]}
IDS = {song["originalId"]:song["id"] for song in json.loads((PROJECT/"Assets/StreamingAssets/Library/selection.json").read_text(encoding="utf-8"))["songs"]}
FONT = Image.open(ROOT/"fnt_phosphor.png").convert("RGBA")
GLYPHS = {int(values[0]):list(map(int,values[1:])) for values in
          (line.split(";") for line in (ROOT/"fnt_phosphor.csv").read_text().splitlines()[1:])}


def label(value, width, height, color, align):
    total = sum(GLYPHS.get(ord(char),GLYPHS[63])[4] for char in value)
    scale = min(1,width/max(1,total))
    layer = Image.new("RGBA",(max(1,math.ceil(max(width,total))),max(24,height+16)))
    x = 0
    for char in value:
        sx,sy,w,h,advance,offset = GLYPHS.get(ord(char),GLYPHS[63])
        glyph = FONT.crop((sx,sy,sx+w,sy+h))
        tint = Image.new("RGBA",glyph.size,color)
        tint.putalpha(glyph.getchannel("A"))
        layer.alpha_composite(tint,(x+offset,0))
        x += advance
    layer = layer.resize((max(1,round(layer.width*scale)),max(1,round(layer.height*scale))),Image.Resampling.NEAREST)
    offset = (width-total*scale)/2 if align in (1,4) else width-total*scale if align in (2,5) else 0
    return layer,round(offset),-round(7*scale)


def render(horizon=False,confirm=False):
    spec = layout()
    nodes = {node["name"]:dict(node) for node in spec["nodes"]}
    selected = DATA["courses"][13 if horizon else 0]
    nodes["Courses"]["active"] = True
    nodes["CourseOptions"]["active"] = confirm
    nodes["CourseOptionPanel"]["x"] = 204
    nodes["CourseTitle"]["text"] = selected["name"]
    nodes["CourseHigh"]["text"] = "HIGH: 0"
    for i,course in enumerate(DATA["courses"]):
        card = nodes["CourseCard"+str(i)]
        card["x"] = 58+210*(int(course["horizon"])-int(horizon))-(56 if confirm and course == selected else 0)
        card["y"] = 51+50*(i-13 if course["horizon"] else i)
        card["opacity"] = 1 if course["horizon"] == horizon else .5
        nodes["CourseCardImage"+str(i)]["frame"] = int(course == selected)
        nodes["CourseCardName"+str(i)]["text"] = course["name"]
        nodes["CourseCardName"+str(i)]["color"] = [0,0,0,1] if course == selected else [1,1,1,1]
        nodes["CourseCardScore"+str(i)]["text"] = "0"
        for j,track in enumerate(course["songs"]):
            song = SONGS[IDS[track["id"]]]
            chart = next(chart for chart in song["charts"] if chart["difficulty"] == ["OPENING","MIDDLE","FINALE","ENCORE"][track["difficulty"]])
            nodes["CourseJacket"+str(i*4+j)]["file"] = PROJECT/"Assets/StreamingAssets/Library"/(chart.get("art") or song["art"])
    for i,track in enumerate(selected["songs"]):
        song = SONGS[IDS[track["id"]]]
        chart = next(chart for chart in song["charts"] if chart["difficulty"] == ["OPENING","MIDDLE","FINALE","ENCORE"][track["difficulty"]])
        nodes["CourseTrack"+str(i)]["text"] = chart.get("title") or song["title"]
        nodes["CourseTrack"+str(i)]["width"] = 125 if horizon else 200
        nodes["CourseDifficulty"+str(i)]["text"] = chart["difficulty"]+" Level "+chart["level"]
        nodes["CourseDifficulty"+str(i)]["active"] = not horizon
    for name in ["CourseLife","CourseRegen"]+[prefix+str(i) for prefix,count in [("CourseLifeLabel",2),("CourseLossLabel",4),("CourseLoss",4)] for i in range(count)]:
        nodes[name]["active"] = horizon
    nodes["CourseLife"]["text"],nodes["CourseRegen"]["text"] = str(selected["life"]),str(selected["regen"])
    for i,value in enumerate(selected["losses"]): nodes["CourseLoss"+str(i)]["text"] = str(-value)
    for i,value in enumerate(["OFF","COMBO","5","OFF","OFF"]): nodes["CourseOptionValue"+str(i)]["text"] = value
    canvas = Image.new("RGBA",(320,180),(0,0,0,255))
    resolved = {}
    for item in spec["nodes"]:
        node = nodes[item["name"]]
        parent = resolved.get(node["parent"])
        if node["parent"] == "@root": parent = (0,0,1,(0,0,320,180),True)
        if parent is None: continue
        px,py,alpha,clip,active = parent
        x,y = round(px+node["x"]-node["width"]*node.get("pivotX",0)),round(py+node["y"]-node["height"]*(1-node.get("pivotY",1)))
        active = active and node.get("active",True)
        alpha *= node.get("opacity",1)
        if node["kind"] == "mask":
            clip = (max(clip[0],x),max(clip[1],y),min(clip[2],x+node["width"]),min(clip[3],y+node["height"]))
        resolved[node["name"]] = x,y,alpha,clip,active
        if not active or clip[2]<=clip[0] or clip[3]<=clip[1]: continue
        layer = Image.new("RGBA",canvas.size)
        color = tuple(round(channel*255) for channel in node.get("color",[1,1,1,1]))
        if node["kind"] == "image":
            ImageDraw.Draw(layer).rectangle((x,y,x+node["width"]-1,y+node["height"]-1),fill=color)
        elif node["kind"] == "raw":
            path = node.get("file")
            if not path and node.get("texture"):
                path = ROOT/node.get("assetFolder","Courses")/(node["texture"]+"_"+str(node.get("frame",0))+".png")
            if not path: continue
            image = Image.open(path).convert("RGBA")
            size = (round(node["width"]),round(node["height"]))
            if node["name"].startswith("CourseBackground"):
                tile = Image.new("RGBA",size)
                for ty in range(0,size[1],image.height): tile.alpha_composite(image,(0,ty))
                image = tile
            else: image = image.resize(size,Image.Resampling.NEAREST)
            layer.alpha_composite(image,(x,y))
        elif node["kind"] == "text" and node.get("text"):
            image,dx,dy = label(node["text"],node["width"],node["height"],color,node.get("align",0))
            layer.alpha_composite(image,(x+dx,y+dy))
        else: continue
        clipped = Image.new("RGBA",canvas.size)
        clipped.paste(layer.crop(tuple(map(int,clip))),tuple(map(int,clip[:2])))
        if alpha < 1: clipped.putalpha(clipped.getchannel("A").point(lambda a:round(a*alpha)))
        canvas.alpha_composite(clipped)
    destination = PROJECT/"Verification/course-preview"
    destination.mkdir(exist_ok=True)
    path = destination/("horizon" if horizon else "options" if confirm else "regular")
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(str(path)+".png")
    print(str(path)+".png")


if __name__ == "__main__":
    render()
    render(horizon=True)
    render(confirm=True)
