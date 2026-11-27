Shader "Vivid/Original/shader_ram_main"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 samplerRandom ("samplerRandom", 2D) = "white" {} time ("time", Float) = 0 stime ("stime", Float) = 0 glitchAmp ("glitchAmp", Float) = 0 twist1 ("twist1", Vector) = (0,0,0,0) twist2 ("twist2", Vector) = (0,0,0,0) twist3 ("twist3", Vector) = (0,0,0,0) twist4 ("twist4", Vector) = (0,0,0,0) move ("move", Vector) = (0,0,0,0) tanm ("tanm", Vector) = (0,0,0,0) sinm ("sinm", Vector) = (0,0,0,0) cosm ("cosm", Vector) = (0,0,0,0) fish ("fish", Float) = 0 howGray ("howGray", Float) = 0 vig ("vig", Float) = 0 bloom ("bloom", Float) = 0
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
            






const float blurSize = 4.0/512.0;

#define saturate(x) clamp(x,0.,1.)
#define lofi(x,d) (floor((x)/(d))*(d))
#define PI 3.1415927

sampler2D samplerRandom;
float time;
float stime;
float glitchAmp;

float4 twist1;
float4 twist2;
float4 twist3;
float4 twist4;

float2 move;

float3 tanm;
float3 sinm;
float3 cosm;

float fish;

float howGray;
float vig;
float bloom;


float fractSin( float x ) {
  return frac( 127.461 * sin( 228.671 * x ) );
}

float gray( float3 _i ) {
  return dot( _i, float3( 0.299, 0.587, 0.114 ) );
}

float2 doDeform( float2 uv ) {
  float2 sum = float2(0.0,0.0);
  float p = 1.0;
  if ( glitchAmp != 0.0 ) {
    for ( int i = 0; i < 4; i ++ ) {
      p *= 0.4;
      float2 v = float2( 0.0, lofi( uv.y, 0.2 * p ) );
      float modOffset = fractSin( v.y );
      v.x = lofi( uv.x + modOffset, p ) - modOffset;
      float4 tex = GmlSample( samplerRandom, frac( v + 0.1 * (time+stime) ) );
      sum += lerp( 1.0 - glitchAmp, 1.0, p ) < tex.z ? ( tex.xy - 0.5 ) * p : float2(0.0,0.0);
    }
  }
  return sum;
}


float2 Spiral( float2 p, float2 o, float a, float d)
{
    p.x=p.x-o.x;
    p.y=p.y-o.y;
	float maxdist = d;
    float r = length(p);
    float theta = lerp(atan2(p.y,p.x) + ((1.0/(r*r))*a*0.05), atan2(p.y,p.x), r/maxdist);
	
    float x = r * cos(theta);
    float y = r * sin(theta);
	
	if (r > maxdist)
	{
		x = p.x;
		y = p.y;
	}
	
    return float2(x+o.x, y+o.y);
}

void GmlMain() {

	float2 uv = Spiral(Spiral(Spiral(Spiral(v_vTexcoord, 
					float2(twist1.x,1.0-twist1.y), twist1.z, twist1.a),
					float2(twist2.x,1.0-twist2.y), twist2.z, twist2.a),
					float2(twist3.x,1.0-twist3.y), twist3.z, twist3.a),
					float2(twist4.x,1.0-twist4.y), twist4.z, twist4.a);
					
  
	float2 deform = doDeform( uv );
  
	uv.x += sinm.x*(sin((8.0*(1.0-uv.y)*(1.0/sinm.y)) + sinm.z * PI * 2.0)*0.06);
	uv.y += cosm.x*(cos((8.0*uv.x*(1.0/cosm.y)) + cosm.z * PI * 2.0)*0.06);
	uv.x += tanm.x*(tan((8.0*(1.0-uv.y)*(1.0/tanm.y)) + tanm.z * PI * 2.0)*0.06);
	
	
	uv -= 0.5;
	uv *= 1.0 - fish / 2.0;

	float r = sqrt(dot(uv,uv));
	uv *= 1.0 + r * fish;
	uv += 0.5;
	
	uv += move;
  
	if( uv.x < 0.0 || uv.y < 0.0 ){
		discard;
	}

	float3 tex = float3(
		GmlSample( gm_BaseTexture,  frac( uv + 0.6 * deform ) ).x,
		GmlSample( gm_BaseTexture,  frac( uv + 0.8 * deform ) ).y,
		GmlSample( gm_BaseTexture,  frac( uv +       deform ) ).z
	);
	
	
	float2 resolution = float2(320.0, 180.0);
	
	float2 fragCoord = uv * resolution;
	float3 col = tex;

	float len = length( fragCoord - resolution * 0.5 ) / resolution.x;
	col -= vig * float3( 0.1, 0.3, 0.3 ) * 10.0 * pow(max(len,0.0),2.0);

	
	col = lerp(
		col,
		float3(
		    smoothstep( 0.0, 1.0, col.x ),
		    smoothstep( 0.2, 0.8, col.y ),
		    smoothstep( -0.1, 1.1, col.z )
		),
		vig*0.2
	);

	float3 coli = lerp(
		col,
		GmlVec3(gray(col)),
		howGray
	);
	
	float4 sum = float4(0.0,0.0,0.0,0.0);
	if (bloom != 0.0){		
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x - 4.0*blurSize, v_vTexcoord.y)) * 0.05;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x - 3.0*blurSize, v_vTexcoord.y)) * 0.09;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x - 2.0*blurSize, v_vTexcoord.y)) * 0.12;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x - blurSize, v_vTexcoord.y)) * 0.15;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y)) * 0.16;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x + blurSize, v_vTexcoord.y)) * 0.15;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x + 2.0*blurSize, v_vTexcoord.y)) * 0.12;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x + 3.0*blurSize, v_vTexcoord.y)) * 0.09;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x + 4.0*blurSize, v_vTexcoord.y)) * 0.05;
	   
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y - 2.0*blurSize)) * 0.12;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y - blurSize)) * 0.15;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y)) * 0.16;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y + blurSize)) * 0.15;
		sum += GmlSample(gm_BaseTexture, float2(v_vTexcoord.x, v_vTexcoord.y + 2.0*blurSize)) * 0.12;
	}

	GmlResult = (sum * bloom * .7) + float4( coli, 1.0 );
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
