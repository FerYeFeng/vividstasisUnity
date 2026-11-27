"""Convert the original procedural background shaders and copy editable textures."""
import hashlib
import pathlib
import shutil
from import_courses import PROJECT
from import_effect_assets import shader

source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\fidelity")
for name in ("_filter_boxes_shader", "_filter_stripes_shader"):
    original = (source / (name + "_GLSL_Fragment.txt")).read_text()
    original = original.replace("p * mat2(.78,-.11,.07,.89)",
                                "vec2(p.x*.78-p.y*.11,p.x*.07+p.y*.89)")
    original = original.replace("mat2 rotate = mat2(vect, -vect.y, vect.x);",
                                "vec2 rotate0 = vect; vec2 rotate1 = vec2(-vect.y,vect.x);")
    original = original.replace("(coord - offset) * rotate",
                                "vec2(dot(coord-offset,rotate0),dot(coord-offset,rotate1))")
    target = PROJECT / ("Assets/Shaders/Original/" + name + ".shader")
    converted = shader(name, original)
    assert "float2x2(" not in converted
    target.write_text(converted, encoding="utf-8")
    meta = pathlib.Path(str(target) + ".meta")
    if not meta.exists():
        meta.write_text("fileFormatVersion: 2\nguid: " + hashlib.md5(("vivid/" + name).encode()).hexdigest() +
                        "\nShaderImporter:\n  externalObjects: {}\n", encoding="utf-8")

folder = PROJECT / "Assets/Original/Soundscan"
folder.mkdir(exist_ok=True)
for image in (PROJECT / "Assets/StreamingAssets/Soundscan").glob("*.png"):
    target = folder / image.name
    shutil.copyfile(image, target)
    meta = pathlib.Path(str(target) + ".meta")
    if not meta.exists():
        meta.write_text("fileFormatVersion: 2\nguid: " + hashlib.md5(("vivid-soundscan/" + image.name).encode()).hexdigest() +
                        "\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n"
                        "  textureSettings:\n    serializedVersion: 2\n    filterMode: 0\n    aniso: 1\n"
                        "    wrapU: 0\n    wrapV: 0\n    wrapW: 0\n  nPOTScale: 0\n"
                        "  maxTextureSize: 8192\n  textureCompression: 0\n  alphaIsTransparency: 1\n"
                        "  textureType: 0\n", encoding="utf-8")
print("Converted original Boxes/Stripes shaders and copied Soundscan textures.")
