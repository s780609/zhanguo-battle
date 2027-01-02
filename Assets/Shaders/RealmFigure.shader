// 大地圖上的主將立像：骨頭的矩陣每幀由 RealmView 給（一根三列），貼圖的 a 是染多少國色。光線和地面一致，第二遍畫影子。
Shader "Zhanguo/RealmFigure"
{
    Properties
    {
        _MainTex ("貼圖", 2D) = "white" {}
        _Dye ("國色", Color) = (1, 1, 1, 1)
    }
    CGINCLUDE
    #include "Realm.cginc"

    sampler2D _MainTex;
    float4 _Dye;
    float4 _Bones[192];

    struct appdata
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        float2 uv : TEXCOORD0;
        float4 bone : TEXCOORD1;       // 存成 0 到 1，乘 255 是編號
        float4 weight : TEXCOORD2;
    };

    // 照四根骨頭的權重搬，w 是 1 搬位置、0 轉方向
    float3 Bend(float4 p, float4 bone, float4 weight)
    {
        float3 o = float3(0, 0, 0);
        for (int k = 0; k < 4; k++)
        {
            int b = int(bone[k] * 765 + .5);      // 一根三列
            o += weight[k] * float3(dot(_Bones[b], p), dot(_Bones[b + 1], p), dot(_Bones[b + 2], p));
        }
        return o;
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float3 n : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 p = float4(Bend(float4(v.vertex.xyz, 1), v.bone, v.weight), 1);
                float3 w = mul(unity_ObjectToWorld, p).xyz, n = UnityObjectToWorldNormal(Bend(float4(v.normal, 0), v.bone, v.weight));
                o.pos = UnityObjectToClipPos(p);
                o.w = float3(w.x, w.y, -w.z);
                o.n = float3(n.x, n.y, -n.z);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float4 x = tex2D(_MainTex, i.uv);
                float3 c = pow(x.rgb * lerp(float3(1, 1, 1), _Dye.rgb, x.a), 2.2);
                float s = lerp(1, tex2D(_RShade, RUv(i.w.xz)).r, .6);      // 站在山影裡也要認得出來
                float3 light = R_SUN * (max(dot(n, _RSun.xyz), 0) * .85 + .1) * s + lerp(float3(.34, .29, .23), float3(.52, .66, .90), n.y * .5 + .5) * .9;
                return fixed4(RTone(RHaze(c * light, i.w)), 1);
            }
            ENDCG
        }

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

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, float4(Bend(float4(v.vertex.xyz, 1), v.bone, v.weight), 1)).xyz;
                o.w = RCast(float3(w.x, w.y, -w.z));
                o.pos = distance(o.w, REye()) > 420 ? 0 : mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return RShadow(i.w, 420); }
            ENDCG
        }
    }
}
