Shader "Vivid/Original/_filter_stripes_shader"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pTime ("gm_pTime", Float) = 0 gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) gm_pSurfaceTexelSize ("gm_pSurfaceTexelSize", Vector) = (0,0,0,0) gm_pCamOffset ("gm_pCamOffset", Vector) = (0,0,0,0) g_StripesWidth ("g_StripesWidth", Float) = 0 g_StripesDirection ("g_StripesDirection", Float) = 0 g_StripesOffset ("g_StripesOffset", Vector) = (0,0,0,0) g_StripesDisplacement ("g_StripesDisplacement", Float) = 0 g_StripesSpeed ("g_StripesSpeed", Float) = 0 g_StripesFrequency ("g_StripesFrequency", Float) = 0 g_StripesAmplitude ("g_StripesAmplitude", Float) = 0 g_StripesColours ("g_StripesColours", Float) = 0 g_StripesSharpness ("g_StripesSharpness", Float) = 0 g_StripesPalette ("g_StripesPalette", 2D) = "white" {}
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
            






float gm_pTime;

float2 gm_pSurfaceDimensions;

float2 gm_pSurfaceTexelSize;

float2 gm_pCamOffset;


float g_StripesWidth;

float g_StripesDirection;

float2  g_StripesOffset;

float g_StripesDisplacement;

float g_StripesSpeed;

float g_StripesFrequency;

float g_StripesAmplitude;

float g_StripesColours;

float g_StripesSharpness;


sampler2D g_StripesPalette;

#define TAU 6.283185307


float4 palette(float p)
{
	
	float rcp = 1.0 / g_StripesColours;
	
 	return GmlSample(g_StripesPalette, float2(p, g_StripesSpeed) * rcp);
}

float wave(float p)
{
	float t = g_StripesSpeed * TAU;
 	return sin(p + t + 0.6 * cos(p * 0.91 - t)) * 0.5 * g_StripesDisplacement;
}

void GmlMain()
{
	
	float4 colour = v_vColour * GmlSample(gm_BaseTexture, v_vTexcoord);

	
	float rcp  = 1.0 / g_StripesWidth;
	
	float angle = radians(g_StripesDirection);
	
	float2 dir = float2(cos(angle), -sin(angle));

	
	float2 pixel = v_vTexcoord * gm_pSurfaceDimensions - gm_pCamOffset;
	
	pixel -= g_StripesOffset;
	
	float pos = dot(pixel, dir * rcp);
	
	float side = dot(pixel, float2(dir.y,-dir.x));

	
	float scale = 3.1415 / g_StripesFrequency;
	
	pos += cos(side * scale) * rcp * g_StripesAmplitude;

	
	float w0 = wave(pos);
	float w1 = wave(pos + rcp);
	
    float d = g_StripesSharpness / abs(w0 - w1 - rcp);
	
	float p = floor(pos + w0) + clamp((frac(pos + w0)-0.5) * d + 0.5, 0.0, 1.0) + 0.5;
	
    float4 stripe_colour = palette(p);

	
	stripe_colour.a *= colour.a;

	
	colour.rgb = lerp(colour.rgb, stripe_colour.rgb, stripe_colour.a);
    GmlResult = colour;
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
