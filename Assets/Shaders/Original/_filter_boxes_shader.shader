Shader "Vivid/Original/_filter_boxes_shader"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 gm_pTime ("gm_pTime", Float) = 0 gm_pSurfaceDimensions ("gm_pSurfaceDimensions", Vector) = (0,0,0,0) gm_pSurfaceTexelSize ("gm_pSurfaceTexelSize", Vector) = (0,0,0,0) gm_pCamOffset ("gm_pCamOffset", Vector) = (0,0,0,0) gm_pPreMultiplyAlpha ("gm_pPreMultiplyAlpha", Float) = 0 g_BoxesScale ("g_BoxesScale", Float) = 0 g_BoxesSize ("g_BoxesSize", Vector) = (0,0,0,0) g_BoxesOffset ("g_BoxesOffset", Vector) = (0,0,0,0) g_BoxesDisplacement ("g_BoxesDisplacement", Float) = 0 g_BoxesSpeed ("g_BoxesSpeed", Float) = 0 g_BoxesAngle ("g_BoxesAngle", Float) = 0 g_BoxesRotation ("g_BoxesRotation", Vector) = (0,0,0,0) g_BoxesRoundness ("g_BoxesRoundness", Float) = 0 g_BoxesColourSpeed ("g_BoxesColourSpeed", Float) = 0 g_BoxesColours ("g_BoxesColours", Float) = 0 g_BoxesSharpness ("g_BoxesSharpness", Float) = 0 g_BoxesPalette ("g_BoxesPalette", 2D) = "white" {}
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


float gm_pPreMultiplyAlpha;


float g_BoxesScale;

float2 g_BoxesSize;

float2 g_BoxesOffset;

float g_BoxesDisplacement;

float g_BoxesSpeed;

float g_BoxesAngle;

float2 g_BoxesRotation;


float g_BoxesRoundness;

float g_BoxesColourSpeed;

float g_BoxesColours;

float g_BoxesSharpness;


sampler2D g_BoxesPalette;


#define HALF_PI 1.570796
#define DOUBLE_PI 6.283185307


float4 palette(float p, float r)
{
	
	float rcp = 1.0 / g_BoxesColours;
	
	float2 coord = float2((floor(p * g_BoxesColours) + 0.5) * rcp, g_BoxesColourSpeed);
	
 	return GmlSample(g_BoxesPalette, coord);
}

float2 wave(float2 p)
{
 	return sin((g_BoxesSpeed * DOUBLE_PI) + p.yx + cos(float2(p.x*.78-p.y*.11,p.x*.07+p.y*.89))) * g_BoxesDisplacement * 0.7+0.5;
}

float4 hash(float2 p)
{
 	return frac(sin(p.x * float4(45,61,53,50) - p.y * float4(52,63,42,59))*394.);
}

void GmlMain()
{
	
	float4 colour = v_vColour * GmlSample(gm_BaseTexture, v_vTexcoord);

	
	float2 pixel = v_vTexcoord * gm_pSurfaceDimensions - gm_pCamOffset;
	
	float2 coord = pixel / g_BoxesScale;
	
	float2 sub = frac(coord);
	
	float2 cell = coord - sub;
	
	float edge = 1.0 / g_BoxesSharpness / g_BoxesScale;

	
	for(int x = -1; x<=1; x++)
	for(int y = -1; y<=1; y++)
	{
		
		float2 current_cell = cell + float2(x,y);
		
		float4 rand = hash(current_cell + 1.0);
		
		float angle =  lerp(g_BoxesRotation.x, g_BoxesRotation.y, rand.x) * gm_pTime;
		
		float2 vect = cos( -(g_BoxesAngle * (HALF_PI / 90.0) + angle) + float2(0, HALF_PI));
		
		float2 rotate0 = vect; float2 rotate1 = float2(-vect.y,vect.x);
		
		float2 offset = current_cell + wave(current_cell);

		
		float size = lerp(g_BoxesSize[0], g_BoxesSize[1], rand.y) * 0.5;
		
		float2 square = max(abs(float2(dot(coord-offset,rotate0),dot(coord-offset,rotate1))) + size * (g_BoxesRoundness - 1.0) - edge, 0.0);
		
		float dist =  size * g_BoxesRoundness - length(square);
		
		float4 box_colour = palette(rand.z, rand.w);
		
		float alpha = clamp(dist * g_BoxesScale * g_BoxesSharpness + 1.0, 0.0, 1.0) * box_colour.a;		

		
		if (gm_pPreMultiplyAlpha > 0.0)
		{			
			box_colour *= colour.a;
		}				
		colour.rgb = lerp(colour.rgb, box_colour.rgb, alpha);
	}

	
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
