Shader "Vivid/Original/shader_times_main"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 samplerRandom ("samplerRandom", 2D) = "white" {} time ("time", Float) = 0 uGlitchAmp ("uGlitchAmp", Float) = 0 UHnoise ("UHnoise", Float) = 0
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
            






#define saturate(x) clamp(x,0.,1.)
#define lofi(x,d) (floor((x)/(d))*(d))

sampler2D samplerRandom;
float time;
float uGlitchAmp;
float UHnoise;

float fractSin( float x ) {
  return frac( 127.461 * sin( 228.671 * x ) );
}

float2 doDeform( float2 uv ) {
  float2 sum = float2(0.0,0.0);
  float p = 1.0;
  if ( uGlitchAmp != 0.0 ) {
    for ( int i = 0; i < 4; i ++ ) {
      p *= 0.4;
      float2 v = float2( 0.0, lofi( uv.y, 0.2 * p ) );
      float modOffset = fractSin( v.y );
      v.x = lofi( uv.x + modOffset, p ) - modOffset;
      float4 tex = GmlSample( samplerRandom, frac( v + 0.1 * time ) );
      sum += lerp( 1.0 - (uGlitchAmp*0.6), 1.0, p ) < tex.z ? ( tex.xy - 0.5 ) * p : float2(0.0,0.0);
    }
  }
  sum.x += 0.0 != UHnoise
    ? UHnoise * ( GmlSample( samplerRandom, float2( uv.y, frac( 0.2 * time ) ) ).x - 0.5 )
    : 0.0;
  return sum;
}

void GmlMain() {
  float2 uv = v_vTexcoord;
  float2 deform = doDeform( uv );
  float3 tex = float3(
    GmlSample( gm_BaseTexture, ( frac( uv + 0.6 * deform ) ) ).x,
    GmlSample( gm_BaseTexture, ( frac( uv + 0.8 * deform ) ) ).y,
    GmlSample( gm_BaseTexture, ( frac( uv +       deform ) ) ).z
  );

  float3 col = tex;

  GmlResult = float4( col, 1.0 );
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
