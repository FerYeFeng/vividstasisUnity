"""Author original course selection, options, gauge and result controls offline."""
import hashlib
import json
import pathlib
import shutil
from PIL import Image
from author_worldcross import PROJECT, author, yaml

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd102"


def layout():
    nodes, bindings = [], []
    sprites = {sprite["name"]: sprite for sprite in json.loads(
        (PROJECT/"Assets/StreamingAssets/Courses/sprites.json").read_text())["sprites"]}

    def node(name, parent, kind="node", rect=(0, 0, 320, 180), **values):
        x, y, width, height = rect
        nodes.append(dict(name=name, parent=parent, kind=kind, x=x, y=y, width=width, height=height,
                          pivotX=0, pivotY=1, **values))
        return name

    def bind(field, names, component):
        array = isinstance(names, list)
        bindings.append(dict(field=field, names=names if array else [names], component=component, array=array))

    def text(name, parent, rect, value="", **values):
        return node(name, parent, "text", rect, text=value, font="fnt_phosphor", **values)

    def sprite(name, parent, texture, x=0, y=0, width=None, height=None, frame=0, **values):
        entry = sprites.get(texture)
        if entry:
            width = width or entry["width"]
            height = height or entry["height"]
            x -= entry["x"]
            y -= entry["y"]
        return node(name, parent, "raw", (x,y,width,height), texture=texture, frame=frame, **values)

    root = node("Courses", "@root", "image", color=[0,0,0,1], active=False)
    bind("view", root, "go")
    for i in range(2):
        sprite("CourseBackground"+str(i),root,"sp_raingrad",width=320,height=180)
    bind("backgrounds",["CourseBackground"+str(i) for i in range(2)],"raw")
    clip = node("CourseCardsClip",root,"mask",(0,19,320,118))
    for i in range(24):
        card = node("CourseCard"+str(i),clip,"group",(58,51+50*i,200,47))
        sprite("CourseCardImage"+str(i),card,"sp_courseselect_course")
        node("CourseCardButton"+str(i),card,"button",(0,0,200,47),color=[0,0,0,0])
        text("CourseCardName"+str(i),card,(2,7,200,10),align=1)
        text("CourseCardScore"+str(i),card,(114,28,80,10),align=1)
        text("CourseCardGrade"+str(i),card,(6,7,40,10),align=1)
        for j in range(4):
            node("CourseJacket"+str(i*4+j),card,"raw",(9+27*j,24,18,18))
    for field,prefix,component in [
        ("cards","CourseCard","rect"),("cardOpacity","CourseCard",225),("cardButtons","CourseCardButton","button"),
        ("cardImages","CourseCardImage","raw"),("cardNames","CourseCardName","text"),
        ("cardScores","CourseCardScore","text"),("cardGrades","CourseCardGrade","text")]:
        bind(field,[prefix+str(i) for i in range(24)],component)
    bind("jackets",["CourseJacket"+str(i) for i in range(96)],"raw")
    sprite("CourseTopFrame",root,"sp_courseselect_top")
    text("CourseTitle",root,(5,5,130,10))
    text("CourseHigh",root,(135,5,86,10),align=2)
    bind("title","CourseTitle","text"); bind("high","CourseHigh","text")
    for i in range(4):
        text("CourseTrack"+str(i),root,(3,140+i*10,200,10))
        text("CourseDifficulty"+str(i),root,(203,139+i*10,115,10),align=2)
    bind("trackNames",["CourseTrack"+str(i) for i in range(4)],"text")
    bind("trackDifficulties",["CourseDifficulty"+str(i) for i in range(4)],"text")
    for i,label in enumerate(["Course Life","Regen/Song"]):
        text("CourseLifeLabel"+str(i),root,(135,140+i*10,83,10),label)
    text("CourseLife",root,(218,140,25,10),align=2)
    text("CourseRegen",root,(218,150,25,10),align=2)
    bind("lifeLabels",["CourseLifeLabel"+str(i) for i in range(2)],"text")
    bind("life","CourseLife","text"); bind("regen","CourseRegen","text")
    for i,(label,color) in enumerate([("CRITICAL",[1,.85,0,1]),("GREAT",[0,1,1,1]),
                                     ("GOOD",[0,.58,1,1]),("FAILED",[1,0,0,1])]):
        text("CourseLossLabel"+str(i),root,(250,139+i*10,58,10),label,color=color)
        text("CourseLoss"+str(i),root,(299,140+i*10,19,10),align=2)
    bind("lossLabels",["CourseLossLabel"+str(i) for i in range(4)],"text")
    bind("losses",["CourseLoss"+str(i) for i in range(4)],"text")
    node("CourseBack",root,"button",(1,20,18,15),color=[0,0,0,0])
    text("CourseBackLabel","CourseBack",(0,0,18,15),"<",align=4)
    node("CourseRegularTab",root,"button",(0,36,18,100),color=[0,0,0,0])
    node("CourseHorizonTab",root,"button",(302,20,18,116),color=[0,0,0,0])
    bind("back","CourseBack","button"); bind("regularTab","CourseRegularTab","button"); bind("horizonTab","CourseHorizonTab","button")
    rating = node("CourseRating",root,rect=(225,0,95,19))
    sprite("CourseRatingBox",rating,"sp_ratingBoxClasses",0,0,95,19,assetFolder="")
    sprite("CourseClassImage",rating,"sp_classes",1,1,46,17,assetFolder="")
    sprite("CourseRatingBacking",rating,"sp_rate1225_star",48,2,45,15,5,assetFolder="")
    sprite("CourseRatingStar",rating,"sp_rate1225_star",50,6,7,7,assetFolder="")
    text("CourseRatingValue",rating,(50,6,43,9),"0.000",align=2)
    options = node("CourseOptions",root,"node",active=False)
    bind("options",options,"go")
    panel = node("CourseOptionPanel",options,"image",(320,27,112,123),color=[0,0,0,1])
    bind("optionPanel",panel,"rect")
    mask = node("CourseOptionsClip",panel,"mask",(1,1,110,121))
    content = node("CourseOptionContent",mask,"image",(0,0,110,125))
    bind("optionContent",content,"rect")
    for i,label in enumerate(["Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost Type"]):
        row = node("CourseOption"+str(i),content,"button",(0,i*22,110,22),color=[0,0,0,0])
        node("CourseValueBar"+str(i),row,"image",(0,11,110,10),color=[0,0,0,1])
        text("CourseOptionLabel"+str(i),row,(0,0,110,10),label,align=1,color=[0,0,0,1])
        text("CourseOptionValue"+str(i),row,(0,12,110,10),align=1)
        node("CourseDecrease"+str(i),row,"button",(0,11,12,10),color=[0,0,0,0])
        node("CourseIncrease"+str(i),row,"button",(98,11,12,10),color=[0,0,0,0])
    for field,prefix,component in [("optionButtons","CourseOption","button"),("decrease","CourseDecrease","button"),
        ("increase","CourseIncrease","button"),("optionLabels","CourseOptionLabel","text"),("optionValues","CourseOptionValue","text")]:
        bind(field,[prefix+str(i) for i in range(5)],component)
    sprite("CourseOptionCursor",content,"sp_songconfirm_arrows",2,12,106,10,assetFolder="")
    bind("optionCursor","CourseOptionCursor","raw")
    node("CourseConfirm",content,"button",(0,110,110,15),color=[0,0,0,0])
    text("CourseBeginLabel","CourseConfirm",(0,1,110,12),"BEGIN SONG",align=1,color=[0,0,0,1])
    node("CourseCancel",options,"button",(1,20,18,15),color=[0,0,0,0])
    text("CourseCancelLabel","CourseCancel",(0,0,18,15),"<",align=4)
    bind("beginLabel","CourseBeginLabel","text"); bind("confirm","CourseConfirm","button"); bind("cancel","CourseCancel","button")
    hud = node("CourseHud","@gameplay","node",active=False)
    bind("hud",hud,"go")
    sprite("CourseGaugeOuter",hud,"sp_challengegauge_outer",209,58,frame=0)
    sprite("CourseGaugeInner",hud,"sp_challengegauge_inner",211,160,frame=0)
    # Bottom anchor makes the gauge rise from the same source origin at y=160.
    nodes[-1]["y"] = 160
    nodes[-1]["pivotY"] = 0
    sprite("CourseGaugeType",hud,"sp_challengegauge_types",226,97,frame=5)
    text("CourseHealth",hud,(201,49,32,10),"100",align=1)
    bind("gaugeInner","CourseGaugeInner","raw"); bind("health","CourseHealth","text")
    failed = node("CourseFailed","@gameplay","node",active=False)
    sprite("CourseFailedTint",failed,"sp_lifedepleted_tint")
    sprite("CourseFailedLabel",failed,"sp_lifedepleted",160,90)
    nodes[-1].update(x=160,y=90,pivotX=85/171,pivotY=.5)
    bind("failed",failed,"go"); bind("failedLabel","CourseFailedLabel","rect")
    controls = node("CourseResultControls","@results","node",active=False)
    bind("resultControls",controls,"go")
    for name,x,value in [("CoursePreviousResult",112,"<"),("CourseNextResult",188,">")]:
        node(name,controls,"button",(x,20,20,15),color=[0,0,0,0])
        text(name+"Label",name,(0,0,20,15),value,align=4)
    text("CourseResultPage",controls,(132,22,56,12),"1/4",align=1)
    bind("previousResult","CoursePreviousResult","button"); bind("nextResult","CourseNextResult","button")
    bind("resultPage","CourseResultPage","text")
    summary = node("CourseSummary",controls,"node",rect=(4,49,104,127),active=False)
    sprite("CourseSummaryFrame",summary,"sp_2023res_coursesummarywindow")
    for i in range(4):
        text("CourseSummaryTitle"+str(i),summary,(2,4+31*i,100,17),align=4)
        text("CourseSummaryScore"+str(i),summary,(2,23+31*i,100,10),align=1)
        node("CourseSummaryLine"+str(i),summary,"image",(2,32+31*i,100,1))
    bind("summary",summary,"go")
    bind("summaryTitles",["CourseSummaryTitle"+str(i) for i in range(4)],"text")
    bind("summaryScores",["CourseSummaryScore"+str(i) for i in range(4)],"text")
    node("CourseAudio","@controller","audio",(0,0,0,0))
    bind("music","CourseAudio",82)
    node("CourseTransitionProgress","@transition","transition",(3,111,100,20))
    return dict(nodes=nodes,bindings=bindings)


def main():
    target = PROJECT/"Assets/Original/Courses"
    target.mkdir(exist_ok=True)
    for image in (PROJECT/"Assets/StreamingAssets/Courses").glob("*.png"):
        copied = target/image.name
        shutil.copyfile(image,copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident = hashlib.md5(("vivid-courses/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+"\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    serializedVersion: 2\n    filterMode: 0\n    aniso: 1\n    wrapU: 0\n    wrapV: 0\n    wrapW: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  alphaIsTransparency: 1\n  textureType: 0\n",encoding="utf-8")
    font = PROJECT/"Assets/Original/fnt_superstar"
    atlas_guid = "71fcb4bd914b475ba57d65b9122bd105"
    pathlib.Path(str(font)+".png.meta").write_text("fileFormatVersion: 2\nguid: "+atlas_guid+
        "\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  textureType: 0\n",encoding="utf-8")
    glyphs = []
    for line in pathlib.Path(str(font)+".csv").read_text().splitlines()[1:]:
        values = [int(value) for value in line.split(";")]
        glyphs.append(dict(zip(["character","x","y","width","height","advance","offset"],values)))
    face = dict(m_ObjectHideFlags=0,m_CorrespondingSourceObject={"fileID":0},m_PrefabInstance={"fileID":0},
        m_PrefabAsset={"fileID":0},m_GameObject={"fileID":0},m_Enabled=1,m_EditorHideFlags=0,
        m_Script={"fileID":11500000,"guid":"407456bb4fae84045a29343e0836c010","type":3},m_Name="fnt_superstar",
        m_EditorClassIdentifier="",atlas={"fileID":2800000,"guid":atlas_guid,"type":3},
        glyphs=glyphs,lineHeight=10,verticalOffset=0)
    pathlib.Path(str(font)+".asset").write_text("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\n"+
        yaml.safe_dump({"MonoBehaviour":face},sort_keys=False),encoding="utf-8")
    pathlib.Path(str(font)+".asset.meta").write_text("fileFormatVersion: 2\nguid: 71fcb4bd914b475ba57d65b9122bd106\n",encoding="utf-8")
    spec = layout()
    (PROJECT/"Assets/StreamingAssets/Courses/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    scene = PROJECT/"Assets/Scenes/Courses.unity"
    if not scene.exists():
        shutil.copyfile(PROJECT/"Assets/Scenes/Main.unity",scene)
        pathlib.Path(str(scene)+".meta").write_text("fileFormatVersion: 2\nguid: 71fcb4bd914b475ba57d65b9122bd107\nDefaultImporter:\n  externalObjects: {}\n",encoding="utf-8")
    config = dict(firstId=9200000000,assetFolder="Courses",script=CONTROLLER,binding="courses",
        standalone="Courses",startup="startAtCourses",root="Courses",
        parents={"@results":"results","@transition":"songTransition"},
        extraBindings={"songTransition":{"courseProgress":("CourseTransitionProgress","transition")}},
        clones=[dict(node="CourseRating",guid="3b6c0031a1a54244a90cc8605dbb4c13",fields={
            "classImage":("CourseClassImage","raw"),"ratingBacking":("CourseRatingBacking","raw"),
            "star":("CourseRatingStar","raw"),"value":("CourseRatingValue","text")})])
    report = [author(path,spec,config) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]
    (PROJECT/"Verification/course-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
