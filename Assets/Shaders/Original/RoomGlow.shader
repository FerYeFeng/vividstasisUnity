Shader "Vivid/Original/RoomGlow"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        g_GlowRadius ("Radius", Float) = 0
        g_GlowIntensity ("Intensity", Float) = .5
        _GlowTex ("Blurred", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float g_GlowRadius;
            float4 frag(v2f_img i) : SV_Target
            {
                float4 total = 0;
                float weights = 0, radius = 1;
                float2 offset = float2(.1666667, 0) * g_GlowRadius;
                for (int index = 0; index < 36; index++)
                {
                    radius += .48184812891336154 / radius;
                    offset = mul(float2x2(-.7373688, -.6754904, .6754904, -.7373688), offset);
                    float weight = 1 / radius;
                    total += tex2D(_MainTex, i.uv + offset * (radius - 1) * _MainTex_TexelSize.xy) * weight;
                    weights += weight;
                }
                return total / weights;
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _GlowTex;
            float g_GlowIntensity;
            float4 frag(v2f_img i) : SV_Target
            {
                float4 glow = tex2D(_GlowTex, i.uv) * float4(g_GlowIntensity.xxx, 1);
                return glow * glow.a + tex2D(_MainTex, i.uv) * (1 - glow);
            }
            ENDCG
        }
    }
}
