Shader "Vivid/Original/_filter_underwater_shader"
{
    Properties {
        _BlitSource ("Fullscreen Source", Float) = 0
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) gm_pPreMultiplyAlpha ("gm_pPreMultiplyAlpha", Float) = 0 gm_pSurfaceTexelSize ("gm_pSurfaceTexelSize", Vector) = (0,0,0,0) gm_pCamOffset ("gm_pCamOffset", Vector) = (0,0,0,0) gm_pTime ("gm_pTime", Float) = 0 g_DistortTexture ("g_DistortTexture", 2D) = "white" {} g_DistortTextureTexelSize ("g_DistortTextureTexelSize", Vector) = (0,0,0,0) g_Distort1Speed ("g_Distort1Speed", Float) = 0 g_Distort2Speed ("g_Distort2Speed", Float) = 0 g_Distort1Scale ("g_Distort1Scale", Vector) = (0,0,0,0) g_Distort2Scale ("g_Distort2Scale", Vector) = (0,0,0,0) g_Distort1Amount ("g_Distort1Amount", Float) = 0 g_Distort2Amount ("g_Distort2Amount", Float) = 0 g_ChromaSpreadAmount ("g_ChromaSpreadAmount", Float) = 0 g_CamOffsetScale ("g_CamOffsetScale", Float) = 0 g_GlintCol ("g_GlintCol", Vector) = (0,0,0,0) g_TintCol ("g_TintCol", Vector) = (0,0,0,0) g_AddCol ("g_AddCol", Vector) = (0,0,0,0)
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
            float4 GmlSample(sampler2D image,float2 uv) {
                return tex2D(image,lerp(float2(uv.x,1-uv.y),uv,_BlitSource));
            }
            float2 GmlVec2(float value) { return float2(value,value); }
            float2 GmlVec2(float2 value) { return value; }
            float2 GmlVec2(float3 value) { return value.xy; }
            float2 GmlVec2(float4 value) { return value.xy; }
            float3 GmlVec3(float value) { return float3(value,value,value); }
            float3 GmlVec3(float3 value) { return value; }
            float3 GmlVec3(float4 value) { return value.xyz; }
            float4 GmlVec4(float value) { return float4(value,value,value,value); }
            float4 GmlVec4(float4 value) { return value; }
            






float2 gm_pSurfaceDimensions;
float gm_pPreMultiplyAlpha;
float2 gm_pSurfaceTexelSize;
float2 gm_pCamOffset;
float gm_pTime;

sampler2D g_DistortTexture;

float2 g_DistortTextureTexelSize;
float g_Distort1Speed;
float g_Distort2Speed;
float2 g_Distort1Scale;
float2 g_Distort2Scale;
float g_Distort1Amount;
float g_Distort2Amount;
float g_ChromaSpreadAmount;
float g_CamOffsetScale;
float4 g_GlintCol;
float4 g_TintCol;
float4 g_AddCol;

void GmlMain()
{
	
	float2 rcpDistort1Scale = float2(1.0 / g_Distort1Scale.x, 1.0 / g_Distort1Scale.y);
	float2 rcpDistort2Scale = float2(1.0 / g_Distort2Scale.x, 1.0 / g_Distort2Scale.y);
	
	float2 noise1coord = ((v_vTexcoord * gm_pSurfaceDimensions) * g_DistortTextureTexelSize) * rcpDistort1Scale;
	float2 noise2coord = ((v_vTexcoord * gm_pSurfaceDimensions) * g_DistortTextureTexelSize) * rcpDistort2Scale;	
	noise1coord.y += g_Distort1Speed;
	noise2coord.y += g_Distort2Speed;	
	
	noise1coord += (gm_pCamOffset * g_DistortTextureTexelSize) * rcpDistort1Scale * g_CamOffsetScale;	
	noise2coord += (gm_pCamOffset * g_DistortTextureTexelSize) * rcpDistort2Scale * g_CamOffsetScale;
	
	float4 noise1col = GmlSample( g_DistortTexture, noise1coord );
	float4 noise2col = GmlSample( g_DistortTexture, noise2coord );	
	noise1col -= 0.5;
	noise2col -= 0.5;	
	
	float4 blendednoisecol = (noise1col * g_Distort1Amount) + (noise2col * g_Distort2Amount);	
	
	float4 tempcol = blendednoisecol / ((g_Distort1Amount + g_Distort2Amount) * 0.5);	
	float colscale = dot(tempcol.rg, tempcol.rg);
	colscale *= 0.70711;
	colscale *= colscale;
	colscale *= colscale;	
	
	float2 sampleoffset = blendednoisecol.xy * gm_pSurfaceTexelSize;
	float2 sampleoffset_r = sampleoffset * (1.0 + g_ChromaSpreadAmount);
	float2 sampleoffset_g = sampleoffset * (1.0 + (g_ChromaSpreadAmount * 0.5));
	float2 sampleoffset_b = sampleoffset * 1.0;
	
	float4 wobbledcol;
	wobbledcol.r = GmlSample( gm_BaseTexture, v_vTexcoord + sampleoffset_r ).r;
	wobbledcol.g = GmlSample( gm_BaseTexture, v_vTexcoord + sampleoffset_g ).g;
	wobbledcol.b = GmlSample( gm_BaseTexture, v_vTexcoord + sampleoffset_b ).b;
	wobbledcol.a = GmlSample( gm_BaseTexture, v_vTexcoord + sampleoffset_r ).a;

	float colmul = 1.0;
	if (gm_pPreMultiplyAlpha > 0.0)
	{
		colmul = wobbledcol.a;
	}
	
	wobbledcol.rgb += float3(colscale, colscale, colscale) * (g_GlintCol.rgb * colmul);
	wobbledcol.rgb *= g_TintCol.rgb;
	wobbledcol.rgb += (g_AddCol.rgb * colmul);
	    
	GmlResult = v_vColour * wobbledcol;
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
