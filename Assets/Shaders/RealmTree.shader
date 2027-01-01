// 大地圖的樹：一棵一片面向鏡頭的板子，圖裡有顏色和法線，陽光才照得出立體。圖由 tools/campaign/tree 產生。
Shader "Zhanguo/RealmTree"
{
    Properties { _MainTex ("四種樹和一棵枯樹：上半顏色、下半法線", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "Geometry-1" }      // 比地面先畫：被樹擋住的地面就不用算了
        Cull Off

        Pass
        {
            AlphaToMask On      // 葉子邊緣靠多重取樣變柔，遠看才不會一閃一閃

            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "RealmTree.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float4 uv : TEXCOORD1;         // z 亂數、w 多高
                float2 flip : TEXCOORD2;       // x 左右翻、y 多遠（0 近、1 遠）
                float3 leaf : TEXCOORD3;       // 葉子多黃、是不是枯樹（松和竹不變）、這一帶的深淺
                float kind : TEXCOORD4;
            };

            v2f vert(uint id : SV_VertexID)
            {
                v2f o;
                float4 t = _RLeaves[id / 4u];
                float2 c = RCorner(id);
                float2 leaf;
                float seed = t.w, kind, size = Grow(t, kind, leaf);
                o.leaf = float3(leaf, lerp(.74, 1.26, tex2Dlod(_RShade, float4(RUv(t.xz), 0, 0)).b) * (.74 + .5 * smoothstep(.3, .7, tex2Dlod(_RWave, float4(t.xz * .009 / 64, 0, 0)).g)));
                o.kind = kind;
                float3 right = UNITY_MATRIX_V[0].xyz * float3(1, 1, -1), up = normalize(lerp(float3(0, 1, 0), UNITY_MATRIX_V[1].xyz * float3(1, 1, -1), .55));
                o.w = t.xyz + right * c.x * size + up * (c.y * 1.05 - .13) * size;      // 往下埋一點，不要每棵都露出長長的樹幹
                o.flip = float2(frac(seed * 31) < .5 ? 1 : -1, smoothstep(110, 340, distance(t.xyz, REye())));
                o.uv = float4((kind + c.x * o.flip.x + .5) / 5, (1 - c.y) * .5, frac(seed * 3.7), c.y);
                o.pos = mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 x = tex2D(_MainTex, i.uv.xy);
                float cover = saturate((x.a - .42 + i.leaf.y * .14) / max(fwidth(x.a), .001) + .5);      // 枯枝細，門檻低一點，遠看才不會整棵不見
                clip(cover - .02);
                float3 b = tex2D(_MainTex, i.uv.xy + float2(0, .5)).xyz * 2 - 1;
                float3 right = UNITY_MATRIX_V[0].xyz * float3(1, 1, -1), face = UNITY_MATRIX_V[2].xyz * float3(1, 1, -1);
                float3 n = normalize(right * b.x * i.flip.x + float3(0, 1, 0) * (b.y + .25) + face * b.z);
                float2 uv = RUv(i.w.xz);
                float4 s = tex2D(_RShade, uv);
                float3 c = pow(x.rgb, 2.2) * 1.12 * lerp(.7 + .5 * i.uv.z, .95, i.flip.y * .6);
                c = lerp(dot(c, float3(.3, .6, .1)), c, .78) * (i.kind > 1.5 && i.kind < 2.5 ? 1.25 + .9 * i.flip.y : 1);      // 松樹深，遠了會變成黑點，提亮一點
                // 遠了一棵只剩幾個像素，各有各的顏色就會像撒了一地彩色碎紙：往同一種林子的綠靠攏
                c = lerp(c, lerp(float3(.052, .078, .024), float3(.078, .088, .034), i.uv.z) * (.55 + .9 * i.uv.w), i.flip.y * .72 * (1 - i.leaf.y));
                c = lerp(c, c * float3(1.35, 1.1, .8), tex2D(_RCover, RCv(i.w.xz)).b * .7);
                float grey = dot(c, float3(.3, .6, .1));
                float3 turned = i.uv.z < .4 ? float3(2.3, 1.05, .30) : i.uv.z < .75 ? float3(1.9, 1.35, .32) : float3(2.1, .72, .30);
                c *= lerp(1, float3(1.15, 1.25, .85), _RSeason.x);
                c = lerp(c, grey * turned, i.leaf.x * .85 * (1 - i.leaf.y));
                float hollow = lerp(.35 + .65 * smoothstep(.1, .75, i.uv.w), 1, i.flip.y * .8);      // 樹底下比較暗；遠看是一片樹冠，不要每棵都有黑邊
                n = normalize(lerp(n, float3(0, 1, 0), i.flip.y * .6));
                c = lerp(c, .62, RSnow(i.w.xz, i.w.y + (i.uv.z - .5) * 8) * saturate(n.y * 1.3 - .25) * smoothstep(.2, .8, i.uv.w) * (1 - .5 * i.leaf.y));
                c *= i.leaf.z;
                float3 light = R_SUN * saturate(dot(n, _RSun.xyz) * .85 + .15) * s.r * RCloud(i.w.xz) * hollow + float3(.42, .52, .66) * s.g * hollow * .8;
                return fixed4(RTone(RHaze(c * light, i.w)), cover);
            }
            ENDCG
        }
    }
}
