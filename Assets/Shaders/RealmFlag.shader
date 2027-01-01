// 大地圖上的軍旗。布怎麼飄、畫什麼和戰場同一份（Flag.cginc），光線和影子照大地圖的算法（RealmThing.shader），布薄會透光。
// 每面旗的顏色、字、風由 RealmView 用 MaterialPropertyBlock 填。
Shader "Zhanguo/RealmFlag"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Cull Off

        Pass
        {
            AlphaToMask On

            CGPROGRAM
            #pragma target 3.5
            #pragma require 2darray
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"
            #include "Flag.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 on : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 w : TEXCOORD2;      // w 是 1 就看到背面
            };

            v2f vert(FgIn v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float3 p, n;
                FgPlace(v, p, n, o.on);
                v.vertex = float4(p, 1);
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                n = UnityObjectToWorldNormal(n);
                o.n = float3(n.x, n.y, -n.z);
                o.w = float4(w.x, w.y, -w.z, FgBack());
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float cut = FgCut(i.on), cover = saturate(cut / max(fwidth(cut), 1e-5) + .5);
                clip(cover - .02);
                float3 n = normalize(i.n);
                n *= dot(n, REye() - i.w.xyz) < 0 ? -1 : 1;
                float d = dot(n, _RSun.xyz);
                float3 light = R_SUN * max(d, -.62 * d) * tex2D(_RShade, RUv(i.w.xz)).r + lerp(float3(.34, .29, .23), float3(.52, .66, .90), n.y * .5 + .5) * .9;
                float3 c = pow(FgPaint(i.on, i.w.w), 2.2) * light * .8;
                return fixed4(RTone(RHaze(c, i.w.xyz)), cover);
            }
            ENDCG
        }

        // 影子：和旗杆、城同一種畫法（RealmThing.shader），順著陽光壓到地上，和它們疊在一起的地方只暗一次
        Pass
        {
            ZWrite Off
            Offset -2, -2
            Blend DstColor Zero
            Stencil { Ref 1 Comp NotEqual Pass Replace }

            CGPROGRAM
            #pragma target 3.5
            #pragma require 2darray
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"
            #include "Flag.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 on : TEXCOORD0;
                float3 w : TEXCOORD1;
            };

            v2f vert(FgIn v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float3 p, n;
                FgPlace(v, p, n, o.on);
                float3 w = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
                o.w = RCast(float3(w.x, w.y, -w.z));
                o.pos = distance(o.w, REye()) > 420 ? 0 : mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { clip(FgCut(i.on)); return RShadow(i.w, 420); }
            ENDCG
        }
    }
}
