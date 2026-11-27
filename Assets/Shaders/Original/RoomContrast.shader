Shader "Vivid/Original/RoomContrast"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        g_ContrastIntensity ("Contrast", Float) = 1.6
        g_ContrastBrightness ("Brightness", Float) = 1
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float g_ContrastIntensity, g_ContrastBrightness;
            float4 frag(v2f_img i) : SV_Target
            {
                float4 color = tex2D(_MainTex, i.uv);
                color.rgb = .5 + (color.rgb + g_ContrastBrightness - 1.5) * g_ContrastIntensity;
                return color;
            }
            ENDCG
        }
    }
}
