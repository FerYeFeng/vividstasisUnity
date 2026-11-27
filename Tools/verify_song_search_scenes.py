"""Check authored search references, input hit areas and viewport bounds offline."""
import json
from author_worldcross import PROJECT, guid, parse_blocks, yaml

if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)


def check(path):
    blocks = parse_blocks(path.read_text(encoding="utf-8"))
    bodies = {ident: (kind, body) for kind, ident, body in blocks}
    cache = {}
    def data(ident):
        assert ident in bodies, (path.name, "missing reference", ident)
        if ident not in cache:
            cache[ident] = next(iter(yaml.safe_load(bodies[ident][1]).values()))
        return cache[ident]
    def rect(component):
        owner = data(data(component)["m_GameObject"]["fileID"])
        return data(owner["m_Component"][0]["component"]["fileID"])
    binding = next(data(ident) for kind,ident,body in blocks
                   if kind == 114 and guid(PROJECT/"Assets/Scripts/SceneBindings.cs") in body)
    search = data(binding["songSearch"]["fileID"])
    assert search["m_Script"]["guid"] == guid(PROJECT/"Assets/Scripts/OriginalSongSearch.cs")
    for field in ("panel","open","clear","close","input","viewport","query","placeholder","empty","tooltip"):
        assert search[field]["fileID"] in bodies, (path.name, field)
    assert search["input"] == binding["search"]
    assert search["viewport"] == data(binding["scroll"]["fileID"])["m_Viewport"]
    panel = data(search["panel"]["fileID"])
    panel_rect_id = panel["m_Component"][0]["component"]["fileID"]
    panel_rect = data(panel_rect_id)
    assert panel["m_IsActive"] == 0
    assert rect(search["input"]["fileID"])["m_Father"]["fileID"] == panel_rect_id
    assert panel_rect["m_AnchoredPosition"] == dict(x=2,y=-148)
    assert panel_rect["m_SizeDelta"] == dict(x=204,y=18)
    field = data(search["input"]["fileID"])
    assert field["m_CharacterLimit"] == 120 and field["m_LineType"] == 0
    assert field["m_Placeholder"]["fileID"] == 0
    assert data(field["m_TextComponent"]["fileID"])["m_Color"]["a"] == 0
    assert data(search["query"]["fileID"])["m_Script"]["guid"] == guid(PROJECT/"Assets/Scripts/BitmapText.cs")
    assert rect(search["open"]["fileID"])["m_AnchoredPosition"] == dict(x=180,y=-167)
    assert rect(search["open"]["fileID"])["m_AnchoredPosition"]["x"] + rect(search["open"]["fileID"])["m_SizeDelta"]["x"] < 208
    assert rect(binding["collectionButton"]["fileID"])["m_SizeDelta"] == dict(x=176,y=13)
    for child in rect(search["input"]["fileID"])["m_Children"]:
        go = data(data(child["fileID"])["m_GameObject"]["fileID"])
        if go["m_Name"] == "Placeholder":
            assert go["m_IsActive"] == 0
    return dict(scene=path.name, searchBindings=10, bitmapQuery=True)


if __name__ == "__main__":
    print(json.dumps([check(path) for path in sorted((PROJECT/"Assets/Scenes").glob("*.unity"))]))
