"""Add the settings shortcut and tilt shader to existing authored scenes."""
import copy
from author_worldcross import PROJECT, guid, parse_blocks, ref, yaml
from normalize_empty_ui_text import normalize_empty_ui_text

FIRST = 9940000000
if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)
    yaml.safe_dump = lambda value, **kw: yaml.dump(value, Dumper=yaml.CSafeDumper, **kw)


def patch(path):
    original = path.read_text(encoding="utf-8")
    blocks = [b for b in parse_blocks(original) if not FIRST <= b[1] < FIRST + 100]
    bodies = {ident: (kind, body) for kind, ident, body in blocks}
    changed = {}
    def data(ident):
        if ident not in changed:
            changed[ident] = yaml.safe_load(bodies[ident][1])
        return next(iter(changed[ident].values()))
    def script(name):
        return next(data(ident) for kind, ident, body in blocks if kind == 114
                    and guid(PROJECT / ("Assets/Scripts/" + name + ".cs")) in body)
    binding = script("SceneBindings")
    director = script("EffectDirector")
    director["tiltedShader"] = ref(4800000, guid(PROJECT / "Assets/Shaders/TiltedGameplay.shader"))
    go_ids = {}
    for kind, ident, body in blocks:
        if kind == 1:
            import re
            name = re.search(r"^  m_Name: (.+)$", body, re.M)
            if name:
                go_ids[name[1]] = ident
    parent = data(binding["songSelect"]["fileID"])["m_Component"][0]["component"]["fileID"]
    # Clone the existing editable collection hit area and label, preserving uGUI serialization.
    button = data(binding["collectionButton"]["fileID"])
    button_go = data(button["m_GameObject"]["fileID"])
    button_rect = data(button_go["m_Component"][0]["component"]["fileID"])
    label = data(binding["collectionLabel"]["fileID"])
    label_go = data(label["m_GameObject"]["fileID"])
    label_rect = data(label_go["m_Component"][0]["component"]["fileID"])
    added = []
    def add(kind, ident, key, source, **fields):
        item = copy.deepcopy(source)
        item.update(fields)
        added.append((kind, ident, {key: item}))
        return item
    image = next(data(c["component"]["fileID"]) for c in button_go["m_Component"]
                 if c["component"]["fileID"] in bodies and bodies[c["component"]["fileID"]][0] == 114
                 and "m_Sprite" in data(c["component"]["fileID"]))
    renderer = next(data(c["component"]["fileID"]) for c in button_go["m_Component"]
                    if bodies[c["component"]["fileID"]][0] == 222)
    add(1,FIRST,"GameObject",button_go,m_Name="SelectionSettings",
        m_Component=[dict(component=ref(FIRST+i)) for i in (1,2,3,4)])
    add(224,FIRST+1,"RectTransform",button_rect,m_GameObject=ref(FIRST),m_Father=ref(parent),
        m_Children=[ref(FIRST+6)],m_AnchoredPosition=dict(x=223,y=-167),m_SizeDelta=dict(x=94,y=13))
    add(222,FIRST+2,"CanvasRenderer",renderer,m_GameObject=ref(FIRST))
    add(114,FIRST+3,"MonoBehaviour",image,m_GameObject=ref(FIRST),
        m_Color=dict(r=0,g=0,b=0,a=0))
    add(114,FIRST+4,"MonoBehaviour",button,m_GameObject=ref(FIRST),m_TargetGraphic=ref(FIRST+3),
        m_OnClick=dict(m_PersistentCalls=dict(m_Calls=[])))
    add(1,FIRST+5,"GameObject",label_go,m_Name="SelectionSettingsLabel",
        m_Component=[dict(component=ref(FIRST+i)) for i in (6,7,8)])
    add(224,FIRST+6,"RectTransform",label_rect,m_GameObject=ref(FIRST+5),m_Father=ref(FIRST+1),
        m_Children=[],m_AnchoredPosition=dict(x=0,y=-1),m_SizeDelta=dict(x=94,y=11))
    add(222,FIRST+7,"CanvasRenderer",renderer,m_GameObject=ref(FIRST+5))
    add(114,FIRST+8,"MonoBehaviour",label,m_GameObject=ref(FIRST+5),value="P  System Options",
        alignment=2,fit=1,fitHeight=1,m_RaycastTarget=0)
    binding["selectionSettings"], binding["selectionSettingsLabel"] = ref(FIRST+4),ref(FIRST+8)
    children = data(parent)["m_Children"]
    children[:] = [c for c in children if not FIRST <= c["fileID"] < FIRST+100] + [ref(FIRST+1)]
    # Course and multiplayer HUDs must enter the same composition as the lanes.
    hud = data(director["controllerHud"]["fileID"])["m_GameObject"]["fileID"]
    hud_rect = data(hud)["m_Component"][0]["component"]["fileID"]
    for name in ("CourseHud", "WorldcrossScoreHud"):
        if name not in go_ids:
            continue
        root = data(go_ids[name])["m_Component"][0]["component"]["fileID"]
        rect = data(root)
        old_parent = rect["m_Father"]["fileID"]
        if old_parent != hud_rect:
            data(old_parent)["m_Children"] = [c for c in data(old_parent)["m_Children"] if c["fileID"] != root]
            data(hud_rect)["m_Children"].append(ref(root))
            rect["m_Father"] = ref(hud_rect)
        def layer(ident):
            value = data(ident)
            data(value["m_GameObject"]["fileID"])["m_Layer"] = 30
            for child in value["m_Children"]:
                layer(child["fileID"])
        layer(root)
    output = [original[:original.index("--- !u!")]]
    for kind, ident, body in blocks:
        output.append(f"--- !u!{kind} &{ident}\n" +
                      (yaml.safe_dump(changed[ident],sort_keys=False,width=200) if ident in changed else body))
    output.extend(f"--- !u!{kind} &{ident}\n"+yaml.safe_dump(value,sort_keys=False,width=200)
                  for kind,ident,value in added)
    path.write_text(normalize_empty_ui_text("".join(output)),encoding="utf-8")
    print("Authored selection settings, tilt shader and composed HUDs:",path.name)


if __name__ == "__main__":
    for scene in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        patch(scene)
