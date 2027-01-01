// 大地圖上的城、資源地和旗：頂點上色，光線和地面一致，第二遍畫影子。_Lift 讓選到的東西亮一點。
Shader "Zhanguo/RealmThing"
{
    Properties
    {
        _MainTex ("貼圖", 2D) = "white" {}
        _Lift ("提亮", Float) = 0
        _Cull ("剔除", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Cull [_Cull]

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"

            sampler2D _MainTex;
            float _Lift;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float3 n : TEXCOORD1;
                float2 uv : TEXCOORD2;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz, n = UnityObjectToWorldNormal(v.normal);
                o.w = float3(w.x, w.y, -w.z);
                o.n = float3(n.x, n.y, -n.z);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i, fixed face : VFACE) : SV_Target
            {
                float3 n = normalize(i.n) * (face < 0 ? -1 : 1), c = pow(i.color.rgb * tex2D(_MainTex, i.uv).rgb, 2.2);
                float4 s = tex2D(_RShade, RUv(i.w.xz));
                c = lerp(c, float3(.60, .65, .75), RSnow(i.w.xz, i.w.y + 1 + 3 * _RSeason.w + (RN(i.w.xz * 1.7) - .5) * 7) * smoothstep(.5, .75, n.y) * .9);      // 屋頂和田上的雪
                float3 light = R_SUN * max(dot(n, _RSun.xyz), 0) * s.r + lerp(float3(.34, .29, .23), float3(.52, .66, .90), n.y * .5 + .5) * .9;
                return fixed4(RTone(RHaze(c * light * .8 + c * _Lift, i.w)), 1);
            }
            ENDCG
        }

        // 影子：每一點順著陽光壓到地上，一個像素只暗一次
        Pass
        {
            Cull Off
            ZWrite Off
            Offset -2, -2
            Blend DstColor Zero
            Stencil { Ref 1 Comp NotEqual Pass Replace }

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, vertex).xyz;
                o.w = RCast(float3(w.x, w.y, -w.z));
                o.pos = distance(o.w, REye()) > 420 ? 0 : mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));      // 太遠看不出影子，不畫
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return RShadow(i.w, 420); }
            ENDCG
        }
    }
}
