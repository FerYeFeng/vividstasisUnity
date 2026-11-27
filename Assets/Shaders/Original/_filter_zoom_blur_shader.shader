Shader "Vivid/Original/_filter_zoom_blur_shader"
{
    Properties {
        _BlitSource ("Fullscreen Source", Float) = 0
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pSurfaceTexelSize ("gm_pSurfaceTexelSize", Vector) = (0,0,0,0) gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) g_ZoomBlurCenter ("g_ZoomBlurCenter", Vector) = (0,0,0,0) g_ZoomBlurIntensity ("g_ZoomBlurIntensity", Float) = 0 g_ZoomBlurFocusRadius ("g_ZoomBlurFocusRadius", Float) = 0 g_ZoomBlurTexture ("g_ZoomBlurTexture", 2D) = "white" {} g_ZoomBlurTextureTexelSize ("g_ZoomBlurTextureTexelSize", Vector) = (0,0,0,0)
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
            






float2 gm_pSurfaceTexelSize;

float2 gm_pSurfaceDimensions;


float2  g_ZoomBlurCenter;

float g_ZoomBlurIntensity;

float g_ZoomBlurFocusRadius;


sampler2D g_ZoomBlurTexture;

float2 g_ZoomBlurTextureTexelSize;


#define FADE 0.5

#define SAMPLES 64


#define STEP_SIZE 0.015625

void GmlMain()
{
	
	float4 samples_total = float4(0.0, 0.0, 0.0, 0.0);
	
	float weights_total = 0.0;
	
	
	float2 pixel_coord = v_vTexcoord * gm_pSurfaceDimensions;
	
	float2 pixel_center = g_ZoomBlurCenter * gm_pSurfaceDimensions;
	
	
	float2 noise_texcoord = pixel_coord * g_ZoomBlurTextureTexelSize;
	
	float noise = GmlSample(g_ZoomBlurTexture, noise_texcoord).r;
	
	
	float step_size = g_ZoomBlurIntensity * STEP_SIZE;
	
	float focus_dist = length(pixel_coord - pixel_center);
	
	step_size *= smoothstep(0.0, g_ZoomBlurFocusRadius, focus_dist);
	
	
	float pos = noise * step_size;
	
	float fade = noise * STEP_SIZE;
	
	
	for(int i = 0; i < SAMPLES; i++)
	{
		
		float2 sample_texcoord = lerp(v_vTexcoord, g_ZoomBlurCenter, pos);
		
		float4 sample = GmlSample(gm_BaseTexture, sample_texcoord);
		sample *= sample;
		
		float weight = 1.0 - fade * fade * FADE;
		
		
		samples_total += sample * weight;
		weights_total += weight;
		
		
		pos += step_size;
		
		fade += STEP_SIZE;
	}
	
	float4 blur_colour = sqrt(samples_total / weights_total);
	
	GmlResult = v_vColour * blur_colour;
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
