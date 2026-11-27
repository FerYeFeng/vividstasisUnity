"""Validate actual managed reference types, rather than only serialized IDs."""
import json
import pathlib
import re
from author_worldcross import PROJECT, parse_blocks, yaml

if hasattr(yaml, "CSafeLoader"):
    yaml.safe_load = lambda value: yaml.load(value, Loader=yaml.CSafeLoader)

SCHEMA = json.loads((PROJECT / "Verification/binding-types.json").read_text())
GUID_TYPES = {}
for folder in (PROJECT / "Assets/Scripts", next((PROJECT / "Library/PackageCache").glob("com.unity.ugui@*"))):
    for meta in folder.rglob("*.cs.meta"):
        match = re.search(r"^guid: (\w+)", meta.read_text(), re.M)
        name = meta.name.removesuffix(".cs.meta")
        if match and name in SCHEMA:
            GUID_TYPES[match[1]] = name
CLASS_TYPES = {1: "GameObject", 4: "Transform", 20: "Camera", 82: "AudioSource",
               222: "CanvasRenderer", 223: "Canvas", 224: "RectTransform", 225: "CanvasGroup"}
ASSET_TYPES = {2800000: "Texture2D", 8400000: "RenderTexture", 4800000: "Shader", 8300000: "AudioClip",
               2100000: "Material", 12800000: "Font", 21300000: "Sprite"}
ASSETS = {}
for meta in (PROJECT / "Assets").rglob("*.meta"):
    match = re.search(r"^guid: (\w+)", meta.read_text(errors="replace"), re.M)
    if match:
        ASSETS[match[1]] = pathlib.Path(str(meta).removesuffix(".meta"))
ASSET_CACHE = {}


def asset_type(reference):
    asset_guid = reference["guid"]
    if asset_guid.startswith("0000000000000000"):
        return ASSET_TYPES.get(reference["fileID"])
    if asset_guid not in ASSETS or not ASSETS[asset_guid].exists():
        return None
    if reference["fileID"] in ASSET_TYPES:
        return ASSET_TYPES[reference["fileID"]]
    if asset_guid not in ASSET_CACHE:
        asset = ASSETS[asset_guid]
        match = re.search(r"m_Script:\s*(?:\{[^}]*guid: |.*?\n\s*guid: )(\w+)",
                          asset.read_text(errors="replace") if asset.suffix == ".asset" else "", re.S)
        ASSET_CACHE[asset_guid] = GUID_TYPES.get(match[1]) if match else None
    return ASSET_CACHE[asset_guid]


def check(path):
    blocks = parse_blocks(path.read_text(encoding="utf-8"))
    bodies = {ident: (kind, body) for kind, ident, body in blocks}
    cache, types = {}, {}
    errors, empty = [], []
    checked = 0

    def data(ident):
        if ident not in cache:
            cache[ident] = next(iter(yaml.safe_load(bodies[ident][1]).values()))
        return cache[ident]

    def object_type(ident):
        if ident not in types:
            kind, body = bodies[ident]
            match = re.search(r"m_Script:\s*(?:\{[^}]*guid: |.*?\n\s*guid: )(\w+)", body, re.S)
            types[ident] = GUID_TYPES.get(match[1]) if kind == 114 and match else CLASS_TYPES.get(kind)
        return types[ident]

    for kind, ident, body in blocks:
        owner_type = object_type(ident)
        if owner_type not in SCHEMA:
            continue
        # Skip asset-only graphics; audit all controller and component references.
        fields = SCHEMA[owner_type]["fields"]
        if not fields:
            continue
        owner = data(ident)
        if owner_type == "SceneBindings" and not (owner.get("narrative") or {}).get("fileID"):
            errors.append((ident, owner_type, "narrative", "required story controller reference is empty"))
        for name, field in fields.items():
            if name not in owner:
                continue
            values = owner[name] if field["array"] else [owner[name]]
            if not isinstance(values, list):
                errors.append((ident, owner_type, name, "invalid array"))
                continue
            for index, reference in enumerate(values):
                if not reference or reference.get("fileID", 0) == 0:
                    empty.append((ident, owner_type, name, index))
                    continue
                if reference.get("guid"):
                    target_type = asset_type(reference)
                    if not target_type or field["type"] not in SCHEMA.get(target_type, {}).get("bases", [target_type]):
                        errors.append((ident, owner_type, name, index, field["type"], target_type, reference["guid"]))
                    checked += 1
                    continue
                target_id = reference["fileID"]
                if target_id not in bodies:
                    errors.append((ident, owner_type, name, index, "missing object", target_id))
                    continue
                target_type = object_type(target_id)
                if not target_type or field["type"] not in SCHEMA.get(target_type, {}).get("bases", [target_type]):
                    errors.append((ident, owner_type, name, index, field["type"], target_type, target_id))
                checked += 1
        if owner_type.startswith("Original") and owner_type.removeprefix("Original") in (
                "Results", "Worldcross", "Shop", "Profile", "RatingWindow", "Characters", "Courses", "Flowchart", "Narrative"):
            folder = "Rating" if owner_type == "OriginalRatingWindow" else owner_type.removeprefix("Original")
            layout = json.loads((PROJECT / "Assets/StreamingAssets" / folder / "layout.json").read_text())
            for binding in layout["bindings"]:
                value = owner.get(binding["field"])
                references = value if isinstance(value, list) else [value]
                if len(references) != len(binding["names"]):
                    errors.append((ident, owner_type, binding["field"], "array size mismatch"))
                for reference in references:
                    if not reference or not reference.get("fileID"):
                        errors.append((ident, owner_type, binding["field"], "required layout reference is empty"))
    return {"scene": path.name, "checked": checked, "errors": errors, "empty": empty}


if __name__ == "__main__":
    report = [check(path) for path in sorted((PROJECT / "Assets/Scenes").glob("*.unity"))]
    output = PROJECT / "Verification/scene-binding-types.json"
    output.write_text(json.dumps(report, indent=2))
    for scene in report:
        print(scene["scene"], "checked", scene["checked"], "mismatches", len(scene["errors"]), "empty", len(scene["empty"]))
        for error in scene["errors"][:20]:
            print(error)
    raise SystemExit(int(any(scene["errors"] for scene in report)))
