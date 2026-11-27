"""Check the selection backgrounds used during Awake without launching Unity."""
import json
from author_worldcross import PROJECT, guid, parse_blocks, yaml

if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)


def check(path):
    blocks = parse_blocks(path.read_text(encoding="utf-8"))
    bodies = {ident: (kind, body) for kind, ident, body in blocks}
    cache = {}

    def data(ident):
        assert ident in bodies, (path.name, "missing object", ident)
        if ident not in cache:
            cache[ident] = next(iter(yaml.safe_load(bodies[ident][1]).values()))
        return cache[ident]

    bindings = next(
        data(ident) for kind, ident, body in blocks
        if kind == 114 and guid(PROJECT / "Assets/Scripts/SceneBindings.cs") in body
    )
    package = next((PROJECT / "Library/PackageCache").glob("com.unity.ugui@*"))
    button_guid = guid(next(package.rglob("Button.cs")))
    backgrounds = {guid(next(package.rglob(name + ".cs"))) for name in ("Image", "RawImage")}
    text_guid = guid(PROJECT / "Assets/Scripts/BitmapText.cs")
    assert len(bindings["difficultyButtons"]) == len(bindings["difficultyTexts"]) == 4
    for index, reference in enumerate(bindings["difficultyButtons"]):
        button = data(reference["fileID"])
        assert button["m_Script"]["guid"] == button_guid, (path.name, index, "not a Button")
        graphic_id = button["m_TargetGraphic"]["fileID"]
        graphic = data(graphic_id)
        assert graphic["m_Script"]["guid"] in backgrounds, (path.name, index, "invalid background")
        assert graphic["m_GameObject"] == button["m_GameObject"], (path.name, index, "background owner")
        owner = data(button["m_GameObject"]["fileID"])
        components = {item["component"]["fileID"] for item in owner["m_Component"]}
        assert graphic_id in components and reference["fileID"] in components
        assert graphic["m_Enabled"] == 1 and graphic["m_RaycastTarget"] == 1
        label = data(bindings["difficultyTexts"][index]["fileID"])
        assert label["m_Script"]["guid"] == text_guid
    return {"scene": path.name, "difficultyBackgrounds": 4, "difficultyLabels": 4}


if __name__ == "__main__":
    report = [check(path) for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity"))]
    print(json.dumps({"scenes": report, "launchedUnity": False}))
