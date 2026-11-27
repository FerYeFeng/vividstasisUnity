"""Author editable original shop uGUI without opening Unity."""
import argparse
import hashlib
import json
import pathlib
import shutil
from author_worldcross import PROJECT, author

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd202"


def layout():
    nodes, bindings = [], []
    sprites = {sprite["name"]: sprite for sprite in json.loads(
        (PROJECT/"Assets/StreamingAssets/Shop/sprites.json").read_text())["sprites"]}
    data = json.loads((PROJECT/"Assets/StreamingAssets/Shop/shop.json").read_text())

    def node(name, parent, kind="node", rect=(0,0,320,180), **values):
        x,y,w,h = rect
        nodes.append(dict(name=name,parent=parent,kind=kind,x=x,y=y,width=w,height=h,
                          pivotX=0,pivotY=1,**values))
        return name

    def bind(field, names, component):
        array = isinstance(names,list)
        bindings.append(dict(field=field,names=names if array else [names],component=component,array=array))

    def text(name,parent,rect,value="",**values):
        return node(name,parent,"text",rect,text=value,font=values.pop("font","fnt_phosphor"),**values)

    def sprite(name,parent,texture,x=0,y=0,scale=1,frame=0,**values):
        entry = sprites[texture]
        return node(name,parent,"raw",(x-entry["x"]*scale,y-entry["y"]*scale,
            entry["width"]*scale,entry["height"]*scale),texture=texture,frame=frame,**values)

    root = node("Shop","@root","mask",active=False)
    bind("view",root,"go")
    sprite("ShopGradient",root,"sp_newstore_gradient2")
    sprite("ShopChecker",root,"sp_newstore_checker")
    nodes[-1].update(width=320,height=180)
    bind("gradient","ShopGradient","raw"); bind("checker","ShopChecker","raw")
    for i in range(96):
        sprite("ShopParticle"+str(i),root,"pt_dollar",frame=i%6,color=[1,1,1,0])
    bind("particles",["ShopParticle"+str(i) for i in range(96)],"raw")
    song_view = node("ShopSongs",root,"mask")
    outfit_view = node("ShopOutfits",root,"mask",active=False)
    daily = node("ShopDaily",root,active=False)
    for field,name in [("songsView",song_view),("outfitsView",outfit_view),("dailyView",daily)]:
        bind(field,name,"go")
    for i,entry in enumerate(data["songs"]+data["outfits"]):
        parent = song_view if i < len(data["songs"]) else outfit_view
        card = node("ShopCard"+str(i),parent,"group",(148,62,150,53))
        sprite("ShopCardImage"+str(i),card,"sp_newstore_object")
        text("ShopCardTitle"+str(i),card,(5,5,140,10))
        text("ShopCardDetail"+str(i),card,(5,15,140,10),color=[1,1,0,1])
        node("ShopCardButton"+str(i),card,"button",(0,0,150,53),color=[0,0,0,0])
    for field,prefix,component in [("cards","ShopCard","rect"),("cardOpacity","ShopCard",225),
        ("cardTitles","ShopCardTitle","text"),("cardDetails","ShopCardDetail","text"),
        ("cardButtons","ShopCardButton","button")]:
        bind(field,[prefix+str(i) for i in range(len(data["songs"])+len(data["outfits"]))],component)
    for i in range(2):
        sprite("ShopJacketFrame"+str(i),song_view,"sp_newstore_jacketbg",74,70,color=[1,1,1,.3])
        nodes[-1].update(x=74,y=70,pivotX=.5,pivotY=.5)
    bind("jacketFrames",["ShopJacketFrame"+str(i) for i in range(2)],"raw")
    node("ShopJacket",song_view,"raw",(74,70,100,100))
    nodes[-1].update(pivotX=.5,pivotY=.5)
    bind("jacket","ShopJacket","raw")
    diff_colors = [[0,1,1,1],[0,.58,1,1],[1,.42,0,1],[1,0,.7,1]]
    for i in range(4):
        row = node("ShopLevelRow"+str(i),song_view,rect=(36,126+10*i,75,9))
        sprite("ShopLevelBacking"+str(i),row,"sp_newstore_difflabel")
        text("ShopLevelName"+str(i),row,(8,0,36,9),"Level",color=diff_colors[i])
        text("ShopLevel"+str(i),row,(44,0,23,9),align=2,color=diff_colors[i])
    bind("levels",["ShopLevel"+str(i) for i in range(4)],"text")
    node("ShopOutfitImage",outfit_view,"raw",(-170,0,320,180))
    bind("outfit","ShopOutfitImage","raw")
    sprite("ShopTori",daily,"sp_tori",85,145,scale=.0462)
    nodes[-1].update(x=85,y=145,pivotX=1622/3072,pivotY=3174/4096)
    bind("tori","ShopTori","raw")
    node("ShopPet",daily,"button",(31,10,88,170),color=[0,0,0,0])
    bind("pet","ShopPet","button")
    offer = node("ShopDailyOffer",daily)
    bind("dailyOffer",offer,"go")
    sprite("ShopDailyFrame",offer,"sp_newstore_sotd",187,50)
    node("ShopDailyJacket",offer,"raw",(189,52,100,100))
    bind("dailyJacket","ShopDailyJacket","raw")
    text("ShopDailyPrice",offer,(180,157,120,10),align=1)
    text("ShopDailyDiscount",offer,(180,167,120,10),align=1)
    bind("dailyPrice","ShopDailyPrice","text"); bind("dailyDiscount","ShopDailyDiscount","text")
    node("ShopOffer",offer,"button",(179,50,120,127),color=[0,0,0,0])
    bind("offer","ShopOffer","button")
    clicker = node("ShopClicker",daily,active=False)
    bind("clickerView",clicker,"go")
    sprite("ShopClickerPanel",clicker,"sp_tc_ui",163,53)
    bind("clickerPanel","ShopClickerPanel","raw")
    sprite("ShopClickerCursor",clicker,"sp_tc_cursor",159,107)
    bind("clickerCursor","ShopClickerCursor","raw")
    for field,name,rect in [("power","ShopPower",(163,61,124,10)),("multiplier","ShopMultiplier",(163,85,124,10)),
        ("upgradeLevel","ShopUpgradeLevel",(166,107,122,10)),("upgradeProgress","ShopUpgradeProgress",(166,121,122,10)),
        ("donateLabel","ShopDonation",(166,141,122,20))]:
        text(name,clicker,rect,align=1)
        bind(field,name,"text")
    sprite("ShopProgress",clicker,"sp_tc_bar",172,132)
    bind("progress","ShopProgress","raw")
    for i in range(3):
        name = "ShopUpgrade"+str(i)
        node(name,clicker,"button",(166,107+22*i,130,22),color=[0,0,0,0])
        text("ShopUpgradeLabel"+str(i),name,(6,10,120,10))
    bind("upgradeButtons",["ShopUpgrade"+str(i) for i in range(3)],"button")
    bind("upgradeLabels",["ShopUpgradeLabel"+str(i) for i in range(3)],"text")
    for field,name,x,label in [("donateLess","ShopDonateLess",163,"<"),("donateMore","ShopDonateMore",281,">")]:
        node(name,clicker,"button",(x,140,16,20),color=[0,0,0,0])
        text(name+"Label",name,(0,0,16,20),label,align=4)
        bind(field,name,"button")
    node("ShopUpgradeConfirm",clicker,"button",(170,160,115,13),color=[0,0,0,0])
    node("ShopUpgradeBack",clicker,"button",(148,53,14,14),color=[0,0,0,0])
    text("ShopUpgradeBackLabel","ShopUpgradeBack",(0,0,14,14),"<",align=4)
    bind("upgradeConfirm","ShopUpgradeConfirm","button"); bind("upgradeBack","ShopUpgradeBack","button")
    sprite("ShopAlreadyOwned",daily,"sp_alreadyown",160,120,color=[1,1,1,0])
    bind("alreadyOwn","ShopAlreadyOwned","raw")
    sprite("ShopTopFrame",root,"sp_newstore_topwindow",136,15)
    text("ShopTabTitle",root,(162,29,100,10),font="fnt_superstar")
    text("ShopNextTab",root,(263,32,45,10),align=2,color=[.5,.5,.5,1])
    text("ShopMoney",root,(240,17,80,10),align=2,color=[1,.87,.32,1])
    text("ShopClickerScore",root,(145,28,175,12),align=1,font="fnt_superstar")
    for field,name in [("title","ShopTabTitle"),("nextTab","ShopNextTab"),("money","ShopMoney"),("clickerScore","ShopClickerScore")]:
        bind(field,name,"text")
    for i,(x,w) in enumerate([(136,26),(262,58)]):
        node("ShopTab"+str(i),root,"button",(x,15,w,31),color=[0,0,0,0])
    bind("tabs",["ShopTab"+str(i) for i in range(2)],"button")
    node("ShopBack",root,"button",(2,2,18,16),color=[0,0,0,0])
    text("ShopBackLabel","ShopBack",(0,0,18,16),"<",align=4)
    bind("back","ShopBack","button")
    options = node("ShopOptions",root,"group",active=False)
    node("ShopOptionsDim",options,"image",color=[1,1,1,.6])
    bind("options",options,"go"); bind("optionOpacity",options,225)
    panel = node("ShopOptionsPanel",options,"image",(210,18,107,145),color=[0,0,0,1])
    clip = node("ShopOptionsClip",panel,"mask",(1,1,106,143))
    content = node("ShopOptionsContent",clip,"image",(0,0,106,147))
    bind("optionContent",content,"rect")
    for i,label in enumerate(["Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost Type","Gauge Type"]):
        row = node("ShopOption"+str(i),content,"button",(1,22*i,104,22),color=[0,0,0,0])
        text("ShopOptionLabel"+str(i),row,(0,0,104,10),label,align=1,color=[0,0,0,1])
        node("ShopOptionStripe"+str(i),row,"image",(0,11,104,10),color=[0,0,0,1])
        text("ShopOptionValue"+str(i),row,(11,12,82,10),align=1)
        for prefix,x in [("ShopDecrease",0),("ShopIncrease",94)]:
            node(prefix+str(i),row,"button",(x,11,10,10),color=[0,0,0,0])
    for field,prefix,component in [("optionLabels","ShopOptionLabel","text"),("optionValues","ShopOptionValue","text"),
        ("optionButtons","ShopOption","button"),("decrease","ShopDecrease","button"),("increase","ShopIncrease","button")]:
        bind(field,[prefix+str(i) for i in range(6)],component)
    node("ShopOptionCursor",content,"raw",(2,12,102,9),texture="sp_songconfirm_arrows",assetFolder="")
    bind("optionCursor","ShopOptionCursor","raw")
    node("ShopConfirm",content,"button",(1,133,104,12),color=[0,0,0,0])
    text("ShopBeginLabel","ShopConfirm",(0,0,104,12),"BEGIN SONG",align=1,color=[0,0,0,1])
    bind("confirm","ShopConfirm","button"); bind("beginLabel","ShopBeginLabel","text")
    card = node("ShopConfirmSong",options,"image",(2,18,209,70),color=[0,0,0,1])
    node("ShopConfirmSongBorder",card,"image",(2,2,205,66))
    node("ShopConfirmSongInner",card,"image",(3,3,203,64),color=[0,0,0,1])
    node("ShopConfirmSongStrip",card,"raw",(3,3,205,65),color=[.35,.35,.35,1])
    bind("songStrip","ShopConfirmSongStrip","raw")
    for i,(label,color) in enumerate([("Song",[1,.65,0,1]),("Artist",[0,1,1,1]),("Chart Designer",[1,0,1,1])]):
        text("ShopSongLabel"+str(i),card,(5,4+20*i,199,10),label,color=color)
        text("ShopSongDetail"+str(i),card,(5,14+20*i,199,10))
    bind("songLabels",["ShopSongLabel"+str(i) for i in range(3)],"text")
    bind("songDetails",["ShopSongDetail"+str(i) for i in range(3)],"text")
    node("ShopDiffFrame",options,"raw",(2,88,208,75),texture="sp_songselect_newconfirm_difficulties",assetFolder="")
    bind("difficultyFrame","ShopDiffFrame","raw")
    for i,label in enumerate(["OPENING","MIDDLE","FINALE","ENCORE"]):
        text("ShopDiffLabel"+str(i),options,(8,99+18*i,62,10),label,color=diff_colors[i])
        text("ShopDiffLevel"+str(i),options,(70,99+18*i,60,10))
        text("ShopDiffScore"+str(i),options,(145,99+18*i,60,10),"0",align=2)
        text("ShopDiffGrade"+str(i),options,(135,99+18*i,28,10),align=2)
        node("ShopDifficulty"+str(i),options,"button",(3,90+18*i,206,18),color=[0,0,0,0])
    bind("difficultyLabels",["ShopDiffLabel"+str(i) for i in range(4)],"text")
    bind("difficultyLevels",["ShopDiffLevel"+str(i) for i in range(4)],"text")
    bind("difficultyScores",["ShopDiffScore"+str(i) for i in range(4)],"text")
    bind("difficultyGrades",["ShopDiffGrade"+str(i) for i in range(4)],"text")
    bind("difficultyButtons",["ShopDifficulty"+str(i) for i in range(4)],"button")
    node("ShopCancel",options,"button",(1,1,18,16),color=[0,0,0,0])
    text("ShopCancelLabel","ShopCancel",(0,0,18,16),"<",align=4,color=[0,0,0,1])
    bind("cancel","ShopCancel","button")
    for field in ["music","preview","effects"]:
        name = "ShopAudio"+field
        node(name,"@controller","audio",(0,0,0,0)); bind(field,name,82)
    return dict(nodes=nodes,bindings=bindings)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene",action="append")
    args = parser.parse_args()
    folder = PROJECT/"Assets/Original/Shop"
    folder.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Shop").glob("*.png"):
        copied = folder/image.name
        shutil.copyfile(image,copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident = hashlib.md5(("vivid-shop/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+"\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    serializedVersion: 2\n    filterMode: 0\n    aniso: 1\n    wrapU: 0\n    wrapV: 0\n    wrapW: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  alphaIsTransparency: 1\n  textureType: 0\n",encoding="utf-8")
    spec = layout()
    (PROJECT/"Assets/StreamingAssets/Shop/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    scene = PROJECT/"Assets/Scenes/SongShop.unity"
    if not scene.exists():
        shutil.copyfile(PROJECT/"Assets/Scenes/Main.unity",scene)
        pathlib.Path(str(scene)+".meta").write_text("fileFormatVersion: 2\nguid: 71fcb4bd914b475ba57d65b9122bd204\nDefaultImporter:\n  externalObjects: {}\n",encoding="utf-8")
    config = dict(firstId=9300000000,assetFolder="Shop",script=CONTROLLER,binding="shop",
                  standalone="SongShop",startup="startAtShop",root="Shop")
    paths = [PROJECT/"Assets/Scenes"/(name+".unity") for name in args.scene] if args.scene else sorted((PROJECT/"Assets/Scenes").glob("*.unity"))
    report = [author(path,spec,config) for path in paths]
    (PROJECT/"Verification/shop-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
