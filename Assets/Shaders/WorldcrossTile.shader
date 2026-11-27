Shader "Vivid/WorldcrossTile"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {}
        _Window ("Window", Vector) = (1,1,0,0)
        _TileX ("Tile X", Float) = 1
        _TileY ("Tile Y", Float) = 1
    }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Window;
            float _TileX, _TileY;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = float2(i.uv.x * _Window.x + _Window.z, 1 - (1 - i.uv.y) * _Window.y + _Window.w);
                if ((_TileX < .5 && (uv.x < 0 || uv.x > 1)) || (_TileY < .5 && (uv.y < 0 || uv.y > 1))) return 0;
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
}
