"""Offline raster layout evidence for shop UI; not a Unity/game capture."""
import json
import math
from PIL import Image, ImageDraw, ImageChops
from author_shop import PROJECT, layout

ROOT = PROJECT/"Assets/Original"
LIBRARY = json.loads((PROJECT/"Assets/StreamingAssets/Shop/shop.json").read_text())
SONGS = {song["id"]:song for song in json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]}
FONTS = {}


def text_layer(node,color):
    name = node.get("font","fnt_phosphor")
    if name not in FONTS:
        atlas = Image.open(ROOT/(name+".png")).convert("RGBA")
        glyphs = {int(values[0]):list(map(int,values[1:])) for values in
                  (line.split(";") for line in (ROOT/(name+".csv")).read_text().splitlines()[1:])}
        FONTS[name] = atlas,glyphs
    atlas,glyphs = FONTS[name]
    lines = node["text"].split("\n")
    width = max(sum(glyphs.get(ord(char),glyphs[63])[4] for char in line) for line in lines)
    scale = min(1,node["width"]/max(1,width))
    layer = Image.new("RGBA",(max(1,math.ceil(max(node["width"],width))),max(24,10*len(lines)+16)))
    for row,line in enumerate(lines):
        length = sum(glyphs.get(ord(char),glyphs[63])[4] for char in line)
        x = (node["width"]/scale-length)/2 if node.get("align",0) in (1,4) else node["width"]/scale-length if node.get("align",0) in (2,5) else 0
        for char in line:
            sx,sy,w,h,advance,offset = glyphs.get(ord(char),glyphs[63])
            glyph = atlas.crop((sx,sy,sx+w,sy+h))
            tint = Image.new("RGBA",glyph.size,color)
            tint.putalpha(glyph.getchannel("A"))
            layer.alpha_composite(tint,(round(x+offset),row*10))
            x += advance
    layer = layer.resize((max(1,round(layer.width*scale)),max(1,round(layer.height*scale))),Image.Resampling.NEAREST)
    return layer,-round((7 if name == "fnt_phosphor" else 0)*scale)


def render(tab=0,clicker=False,confirm=False):
    spec = layout()
    nodes = {node["name"]:dict(node) for node in spec["nodes"]}
    nodes["Shop"]["active"] = True
    for i,name in enumerate(["ShopSongs","ShopOutfits","ShopDaily"]):
        nodes[name]["active"] = i == tab
    nodes["ShopDailyOffer"]["active"] = not clicker
    nodes["ShopClicker"]["active"] = clicker
    nodes["ShopOptions"]["active"] = confirm
    nodes["ShopGradient"]["color"] = [[0,123/255,1,1],[1,0,106/255,1],[0,1,153/255,1]][tab]
    nodes["ShopTabTitle"]["text"] = ["Songs","Outfits","Daily"][tab]
    nodes["ShopNextTab"]["text"] = ["Outfits","Daily","Songs"][tab]
    nodes["ShopMoney"]["text"] = "0P"
    for i in range(80):
        node = nodes["ShopCard"+str(i)]
        index = i if i < 55 else i-55
        node["y"] = 62+60*index
        node["opacity"] = 1 if index == 0 else .5
        nodes["ShopCardTitle"+str(i)]["text"] = "Already unlocked!" if i < 55 else LIBRARY["outfits"][index]["title"]
        nodes["ShopCardDetail"+str(i)]["text"] = "" if i < 55 else "Unlocked!"
    song = SONGS[LIBRARY["songs"][0]["id"]]
    nodes["ShopJacket"]["file"] = PROJECT/"Assets/StreamingAssets/Library"/song["art"]
    for i in range(4):
        chart = next((chart for chart in song["charts"] if chart["difficulty"] == ["OPENING","MIDDLE","FINALE","ENCORE"][i]),None)
        nodes["ShopLevelRow"+str(i)]["active"] = chart is not None
        nodes["ShopLevel"+str(i)]["text"] = chart["level"] if chart else ""
        nodes["ShopDiffLevel"+str(i)]["text"] = "Level "+chart["level"] if chart else ""
    nodes["ShopOutfitImage"]["texture"] = "sp_cs_"+LIBRARY["outfits"][0]["key"]
    nodes["ShopDailyJacket"]["file"] = PROJECT/"Assets/StreamingAssets/Library"/song["art"]
    nodes["ShopDailyPrice"]["text"] = "350 P -> 280 P"
    nodes["ShopDailyDiscount"]["text"] = "(20% Off!)"
    if clicker:
        nodes["ShopClickerScore"]["text"] = "10"
        nodes["ShopTabTitle"]["text"] = nodes["ShopNextTab"]["text"] = nodes["ShopMoney"]["text"] = ""
        nodes["ShopPower"]["text"],nodes["ShopMultiplier"]["text"] = "10","1"
        for i in range(2):
            nodes["ShopUpgradeLabel"+str(i)]["text"] = "Level 1 [A1]"
        for name in ["ShopUpgradeLevel","ShopUpgradeProgress","ShopDonation","ShopProgress","ShopDonateLess","ShopDonateMore","ShopUpgradeConfirm","ShopUpgradeBack"]:
            nodes[name]["active"] = False
    for i,value in enumerate(["OFF","COMBO","5","OFF","OFF","BASIC"]):
        nodes["ShopOptionValue"+str(i)]["text"] = value
    for i,value in enumerate([song["title"],song["artist"],song["charts"][0]["designer"]]):
        nodes["ShopSongDetail"+str(i)]["text"] = value
    nodes["ShopConfirmSongStrip"]["file"] = PROJECT/"Assets/StreamingAssets/Library"/song["art"]
    nodes["ShopConfirmSongStrip"]["crop"] = True
    canvas = Image.new("RGBA",(320,180),(0,0,0,255))
    resolved = {}
    for item in spec["nodes"]:
        node = nodes[item["name"]]
        parent = resolved.get(node["parent"],(0,0,1,(0,0,320,180),True) if node["parent"] == "@root" else None)
        if parent is None:
            continue
        px,py,alpha,clip,active = parent
        x,y = round(px+node["x"]-node["width"]*node.get("pivotX",0)),round(py+node["y"]-node["height"]*(1-node.get("pivotY",1)))
        active = active and node.get("active",True)
        alpha *= node.get("opacity",1)
        if node["kind"] == "mask":
            clip = max(clip[0],x),max(clip[1],y),min(clip[2],x+node["width"]),min(clip[3],y+node["height"])
        resolved[node["name"]] = x,y,alpha,clip,active
        if not active or clip[2] <= clip[0] or clip[3] <= clip[1]:
            continue
        layer = Image.new("RGBA",canvas.size)
        color = tuple(round(channel*255) for channel in node.get("color",[1,1,1,1]))
        if node["kind"] == "image":
            ImageDraw.Draw(layer).rectangle((x,y,x+node["width"]-1,y+node["height"]-1),fill=color)
        elif node["kind"] == "raw":
            path = node.get("file")
            if not path and node.get("texture"):
                path = ROOT/node.get("assetFolder","Shop")/(node["texture"]+"_"+str(node.get("frame",0))+".png")
            if not path:
                continue
            image = Image.open(path).convert("RGBA")
            if node.get("crop"):
                image = image.crop((0,round(image.height*.34),image.width,round(image.height*.66)))
            size = round(node["width"]),round(node["height"])
            if node["name"] == "ShopChecker":
                tile = Image.new("RGBA",size)
                for ty in range(0,size[1],image.height):
                    for tx in range(0,size[0],image.width):
                        tile.alpha_composite(image,(tx,ty))
                image = tile
            else:
                image = image.resize(size,Image.Resampling.NEAREST)
            image = ImageChops.multiply(image,Image.new("RGBA",image.size,color))
            layer.alpha_composite(image,(x,y))
        elif node["kind"] == "text" and node.get("text"):
            image,dy = text_layer(node,color)
            layer.alpha_composite(image,(x,y+dy))
        else:
            continue
        clipped = Image.new("RGBA",canvas.size)
        clipped.paste(layer.crop(tuple(map(int,clip))),tuple(map(int,clip[:2])))
        if alpha < 1:
            clipped.putalpha(clipped.getchannel("A").point(lambda value:round(value*alpha)))
        canvas.alpha_composite(clipped)
    destination = PROJECT/"Verification/shop-preview"
    destination.mkdir(exist_ok=True)
    name = "confirm" if confirm else "clicker" if clicker else ["songs","outfits","daily"][tab]
    path = destination/(name+".png")
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(path)
    print(path)


if __name__ == "__main__":
    render()
    render(1)
    render(2)
    render(2,True)
    render(confirm=True)
