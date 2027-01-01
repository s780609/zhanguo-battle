// 大地圖的路：貼著地面的長條，黃土壓出兩道車轍，邊上雜草。遠了看不出細節，改由地面自己畫。
Shader "Zhanguo/RealmRoad"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+5" }

        Pass
        {
            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"

            struct appdata
            {
                float4 vertex : POSITION;      // 中線（y 不用）
                float4 uv : TEXCOORD0;         // 往旁邊展開的方向、哪一邊、走了多遠
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float2 p = float2(v.vertex.x, -v.vertex.z) + v.uv.xy * v.uv.z * .42;
                o.w = float3(p.x, tex2Dlod(_RHigh, float4(RUv(p), 0, 0)).r + .03, p.y);
                o.uv = v.uv.zw;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.w.xz;
                float px = distance(i.w, REye()) * .0011, side = abs(i.uv.x);
                float4 k = RWave(p, 1.3), s = tex2D(_RShade, RUv(p));
                float2 lean = RLean(p);
                float3 n = normalize(float3(lean.x, 2 * _RSize.z, lean.y));
                float rut = 1 - smoothstep(.06, .2, abs(side - .42));
                float3 c = lerp(float3(.26, .195, .115), float3(.40, .315, .20), tex2D(_RCover, RCv(p)).b) * (.72 + .55 * k.r) * (1 - .34 * rut * saturate(1 - px * 5)) * lerp(1, .55, _RSeason.w * .4);
                c = lerp(c, float3(.60, .64, .72), RSnow(p, i.w.y + (k.g - .5) * 9) * .55);
                float3 light = R_SUN * max(dot(n, _RSun.xyz), 0) * s.r * RCloud(p) + lerp(float3(.30, .26, .21), float3(.52, .66, .90), .9) * s.g * .95;
                float a = smoothstep(1, .55, side + (k.b - .484) * 1.1) * smoothstep(.05, .2, i.w.y) * (1 - smoothstep(.35, .6, px));
                return fixed4(RTone(RHaze(c * light, i.w)), a * .92);
            }
            ENDCG
        }
    }
}
