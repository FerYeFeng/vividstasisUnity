Shader "Vivid/Original/shader_angelstar_main"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 uBarrelAmp ("uBarrelAmp", Float) = 0 uGrayAmp ("uGrayAmp", Float) = 0 uVigAmp ("uVigAmp", Float) = 0 uFishAmp ("uFishAmp", Float) = 0 uHDistortAmp ("uHDistortAmp", Float) = 0 aberrationx ("aberrationx", Float) = 0 aberrationy ("aberrationy", Float) = 0 time ("time", Float) = 0 bloom ("bloom", Float) = 0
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
            




#define BARREL_ITER 10
#define BARREL_AMP 0.5
#define BARREL_DIFF 0.5

#define HUGE 9E16
#define PI 3.14159265
#define saturate(i) clamp(i,0.,1.)

const float blurSize = 4.0/512.0;






float uBarrelAmp;
float uGrayAmp;
float uVigAmp;
float uFishAmp;
float uHDistortAmp;
float aberrationx;
float aberrationy;
float time;
float bloom;



float gray( float3 rgb ) {
  return 0.299 * rgb.r + 0.587 * rgb.g + 0.114 * rgb.b;
}

float rand(float2 co){
    return frac(sin(dot(co.xy ,float2(12.9898,78.233))) * 43758.5453);
}

bool isValidUV( float2 v ) { return 0.0 < v.x && v.x < 1.0 && 0.0 < v.y && v.y < 1.0; }

float3 barrel( float amp, float2 uv ) {
	float corn = length( float2(0.5,0.5) );
	float a = min( 3.0 * sqrt( amp ), corn * PI );
	float zoom = corn / ( tan( corn * a ) + corn );
	float2 p = saturate(
    ( uv + normalize( uv - 0.5 ) * tan( length( uv - 0.5 ) * a ) ) * zoom +
    0.5 * ( 1.0 - zoom )
  );
  
  
	
	float4 cola;
	if (aberrationx == 0.0 && aberrationy == 0.0)
	{
		cola = GmlVec4(GmlSample( gm_BaseTexture, (p) ));
	}
	else
	{
		float r = GmlSample( gm_BaseTexture, (float2(p.x+.02*aberrationx,p.y+.02*aberrationy)) ).r;
		float g = GmlSample( gm_BaseTexture, (p)                                              ).g;
		float b = GmlSample( gm_BaseTexture, (float2(p.x-.02*aberrationx,p.y-.02*aberrationy)) ).b;
		cola = float4(r, g, b, 1.0);
	}
  
	return cola.xyz;
}



void GmlMain()
{
	float2 uv = v_vTexcoord;
	
	float2 resolution = float2(320.0, 180.0);
	
	
	uv.x = uv.x - (uHDistortAmp/2.0) + (rand(float2(v_vTexcoord.y, time)) * uHDistortAmp);
  
	
	uv -= 0.5;
	uv *= 1.0 - uFishAmp / 2.0;

	float r = sqrt(dot(uv,uv));
	uv *= 1.0 + r * uFishAmp;
	uv += 0.5;

	float2 res = resolution;
	uv = clamp( uv, 1.0 / res, (res - 1.0) / res );

	float3 tex = float3(0.0,0.0,0.0);
	
	float testBarrel = max(uBarrelAmp,0.0);
	
	
	for ( int i = 0; i < BARREL_ITER; i ++ ) {
		float fi = ( float( i ) + 0.5 ) / float( BARREL_ITER );
		float3 a = saturate( float3(
		    1.0 - 3.0 * abs( 1.0 / 6.0 - fi ),
		    1.0 - 3.0 * abs( 1.0 / 2.0 - fi ),
		    1.0 - 3.0 * abs( 5.0 / 6.0 - fi )
		) ) / float( BARREL_ITER ) * 4.0;
		float3 b = GmlVec3(1.0 / float(BARREL_ITER));
		tex += lerp(b, a, smoothstep(0.0, 0.2, testBarrel)) * barrel( BARREL_AMP * testBarrel + BARREL_DIFF * testBarrel * fi, uv );
	}
	
	
	float3 grayOut = GmlVec3(gray(tex.rgb));
	tex = lerp( tex, grayOut, uGrayAmp );
	
	
	float2 fragCoord = uv * resolution;
	float3 coli = tex.xyz;

	float len = length( fragCoord - resolution * 0.5 ) / resolution.x;
	coli -= uVigAmp * float3( 0.1, 0.3, 0.3 ) * len;

	
	coli = lerp(
		coli,
		float3(
		    smoothstep( 0.0, 1.0, coli.x ),
		    smoothstep( 0.2, 0.8, coli.y ),
		    smoothstep( -0.1, 1.1, coli.z )
		),
		uVigAmp
	);
	
    GmlResult = float4 (coli, 1.0);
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
