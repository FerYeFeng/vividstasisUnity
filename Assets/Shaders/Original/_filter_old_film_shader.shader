Shader "Vivid/Original/_filter_old_film_shader"
{
    Properties {
        _BlitSource ("Fullscreen Source", Float) = 0
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pTime ("gm_pTime", Float) = 0 gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) gm_pSurfaceTexelSize ("gm_pSurfaceTexelSize", Vector) = (0,0,0,0) g_OldFilmFlickerIntensity ("g_OldFilmFlickerIntensity", Float) = 0 g_OldFilmFlickerSpeed ("g_OldFilmFlickerSpeed", Float) = 0 g_OldFilmJitterIntensity ("g_OldFilmJitterIntensity", Float) = 0 g_OldFilmSaturation ("g_OldFilmSaturation", Float) = 0 g_OldFilmSpeckIntensity ("g_OldFilmSpeckIntensity", Float) = 0 g_OldFilmBarScale ("g_OldFilmBarScale", Float) = 0 g_OldFilmBarSpeed ("g_OldFilmBarSpeed", Float) = 0 g_OldFilmBarFrequency ("g_OldFilmBarFrequency", Float) = 0 g_OldFilmRingScale ("g_OldFilmRingScale", Float) = 0 g_OldFilmRingSharpness ("g_OldFilmRingSharpness", Float) = 0 g_OldFilmRingIntensity ("g_OldFilmRingIntensity", Float) = 0 g_OldFilmTexture ("g_OldFilmTexture", 2D) = "white" {} g_OldFilmTextureTexelSize ("g_OldFilmTextureTexelSize", Vector) = (0,0,0,0)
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
            float _BlitSource;
            #define gm_BaseTexture _MainTex
            static float2 v_vTexcoord;
            static float4 v_vColour;
            static float4 GmlResult;
            static float4 gl_FragCoord;
            float GmlMod(float x,float y) { return x-y*floor(x/y); }
            float2 GmlMod(float2 x,float y) { return x-y*floor(x/y); }
            float4 GmlSample(sampler2D image,float2 uv) { return tex2D(image,lerp(float2(uv.x,1-uv.y),uv,_BlitSource)); }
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


float g_OldFilmFlickerIntensity;

float g_OldFilmFlickerSpeed;

float g_OldFilmJitterIntensity;

float g_OldFilmSaturation;

float g_OldFilmSpeckIntensity;

float g_OldFilmBarScale;

float g_OldFilmBarSpeed;

float g_OldFilmBarFrequency;

float g_OldFilmRingScale;

float g_OldFilmRingSharpness;

float g_OldFilmRingIntensity;


sampler2D g_OldFilmTexture;

float2 g_OldFilmTextureTexelSize;


float4 noise_sample(float2 p)
{
	float2 f = floor(p);
	float2 s = p-f;
	
	s *= s*(3.0-s*2.0);

	return GmlSample(g_OldFilmTexture, (f+s+0.5) * g_OldFilmTextureTexelSize);
}

float noise_fractal(in float2 p)
{
	
	float2x2 trans = float2x2(-0.7373688, -0.6754904, 0.6754904, -0.7373688) * 2.5;

	
	float total = 0.0;
	
	for(int i = 0; i<3; i++)
	{
		p = mul(trans, p);
		total += noise_sample(p+gm_pTime*9.)[i];
	}
	
	return total;
}
void GmlMain()
{
	
	float2 offset_coord = v_vTexcoord * 0.1 + g_OldFilmFlickerSpeed;
	
	float3 offset = noise_sample(offset_coord).rgb - 0.5;
	
	float flicker = offset.b * g_OldFilmFlickerIntensity;

	
	float2 coord = v_vTexcoord + offset.xy * g_OldFilmJitterIntensity * gm_pSurfaceTexelSize;
	
	float4 base_colour = GmlSample(gm_BaseTexture, coord);

	
	float2 pixel = coord * gm_pSurfaceDimensions;

	
	float2 noise_coord = pixel * g_OldFilmTextureTexelSize;

	
	float2 speck_coord = noise_coord*0.7;

	
	float noise = noise_fractal(speck_coord);
	
	float speck = clamp((noise - g_OldFilmSpeckIntensity) * 4.0, 0.0, 1.0);

	
	float2 bar_coord = noise_coord.x*float2(5,2)/g_OldFilmBarScale + noise_coord.y*float2(0,6e-3);
	
	bar_coord += float2(-2e2,5e2)*g_OldFilmBarSpeed;
	
	float bar = max(1.0 - exp(0.5 - noise - noise_sample(bar_coord).b*g_OldFilmBarFrequency),0.0);

	
	float2 ring_coord = noise_coord / g_OldFilmRingScale * float2(0.1, 0.06);
	
	float ring = noise_fractal(ring_coord) + noise*0.03;
	
	float bias = noise_sample(ring_coord + offset.xy*9.0).r * 20.0 - 2.0;
	
	ring = clamp(abs(ring-2.0) * g_OldFilmRingSharpness + bias, 1.0-g_OldFilmRingIntensity, 1.0);

	
	float light = speck * ring * bar + flicker;

	
	float gray = dot(base_colour.rgb, float3(0.299, 0.587, 0.114));

	
	float4 colour = base_colour;
	
	colour.rgb = (gray + (colour.rgb - gray) * g_OldFilmSaturation) * light;
	
	GmlResult = v_vColour * colour;
}

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            float4 frag(v2f i):SV_Target {
                v_vTexcoord=lerp(float2(i.uv.x,1-i.uv.y),i.uv,_BlitSource);
                v_vColour=lerp(i.color,float4(1,1,1,1),_BlitSource); gl_FragCoord=i.vertex;
                GmlResult=float4(0,0,0,0); GmlMain(); return GmlResult;
            }
            ENDCG
        }
    }
}
