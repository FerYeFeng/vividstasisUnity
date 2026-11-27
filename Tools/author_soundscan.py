"""Author original Soundscan map, route, exchange and medal panels as serialized uGUI."""
import json
from author_worldcross import PROJECT, author, guid, ref


def layout():
    nodes, bindings = [], []
    sprites = {item["name"]:item for item in json.loads((PROJECT/"Assets/StreamingAssets/Soundscan/sprites.json").read_text())["sprites"]}
    library = json.loads((PROJECT/"Assets/StreamingAssets/Soundscan/soundscan.json").read_text())
    def node(name,parent,kind="node",rect=(0,0,320,180),**kw):
        x,y,w,h=rect
        nodes.append(dict(name=name,parent=parent,kind=kind,x=x,y=y,width=w,height=h,pivotX=0,pivotY=1,**kw))
        return name
    def bind(field,names,component):
        bindings.append(dict(field=field,names=names if isinstance(names,list) else [names],
                             component=component,array=isinstance(names,list)))
    def text(name,parent,rect,value="",**kw):
        return node(name,parent,"text",rect,text=value,font="fnt_phosphor",**kw)
    def sprite(name,parent,texture,x=0,y=0,frame=0,**kw):
        info=sprites[texture]
        return node(name,parent,"raw",(x-info["x"],y-info["y"],info["width"],info["height"]),texture=texture,frame=frame,**kw)
    root=node("Soundscan","@root","mask",active=False); bind("view",root,"go")
    node("SoundscanBackground",root,"raw")
    maps=node("SoundscanMaps",root,"group"); bind("mapsView",maps,"go"); bind("mapOpacity",maps,225)
    content=node("SoundscanMapContent",maps); bind("mapContent",content,"rect")
    count=len(library["order"])+4
    for i in range(count):
        row=node("SoundscanMap"+str(i),content,rect=(5,75+30*i,162,29))
        sprite("SoundscanMapImage"+str(i),row,"sp_soundscan_map" if i<len(library["order"]) else "sp_soundscan_fakemap",
               frame=0 if i<len(library["order"]) else i-len(library["order"]))
        if i<len(library["order"]):
            text("SoundscanMapName"+str(i),row,(4,4,154,10),color=[0,0,0,1])
        text("SoundscanMapProgress"+str(i),row,(4,17 if i<len(library["order"]) else 16,154,10),
             align=0 if i<len(library["order"]) else 1)
        node("SoundscanMapButton"+str(i),row,"button",(0,0,162,29),color=[0,0,0,0])
    for field,prefix,component in [("mapRows","SoundscanMap","rect"),("mapImages","SoundscanMapImage","raw"),
                                  ("mapProgress","SoundscanMapProgress","text"),("mapButtons","SoundscanMapButton","button")]:
        bind(field,[prefix+str(i) for i in range(count)],component)
    bind("mapNames",["SoundscanMapName"+str(i) for i in range(len(library["order"]))],"text")
    info=node("SoundscanInfo",maps,rect=(172,5,143,170))
    sprite("SoundscanInfoPanel",info,"sp_soundscan_infopanel"); bind("infoPanel","SoundscanInfoPanel","raw")
    text("SoundscanInfoTitle",info,(3,8,137,16),align=4,color=[0,0,0,1]); bind("infoTitle","SoundscanInfoTitle","text")
    text("SoundscanInfoDescription",info,(3,29,137,92),align=1); bind("infoDescription","SoundscanInfoDescription","text")
    for i in range(10):
        sprite("SoundscanRewardIcon"+str(i),info,"sp_soundscan_type_icons",7,43+10*i)
        text("SoundscanRewardName"+str(i),info,(18,43+10*i,94,10))
        text("SoundscanRewardCount"+str(i),info,(111,43+10*i,25,10),align=2)
    for field,prefix,component in [("rewardIcons","SoundscanRewardIcon","raw"),("rewardNames","SoundscanRewardName","text"),
                                  ("rewardCounts","SoundscanRewardCount","text")]:
        bind(field,[prefix+str(i) for i in range(10)],component)
    routes=node("SoundscanRoutes",root,active=False); bind("routesView",routes,"go")
    routecontent=node("SoundscanRouteContent",routes); bind("routeContent",routecontent,"rect")
    sprite("SoundscanRouteDifficulty",routecontent,"sp_pyro_difficultysel",66,3); bind("difficulty","SoundscanRouteDifficulty","raw")
    for name,x in [("SoundscanPreviousDifficulty",66),("SoundscanNextDifficulty",120)]:
        node(name,routecontent,"button",(x,3,14,23),color=[0,0,0,0])
    bind("previousDifficulty","SoundscanPreviousDifficulty","button"); bind("nextDifficulty","SoundscanNextDifficulty","button")
    node("SoundscanReroll",routecontent,"button",(135,8,176,12),color=[0,0,0,1]); bind("reroll","SoundscanReroll","button")
    text("SoundscanTickets","SoundscanReroll",(0,0,176,12),align=1); bind("tickets","SoundscanTickets","text")
    for i in range(3):
        button=node("SoundscanRoute"+str(i),routecontent,"button",(23+92*i,29,90,120))
        node("SoundscanRouteJacket"+str(i),button,"raw",(2,2,86,116))
        sprite("SoundscanRouteHeader"+str(i),button,"sp_soundscan_paths",1,1,frame=i)
        text("SoundscanRouteTitle"+str(i),button,(3,24,84,28),align=4,color=[0,0,0,1])
        text("SoundscanRouteLevel"+str(i),button,(3,55,84,10),align=1,color=[0,.5,1,1])
        text("SoundscanRouteDescription"+str(i),button,(3,78,84,28),align=4,color=[0,0,0,1])
        text("SoundscanRouteMultiplier"+str(i),button,(3,109,84,10),align=1,color=[0,1,1,1])
    for field,prefix,component in [("routeButtons","SoundscanRoute","button"),("routeBackings","SoundscanRoute","image"),
        ("routeJackets","SoundscanRouteJacket","raw"),("routeHeaders","SoundscanRouteHeader","raw"),
        ("routeTitles","SoundscanRouteTitle","text"),("routeLevels","SoundscanRouteLevel","text"),
        ("routeDescriptions","SoundscanRouteDescription","text"),("routeMultipliers","SoundscanRouteMultiplier","text")]:
        bind(field,[prefix+str(i) for i in range(3)],component)
    sprite("SoundscanRouteDetails",routecontent,"sp_soundscan_mapdetails",0,153)
    text("SoundscanRouteProgress",routecontent,(3,160,314,12),align=1); bind("routeProgress","SoundscanRouteProgress","text")
    node("SoundscanRouteBack",routecontent,"button",(2,2,24,18),color=[0,0,0,0])
    text("SoundscanRouteBackLabel","SoundscanRouteBack",(0,0,24,18),"<",align=4)
    bind("routeBack","SoundscanRouteBack","button")
    exchange=node("SoundscanExchange",root,active=False); bind("exchangeView",exchange,"go")
    sprite("SoundscanTori",exchange,"sp_tori")
    nodes[-1].update(x=70-1622*.0462,y=145-3174*.0462,width=3072*.0462,height=4096*.0462)
    for i,(y,cost,quantity) in enumerate(zip([45,55,65,75,97,107,117,139],[500,1200,2000,3200,100,250,400,444],[1,3,5,10,1,3,5,1])):
        node("SoundscanExchangeButton"+str(i),exchange,"button",(118,y,185,10),color=[0,0,0,1])
        text("SoundscanExchangeLabel"+str(i),"SoundscanExchangeButton"+str(i),(0,0,185,10),
             str(quantity)+" "+("Boost Ticket" if i<4 else "Reroll Ticket" if i<7 else "Arcade Ticket")+"  "+str(cost)+"P")
    bind("exchangeButtons",["SoundscanExchangeButton"+str(i) for i in range(8)],"button")
    sprite("SoundscanShopCursor",exchange,"sp_soundscan_shop_cursor",109,45); bind("shopCursor","SoundscanShopCursor","raw")
    text("SoundscanCurrency",exchange,(220,5,95,10),align=2,color=[1,0,1,1]); bind("currency","SoundscanCurrency","text")
    medal=node("SoundscanMedals",root,active=False); bind("medalsView",medal,"go")
    node("SoundscanMedalWindow",medal,"image",(41,47,238,85),color=[0,0,0,1])
    for i in range(3):
        text("SoundscanUpgradeLabel"+str(i),medal,(44,49+21*i,227,10))
        node("SoundscanUpgradeTrack"+str(i),medal,"image",(52,60+21*i,219,7),color=[18/255,96/255,73/255,1])
        node("SoundscanUpgradeBar"+str(i),medal,"image",(52,60+21*i,0,7),color=[40/255,220/255,167/255,1])
        node("SoundscanUpgradeButton"+str(i),medal,"button",(44,49+21*i,227,20),color=[0,0,0,0])
    text("SoundscanMedalCount",medal,(51,111,220,9)); bind("medals","SoundscanMedalCount","text")
    text("SoundscanRespec",medal,(51,120,220,9),color=[1,0,1,1]); bind("respec","SoundscanRespec","text")
    node("SoundscanUpgradeButton3",medal,"button",(44,119,227,12),color=[0,0,0,0])
    bind("upgradeButtons",["SoundscanUpgradeButton"+str(i) for i in range(4)],"button")
    bind("upgradeLabels",["SoundscanUpgradeLabel"+str(i) for i in range(3)],"text")
    bind("upgradeBars",["SoundscanUpgradeBar"+str(i) for i in range(3)],"image")
    node("SoundscanBack",root,"button",(0,163,20,17),color=[0,0,0,0])
    text("SoundscanBackLabel","SoundscanBack",(0,0,20,17),"<",align=4); bind("back","SoundscanBack","button")
    for field in ["music","effects"]:
        node("SoundscanAudio"+field,"@controller","audio",(0,0,0,0)); bind(field,"SoundscanAudio"+field,82)
    return dict(nodes=nodes,bindings=bindings)


if __name__=="__main__":
    spec=layout()
    (PROJECT/"Assets/StreamingAssets/Soundscan/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    # Clone a serialized background component and replace every object/shader binding.
    config=dict(firstId=9800000000,assetFolder="Soundscan",script=guid(PROJECT/"Assets/Scripts/OriginalSoundscan.cs"),
                binding="soundscan",standalone="Soundscan",root="Soundscan",
                behaviours=[dict(node="Soundscan",script=guid(PROJECT/"Assets/Scripts/SoundscanBackground.cs"),
                    objects=dict(display=("SoundscanBackground","raw")),assets={
                        field:ref(4800000,guid(PROJECT/("Assets/Shaders/Original/"+name+".shader"))) for field,name in [
                            ("boxesShader","_filter_boxes_shader"),("stripesShader","_filter_stripes_shader"),
                            ("contrastShader","_filter_contrast_shader"),("colourShader","_filter_colourise_shader")]
                    })])
    reports=[author(path,spec,config) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/soundscan-authoring.json").write_text(json.dumps(reports,indent=2),encoding="utf-8")
    print(json.dumps(reports))
