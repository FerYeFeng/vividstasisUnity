"""Offline composition of Profile pages; no live game or Unity capture."""
import json
from PIL import Image, ImageDraw
from author_profile import layout
from author_worldcross import PROJECT
from render_rating_preview import label


def render(page):
    spec=layout()
    nodes={node["name"]:dict(node) for node in spec["nodes"]}
    nodes["ProfileOverlay"]["active"]=True
    nodes["ProfileWindow"]["x"]=20
    nodes["ProfileBacking"]["frame"]=page
    for index,name in enumerate(["ProfileOverview","ProfileAchievements","ProfileTitles"]):
        nodes[name]["active"]=page == index
    catalog=json.loads((PROJECT/"Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
    counts=[0]*4
    for song in catalog:
        if song["title"] in ("N/A","Song Name","Tutorial"): continue
        for chart in song["charts"]:
            counts[["OPENING","MIDDLE","FINALE","ENCORE"].index(chart["difficulty"])]+=1
    for difficulty in range(4):
        for row in (1,3): nodes[f"ProfileStatistic{difficulty*4+row}"]["text"]=str(counts[difficulty])
    for i in range(53):
        data=json.loads((PROJECT/"Assets/StreamingAssets/Profile/profile.json").read_text(encoding="utf-8"))["achievements"][i]
        nodes[f"ProfileAchievementIcon{i}"]["texture"]="sp_achievement_hidden" if data["hidden"] else "sp_achievements"
        nodes[f"ProfileAchievementIcon{i}"]["frame"]=0 if data["hidden"] else i
        if data["hidden"]:
            nodes[f"ProfileAchievementName{i}"]["text"]="?????"
            nodes[f"ProfileAchievementDescription{i}"]["text"]="?????????????????????????"
    for name in ("ProfilePrevious","ProfileNext"): nodes[name]["active"]=page != 1
    for name in ("ProfileUp","ProfileDown"): nodes[name]["active"]=page == 1
    nodes["ProfileRate"]["font"]="sp_rate1225_0"
    nodes["ProfileSelectedTitleName"]["text"]="Initiate"
    canvas=Image.new("RGBA",(320,180),(0,0,0,255))
    resolved={"@menu":(0,0,(0,0,320,180),True)}
    for item in spec["nodes"]:
        node=nodes[item["name"]]
        if node["parent"] not in resolved: continue
        px,py,clip,active=resolved[node["parent"]]
        x,y=round(px+node["x"]),round(py+node["y"])
        active=active and node.get("active",True)
        if node["kind"] == "mask":
            clip=(max(clip[0],x),max(clip[1],y),min(clip[2],x+node["width"]),min(clip[3],y+node["height"]))
        resolved[node["name"]]=(x,y,clip,active)
        if not active or clip[2]<=clip[0] or clip[3]<=clip[1]: continue
        layer=Image.new("RGBA",canvas.size)
        color=tuple(round(channel*255) for channel in node.get("color",[1,1,1,1]))
        if node["kind"] in ("button","image"):
            ImageDraw.Draw(layer).rectangle((x,y,x+node["width"]-1,y+node["height"]-1),fill=color)
        if node["kind"] == "raw":
            path=PROJECT/"Assets/StreamingAssets"/node.get("assetFolder","Profile")/(node["texture"]+"_"+str(node.get("frame",0))+".png")
            image=Image.open(path).convert("RGBA")
            if node["name"] == "ProfileRateBacking": image=image.resize((47,17),Image.Resampling.NEAREST)
            layer.alpha_composite(image,(x,y))
        if node["kind"] == "text":
            label(layer,node.get("text",""),x,y,node["width"],node.get("align",0),node["font"],color)
        canvas.alpha_composite(layer.crop(clip),(clip[0],clip[1]))
    path=PROJECT/f"Verification/profile-preview/page-{page}.png"
    path.parent.mkdir(exist_ok=True)
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(path)
    return str(path)


if __name__ == "__main__":
    print(json.dumps(dict(pages=[render(i) for i in range(3)],runtimeCapture=False)))
