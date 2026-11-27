"""Serialize original Flowchart graph and song confirmation as editable uGUI."""
import hashlib
import json
import pathlib
import shutil
from author_worldcross import PROJECT, author, guid, ref
from import_flowchart import read_nodes, resolve
from author_shop import layout as shop_layout

CONTROLLER = "71fcb4bd914b475ba57d65b9122bd602"


def layout():
    variants = read_nodes()
    data = resolve(variants)
    sprites = {item["name"]: item for item in json.loads(
        (PROJECT / "Assets/StreamingAssets/Flowchart/sprites.json").read_text(encoding="utf-8"))["sprites"]}
    nodes, bindings = [], []

    def node(name, parent, kind="node", rect=(0, 0, 320, 180), **values):
        x, y, w, h = rect
        nodes.append(dict(name=name, parent=parent, kind=kind, x=x, y=y, width=w, height=h,
                          pivotX=0, pivotY=1, **values))
        return name

    def bind(field, names, component):
        array = isinstance(names, list)
        bindings.append(dict(field=field, names=names if array else [names], component=component, array=array))

    def text(name, parent, rect, value="", **values):
        return node(name, parent, "text", rect, text=value, font="fnt_phosphor", **values)

    root = node("Flowchart", "@root", "mask", active=False)
    bind("view", root, "go")
    base = 4293000960
    node("FlowchartBase", root, "image", color=[(base & 255)/255, (base >> 8 & 255)/255,
                                              (base >> 16 & 255)/255, 1])
    node("FlowchartBackground", root, "raw")
    bind("background", "FlowchartBackground", "raw")
    world = node("FlowchartWorld", root, rect=(0, 0, 4800, 1500))
    bind("world", world, "rect")
    for i, (sprite, x, y) in enumerate([
        ("flow1", 136, 594), ("flow2", 870, 594), ("flow3", 1790, 594), ("flow5", 2656, 594),
        ("flow6a", 3455, 594), ("flow6", 3455, 594), ("flowa", 1716, 356),
    ]):
        size = sprites[sprite]
        node(f"FlowBackdrop{i}", world, "raw", (x, y, size["width"], size["height"]), texture=sprite)
    bind("backdrops", [f"FlowBackdrop{i}" for i in range(7)], "raw")
    edges = sorted({(prerequisite, entry["id"]) for entry in variants for prerequisite in entry["prerequisites"]})
    for i, (source, target) in enumerate(edges):
        entry = data[source]
        node(f"FlowEdge{i}", world, "image", (entry["x"]-1, entry["y"], 30, 2), color=[0, 0, 0, .5])
    bind("edgeRects", [f"FlowEdge{i}" for i in range(len(edges))], "rect")
    bind("edgeImages", [f"FlowEdge{i}" for i in range(len(edges))], "image")
    for entry in data:
        index = entry["id"]
        button = node(f"FlowNode{index}", world, "button",
                      (entry["x"]-12, entry["y"]-11, 24, 24), color=[0, 0, 0, 0])
        node(f"FlowNodeSprite{index}", button, "raw", (0, 0, 24, 24),
             texture="sp_eventnode", frame=entry["type"]*3+1)
    bind("nodeRects", [f"FlowNode{i}" for i in range(len(data))], "rect")
    bind("nodeSprites", [f"FlowNodeSprite{i}" for i in range(len(data))], "raw")
    bind("nodeButtons", [f"FlowNode{i}" for i in range(len(data))], "button")
    node("FlowCursor", world, "raw", (148, 659, 32, 32), texture="sp_s_nodecursor")
    bind("cursor", "FlowCursor", "raw")
    info = node("FlowInfo", world, "group", (10, 685, 300, 64))
    bind("info", info, "rect"); bind("infoOpacity", info, 225)
    node("FlowInfoBacking", info, "raw", (0, 0, 300, 64), texture="sp_nodeinfo", frame=3)
    bind("infoBacking", "FlowInfoBacking", "raw")
    for i, y in enumerate([8, 17, 29, 42, 52]):
        text(f"FlowInfoLine{i}", info, (0, y, 300, 10), align=1)
    bind("infoLines", [f"FlowInfoLine{i}" for i in range(5)], "text")
    node("FlowHud", root, "raw", texture="sp_eventline_hud", frame=1)
    bind("hud", "FlowHud", "raw")
    text("FlowBattery", root, (230, 2, 82, 10), "0", align=2, color=[119/255, 1, 1, 1])
    bind("battery", "FlowBattery", "text")
    node("FlowBack", root, "button", (1, 162, 16, 16), color=[0, 0, 0, 0])
    text("FlowBackLabel", "FlowBack", (0, 0, 16, 16), "<", align=4)
    bind("back", "FlowBack", "button")
    node("FlowChapterButton", root, "button", (0, 0, 220, 13), color=[0, 0, 0, 0])
    bind("chapterButton", "FlowChapterButton", "button")
    node("FlowTravel", root, "image", (0, 14, 144, 18), active=False, color=[0, 0, 0, .8])
    bind("travelView", "FlowTravel", "go")
    for i in range(8):
        button = node(f"FlowTravel{i}", "FlowTravel", "button", (18*i, 0, 18, 18), color=[0, 0, 0, 0])
        text(f"FlowTravelLabel{i}", button, (0, 0, 18, 18), str(i+1) if i < 7 else "A", align=4)
    bind("travelButtons", [f"FlowTravel{i}" for i in range(8)], "button")
    warning = node("FlowWarning", root, "group", active=False)
    bind("warningView", warning, "go"); bind("warningOpacity", warning, 225)
    node("FlowWarningBlocking", warning, "image", color=[0, 0, 0, 0])
    node("FlowWarningSprite", warning, "raw", (0, 14, 320, 166), texture="sp_nodeflow_warning")
    bind("warningSprite", "FlowWarningSprite", "raw")
    for field, name, x in [("warningContinue", "FlowWarningContinue", 160), ("warningBack", "FlowWarningBack", 0)]:
        node(name, warning, "button", (x, 140, 160, 40), color=[0, 0, 0, 0])
        bind(field, name, "button")
    options = shop_layout()
    option_nodes = []
    started = False
    for item in options["nodes"]:
        if item["name"] == "ShopOptions":
            started = True
        if started and item["kind"] == "audio":
            break
        if started:
            copied = dict(item)
            copied["name"] = copied["name"].replace("Shop", "Flow")
            copied["parent"] = root if copied["parent"] == "Shop" else copied["parent"].replace("Shop", "Flow")
            option_nodes.append(copied)
    nodes.extend(option_nodes)
    names = {entry["name"] for entry in option_nodes}
    for binding in options["bindings"]:
        replaced = [name.replace("Shop", "Flow") for name in binding["names"]]
        if all(name in names for name in replaced):
            bindings.append(dict(binding, names=replaced))
    for field in ("music", "effects"):
        name = node("FlowAudio"+field, "@controller", "audio", (0, 0, 0, 0))
        bind(field, name, 82)
    return dict(nodes=nodes, bindings=bindings), edges


def main():
    target = PROJECT / "Assets/Original/Flowchart"
    target.mkdir(exist_ok=True)
    for image in (PROJECT / "Assets/StreamingAssets/Flowchart").glob("*.png"):
        copied = target / image.name
        shutil.copyfile(image, copied)
        meta = pathlib.Path(str(copied)+".meta")
        if not meta.exists():
            ident = hashlib.md5(("vivid-flowchart/"+image.name).encode()).hexdigest()
            meta.write_text("fileFormatVersion: 2\nguid: "+ident+
                "\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n"
                "  textureSettings:\n    filterMode: 0\n  nPOTScale: 0\n  maxTextureSize: 8192\n"
                "  textureCompression: 0\n  alphaIsTransparency: 1\n  textureType: 0\n", encoding="utf-8")
    spec, edges = layout()
    (PROJECT / "Assets/StreamingAssets/Flowchart/layout.json").write_text(json.dumps(spec, indent=2), encoding="utf-8")
    config = dict(firstId=9700000000, assetFolder="Flowchart", script=CONTROLLER, binding="flowchart",
                  standalone="Flowchart", root="Flowchart", fields=dict(
                      edgeFrom=[entry[0] for entry in edges], edgeTo=[entry[1] for entry in edges],
                      tileShader=ref(4800000, guid(PROJECT / "Assets/Shaders/WorldcrossTile.shader")),
                      heatShader=ref(4800000, guid(PROJECT / "Assets/Shaders/Original/_filter_heathaze_shader.shader"))))
    report = [author(path, spec, config) for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity"))]
    (PROJECT / "Verification/flowchart-authoring.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report))


if __name__ == "__main__":
    main()
