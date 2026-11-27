"""Convert original gameplay room filters into build-referenced Unity assets."""
import hashlib
import json
import pathlib
from author_worldcross import PROJECT, yaml
from import_effect_assets import shader
from import_narrative_shaders import meta


def convert(name, source):
    if name == "_filter_hue_shader":
        source = source.replace("col * RGBtoYIQ", "mul(RGBtoYIQ, col)")
        source = source.replace("YIQ * YIQtoRGB", "mul(YIQtoRGB, YIQ)")
        source = source.replace("YIQ.yz *= mat2(cos(ang), -sin(ang), sin(ang), cos(ang)) * sat;",
                                "YIQ.yz = mul(mat2(cos(ang), -sin(ang), sin(ang), cos(ang)), YIQ.yz) * sat;")
    if name == "_filter_edgedetect_shader":
        source = source.replace("#define _YY_GLSL_ 1", "#define _YY_GLSL_ 1\nuniform vec2 gm_pSurfaceDimensions;")
        source = source.replace("highp vec2", "vec2")
    result = shader(name, source)
    result = result.replace("Properties {", 'Properties {\n        _BlitSource ("Fullscreen Source", Float) = 0', 1)
    result = result.replace("sampler2D _MainTex;", "sampler2D _MainTex;\n            float _BlitSource;", 1)
    result = result.replace("tex2D(image,float2(uv.x,1-uv.y))",
                            "tex2D(image,lerp(float2(uv.x,1-uv.y),uv,_BlitSource))")
    result = result.replace("v_vTexcoord=float2(i.uv.x,1-i.uv.y);",
                            "v_vTexcoord=lerp(float2(i.uv.x,1-i.uv.y),i.uv,_BlitSource);")
    result = result.replace("v_vColour=i.color;", "v_vColour=lerp(i.color,float4(1,1,1,1),_BlitSource);")
    if name == "_filter_edgedetect_shader":
        result = result.replace("GmlResult=float4(0,0,0,0); GmlMain();",
                                "v_vTexcoord*=gm_pSurfaceDimensions;\n"
                                "                v_vColour=float4(gm_pSurfaceDimensions,0,0);\n"
                                "                GmlResult=float4(0,0,0,0); GmlMain();")
    return result


def main():
    source = pathlib.Path(r"E:/Documents/Codex/2026-10-12/ban/work/fidelity")
    names = ("_filter_hue_shader", "_filter_edgedetect_shader", "_filter_posterise_shader",
             "_filter_colour_balance_shader", "_filter_zoom_blur_shader", "_filter_contrast_shader",
             "_filter_colourise_shader", "_filter_old_film_shader",
             "_filter_large_blur_shader", "_filter_twirl_distort_shader")
    records = []
    for name in names:
        original = source/(name+"_GLSL_Fragment.txt")
        output = PROJECT/"Assets/Shaders/Original"/(name+".shader")
        output.write_text(convert(name, original.read_text(encoding="utf-8")), encoding="utf-8")
        shader_guid = meta(output,"ShaderImporter")
        material = dict(serializedVersion=8, m_ObjectHideFlags=0, m_CorrespondingSourceObject={"fileID":0},
                        m_PrefabInstance={"fileID":0}, m_PrefabAsset={"fileID":0}, m_Name=name,
                        m_Shader={"fileID":4800000,"guid":shader_guid,"type":3}, m_Parent={"fileID":0},
                        m_ModifiedSerializedProperties=0, m_ValidKeywords=[], m_InvalidKeywords=[],
                        m_LightmapFlags=4, m_EnableInstancingVariants=0, m_DoubleSidedGI=0,
                        m_CustomRenderQueue=-1, stringTagMap={}, disabledShaderPasses=[],
                        m_LockedProperties="", m_SavedProperties=dict(serializedVersion=3,
                        m_TexEnvs=[],m_Ints=[],m_Floats=[],m_Colors=[]),m_BuildTextureStacks=[])
        target = PROJECT/"Assets/Resources/OriginalNarrative"/(name+".mat")
        target.write_text("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\n"+
                          yaml.safe_dump(dict(Material=material),sort_keys=False),encoding="utf-8")
        meta(target,"NativeFormatImporter")
        records.append(dict(shader=name, originalSha256=hashlib.sha256(original.read_bytes()).hexdigest()))
    (PROJECT/"Verification/evan-filters.json").write_text(json.dumps(records,indent=2),encoding="utf-8")
    print(f"Imported {len(records)} original room filter shaders and build-referenced materials.")


if __name__ == "__main__":
    main()
