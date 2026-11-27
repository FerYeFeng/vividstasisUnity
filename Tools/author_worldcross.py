"""Author editable Worldcross uGUI into existing scenes without starting Unity."""
import argparse
import copy
import hashlib
import json
import pathlib
import re
import shutil
import sys
from functools import lru_cache
from normalize_empty_ui_text import normalize_empty_ui_text

sys.path.insert(0, r"E:\Documents\Codex\2026-10-12\ban\work\offline-check\deps")
import yaml


def unity_dictionary(dumper, value):
    node = dumper.represent_dict(value)
    if "fileID" in value and set(value) <= {"fileID", "guid", "type"}:
        node.flow_style = True
    return node


for dumper in (yaml.SafeDumper, getattr(yaml, "CSafeDumper", yaml.SafeDumper)):
    dumper.add_representer(dict, unity_dictionary)

PROJECT = pathlib.Path(__file__).resolve().parents[1]
GUIDS = {
    "worldcross": "71fcb4bd914b475ba57d65b9122bd003",
    "background": "71fcb4bd914b475ba57d65b9122bd004",
    "tile": "71fcb4bd914b475ba57d65b9122bd005",
    "text": "ba85265cfe67e344c81faa3f9cd8adc9",
}


@lru_cache(maxsize=None)
def guid(path):
    return re.search(r"^guid: (\w+)", pathlib.Path(str(path) + ".meta").read_text(), re.M)[1]


def ref(ident=0, asset=None, kind=3):
    return {"fileID": ident, **({"guid": asset, "type": kind} if asset else {})}


def layout():
    nodes, bindings = [], {}
    def node(name, parent, kind, rect=(0, 0, 320, 180), **kw):
        nodes.append(dict(name=name, parent=parent, kind=kind, x=rect[0], y=rect[1],
                          width=rect[2], height=rect[3], **kw))
        return name
    def bind(field, names):
        bindings[field] = names if isinstance(names, list) else [names]
    def text(name, parent, rect, value="", font="fnt_phosphor", align=0, **kw):
        return node(name, parent, "text", rect, text=value, font=font, align=align, **kw)
    def image(name, parent, sprite, x=0, y=0, width=None, height=None, frame=0):
        sizes = json.loads((PROJECT / "Assets/StreamingAssets/Worldcross/sprites.json").read_text())["sprites"]
        size = next(s for s in sizes if s["name"] == sprite)
        return node(name, parent, "raw", (x, y, width or size["width"], height or size["height"]), texture=sprite, frame=frame)
    root = node("Worldcross", "@root", "node", active=False)
    bind("view", root)
    for i in range(5):
        node("Background" + str(i), root, "raw")
    landing = node("Landing", root, "node")
    lobby = node("Lobby", root, "node", active=False)
    waiting = node("Waiting", root, "image", color=[0, 0, 0, 1], active=False)
    for field, name in [("landing", landing), ("lobby", lobby), ("waiting", waiting)]:
        bind(field, name)
    for i, value in enumerate(["Host Lobby", "Paste Code", "Join Lobby"]):
        outer = node("LandingBorder" + str(i), landing, "image", (105, 51 + 30 * i, 111, 20))
        node("LandingButton" + str(i), outer, "button", (1, 1, 109, 18), color=[1, 1, 1, 1] if i == 0 else [0, 0, 0, 1])
        text("LandingLabel" + str(i), outer, (1, 1, 109, 18), value, align=4, color=[0, 0, 0, 1] if i == 0 else [1, 1, 1, 1])
    for field, prefix in [("landingButtons", "LandingButton"), ("landingFills", "LandingButton"), ("landingLabels", "LandingLabel")]:
        bind(field, [prefix + str(i) for i in range(3)])
    image("CodeBox", landing, "sp_multiplayer_entercode", 135, 135)
    bind("codeBox", "CodeBox")
    node("CodeSubmit", "CodeBox", "button", (0, 0, 50, 11), color=[0, 0, 0, 0])
    bind("codeSubmit", "CodeSubmit")
    text("CodeInput", "CodeBox", (0, 1, 50, 10), "", align=1)
    bind("codeInput", "CodeInput")
    image("MenuPanel", lobby, "sp_wc_newlobby_menu")
    node("MenuClip", lobby, "mask", (0, 0, 177, 25))
    for i in range(5):
        node("MenuButton" + str(i), "MenuClip", "button", (54 + i * 70, 2, 70, 19), color=[1, 1, 1, 0])
        text("MenuLabel" + str(i), "MenuButton" + str(i), (0, 4, 70, 12), "", align=1)
    bind("menuButtons", ["MenuButton" + str(i) for i in range(5)])
    bind("menuLabels", ["MenuLabel" + str(i) for i in range(5)])
    node("MemberClip", lobby, "mask", (0, 25, 177, 145))
    node("MemberScroll", "MemberClip", "node", (0, -25, 177, 305))
    bind("membersRoot", "MemberScroll")
    for i in range(8):
        row = image("Member" + str(i), "MemberScroll", "sp_wc_player", 15, 25 + i * 35)
        node("Avatar" + str(i), row, "raw", (5, 5, 23, 23), color=[0, 0, 0, 0])
        image("MemberSticker" + str(i), row, "sp_wc_stickers", -1.5, 4.5, 23, 23)
        # Center the sticker around original draw coordinates (25, by + 16).
        nodes[-1]["pivotX"], nodes[-1]["pivotY"] = 1, .5
        nodes[-1]["x"], nodes[-1]["y"] = 10, 16
        text("MemberName" + str(i), row, (32, 3, 112, 10), font="fnt_monacovs")
        text("MemberClass" + str(i), row, (32, 12, 75, 10))
        text("MemberRating" + str(i), row, (32, 21, 60, 10))
        text("MemberScore" + str(i), row, (90, 21, 53, 10), align=2)
        text("MemberFlag" + str(i), row, (108, 12, 35, 10), align=2)
    for field, prefix in [("memberRows", "Member"), ("avatars", "Avatar"), ("memberStickers", "MemberSticker"),
                          ("memberNames", "MemberName"), ("memberClasses", "MemberClass"), ("memberRatings", "MemberRating"),
                          ("memberScores", "MemberScore"), ("memberFlags", "MemberFlag")]:
        bind(field, [prefix + str(i) for i in range(8)])
    # Original mask/decoration is drawn over member rows and scrolling menu text.
    image("LobbyFrame", lobby, "sp_multiplayer_newlobby")
    for i, (label, y) in enumerate([("Previous Song", 4), ("Next Song", 40), ("Previous Winner", 76)]):
        text("Heading" + str(i), lobby, (188, y-1, 124, 10), label, font="fnt_monacovs", align=1)
    for i, y in enumerate([35, 71, 98]):
        image("Separator" + str(i), lobby, "sp_wc_line", 189, y)
    for field, y, height in [("previousTitle", 15, 20), ("nextTitle", 51, 20), ("winner", 87, 10), ("codeLabel", 105, 11)]:
        text(field, lobby, (188, y if field in ("previousTitle","nextTitle") else y-1, 124, height),
             font="fnt_monacovs" if field == "codeLabel" else "fnt_phosphor", align=1)
        bind(field, field)
    text("Countdown", lobby, (20, 1, 280, 12), align=1)
    bind("countdown", "Countdown")
    image("Stickers", lobby, "sp_wc_sticker_window", 177, 179)
    bind("stickers", "Stickers")
    image("StickerCursor", "Stickers", "sp_wc_stickercursor", 4, 4)
    bind("stickerCursor", "StickerCursor")
    for i in range(12):
        button = node("StickerButton" + str(i), "Stickers", "button", (5 + i % 6 * 23, 5 + i // 6 * 23, 20, 20), color=[0, 0, 0, 0])
        image("StickerImage" + str(i), button, "sp_wc_stickers", 0, 0, 20, 20, i)
    bind("stickerButtons", ["StickerButton" + str(i) for i in range(12)])
    node("EmotesButton", "Stickers", "button", (0, -12, 143, 16), color=[0, 0, 0, 0])
    text("StickerHint", "EmotesButton", (0, 4, 143, 12), "SHIFT: Emotes / Stickers", align=2, color=[1, 1, 0, 1])
    bind("emotes", "EmotesButton"); bind("stickerHint", "StickerHint")
    text("WaitingText", waiting, (10, 10, 300, 16), "Waiting for results...")
    bind("waitingText", "WaitingText")
    text("SteamPrefix", root, (2, 170, 100, 10), "Steamworks:")
    text("SteamStatus", root, (64, 170, 175, 10), "Disconnected")
    text("Error", root, (2, 154, 316, 14), "", align=1, color=[1, .3, .3, 1])
    bind("steamPrefix", "SteamPrefix"); bind("steamStatus", "SteamStatus"); bind("error", "Error")
    node("BackButton", root, "button", (296, 164, 22, 14), color=[0, 0, 0, 0])
    text("BackLabel", "BackButton", (0, 0, 22, 14), "<", align=4)
    bind("back", "BackButton")
    node("ReadyOverlay", root, "group", active=False)
    bind("readyOverlay", "ReadyOverlay"); bind("readyOpacity", "ReadyOverlay")
    for name,rect in [("Top",(0,0,320,18)),("Bottom",(0,163,320,17)),("Left",(0,18,2,145)),("Right",(316,18,4,145))]:
        node("ReadyVeil"+name, "ReadyOverlay", "image", rect, color=[1,1,1,.6])
    node("ReadySongBorder", "ReadyOverlay", "image", (3,19,207,68),color=[0,0,0,1])
    node("ReadyJacket", "ReadyOverlay", "raw", (5,21,205,65))
    bind("readyJacket", "ReadyJacket")
    # Original double song border surrounds a horizontal jacket crop.
    for name,rect in [("Top",(4,20,205,1)),("Bottom",(4,85,205,1)),("Left",(4,20,1,66)),("Right",(208,20,1,66))]:
        node("ReadySongLine"+name,"ReadyOverlay","image",rect)
    for name,y,label,color in [("Title",22,"Song",[1,.65,0,1]),("Artist",42,"Artist",[0,1,1,1]),("Designer",62,"Chart Designer",[1,0,1,1])]:
        text("Ready"+name+"Heading","ReadyOverlay",(7,y,199,10),label,color=color)
        text("Ready"+name,"ReadyOverlay",(7,y+10,199,10))
        bind({"Title":"readyTitle","Artist":"readyArtist","Designer":"readyDesigner"}[name],"Ready"+name)
    image("ReadyDifficultyFrame","ReadyOverlay","sp_songselect_newconfirm_difficulties",2,88)
    bind("readyDifficultyFrame","ReadyDifficultyFrame")
    for i in range(4):
        text("ReadyDifficulty"+str(i),"ReadyOverlay",(8,99+18*i,62,10))
        text("ReadyLevel"+str(i),"ReadyOverlay",(70,99+18*i,60,10))
        text("ReadyScore"+str(i),"ReadyOverlay",(133,99+18*i,72,10),align=2)
        text("ReadyGrade"+str(i),"ReadyOverlay",(104,99+18*i,28,10),align=2)
    for field,prefix in [("readyDifficulties","ReadyDifficulty"),("readyLevels","ReadyLevel"),("readyScores","ReadyScore"),("readyGrades","ReadyGrade")]:
        bind(field,[prefix+str(i) for i in range(4)])
    node("ReadyOptionsBorder","ReadyOverlay","image",(210,18,106,145),color=[0,0,0,1])
    node("ReadyOptionsClip","ReadyOptionsBorder","mask",(1,1,104,143))
    node("ReadyContent","ReadyOptionsClip","image",(0,0,106,183))
    bind("readyContent","ReadyContent")
    for i,label in enumerate(["Note Sounds","Top Display","Scroll Speed","Mirror Mode","Boost Type","Gauge Type"]):
        button = node("ReadyOption"+str(i),"ReadyContent","button",(0,22*i,104,22),color=[0,0,0,0])
        node("ReadyValueBar"+str(i),button,"image",(0,11,104,10),color=[0,0,0,1])
        text("ReadyLabel"+str(i),button,(0,0,104,10),label,align=1,color=[0,0,0,1])
        text("ReadyValue"+str(i),button,(0,12,104,10),align=1)
        node("ReadyDecrease"+str(i),button,"button",(0,11,12,10),color=[0,0,0,0])
        node("ReadyIncrease"+str(i),button,"button",(92,11,12,10),color=[0,0,0,0])
    for field,prefix in [("readyLabels","ReadyLabel"),("readyValues","ReadyValue"),("readyButtons","ReadyOption"),
                         ("readyDecrease","ReadyDecrease"),("readyIncrease","ReadyIncrease")]:
        bind(field,[prefix+str(i) for i in range(6)])
    image("ReadyCursor","ReadyContent","sp_songconfirm_arrows",2,12)
    bind("readyCursor","ReadyCursor")
    node("ReadyConfirm","ReadyContent","button",(0,132,104,15),color=[0,0,0,0])
    text("ReadyBegin","ReadyConfirm",(0,1,104,12),"BEGIN SONG",align=1,color=[0,0,0,1])
    bind("readyBegin","ReadyBegin"); bind("readyConfirm","ReadyConfirm")
    node("ReadyCancel","ReadyOverlay","button",(298,1,20,16),color=[0,0,0,0])
    text("ReadyCancelLabel","ReadyCancel",(0,0,20,16),"<",align=4,color=[0,0,0,1])
    bind("readyCancel","ReadyCancel")
    node("WorldcrossScoreHud","@gameplay","node",active=False)
    bind("scoreHud","WorldcrossScoreHud")
    for i in range(8):
        text("LiveName"+str(i),"WorldcrossScoreHud",(216,154-10*i,50,10),align=2)
        text("LiveScore"+str(i),"WorldcrossScoreHud",(266,154-10*i,50,10),align=2)
    bind("liveNames",["LiveName"+str(i) for i in range(8)])
    bind("liveScores",["LiveScore"+str(i) for i in range(8)])
    for field in ["realMusic", "mutedMusic"]:
        node(field, "@controller", "audio", (0, 0, 0, 0)); bind(field, field)
    return dict(nodes=nodes, bindings=[dict(field=key, names=value) for key, value in bindings.items()])


def parse_blocks(text):
    pattern = re.compile(r"^--- !u!(\d+) &(\d+).*\n", re.M)
    matches = list(pattern.finditer(text))
    return [(int(m[1]), int(m[2]), text[m.end():matches[i + 1].start() if i + 1 < len(matches) else len(text)])
            for i, m in enumerate(matches)]


def author(path, spec, config=None):
    config = config or {}
    original = path.read_text(encoding="utf-8")
    blocks = parse_blocks(original)
    # Re-running refreshes only this tool's generated objects, preserving all existing scene edits.
    generated_min = config.get("firstId", 9100000000)
    generated_max = generated_min + 1000000
    blocks = [b for b in blocks if not generated_min <= b[1] < generated_max]
    templates = {}
    objects = {}
    root_go = next(ident for kind, ident, body in blocks if kind == 1 and "m_Name: Original320x180\n" in body)
    for kind, ident, body in blocks:
        if kind == 224 and (f"m_GameObject: {{fileID: {root_go}}}" in body or f"m_GameObject:\n    fileID: {root_go}\n" in body):
            templates["root"] = ident
        if kind == 114 and GUIDS["text"] in body and "text" not in templates:
            templates["text"] = yaml.safe_load(body)["MonoBehaviour"]
        if kind == 114 and guid(PROJECT / "Assets/Scripts/SceneBindings.cs") in body:
            templates["bindings_id"] = ident
            objects["bindings"] = yaml.safe_load(body)["MonoBehaviour"]
        if kind == 114 and "  art:" in body and "  backgroundMusic:" in body:
            templates["art"] = yaml.safe_load(body)["MonoBehaviour"]["art"]
        if kind in (82, 222, 225) and kind not in templates:
            templates[kind] = yaml.safe_load(body)[{82: "AudioSource", 222: "CanvasRenderer",225:"CanvasGroup"}[kind]]
    assert "bindings" in objects and "root" in templates, path
    controller_go = objects["bindings"]["m_GameObject"]["fileID"]
    gameplay_go = objects["bindings"]["gameplay"]["fileID"]
    gameplay_data = next(yaml.safe_load(body)["GameObject"] for kind,ident,body in blocks if ident == gameplay_go)
    external_parents = {"@root":templates["root"],"@gameplay":gameplay_data["m_Component"][0]["component"]["fileID"]}
    for alias, field in config.get("parents", {}).items():
        ident = objects["bindings"][field]["fileID"]
        data = next(next(iter(yaml.safe_load(body).values())) for _, key, body in blocks if key == ident)
        if "m_GameObject" in data:
            data = next(yaml.safe_load(body)["GameObject"] for _, key, body in blocks if key == data["m_GameObject"]["fileID"])
        external_parents[alias] = data["m_Component"][0]["component"]["fileID"]
    package = PROJECT / "Library/PackageCache/com.unity.ugui"
    if not package.exists():
        package = next((PROJECT / "Library/PackageCache").glob("com.unity.ugui@*"))
    for key, name in [("button", "Button"), ("image", "Image"), ("raw", "RawImage"), ("mask", "RectMask2D")]:
        template_guid = guid(next(package.rglob(name + ".cs")))
        templates[key] = next(yaml.safe_load(body)["MonoBehaviour"] for kind, _, body in blocks if kind == 114 and template_guid in body)
    if any(node["kind"] == "transition" for node in spec["nodes"]):
        template_guid = guid(PROJECT/"Assets/Scripts/OriginalTransitionText.cs")
        templates["transition"] = next(yaml.safe_load(body)["MonoBehaviour"] for kind, _, body in blocks if kind == 114 and template_guid in body)
    ids = iter(range(generated_min, generated_max))
    added, by_name = [], {}
    def add(kind, classname, data):
        ident = next(ids); added.append((kind, ident, {classname: data})); return ident
    def component(go, key, **fields):
        data = copy.deepcopy(templates[key])
        data.update(m_GameObject=ref(go), m_CorrespondingSourceObject=ref(), m_PrefabInstance=ref(), m_PrefabAsset=ref())
        data.update(fields)
        if key in ("text", "raw", "image"):
            data.update(m_Material=ref(), m_RaycastTarget=int(key == "image"), m_Color={"r": 1, "g": 1, "b": 1, "a": 1})
        ident = add(114 if isinstance(key, str) else key, "MonoBehaviour" if isinstance(key, str) else {82: "AudioSource", 222: "CanvasRenderer",225:"CanvasGroup"}[key], data)
        by_name[go]["components"].append(ref(ident))
        by_name[go][key] = ident
        return ident, data
    for n in spec["nodes"]:
        parent = external_parents[n["parent"]] if n["parent"] in external_parents else 0 if n["parent"] == "@controller" else by_name[n["parent"]]["rect"]
        go_data = dict(m_ObjectHideFlags=0, m_CorrespondingSourceObject=ref(), m_PrefabInstance=ref(), m_PrefabAsset=ref(),
                       serializedVersion=6, m_Component=[], m_Layer=5, m_Name=n["name"], m_TagString="Untagged",
                       m_Icon=ref(), m_NavMeshLayer=0, m_StaticEditorFlags=0, m_IsActive=int(n.get("active", True)))
        go = add(1, "GameObject", go_data)
        entry = dict(go=go, components=[], node=n)
        by_name[go] = by_name[n["name"]] = entry
        rect_data = dict(m_ObjectHideFlags=0, m_CorrespondingSourceObject=ref(), m_PrefabInstance=ref(), m_PrefabAsset=ref(),
                         m_GameObject=ref(go), m_LocalRotation=dict(x=0,y=0,z=0,w=1), m_LocalPosition=dict(x=0,y=0,z=0),
                         m_LocalScale=dict(x=1,y=1,z=1), m_ConstrainProportionsScale=0, m_Children=[], m_Father=ref(parent),
                         m_LocalEulerAnglesHint=dict(x=0,y=0,z=0), m_AnchorMin=dict(x=0,y=1), m_AnchorMax=dict(x=0,y=1),
                         m_AnchoredPosition=dict(x=n["x"],y=-n["y"]), m_SizeDelta=dict(x=n["width"],y=n["height"]),
                         m_Pivot=dict(x=n.get("pivotX",0),y=n.get("pivotY",1)))
        if n["parent"] == "@controller":
            # Audio transforms live under the persistent controller.
            controller = next(yaml.safe_load(body)["GameObject"] for kind, ident, body in blocks if ident == controller_go)
            parent = controller["m_Component"][0]["component"]["fileID"]
            rect_data["m_Father"] = ref(parent)
        rect = add(224, "RectTransform", rect_data)
        entry.update(rect=rect, rect_data=rect_data)
        entry["components"].append(ref(rect))
        if n["parent"] not in external_parents and n["parent"] != "@controller":
            by_name[n["parent"]]["rect_data"]["m_Children"].append(ref(rect))
        kind = n["kind"]
        if kind == "audio":
            component(go, 82, m_audioClip=ref(), m_PlayOnAwake=0, m_Volume=1)
        elif kind == "group":
            component(go,225,m_Alpha=1,m_Interactable=1,m_BlocksRaycasts=1)
        elif kind != "node":
            component(go, 222)
            if kind == "mask":
                component(go, "mask")
            else:
                key = "image" if kind == "button" else kind
                graphic, data = component(go, key)
                color = n.get("color", [1,1,1,1])
                data["m_Color"] = dict(zip(["r","g","b","a"], color))
                if key == "raw":
                    texture_folder = "Assets/Original/" + n.get("assetFolder", config.get("assetFolder", "Worldcross"))
                    texture_folder = texture_folder.rstrip("/") + "/"
                    data["m_Texture"] = ref(2800000, guid(PROJECT / (texture_folder + n["texture"] + "_" + str(n.get("frame",0)) + ".png"))) if "texture" in n else ref()
                    data["m_UVRect"] = dict(serializedVersion=2,x=0,y=0,width=1,height=1)
                if key == "image":
                    data.update(m_Sprite=ref(), m_Type=0, m_FillCenter=1, m_RaycastTarget=1)
                if key == "text":
                    data.update(font=ref(11400000, guid(PROJECT / ("Assets/Original/" + n.get("font","fnt_phosphor") + ".asset")),2),
                                value=n.get("text",""), alignment=n.get("align",0), scale=1, fit=1, fitHeight=0,
                                alignVisibleBounds=0, pixelSnap=1, gradient=0)
                if key == "transition":
                    data.update(font=ref(11400000,guid(PROJECT/"Assets/Original/fnt_superstar.asset"),2),
                                text="",delay=0,rightAligned=0,compactWhenWide=0)
                if kind == "button":
                    _, button = component(go, "button", m_TargetGraphic=ref(graphic), m_Transition=0)
                    button["m_Navigation"]["m_Mode"] = 0
                    button["m_OnClick"]["m_PersistentCalls"]["m_Calls"] = []
        go_data["m_Component"] = [dict(component=c) for c in entry["components"]]
    def behaviour(go, script, **fields):
        return add(114, "MonoBehaviour", dict(m_ObjectHideFlags=0, m_CorrespondingSourceObject=ref(), m_PrefabInstance=ref(),
            m_PrefabAsset=ref(), m_GameObject=ref(go), m_Enabled=1, m_EditorHideFlags=0, m_Script=ref(11500000,script),
            m_Name="", m_EditorClassIdentifier="", **fields))
    fields = {}
    scalar = {"view","landing","lobby","waiting","codeBox","readyOverlay","scoreHud"}
    rects = {"membersRoot","stickers","memberRows","readyContent"}
    raw = {"avatars","memberStickers","stickerCursor","readyJacket","readyDifficultyFrame","readyCursor"}
    buttons = {"landingButtons","menuButtons","stickerButtons","back","emotes","codeSubmit","readyButtons","readyDecrease","readyIncrease","readyConfirm","readyCancel"}
    arrays = {"landingButtons","menuButtons","stickerButtons","landingFills","landingLabels","menuLabels","memberRows",
              "avatars","memberStickers","memberNames","memberClasses","memberRatings","memberScores","memberFlags",
              "readyLabels","readyValues","readyDifficulties","readyLevels","readyScores","readyGrades","readyButtons","readyDecrease","readyIncrease",
              "liveNames","liveScores"}
    for binding in spec["bindings"]:
        field, names = binding["field"], binding["names"]
        component_type = "go" if field in scalar else "rect" if field in rects else "raw" if field in raw else "button" if field in buttons else "image" if field == "landingFills" else 82 if field in ("realMusic","mutedMusic") else 225 if field == "readyOpacity" else "text"
        component_type = binding.get("component", component_type)
        values = [ref(by_name[name][component_type]) for name in names]
        fields[field] = values if binding.get("array", field in arrays) else values[0]
    if not config:
        fields["art"] = templates["art"]
        fields["effects"] = objects["bindings"]["effects"]
    fields.update(config.get("fields", {}))
    for field, source_field in config.get("bindingFields", {}).items():
        fields[field] = objects["bindings"][source_field]
    worldcross_id = behaviour(controller_go, config.get("script",GUIDS["worldcross"]), **fields)
    if not config:
        bg_id = behaviour(by_name["Worldcross"]["go"], GUIDS["background"],
            layers=[ref(by_name["Background" + str(i)]["raw"]) for i in range(5)],
            tileShader=ref(4800000,GUIDS["tile"]),
            heatShader=ref(4800000,guid(PROJECT / "Assets/Shaders/Original/_filter_heathaze_shader.shader")))
        worldcross_go = next(data["GameObject"] for kind, ident, data in added if ident == by_name["Worldcross"]["go"])
        worldcross_go["m_Component"].append(dict(component=ref(bg_id)))
    for clone in config.get("clones", []):
        data = copy.deepcopy(next(yaml.safe_load(body)["MonoBehaviour"] for kind, _, body in blocks
                                  if kind == 114 and clone["guid"] in body))
        data["m_GameObject"] = ref(by_name[clone["node"]]["go"])
        for field, (name, kind) in clone.get("fields", {}).items():
            data[field] = ref(by_name[name][kind])
        ident = add(114,"MonoBehaviour",data)
        next(data["GameObject"] for _, key, data in added if key == by_name[clone["node"]]["go"])["m_Component"].append(dict(component=ref(ident)))
    for extra in config.get("behaviours", []):
        values = dict(extra.get("assets", {}))
        for field, (name, kind) in extra.get("objects", {}).items():
            values[field] = ref(by_name[name][kind])
        ident = behaviour(by_name[extra["node"]]["go"], extra["script"], **values)
        next(data["GameObject"] for _, key, data in added if key == by_name[extra["node"]]["go"])["m_Component"].append(dict(component=ref(ident)))
    changed = {}
    def update(ident):
        kind, _, body = next(b for b in blocks if b[1] == ident)
        data = yaml.safe_load(body)
        changed[ident] = (kind, ident, data)
        return next(iter(data.values()))
    controller = update(controller_go)
    controller["m_Component"] = [c for c in controller["m_Component"] if not generated_min <= c["component"]["fileID"] < generated_max]
    controller["m_Component"].append(dict(component=ref(worldcross_id)))
    bindings = update(templates["bindings_id"]); bindings[config.get("binding","worldcross")] = ref(worldcross_id)
    for field, values in config.get("extraBindings", {}).items():
        target = update(objects["bindings"][field]["fileID"])
        for name, (node, kind) in values.items():
            target[name] = ref(by_name[node][kind])
    parents = set(external_parents.values())
    parents.update(entry["rect_data"]["m_Father"]["fileID"] for name,entry in by_name.items()
                   if isinstance(name,str) and entry["node"]["parent"] == "@controller")
    for parent in sorted(parents):
        data = update(parent)
        data["m_Children"] = [c for c in data["m_Children"] if not generated_min <= c["fileID"] < generated_max]
        children = [ref(entry["rect"]) for name, entry in by_name.items() if isinstance(name,str) and entry["rect_data"]["m_Father"]["fileID"] == parent]
        index = 2 if parent == templates["root"] else len(data["m_Children"])
        data["m_Children"][index:index] = children
    if path.stem == config.get("standalone", "Worldcross"):
        next(data["GameObject"] for _,ident,data in added if ident == by_name[config.get("root","Worldcross")]["go"])["m_IsActive"] = 1
        for kind, ident, body in blocks:
            if kind == 114 and guid(PROJECT/"Assets/Scripts/RhythmApp.cs") in body:
                app = update(ident)
                for flag in ["startAtMainMenu","startAtCredits","startAtWorldcross","startAtCourses","startAtShop"]:
                    app[flag] = int(flag == config.get("startup","startAtWorldcross"))
            if kind == 1 and re.search(r"m_Name: (OriginalMainMenu|OriginalCredits|SongSelect)\n",body):
                update(ident)["m_IsActive"] = 0
    def emit(kind, ident, data):
        return f"--- !u!{kind} &{ident}\n" + yaml.safe_dump(data,sort_keys=False,allow_unicode=True,width=200)
    output = [original[:original.index("--- !u!")]]
    for kind, ident, body in blocks:
        output.append(emit(*changed[ident]) if ident in changed else f"--- !u!{kind} &{ident}\n" + body)
    output.extend(emit(*b) for b in added)
    path.write_text(normalize_empty_ui_text("".join(output)),encoding="utf-8",newline="\n")
    return dict(scene=path.name, authoredObjects=len(added), controllerComponent=worldcross_id)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--scene", action="append")
    args = parser.parse_args()
    from PIL import Image
    sprite_manifest = PROJECT/"Assets/StreamingAssets/Worldcross/sprites.json"
    manifest = json.loads(sprite_manifest.read_text())
    for name in ["sp_songselect_newconfirm_difficulties","sp_songconfirm_arrows"]:
        images = sorted((PROJECT/"Assets/Original").glob(name+"_*.png"))
        assert images
        for image in images: shutil.copyfile(image, PROJECT/"Assets/StreamingAssets/Worldcross"/image.name)
        if not any(s["name"] == name for s in manifest["sprites"]):
            with Image.open(images[0]) as image:
                manifest["sprites"].append(dict(name=name,width=image.width,height=image.height,x=0,y=0,count=len(images)))
    sprite_manifest.write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    target = PROJECT / "Assets/Original/Worldcross"
    target.mkdir(exist_ok=True)
    for image in (PROJECT / "Assets/StreamingAssets/Worldcross").glob("*.png"):
        copied = target / image.name
        shutil.copyfile(image,copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            asset_guid = hashlib.md5(("vivid-worldcross/" + image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: " + asset_guid + "\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    serializedVersion: 2\n    filterMode: 0\n    aniso: 1\n    mipBias: 0\n    wrapU: 0\n    wrapV: 0\n    wrapW: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n  textureCompression: 0\n  alphaIsTransparency: 1\n  textureType: 0\n",encoding="utf-8")
    spec = layout()
    (PROJECT/"Assets/StreamingAssets/Worldcross/layout.json").write_text(json.dumps(spec,indent=2),encoding="utf-8")
    standalone = PROJECT/"Assets/Scenes/Worldcross.unity"
    if not standalone.exists():
        shutil.copyfile(PROJECT/"Assets/Scenes/Main.unity",standalone)
        pathlib.Path(str(standalone)+".meta").write_text("fileFormatVersion: 2\nguid: 71fcb4bd914b475ba57d65b9122bd007\nDefaultImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n",encoding="utf-8")
    paths = [PROJECT/"Assets/Scenes"/(name+".unity") for name in args.scene] if args.scene else sorted((PROJECT/"Assets/Scenes").glob("*.unity"))
    report = [author(path,spec) for path in paths]
    (PROJECT/"Verification/worldcross-authoring.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
