Shader "Vivid/TiltedGameplay"
{
    Properties {
        _MainTex ("Gameplay", 2D) = "black" {}
        _Angle ("Tilt Degrees", Float) = 100
        _TargetY ("Judgement Line", Float) = 144
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Angle, _TargetY;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            v2f vert(appdata v) {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o;
            }
            fixed4 frag(v2f i):SV_Target {
                // Fit the tilted plane between its original top and judgement line.
                float topY=(1-i.uv.y)*180;
                if (topY>166) return 0;
                float k=tan(radians(_Angle>90?180-_Angle:_Angle))/500;
                float distance=_TargetY-topY;
                float denominator=1+_TargetY*k-distance*k;
                if (denominator<=0) return 0;
                float planeDistance=distance/denominator;
                float x=160+(i.uv.x*320-160)*(1+planeDistance*k)/1.6;
                float2 uv=float2(x/320,1-(_TargetY-planeDistance)/180);
                if (any(uv<0) || any(uv>1)) return 0;
                return tex2D(_MainTex,uv)*i.color;
            }
            ENDCG
        }
    }
}
