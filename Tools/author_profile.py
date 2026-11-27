"""Serialize original Profile overview, achievements and title selector."""
import hashlib
import json
import pathlib
import shutil
from author_worldcross import PROJECT, author, guid, ref

CONTROLLER="71fcb4bd914b475ba57d65b9122bd502"


def layout():
    data=json.loads((PROJECT/"Assets/StreamingAssets/Profile/profile.json").read_text(encoding="utf-8"))
    titles=json.loads((PROJECT/"Assets/StreamingAssets/Rating/titles.json").read_text(encoding="utf-8"))["titles"]
    nodes,bindings=[],[]

    def node(name,parent,kind="node",rect=(0,0,320,180),**values):
        x,y,w,h=rect
        nodes.append(dict(name=name,parent=parent,kind=kind,x=x,y=y,width=w,height=h,
                          pivotX=0,pivotY=1,**values))
        return name

    def bind(field,names,component):
        array=isinstance(names,list)
        bindings.append(dict(field=field,names=names if array else [names],component=component,array=array))

    def text(name,parent,rect,value="",**values):
        return node(name,parent,"text",rect,text=value,font="fnt_phosphor",**values)

    root=node("ProfileOverlay","@menu",active=False)
    bind("view",root,"go")
    window=node("ProfileWindow",root,rect=(-280,44,280,127))
    bind("window",window,"rect")
    node("ProfileBacking",window,"raw",(0,0,280,127),texture="sp_statprofile")
    bind("backing","ProfileBacking","raw")
    overview=node("ProfileOverview",window,rect=(0,0,280,127))
    bind("overview",overview,"go")
    text("ProfileName",overview,(4,7,122,10),"A",align=1,color=[0,0,0,1])
    bind("nameLabel","ProfileName","text")
    node("ProfileTitleIcon",overview,"raw",(129,6,145,11),texture="title_basic",assetFolder="Rating")
    text("ProfileTitleLabel",overview,(129,5,145,14),"Initiate",align=4)
    bind("selectedTitle","ProfileTitleIcon","raw")
    bind("titleLabel","ProfileTitleLabel","text")
    node("ProfileClass",overview,"raw",(12,30,47,17),texture="sp_classes")
    node("ProfileRateBacking",overview,"raw",(71,30,47,17),texture="sp_rate1225_star",frame=5)
    node("ProfileRateStar",overview,"raw",(74,35,7,7),texture="sp_rate1225_star")
    text("ProfileRate",overview,(78,35,40,10),"0.000",align=2)
    for field,name,component in [("playerClass","ProfileClass","raw"),("rateBacking","ProfileRateBacking","raw"),
        ("rateStar","ProfileRateStar","raw"),("rateLabel","ProfileRate","text")]:
        bind(field,name,component)
    text("ProfileMoney",overview,(11,50,95,10),"0 / 10000",color=[1,0,1,1])
    text("ProfileBattery",overview,(11,60,95,10),"0 / 1000",color=[0,1,1,1])
    bind("money","ProfileMoney","text"); bind("battery","ProfileBattery","text")
    node("ProfileMoneyIcon",overview,"raw",(110,51,9,9),texture="sp_points")
    node("ProfileBatteryIcon",overview,"raw",(110,61,9,9),texture="sp_battery")
    for i in range(10):
        x=9+14*i if i < 8 else 93+14*(i-8)
        node("ProfileStory"+str(i),overview,"raw",(x,72 if i < 8 else 86,15,15),
             texture="sp_profile_newstoryindic",frame=i,active=False)
    bind("storyIndicators",["ProfileStory"+str(i) for i in range(10)],"raw")
    node("ProfileKey",overview,rect=(9,92,55,10),active=False)
    bind("keyView","ProfileKey","go")
    node("ProfileKeyIcon","ProfileKey","raw",(0,0,5,9),texture="sp_mirikey")
    text("ProfileKeyLabel","ProfileKey",(9,0,44,10),"0",color=[1,0,63/255,1])
    bind("keyLabel","ProfileKeyLabel","text")
    colors=[[0,1,0,1],[0,148/255,1,1],[1,0,0,1],[194/255,0,1,1]]
    for difficulty in range(4):
        for row,y in enumerate([30,40,60,70]):
            number=difficulty*4+row
            text("ProfileStatistic"+str(number),overview,(122+39*difficulty,y,40,10),"0",
                 align=1,color=colors[difficulty])
    bind("statistics",["ProfileStatistic"+str(i) for i in range(16)],"text")
    text("ProfileCompletion",overview,(120,82,150,10),"Completion: 0.00%",align=2)
    text("ProfileCompletionParts",overview,(120,94,150,10),"0.00+0.00%",align=2)
    bind("completion","ProfileCompletion","text"); bind("completionParts","ProfileCompletionParts","text")
    for i,value in enumerate(["Achievements","Titles"]):
        node("ProfileTab"+str(i),overview,"button",(3+137*i,109,136,15),
             color=[1,1,1,1] if i == 0 else [0,0,0,0])
        text("ProfileTabLabel"+str(i),"ProfileTab"+str(i),(0,3,136,10),value,align=1,
             color=[0,0,0,1] if i == 0 else [1,1,1,1])
    bind("tabs",["ProfileTab0","ProfileTab1"],"image")
    bind("tabButtons",["ProfileTab0","ProfileTab1"],"button")
    achievements=node("ProfileAchievements",window,"mask",(0,3,280,121),active=False)
    bind("achievementsView",achievements,"go")
    for i,entry in enumerate(data["achievements"]):
        row=node("ProfileAchievement"+str(i),achievements,rect=(23,0+25*i,274,20))
        node("ProfileAchievementIcon"+str(i),row,"raw",(0,0,20,20),texture="sp_achievements",frame=i)
        text("ProfileAchievementName"+str(i),row,(25,0,249,10),entry["name"],color=[1,1,0,1])
        text("ProfileAchievementDescription"+str(i),row,(25,10,249,10),entry["description"])
        node("ProfileAchievementDim"+str(i),row,"image",(25,0,249,20),color=[0,0,0,.4])
    for field,prefix,component in [("achievementRows","ProfileAchievement","rect"),
        ("achievementIcons","ProfileAchievementIcon","raw"),("achievementNames","ProfileAchievementName","text"),
        ("achievementDescriptions","ProfileAchievementDescription","text"),("achievementDim","ProfileAchievementDim","image")]:
        bind(field,[prefix+str(i) for i in range(len(data["achievements"]))],component)
    titles_view=node("ProfileTitles",window,rect=(0,0,280,127),active=False)
    bind("titlesView",titles_view,"go")
    node("ProfileTitleClip",titles_view,"mask",(3,0,274,40))
    for i,entry in enumerate(titles):
        row=node("ProfileTitle"+str(i),"ProfileTitleClip","mask",rect=(62+160*i,13,149,15))
        node("ProfileTitleBorder"+str(i),row,"raw",(0,0,149,15),texture="sp_title")
        node("ProfileTitleImage"+str(i),row,"raw",(2,2,145,11),texture=entry["sprite"],assetFolder="Rating")
        text("ProfileTitleName"+str(i),row,(2,1,145,14),entry["name"] if entry["drawName"] else "",align=4)
        node("ProfileTitleButton"+str(i),row,"button",(0,0,149,15),color=[0,0,0,0])
    for field,prefix,component in [("titleRows","ProfileTitle","rect"),("titleIcons","ProfileTitleImage","raw"),
        ("titleNames","ProfileTitleName","text"),("titleButtons","ProfileTitleButton","button")]:
        bind(field,[prefix+str(i) for i in range(len(titles))],component)
    text("ProfileSelectedTitleName",titles_view,(63,60,154,10),"Initiate",align=1,color=[0,0,0,1])
    text("ProfileSelectedTitleDescription",titles_view,(65,71,150,48),"",align=4)
    bind("titleName","ProfileSelectedTitleName","text"); bind("titleDescription","ProfileSelectedTitleDescription","text")
    for name,label,rect in [("Back","<",(0,0,18,14)),("Previous","<",(2,94,16,20)),
        ("Next",">",(282,94,16,20)),("Up","^",(302,50,16,20)),("Down","v",(302,140,16,20))]:
        node("Profile"+name,root,"button",rect,color=[0,0,0,0])
        text("Profile"+name+"Label","Profile"+name,(0,0,rect[2],rect[3]),label,align=4)
        bind(name.lower(),"Profile"+name,"button")
    node("ProfileEffects","@controller","audio",(0,0,0,0))
    bind("effects","ProfileEffects",82)
    return dict(nodes=nodes,bindings=bindings)


def main():
    target=PROJECT/"Assets/Original/Profile"
    target.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Profile").glob("*.png"):
        copied=target/image.name; shutil.copyfile(image,copied)
        meta=pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident=hashlib.md5(("vivid-profile/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+"\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  textureType: 0\n",encoding="utf-8")
    spec=layout()
    (PROJECT/"Assets/StreamingAssets/Profile/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    config=dict(firstId=9600000000,assetFolder="Profile",script=CONTROLLER,binding="profile",
        standalone="Profile",root="ProfileOverlay",parents={"@menu":"mainMenu"},fields={
            "backgrounds":[ref(2800000,guid(target/f"sp_statprofile_{i}.png")) for i in range(3)],
            "ratingFonts":[ref(11400000,guid(PROJECT/f"Assets/Original/sp_rate1225_{i}.asset"),2) for i in range(13)]
        })
    report=[author(path,spec,config) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/profile-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
