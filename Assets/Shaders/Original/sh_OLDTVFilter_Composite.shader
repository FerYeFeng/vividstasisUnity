Shader "Vivid/Original/sh_OLDTVFilter_Composite"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 f_screenWidth ("f_screenWidth", Float) = 0 f_screenHeight ("f_screenHeight", Float) = 0 f_distortion ("f_distortion", Float) = 0 f_artifact ("f_artifact", Float) = 0 f_fringing ("f_fringing", Float) = 0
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
            










float f_screenWidth;
float f_screenHeight;
float f_distortion;
float f_artifact;
float f_fringing;
float a_kernel[3];



float RGB2Y(float3 _rgb) {
    return dot(_rgb, float3(0.29900, 0.58700, 0.11400));
}

float RGB2U(float3 _rgb) {
   return dot(_rgb, float3(-0.14713, -0.28886, 0.43600));
}

float RGB2V(float3 _rgb) {
   return dot(_rgb, float3(0.61500, -0.51499, -0.10001));
}

float3 RGB2YUV(float3 _rgb) {
    float3 _yuv;
    _yuv.r = RGB2Y(_rgb);
    _yuv.g = RGB2U(_rgb);
    _yuv.b = RGB2V(_rgb);

   return _yuv;
}

float YUV2R(float3 _yuv) {
   return dot(_yuv, float3(1, 0.00000, 1.13983));
}

float YUV2G(float3 _yuv) {
   return dot(_yuv, float3(1.0, -0.39465, -0.58060));
}

float YUV2B(float3 _yuv) {
    return dot(_yuv, float3(1.0, 2.03211, 0.00000));
}

float3 YUV2RGB(float3 _yuv) {
    float3 _rgb;
    _rgb.r = YUV2R(_yuv);
    _rgb.g = YUV2G(_yuv);
    _rgb.b = YUV2B(_yuv);

   return _rgb;
}

float Overlay(float I, float M) {
    I += 0.5;
    M += 0.5;
    return (I * (I + (2.0 * M)*(1.0 - I))) -0.5;
}

void GmlMain() {
    float even = GmlMod(abs(v_vTexcoord.x / f_screenWidth*0.5 + v_vTexcoord.y / f_screenHeight) + 0.5, 2.0);
    float d = f_screenWidth*(even - 0.5) * f_distortion;

    float4 o = GmlSample( gm_BaseTexture, v_vTexcoord );
    o += GmlSample( gm_BaseTexture, v_vTexcoord + float2( d, 0.0 ) );
    float3 yuv = RGB2YUV(o.rgb * 0.5);
    
    float3 c = float3(0.0, 0.0, 0.0);
    c += GmlSample( gm_BaseTexture, v_vTexcoord + float2(-f_screenWidth+d, 0.0 ) ).rgb * a_kernel[0];
    c += GmlSample( gm_BaseTexture, v_vTexcoord + float2( d, 0.0 ) ).rgb * a_kernel[1];
    c += GmlSample( gm_BaseTexture, v_vTexcoord + float2( f_screenWidth+d, 0.0 ) ).rgb * a_kernel[2];
    
    float yuvComposite = RGB2Y(c);
    
    if( floor(even) == 0.0 )
        yuvComposite = -yuvComposite;
        
    float artifact = yuvComposite * f_artifact;
    float fringing = yuvComposite * f_fringing;
    
    yuv.r = Overlay(yuv.r, artifact);
    yuv.g = Overlay(yuv.g, fringing);
    yuv.b = Overlay(yuv.b, fringing);

    o.rgb = YUV2RGB( yuv );

    GmlResult = o;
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
