"""Raster evidence of serialized rating geometry, not a runtime capture."""
import json
from PIL import Image
from author_rating import layout
from author_worldcross import PROJECT, parse_blocks, yaml

ROOT = PROJECT/"Assets/StreamingAssets/Rating"
FONTS = {}
PAGES = ["TOP 1-10 RATINGS","TOP 11-20 RATINGS","TOP 21-30 RATINGS","TOP 10 EX RATINGS",
         "RATING LEADERBOARD","GENERATE RATING IMAGE"]


def font(name):
    if name not in FONTS:
        path=PROJECT/f"Assets/Original/{name}.asset"
        if path.exists():
            _,_,body=parse_blocks(path.read_text())[0]
            data=yaml.safe_load(body)["MonoBehaviour"]
            atlas=PROJECT/f"Assets/Original/{name}{'_font' if name.startswith('sp_') else ''}.png"
        else:
            lines=(ROOT/f"{name}.csv").read_text().splitlines()[1:]
            fields=["character","x","y","width","height","advance","offset"]
            data=dict(glyphs=[dict(zip(fields,map(int,line.split(";")))) for line in lines],verticalOffset=0)
            atlas=ROOT/f"{name}.png"
        FONTS[name]=(Image.open(atlas).convert("RGBA"),
                     {glyph["character"]:glyph for glyph in data["glyphs"]},data.get("verticalOffset",0))
    return FONTS[name]


def label(canvas,value,x,y,width=0,align=0,name="fnt_phosphor",color=(255,255,255,255),scale=1):
    atlas,glyphs,vertical=font(name)
    length=sum(glyphs.get(ord(ch),{}).get("advance",0) for ch in value)
    if width:
        scale=min(scale,width/max(1,length))
        if align in (1,4): x+=(width-length*scale)/2
        if align in (2,5): x+=width-length*scale
    for ch in value:
        glyph=glyphs.get(ord(ch))
        if not glyph:
            continue
        sx,sy,w,h=(glyph[key] for key in ("x","y","width","height"))
        if w and h:
            image=atlas.crop((sx,sy,sx+w,sy+h))
            tint=Image.new("RGBA",image.size,color)
            tint.putalpha(image.getchannel("A"))
            tint=tint.resize((max(1,round(w*scale)),max(1,round(h*scale))),Image.Resampling.NEAREST)
            canvas.alpha_composite(tint,(round(x+glyph.get("offset",0)*scale),
                round(y+(glyph.get("yOffset",0)-vertical)*scale)))
        x+=glyph["advance"]*scale


def render(page):
    spec=layout()
    nodes={node["name"]:dict(node) for node in spec["nodes"]}
    nodes["RatingOverlay"]["active"]=True
    nodes["RatingWindow"]["y"]=62
    nodes["RatingBacking"]["frame"]=0 if page <= 2 else page-2
    nodes["RatingTable"]["active"]=page < 4
    nodes["RatingLeaderboards"]["active"]=page == 4
    nodes["RatingExport"]["active"]=page == 5
    nodes["RatingPreviousName"]["text"]=PAGES[(page+5)%6]
    nodes["RatingNextName"]["text"]=PAGES[(page+1)%6]
    for i in range(10):
        number=i if page == 3 else page*10+i
        for prefix,value in [("Rank",str(number+1)),("Title","N/A"),("Constant","0.0"),
            ("Score","0"),("Value","0.000")]:
            nodes[f"Rating{prefix}{i}"]["text"]=value
        nodes[f"RatingConstant{i}"]["color"]=[26/255,1,85/255,1]
        nodes[f"RatingValue{i}"]["font"]="sp_rate1225_12" if page == 3 else "sp_rate1225_0"
        nodes[f"RatingStar{i}"]["active"]=page == 3
    for i,value in enumerate(["Include Chart Constants","Include Player Title","Background: missing/link"]):
        nodes[f"RatingExportLabel{i}"]["text"]=value
    nodes["RatingExportLabel0"]["color"]=[1,1,0,1]
    canvas=Image.new("RGBA",(320,180),(0,0,0,255))
    resolved={"@menu":(0,0,True)}
    for item in spec["nodes"]:
        node=nodes[item["name"]]
        px,py,active=resolved[node["parent"]]
        x,y=px+node["x"],py+node["y"]
        active=active and node.get("active",True)
        resolved[node["name"]]=(x,y,active)
        if not active:
            continue
        if node["kind"] == "raw":
            image=Image.open(ROOT/(node["texture"]+"_"+str(node.get("frame",0))+".png")).convert("RGBA")
            canvas.alpha_composite(image,(x,y))
        if node["kind"] == "text":
            value=node.get("text","")
            color=tuple(round(channel*255) for channel in node.get("color",[1,1,1,1]))
            for row,line in enumerate(value.split("\n")):
                label(canvas,line,x,y+row*10,node["width"],node.get("align",0),node["font"],color)
    path=PROJECT/f"Verification/rating-preview/page-{page}.png"
    path.parent.mkdir(exist_ok=True)
    canvas.convert("RGB").resize((1280,720),Image.Resampling.NEAREST).save(path)
    return str(path)


def image_preview():
    canvas=Image.open(ROOT/"ratingimage_bg1_0.png").convert("RGBA")
    for sprite,x,y in [("ratingimage_entryheader",38,155),("ratingimage_topbar",38,38),
        ("ratingimage_title",55,85)]:
        canvas.alpha_composite(Image.open(ROOT/f"{sprite}_0.png").convert("RGBA"),(x,y))
    title=Image.open(ROOT/"title_basic_0.png").convert("RGBA")
    canvas.alpha_composite(title.resize((title.width*2,title.height*2),Image.Resampling.NEAREST),(57,87))
    for value,x,y,name,scale in [("A",55,61,"fnt_monacovs",2),("Initiate",202,84,"fnt_rateimg",2),
        ("Player Rating",389,62,"fnt_monacovs",2),("Rating Class",588,62,"fnt_monacovs",2),
        ("Completion Bonus",786,62,"fnt_monacovs",2)]:
        label(canvas,value,x,y,name=name,scale=scale)
    for value,x,y,name in [("0.000",473,89,"sp_rate1225_0"),("Initiate",662,77,"fnt_rateimg"),
        ("0.000",888,77,"fnt_rateimg")]:
        atlas,glyphs,_=font(name)
        length=sum(glyphs.get(ord(ch),{}).get("advance",0) for ch in value)*3
        label(canvas,value,x-length/2,y,name=name,scale=3)
    empty=Image.open(ROOT/"ratingimage_entry_5.png").convert("RGBA")
    for i in range(30):
        canvas.alpha_composite(empty,(38+240*(i%3),215+109*(i//3)))
    for i in range(10):
        canvas.alpha_composite(empty,(808,215+109*i))
    path=PROJECT/"Verification/rating-preview/empty-profile-rating.png"
    canvas.resize((2162,2664),Image.Resampling.NEAREST).save(path)
    return str(path)


if __name__ == "__main__":
    pages=[render(page) for page in range(6)]
    sheet=Image.new("RGB",(1280,1080))
    for index,path in enumerate(pages):
        sheet.paste(Image.open(path).resize((640,360),Image.Resampling.NEAREST),
                    (640*(index%2),360*(index//2)))
    sheet.save(PROJECT/"Verification/rating-preview/all-pages.png")
    print(json.dumps(dict(pages=pages,export=image_preview(),
        data="zero-score profile",runtimeCapture=False)))
