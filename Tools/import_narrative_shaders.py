"""Import original narrative shaders as build-referenced materials."""
import hashlib
import json
import pathlib
from author_worldcross import PROJECT, yaml
from import_effect_assets import shader

def meta(path, kind):
    sidecar = pathlib.Path(str(path) + ".meta")
    if not sidecar.exists():
        ident = hashlib.md5(("vivid-narrative/" + str(path.relative_to(PROJECT))).encode()).hexdigest()
        sidecar.write_text("fileFormatVersion: 2\nguid: " + ident + "\n" + kind +
                           ":\n  externalObjects: {}\n", encoding="utf-8")
    return sidecar.read_text().split("guid: ", 1)[1].splitlines()[0]

if __name__ == "__main__":
    folder = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\fidelity")
    report = json.loads((PROJECT / "Verification/story-source.json").read_text(encoding="utf-8"))
    target = PROJECT / "Assets/Resources/OriginalNarrative"
    target.mkdir(parents=True, exist_ok=True)
    imported = []
    rooms = json.loads((PROJECT / "Assets/StreamingAssets/Story/rooms.json").read_text(encoding="utf-8"))
    layer_shaders = {layer["effect"] + "_shader" for room in rooms["rooms"] for layer in room["layers"]
                     if layer["effect"]}
    for name in sorted(set(report["referencedNames"]) | layer_shaders):
        source = folder / (name + "_GLSL_Fragment.txt")
        if not source.exists():
            continue
        output = PROJECT / "Assets/Shaders/Original" / (name + ".shader")
        if not output.exists():
            output.write_text(shader(name, source.read_text(encoding="utf-8")), encoding="utf-8")
        shader_guid = meta(output, "ShaderImporter")
        material = dict(m_ObjectHideFlags=0, m_CorrespondingSourceObject={"fileID":0}, m_PrefabInstance={"fileID":0},
                        m_PrefabAsset={"fileID":0}, m_Name=name, m_Shader={"fileID":4800000,"guid":shader_guid,"type":3},
                        m_Parent={"fileID":0}, m_ModifiedSerializedProperties=0, m_ValidKeywords=[], m_InvalidKeywords=[],
                        m_LightmapFlags=4, m_EnableInstancingVariants=0, m_DoubleSidedGI=0, m_CustomRenderQueue=-1,
                        stringTagMap={}, disabledShaderPasses=[], m_LockedProperties="",
                        m_SavedProperties=dict(serializedVersion=3, m_TexEnvs=[], m_Ints=[], m_Floats=[], m_Colors=[]),
                        m_BuildTextureStacks=[])
        material["serializedVersion"] = 8
        path = target / (name + ".mat")
        path.write_text("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\n" +
                        yaml.safe_dump(dict(Material=material), sort_keys=False), encoding="utf-8")
        meta(path, "NativeFormatImporter")
        imported.append(name)
    for folder_name in ("Assets/StreamingAssets/Narrative", "Assets/Resources", "Assets/Resources/OriginalNarrative"):
        folder_path = PROJECT / folder_name
        sidecar = pathlib.Path(str(folder_path) + ".meta")
        if not sidecar.exists():
            ident = hashlib.md5(("vivid-narrative/"+folder_name).encode()).hexdigest()
            sidecar.write_text("fileFormatVersion: 2\nguid: "+ident+"\nfolderAsset: yes\nDefaultImporter:\n"
                               "  externalObjects: {}\n", encoding="utf-8")
    for path in (PROJECT / "Assets/StreamingAssets/Story").glob("*.json"):
        meta(path, "DefaultImporter")
    meta(PROJECT / "Assets/StreamingAssets/Narrative/layout.json", "DefaultImporter")
    (PROJECT / "Verification/narrative-shaders.json").write_text(json.dumps(imported, indent=2), encoding="utf-8")
    print("Imported " + str(len(imported)) + " original narrative shaders and referenced materials.")
