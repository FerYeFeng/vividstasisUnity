"""Convert original effect metadata and GLSL into Unity-compatible assets."""
import json
import pathlib
import re


def vector_constructors(text):
    for match in reversed(list(re.finditer(r"\bvec([234])\s*\(", text))):
        depth, end, multiple = 1, match.end(), False
        while end < len(text) and depth:
            char = text[end]
            if char == "(":
                depth += 1
            elif char == ")":
                depth -= 1
            elif char == "," and depth == 1:
                multiple = True
            end += 1
        if depth == 0 and not multiple:
            text = text[:match.start()] + "GmlVec" + match[1] + "(" + text[match.end():]
    return text


def shader(name, text):
    marker = "#define _YY_GLSL_ 1"
    if marker in text:
        text = text.split(marker, 1)[1]
    text = re.sub(r"/\*[\s\S]*?\*/|//[^\n]*", "", text)
    text = re.sub(r"varying\s+\w+\s+\w+\s*;", "", text)
    text = re.sub(r"#version[^\n]*", "", text)
    uniforms = re.findall(r"\buniform\s+(\w+)\s+(\w+)\s*;", text)
    properties = ['_MainTex ("Source", 2D) = "white" {}']
    properties.extend(['_GmlSrc ("Source Blend", Float) = 5', '_GmlDst ("Destination Blend", Float) = 10',
                       '_GmlOp ("Blend Operation", Float) = 0'])
    for kind, field in uniforms:
        if kind == "sampler2D":
            properties.append(f'{field} ("{field}", 2D) = "white" {{}}')
        elif kind in ("vec2", "vec3", "vec4"):
            properties.append(f'{field} ("{field}", Vector) = (0,0,0,0)')
        elif kind in ("float", "int", "bool"):
            properties.append(f'{field} ("{field}", Float) = 0')
    text = re.sub(r"\buniform\s+", "", text)
    # GLSL splats a scalar constructor; HLSL requires every vector component.
    text = re.sub(r"\bvec([234])\(\s*([-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][-+]?\d+)?)\s*\)",
                  lambda match: "vec" + match[1] + "(" + ",".join([match[2]] * int(match[1])) + ")", text)
    text = vector_constructors(text)
    for old, new in (("vec2", "float2"), ("vec3", "float3"), ("vec4", "float4"),
                     ("mat2", "float2x2"), ("mat3", "float3x3"), ("mat4", "float4x4"),
                     ("texture2D", "GmlSample"), ("fract", "frac"), ("mix", "lerp")):
        text = re.sub(r"\b" + old + r"\b", new, text)
    text = re.sub(r"\batan\(([^(),]+),\s*([^(),]+)\)", r"atan2(\1,\2)", text)
    text = re.sub(r"\bmod\s*\(", "GmlMod(", text)
    text = re.sub(r"\bvoid\s+main\s*\(", "void GmlMain(", text)
    text = text.replace("gl_FragColor", "GmlResult")
    text = text.replace("pnt *= golden_angle;", "pnt = mul(golden_angle, pnt);")
    text = text.replace("p *= trans;", "p = mul(trans, p);")
    return f'''Shader "Vivid/Original/{name}"
{{
    Properties {{
        {' '.join(properties)}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }}
    SubShader {{
        Tags {{ "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }}
        Stencil {{ Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend [_GmlSrc] [_GmlDst]
        BlendOp [_GmlOp]
        ColorMask [_ColorMask]
        Pass {{
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            #define gm_BaseTexture _MainTex
            static float2 v_vTexcoord;
            static float4 v_vColour;
            static float4 GmlResult;
            static float4 gl_FragCoord;
            float GmlMod(float x,float y) {{ return x-y*floor(x/y); }}
            float2 GmlMod(float2 x,float y) {{ return x-y*floor(x/y); }}
            float4 GmlSample(sampler2D image,float2 uv) {{ return tex2D(image,float2(uv.x,1-uv.y)); }}
            float2 GmlVec2(float value) {{ return float2(value,value); }}
            float2 GmlVec2(float2 value) {{ return value; }}
            float2 GmlVec2(float3 value) {{ return value.xy; }}
            float2 GmlVec2(float4 value) {{ return value.xy; }}
            float3 GmlVec3(float value) {{ return float3(value,value,value); }}
            float3 GmlVec3(float3 value) {{ return value; }}
            float3 GmlVec3(float4 value) {{ return value.xyz; }}
            float4 GmlVec4(float value) {{ return float4(value,value,value,value); }}
            float4 GmlVec4(float4 value) {{ return value; }}
            {text}
            struct appdata {{ float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; }};
            struct v2f {{ float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; }};
            v2f vert(appdata v) {{ v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }}
            float4 frag(v2f i):SV_Target {{
                v_vTexcoord=float2(i.uv.x,1-i.uv.y);
                v_vColour=i.color; gl_FragCoord=i.vertex;
                GmlResult=float4(0,0,0,0); GmlMain(); return GmlResult;
            }}
            ENDCG
        }}
    }}
}}
'''


def main():
    project = pathlib.Path(__file__).resolve().parents[1]
    source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\fidelity")
    output = project / "Assets/StreamingAssets/Effects"
    (output / "origins.json").write_text(json.dumps(dict(sprites=json.loads(
        (project / "Assets/Original/sprite-origins.json").read_text())), separators=(",", ":")), encoding="utf-8")
    rooms = []
    for room in json.loads((source / "room-layers.json").read_text()):
        layers = []
        for layer in room["layers"]:
            record = dict(name=layer["LayerName"], depth=layer["LayerDepth"], visible=layer["IsVisible"],
                          x=layer["XOffset"], y=layer["YOffset"], assets=[])
            effect = layer.get("EffectData")
            if effect:
                record["effect"] = effect["EffectType"]
                record["parameters"] = [dict(name=p["Name"], value=p["Value"]) for p in effect["Properties"]]
            background = layer.get("BackgroundData")
            if background and not background.get("Sprite"):
                record["solid"] = bool(background["Visible"])
                record["color"] = background["Color"]
            if background and background.get("Sprite"):
                record["assets"].append(dict(name="", sprite=background["Sprite"],
                    x=background["XOffset"], y=background["YOffset"], sx=1, sy=1,
                    color=background["Color"], frame=background["FirstFrame"],
                    stretch=background["Stretch"], tiled=background["TiledHorizontally"] or background["TiledVertically"]))
            assets = layer.get("AssetsData")
            if assets:
                for sprite in assets["Sprites"]:
                    record["assets"].append(dict(name=sprite["Name"], sprite=sprite["Sprite"],
                        x=sprite["X"], y=sprite["Y"], sx=sprite["ScaleX"], sy=sprite["ScaleY"],
                        color=sprite["Color"], frame=sprite["FrameIndex"], angle=sprite["Rotation"]))
            record["instances"] = []
            instance_data = layer.get("InstancesData")
            if instance_data:
                for obj in instance_data["Instances"]:
                    record["instances"].append(dict(name=obj["ObjectDefinition"], x=obj["X"], y=obj["Y"],
                        sx=obj["ScaleX"], sy=obj["ScaleY"], frame=obj["ImageIndex"]))
            layers.append(record)
        rooms.append(dict(name=room["name"], layers=layers))
    (output / "rooms.json").write_text(json.dumps(dict(rooms=rooms), separators=(",", ":")), encoding="utf-8")
    from import_supernova_effects import restore
    restore(project)
    script_source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\gml-all\CodeEntries")
    shader_names = {"shader_00_sine", "_filter_contrast_shader", "_filter_colourise_shader",
                    "_filter_underwater_shader", "_filter_old_film_shader"}
    scripts = json.loads((output / "scripts.json").read_text())
    object_names = {record["name"] for record in scripts["objects"]}
    for path in script_source.glob("*.gml"):
        if any(path.stem.startswith("gml_Object_" + name + "_") for name in object_names):
            shader_names.update(re.findall(r"\bshader_\w+\b", path.read_text()))
    shader_output = project / "Assets/Shaders/Original"
    shader_output.mkdir(parents=True, exist_ok=True)
    count = 0
    for name in sorted(shader_names):
        path = source / (name + "_GLSL_Fragment.txt")
        if not path.exists():
            continue
        (shader_output / (name + ".shader")).write_text(shader(name, path.read_text()), encoding="utf-8")
        count += 1
    print("Imported", len(rooms), "room layouts and", count, "original shader programs.")


if __name__ == "__main__":
    main()
