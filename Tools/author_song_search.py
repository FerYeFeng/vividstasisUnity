"""Add editable song-search controls to existing scenes without launching Unity."""
import json
from PIL import Image
from author_worldcross import PROJECT, author, guid, parse_blocks, ref, yaml
from normalize_empty_ui_text import normalize_empty_ui_text

if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)
    yaml.safe_dump = lambda value, **kw: yaml.dump(value, Dumper=yaml.CSafeDumper, **kw)


def layout():
    nodes = []
    def node(name, parent, kind, rect, **fields):
        x, y, width, height = rect
        nodes.append(dict(name=name, parent=parent, kind=kind, x=x, y=y,
                          width=width, height=height, **fields))
    node("SongSearchOpen", "@select", "button", (180, 167, 27, 13), color=[0, 0, 0, 0])
    node("SongSearchIcon", "SongSearchOpen", "raw", (9, 2, 9, 9), texture="SongSearchIcon")
    node("SongSearchPanel", "@select", "image", (2, 148, 204, 18), color=[.025, .025, .025, 1], active=False)
    node("SongSearchQuery", "SongSearchPanel", "text", (5, 3, 160, 11))
    node("SongSearchPlaceholder", "SongSearchPanel", "text", (5, 3, 160, 11),
         text="Search all songs", color=[.6, .6, .6, 1])
    node("SongSearchClear", "SongSearchPanel", "button", (169, 2, 14, 14), color=[0, 0, 0, 0])
    node("SongSearchClearText", "SongSearchClear", "text", (0, 1, 14, 12), text="x", align=4)
    node("SongSearchClose", "SongSearchPanel", "button", (186, 2, 14, 14), color=[0, 0, 0, 0])
    node("SongSearchCloseText", "SongSearchClose", "text", (0, 1, 14, 12), text="<", align=4)
    node("SongSearchEmpty", "@select", "text", (12, 85, 184, 22),
         text="No matching songs", align=4, active=False)
    node("SongSearchTooltip", "@select", "text", (97, 153, 109, 12),
         text="Search all songs", align=2, active=False)
    bindings = [
        dict(field=field, names=[name], component=kind)
        for field, name, kind in [
            ("panel", "SongSearchPanel", "go"), ("open", "SongSearchOpen", "button"),
            ("clear", "SongSearchClear", "button"), ("close", "SongSearchClose", "button"),
            ("query", "SongSearchQuery", "text"), ("placeholder", "SongSearchPlaceholder", "text"),
            ("empty", "SongSearchEmpty", "text"), ("tooltip", "SongSearchTooltip", "text")]
    ]
    return dict(nodes=nodes, bindings=bindings)


def patch_input(path):
    text = path.read_text(encoding="utf-8")
    blocks = parse_blocks(text)
    bodies = {ident: (kind, body) for kind, ident, body in blocks}
    changed = {}
    def data(ident):
        if ident not in changed:
            changed[ident] = yaml.safe_load(bodies[ident][1])
        return next(iter(changed[ident].values()))
    bindings = next(data(ident) for kind, ident, body in blocks
                    if kind == 114 and guid(PROJECT/"Assets/Scripts/SceneBindings.cs") in body)
    controller = data(bindings["songSearch"]["fileID"])
    collection = data(bindings["collectionButton"]["fileID"])
    collection_go = data(collection["m_GameObject"]["fileID"])
    data(collection_go["m_Component"][0]["component"]["fileID"])["m_SizeDelta"] = dict(x=176, y=13)
    controller["viewport"] = data(bindings["scroll"]["fileID"])["m_Viewport"]
    field = data(bindings["search"]["fileID"])
    input_go = data(field["m_GameObject"]["fileID"])
    input_rect_id = input_go["m_Component"][0]["component"]["fileID"]
    input_rect = data(input_rect_id)
    old_parent = data(input_rect["m_Father"]["fileID"])
    old_parent["m_Children"] = [child for child in old_parent["m_Children"] if child["fileID"] != input_rect_id]
    panel_go = data(controller["panel"]["fileID"])
    panel_rect_id = panel_go["m_Component"][0]["component"]["fileID"]
    data(panel_rect_id)["m_Children"].insert(0, ref(input_rect_id))
    input_rect.update(m_Father=ref(panel_rect_id), m_AnchoredPosition=dict(x=5, y=-3),
                      m_SizeDelta=dict(x=160, y=11))
    input_go["m_IsActive"] = 0
    native = data(field["m_TextComponent"]["fileID"])
    native["m_Color"] = dict(r=1, g=1, b=1, a=0)
    native_go = data(native["m_GameObject"]["fileID"])
    native_rect = data(native_go["m_Component"][0]["component"]["fileID"])
    native_rect.update(m_AnchoredPosition=dict(x=0,y=0), m_SizeDelta=dict(x=160,y=11))
    old_placeholder = field["m_Placeholder"]["fileID"]
    if old_placeholder:
        data(data(old_placeholder)["m_GameObject"]["fileID"])["m_IsActive"] = 0
    for child in input_rect["m_Children"]:
        child_go = data(data(child["fileID"])["m_GameObject"]["fileID"])
        if child_go["m_Name"] == "Placeholder":
            child_go["m_IsActive"] = 0
    field.update(m_CustomCaretColor=1, m_CaretColor=dict(r=1,g=1,b=1,a=1),
                 m_CharacterLimit=120, m_LineType=0, m_Placeholder=ref(),
                 m_SelectionColor=dict(r=.35,g=.65,b=1,a=.35))
    # Preserve the native input and IME; render the query with the game's bitmap fonts.
    for component in input_go["m_Component"]:
        value = data(component["component"]["fileID"])
        if "m_Sprite" in value:
            value["m_Color"] = dict(r=0,g=0,b=0,a=0)
    output = [text[:text.index("--- !u!")]]
    output.extend(f"--- !u!{kind} &{ident}\n" +
                  (yaml.safe_dump(changed[ident], sort_keys=False, allow_unicode=True, width=200)
                   if ident in changed else body) for kind, ident, body in blocks)
    path.write_text(normalize_empty_ui_text("".join(output)), encoding="utf-8")


def main():
    target = PROJECT/"Assets/Original/SongSearch"
    target.mkdir(exist_ok=True)
    icon = Image.open(PROJECT/"Assets/Plugins/FMOD/images/SearchIconBlack.png").convert("RGBA")
    icon.paste((255,255,255), (0,0,icon.width,icon.height))
    # Reapply alpha after recoloring the source icon.
    icon.putalpha(Image.open(PROJECT/"Assets/Plugins/FMOD/images/SearchIconBlack.png").convert("RGBA").getchannel("A"))
    icon.save(target/"SongSearchIcon_0.png")
    (target/"SongSearchIcon_0.png.meta").write_text(
        "fileFormatVersion: 2\nguid: 8166afc0e3e24bf0b205b8c5d3f37a21\nTextureImporter:\n"
        "  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n"
        "    filterMode: 0\n  nPOTScale: 0\n  textureCompression: 0\n  textureType: 0\n", encoding="utf-8")
    config = dict(firstId=9986000000, script=guid(PROJECT/"Assets/Scripts/OriginalSongSearch.cs"),
                  binding="songSearch", assetFolder="SongSearch", standalone="Unused",
                  parents={"@select":"songSelect"}, bindingFields={"input":"search"})
    reports = []
    for scene in sorted((PROJECT/"Assets/Scenes").glob("*.unity")):
        reports.append(author(scene, layout(), config))
        patch_input(scene)
    (PROJECT/"Verification/song-search-authoring.json").write_text(json.dumps(reports,indent=2),encoding="utf-8")
    print(json.dumps(reports))


if __name__ == "__main__":
    main()
