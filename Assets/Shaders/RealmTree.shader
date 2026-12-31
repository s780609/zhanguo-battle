// 大地圖的樹：一棵一片面向鏡頭的板子，圖裡有顏色和法線，陽光才照得出立體。圖由 tools/campaign/tree 產生。
Shader "Zhanguo/RealmTree"
{
    Properties { _MainTex ("四種樹：上半顏色、下半法線", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"

            sampler2D _MainTex;
            float4 _RTree;      // x 開始縮小、y 完全不見的距離

            struct appdata
            {
                float4 vertex : POSITION;      // 樹根
                float3 uv : TEXCOORD0;         // 板子的角（x -0.5 到 0.5、y 0 到 1）、每棵的亂數
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float4 uv : TEXCOORD1;         // z 亂數、w 多高
                float2 flip : TEXCOORD2;       // x 左右翻、y 多遠（0 近、1 遠）
                float2 leaf : TEXCOORD3;       // 葉子多黃、掉了多少；松和竹不變
            };

            v2f vert(appdata v)
            {
                v2f o;
                float seed = v.uv.z, far = distance(v.vertex.xyz, _WorldSpaceCameraPos), size = (.62 + .55 * frac(seed * 7.3)) * saturate((_RTree.y - far) / (_RTree.y - _RTree.x));
                // 林子外面零星的樹，拉遠了只剩一粒黑點，先收掉
                float alone = 1 - smoothstep(.25, .5, tex2Dlod(_RCover, float4(RUv(float2(v.vertex.x, -v.vertex.z)), 0, 0)).r);
                size *= 1 - alone * smoothstep(130, 230, far);
                float kind = seed < .48 ? 0 : seed < .78 ? 1 : seed < .97 ? 2 : 3;
                if (v.vertex.y > 6 && frac(seed * 13) < .75) kind = 2;
                float3 right = UNITY_MATRIX_V[0].xyz, up = normalize(lerp(float3(0, 1, 0), UNITY_MATRIX_V[1].xyz, .55));
                float3 at = v.vertex.xyz + right * v.uv.x * size + up * v.uv.y * size * 1.05;
                o.flip = float2(frac(seed * 31) < .5 ? 1 : -1, smoothstep(110, 340, far));
                o.uv = float4((kind + v.uv.x * o.flip.x + .5) / 4, (1 - v.uv.y) * .5, frac(seed * 3.7), v.uv.y);
                o.w = float3(at.x, at.y, -at.z);
                // 每棵變色的早晚不一樣
                float broad = kind < 1.5 ? smoothstep(1, .45, RSouth(o.w.xz)) : 0, late = frac(seed * 5.1);
                o.leaf = broad * float2(saturate(_RSeason.z * 1.7 - late * .7), saturate(_RSeason.w * 1.7 - late * .7));
                o.pos = mul(UNITY_MATRIX_VP, float4(at, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 x = tex2D(_MainTex, i.uv.xy);
                clip(x.a - .42 - i.leaf.y * .22);      // 葉子掉了，看得穿
                float3 b = tex2D(_MainTex, i.uv.xy + float2(0, .5)).xyz * 2 - 1;
                float3 right = UNITY_MATRIX_V[0].xyz * float3(1, 1, -1), face = UNITY_MATRIX_V[2].xyz * float3(1, 1, -1);
                float3 n = normalize(right * b.x * i.flip.x + float3(0, 1, 0) * (b.y + .25) + face * b.z);
                float2 uv = RUv(i.w.xz);
                float4 s = tex2D(_RShade, uv);
                float3 c = pow(x.rgb, 2.2) * 1.12 * (.7 + .5 * i.uv.z);
                c = lerp(dot(c, float3(.3, .6, .1)), c, .8);
                c = lerp(c, c * float3(1.35, 1.1, .8), tex2D(_RCover, uv).b * .7);
                float grey = dot(c, float3(.3, .6, .1));
                float3 turned = i.uv.z < .4 ? float3(2.3, 1.05, .30) : i.uv.z < .75 ? float3(1.9, 1.35, .32) : float3(2.1, .72, .30);
                c *= lerp(1, float3(1.15, 1.25, .85), _RSeason.x);
                c = lerp(c, grey * turned, i.leaf.x * .85);
                c = lerp(c, grey * float3(1.35, 1.12, .92), i.leaf.y * .9);
                float hollow = lerp(.35 + .65 * smoothstep(.1, .75, i.uv.w), 1, i.flip.y * .8);      // 樹底下比較暗；遠看是一片樹冠，不要每棵都有黑邊
                n = normalize(lerp(n, float3(0, 1, 0), i.flip.y * .6));
                c = lerp(c, .62, RSnow(i.w.xz, i.w.y + (i.uv.z - .5) * 8) * saturate(n.y * 1.3 - .25) * smoothstep(.2, .8, i.uv.w) * (1 - .5 * i.leaf.y));
                float3 light = R_SUN * saturate(dot(n, _RSun.xyz) * .85 + .15) * s.r * hollow + float3(.42, .52, .66) * s.g * hollow * .8;
                return fixed4(RTone(RHaze(c * light, i.w)), 1);
            }
            ENDCG
        }
    }
}
