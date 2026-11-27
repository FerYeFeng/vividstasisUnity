Shader "Vivid/Original/shader_00_sine"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 xspd ("xspd", Float) = 0 xamp ("xamp", Float) = 0 xperiod ("xperiod", Float) = 0 yspd ("yspd", Float) = 0 yamp ("yamp", Float) = 0 yperiod ("yperiod", Float) = 0 ct ("ct", Float) = 0 ft ("ft", Float) = 0 cb ("cb", Float) = 0 fb ("fb", Float) = 0 cl ("cl", Float) = 0 fl ("fl", Float) = 0 cr ("cr", Float) = 0 fr ("fr", Float) = 0 Time ("Time", Float) = 0 Texel ("Texel", Vector) = (0,0,0,0)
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
            



float xspd;
float xamp;
float xperiod;
float yspd;
float yamp;
float yperiod;

float ct;
float ft;
float cb;
float fb;
float cl;
float fl;
float cr;
float fr;

float Time;
float2 Texel;

void GmlMain()
{
	float2 uv = v_vTexcoord;
	
	float alp = 
		clamp( (uv.y - ct) * (1.0/max(ft,0.0001)) ,0.0,1.0)
		* clamp( ((1.0 - cb) - uv.y) * (1.0/max(fb,0.0001)) ,0.0,1.0)
		* clamp( (uv.x - cl) * (1.0/max(fl,0.0001)) ,0.0,1.0)
		* clamp( ((1.0- cr) - uv.x) * (1.0/max(fr,0.0001)) ,0.0,1.0);
	
    float xWave = sin(Time*xspd*3.1415927 + 180.0*3.1415927*v_vTexcoord.y*(1.0/xperiod)) * (xamp*Texel.x);
    float yWave = cos(Time*yspd*3.1415927 + 180.0*3.1415927*v_vTexcoord.x*(1.0/yperiod)) * (yamp*Texel.y);
	
	float4 col = v_vColour * GmlSample( gm_BaseTexture, v_vTexcoord + float2(xWave, yWave));
	
	col.a *= alp;
	
    GmlResult = col;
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
