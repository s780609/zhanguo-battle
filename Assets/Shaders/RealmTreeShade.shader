// 大地圖樹的影子：同一片板子改成正對太陽，壓到地上。只有近處的樹才畫。
Shader "Zhanguo/RealmTreeShade"
{
    Properties { _MainTex ("四種樹和一棵枯樹：上半顏色、下半法線", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+1" }

        // 一個像素只暗一次，密林才不會變成一片黑
        Pass
        {
            Cull Off
            ZWrite Off
            Offset -2, -2
            Blend DstColor Zero, Zero One
            AlphaToMask On      // 影子的邊也靠多重取樣變柔
            Stencil { Ref 1 Comp NotEqual Pass Replace }

            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "RealmTree.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float3 uv : TEXCOORD1;      // z 是不是枯樹
            };

            v2f vert(uint id : SV_VertexID)
            {
                v2f o;
                float4 t = _RLeaves[id / 4u];
                float2 c = RCorner(id), leaf;
                float kind, size = Grow(t, kind, leaf);
                if (distance(t.xyz, REye()) > 240) size = 0;
                o.w = RCast(t.xyz + normalize(float3(-_RSun.z, 0, _RSun.x)) * c.x * size + float3(0, c.y * size * 1.05, 0));
                o.uv = float3((kind + c.x + .5) / 5, (1 - c.y) * .5, leaf.y);
                o.pos = mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float a = tex2D(_MainTex, i.uv.xy).a, cover = saturate((a - .42 + i.uv.z * .14) / max(fwidth(a), .001) + .5);
                clip(cover - .02);
                return fixed4(1 - (1 - RShadow(i.w, 240).rgb) * .8, cover);      // 枝葉透光，比房子的影子淡一點
            }
            ENDCG
        }
    }
}
