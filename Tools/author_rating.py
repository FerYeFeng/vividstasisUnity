"""Author the original rating window into every existing editable uGUI scene."""
import hashlib
import json
import pathlib
import shutil
from author_worldcross import PROJECT, author, guid, ref

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd403"


def layout():
    nodes, bindings = [], []

    def node(name,parent,kind="node",rect=(0,0,320,180),**values):
        x,y,w,h = rect
        nodes.append(dict(name=name,parent=parent,kind=kind,x=x,y=y,width=w,height=h,
                          pivotX=0,pivotY=1,**values))
        return name

    def bind(field,names,component):
        array = isinstance(names,list)
        bindings.append(dict(field=field,names=names if array else [names],component=component,array=array))

    def text(name,parent,rect,value="",**values):
        return node(name,parent,"text",rect,text=value,font="fnt_phosphor",**values)

    root = node("RatingOverlay","@menu",active=False)
    bind("view",root,"go")
    window = node("RatingWindow",root,rect=(0,180,320,118))
    bind("window",window,"rect")
    node("RatingBacking",window,"raw",(0,0,320,118),texture="sp_ratingWindow0")
    bind("backing","RatingBacking","raw")
    for name,x,w in [("Previous",0,160),("Next",160,160)]:
        node("Rating"+name,window,"button",(x,0,w,14),color=[0,0,0,0])
        text("Rating"+name+"Name",window,(8 if x == 0 else 160,2,152 if x == 0 else 153,10),
             align=0 if x == 0 else 2,color=[0,0,0,1])
        bind(name.lower(),"Rating"+name,"button")
        bind(name.lower()+"Name","Rating"+name+"Name","text")
    table = node("RatingTable",window,rect=(0,0,320,118))
    bind("table",table,"go")
    for i in range(10):
        for name,x,w,y in [("Rank",3,14,25),("Title",24,142,25),("Constant",174,22,25),
            ("Score",197,44,25),("Lamp",242,22,25),("Value",273,38,26)]:
            text("Rating"+name+str(i),table,(x,y+9*i,w,10),align=1)
        node("RatingStar"+str(i),table,"raw",(246,26+9*i,13,7),texture="sp_dxstars",active=False)
    for field,prefix in [("ranks","Rank"),("titles","Title"),("constants","Constant"),
        ("scores","Score"),("lamps","Lamp"),("ratings","Value")]:
        bind(field,["Rating"+prefix+str(i) for i in range(10)],"text")
    bind("stars",["RatingStar"+str(i) for i in range(10)],"raw")
    leaders = node("RatingLeaderboards",window,rect=(0,0,320,118),active=False)
    bind("leaderboardView",leaders,"go")
    for column in range(2):
        base = 160*column
        node("RatingLeaderColumn"+str(column),leaders,"button",(base+4,25,153,88),color=[0,0,0,0])
        text("RatingLeaderHeading"+str(column),leaders,(base+24,16,132,10),
             "Rating Leaderboard" if column == 0 else "Friends")
        bind("globalTitle" if column == 0 else "friendsTitle","RatingLeaderHeading"+str(column),"text")
        for arrow,y in enumerate([27,112]):
            number=column*2+arrow
            node("RatingLeaderScroll"+str(number),leaders,"button",(base+8,y-3,14,10),color=[0,0,0,0])
            node("RatingLeaderArrow"+str(number),leaders,"raw",(base+14,y,7,4),
                 texture="sp_leaderboard_arrow",frame=arrow,active=False)
        for row in range(8):
            number=column*8+row
            text("RatingLeaderRank"+str(number),leaders,(base+3,32+10*row,18,10),align=2)
            text("RatingLeaderName"+str(number),leaders,(base+24,32+10*row,95,10))
            text("RatingLeaderValue"+str(number),leaders,(base+119,33+10*row,36,10),align=2)
    for field,prefix,count,component in [("leaderRanks","Rank",16,"text"),("leaderNames","Name",16,"text"),
        ("leaderRatings","Value",16,"text"),("leaderArrows","Arrow",4,"raw"),
        ("leaderScroll","Scroll",4,"button"),("leaderColumns","Column",2,"button")]:
        bind(field,["RatingLeader"+prefix+str(i) for i in range(count)],component)
    export = node("RatingExport",window,rect=(0,0,320,118),active=False)
    bind("exportView",export,"go")
    text("RatingExportTitle",export,(20,18,280,10),"GENERATE RATING IMAGE",align=1)
    text("RatingExportDescription",export,(20,31,280,22),
         "This will save an image summarizing your player\nrating as a Steam screenshot.",align=1)
    bind("exportTitle","RatingExportTitle","text")
    bind("exportDescription","RatingExportDescription","text")
    for i,y in enumerate([61,73,85]):
        node("RatingExportButton"+str(i),export,"button",(60,y-3,200,12),color=[0,0,0,0])
        if i < 2:
            node("RatingCheck"+str(i),export,"raw",(66,y,7,7),texture="sp_check",frame=1)
        else:
            node("RatingBackgroundArrows",export,"raw",(64,y,11,7),texture="sp_arrows")
        text("RatingExportLabel"+str(i),export,(78,y-1,178,10),align=2)
    node("RatingExportButton3",export,"button",(126,96,69,13),color=[0,0,0,0])
    node("RatingSaveImage",export,"raw",(126,96,69,13),texture="sp_saveimage")
    bind("saveImage","RatingSaveImage","raw")
    bind("checks",["RatingCheck0","RatingCheck1"],"raw")
    bind("exportLabels",["RatingExportLabel"+str(i) for i in range(3)],"text")
    bind("exportButtons",["RatingExportButton"+str(i) for i in range(4)],"button")
    for name,x in [("Previous",62),("Next",70)]:
        node("RatingBackground"+name,export,"button",(x,81,8,12),color=[0,0,0,0])
        bind("background"+name,"RatingBackground"+name,"button")
    node("RatingBack",root,"button",(0,0,16,14),color=[0,0,0,0])
    text("RatingBackLabel","RatingBack",(0,0,16,14),"<",align=4)
    bind("back","RatingBack","button")
    return dict(nodes=nodes,bindings=bindings)


def main():
    target = PROJECT/"Assets/Original/Rating"
    target.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Rating").glob("*.png"):
        copied = target/image.name
        shutil.copyfile(image,copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident = hashlib.md5(("vivid-rating/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+"\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  textureType: 0\n",encoding="utf-8")
    for image in (PROJECT/"Assets/Original").glob("sp_rate1225_*_font.png"):
        shutil.copyfile(image,PROJECT/"Assets/StreamingAssets/Rating"/image.name)
    spec = layout()
    (PROJECT/"Assets/StreamingAssets/Rating/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    config = dict(firstId=9500000000,assetFolder="Rating",script=CONTROLLER,binding="ratingWindow",
                  standalone="Rating",root="RatingOverlay",parents={"@menu":"mainMenu"},fields={
        "backgrounds":[ref(2800000,guid(target/f"sp_ratingWindow0_{i}.png")) for i in range(4)],
        "exStars":[ref(2800000,guid(target/f"sp_dxstars_{i}.png")) for i in range(8)],
        "checkTextures":[ref(2800000,guid(target/f"sp_check_{i}.png")) for i in range(2)],
        "saveTextures":[ref(2800000,guid(target/f"sp_saveimage_{i}.png")) for i in range(2)],
        "ratingFonts":[ref(11400000,guid(PROJECT/f"Assets/Original/sp_rate1225_{i}.asset"),2) for i in range(13)]
    })
    report = [author(path,spec,config) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/rating-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
