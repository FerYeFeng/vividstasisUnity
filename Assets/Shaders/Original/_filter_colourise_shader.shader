Shader "Vivid/Original/_filter_colourise_shader"
{
    Properties {
        _BlitSource ("Fullscreen Source", Float) = 0
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) gm_pPreMultiplyAlpha ("gm_pPreMultiplyAlpha", Float) = 0 g_Intensity ("g_Intensity", Float) = 0 g_TintCol ("g_TintCol", Vector) = (0,0,0,0)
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
            





float2 gm_pSurfaceDimensions;
float gm_pPreMultiplyAlpha;
float g_Intensity;
float4 g_TintCol;

float YUVval(float4 _rgb)
{
	return dot(float3(0.299, 0.587, 0.114), _rgb.rgb);
}

void GmlMain()
{
	
	float4 texcol = GmlSample( gm_BaseTexture, v_vTexcoord);
	if (gm_pPreMultiplyAlpha > 0.0)
	{
		texcol.a += 0.001;
		texcol.rgb /= texcol.a;
	}
	
	float tintval = YUVval(g_TintCol);
	float texval = YUVval(texcol);
	
	float4 outcol;
	if (texval < tintval)
	{
		outcol = lerp(float4(0.0, 0.0, 0.0, 1.0), g_TintCol, texval / tintval);
	}
	else if (texval < 1.0)
	{
		outcol = lerp(g_TintCol, float4(1.0, 1.0, 1.0, 1.0), (texval - tintval) / (1.0 - tintval));
	}
	else
	{
		outcol = float4(1.0, 1.0, 1.0, 1.0);	
	}

	if (gm_pPreMultiplyAlpha > 0.0)
	{		
		outcol.rgb *= texcol.a;
		texcol.a -= 0.001;
	}
	
	outcol.a = texcol.a;	
	
	GmlResult = lerp(texcol, outcol, g_Intensity);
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
