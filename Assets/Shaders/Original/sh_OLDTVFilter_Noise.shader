Shader "Vivid/Original/sh_OLDTVFilter_Noise"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 t_texNoise ("t_texNoise", 2D) = "white" {} f_magnetudeNoise ("f_magnetudeNoise", Float) = 0 f_offsetNoise ("f_offsetNoise", Float) = 0 t_texStatic ("t_texStatic", 2D) = "white" {} f_magnetudeStatic ("f_magnetudeStatic", Float) = 0 f_scaleStatic ("f_scaleStatic", Float) = 0 f_offsetStatic ("f_offsetStatic", Float) = 0 t_texDirt ("t_texDirt", 2D) = "white" {} f_magnetudeDirt ("f_magnetudeDirt", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend [_GmlSrc] [_GmlDst]
        BlendOp [_GmlOp]
        ColorMask [_ColorMask]
        Pass {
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
            float GmlMod(float x,float y) { return x-y*floor(x/y); }
            float2 GmlMod(float2 x,float y) { return x-y*floor(x/y); }
            float4 GmlSample(sampler2D image,float2 uv) { return tex2D(image,float2(uv.x,1-uv.y)); }
            float2 GmlVec2(float value) { return float2(value,value); }
            float2 GmlVec2(float2 value) { return value; }
            float2 GmlVec2(float3 value) { return value.xy; }
            float2 GmlVec2(float4 value) { return value.xy; }
            float3 GmlVec3(float value) { return float3(value,value,value); }
            float3 GmlVec3(float3 value) { return value; }
            float3 GmlVec3(float4 value) { return value.xyz; }
            float4 GmlVec4(float value) { return float4(value,value,value,value); }
            float4 GmlVec4(float4 value) { return value; }
            


















sampler2D t_texNoise;
float f_magnetudeNoise;
float f_offsetNoise;
sampler2D t_texStatic;
float f_magnetudeStatic;
float f_scaleStatic;
float f_offsetStatic;
sampler2D t_texDirt;
float f_magnetudeDirt;




float RGB2Y(float3 _rgb) {
    return dot(_rgb, float3(0.29900, 0.58700, 0.11400));
}

void GmlMain()
{
    float2 offset = float2(sin(f_offsetNoise), cos(f_offsetNoise));
    
    float staticOffset = 0.0;
    float staticMask = GmlSample( t_texStatic, v_vTexcoord + float2(offset.x, 0.0) ).g;
    
    if( f_magnetudeStatic > 0.0 ) {
        staticOffset = (RGB2Y(GmlSample( t_texNoise, float2(offset.x, v_vTexcoord.y) ).rgb)-0.5)*2.0*staticMask*f_magnetudeStatic;
    }
    
    float4 o = GmlSample( gm_BaseTexture, v_vTexcoord + float2(staticOffset, 0.0) );
    float3 noise = GmlSample( t_texNoise, v_vTexcoord + float2(offset.x + staticOffset, offset.y) ).rgb;

    if( f_magnetudeNoise > 0.0 )
        o.rgb = lerp( o.rgb, noise, f_magnetudeNoise );
    else if( f_magnetudeNoise < 0.0 )
        o.rgb = lerp( o.rgb, o.rgb*noise, -f_magnetudeNoise );

    if( f_magnetudeDirt > 0.0 ) {
        float3 dirt = GmlSample( t_texDirt, v_vTexcoord + float2(offset.y, 0.0) ).rgb*10.0*staticMask*f_magnetudeDirt;
        dirt.r = clamp(dirt.r, 0.0, 1.0);
        dirt.g = clamp(dirt.g, 0.0, 1.0);
        dirt.b = clamp(dirt.b, 0.0, 1.0);
        
        o.rgb = o.rgb*(float3(1.0,1.0,1.0)-dirt)+dirt;
    }
    
    GmlResult = o;
}


            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            float4 frag(v2f i):SV_Target {
                v_vTexcoord=float2(i.uv.x,1-i.uv.y);
                v_vColour=i.color; gl_FragCoord=i.vertex;
                GmlResult=float4(0,0,0,0); GmlMain(); return GmlResult;
            }
            ENDCG
        }
    }
}
