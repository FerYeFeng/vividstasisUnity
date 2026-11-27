Shader "Vivid/Original/sh_OLDTVFilter_Television"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {} _GmlSrc ("Source Blend", Float) = 5 _GmlDst ("Destination Blend", Float) = 10 _GmlOp ("Blend Operation", Float) = 0 f_screenWidth ("f_screenWidth", Float) = 0 f_brightness ("f_brightness", Float) = 0 f_contrast ("f_contrast", Float) = 0 f_saturation ("f_saturation", Float) = 0 f_sharpness ("f_sharpness", Float) = 0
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
float f_brightness;
float f_contrast;
float f_saturation;
float f_sharpness;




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
    return (I * (I + (2.0 * (M + 0.5)) * (1.0 - I)));
}

void GmlMain() {    
    float yuvComposite = 0.0;
    float4 o = GmlSample( gm_BaseTexture, v_vTexcoord );
    float3 yuv = RGB2YUV(o.rgb);
    
    
    if( f_sharpness != 0.0 ) {
        
        
        if( f_sharpness > 0.0 ) {
            a_kernel[0] = -1.0; a_kernel[1] = 2.0; a_kernel[2] = -1.0;
        } else {
            a_kernel[0] = 1.0; a_kernel[1] = 3.0; a_kernel[2] = 1.0;
        }
               
        int x = 0;
        float px = 0.0;
        
        for( x = -1; x <= 1; x++ ) {
            px = float(x) * f_screenWidth;
            yuvComposite += RGB2Y( GmlSample( gm_BaseTexture, v_vTexcoord + float2(px, 0.0) ).rgb ) * a_kernel[x+1];
        }
        
        if( f_sharpness > 0.0 ) {
            yuv.r = Overlay( yuv.r, yuvComposite * f_sharpness );
        } else {
            yuvComposite /= 5.0;
            float localSharpness = (1.0 + f_sharpness);
            yuv.r = (yuv.r * localSharpness) + (yuvComposite * (1.0 - localSharpness));
        }
    }
    
    
    yuv.r += f_brightness;

    
    o.rgb = f_contrast * (YUV2RGB(yuv) - float3(0.5,0.5,0.5)) + float3(0.5,0.5,0.5);    
    
    
    
    o.rgb = lerp(o.rgb, GmlVec3(dot(float3(0.2126, 0.7152, 0.0722), o.rgb)), f_saturation);
    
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
