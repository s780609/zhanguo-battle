// 大地圖上的城、關、資源地：圖集上色，帶法線貼圖；頂點顏色的 a 是預先算好曬得到多少太陽，
// uv 的 z 是種類（RealmKit）：2 爐火自己發亮、3 田跟著四季換、4 貼地的面、6 染國色、7 浮在水面的船。光線和地面一致，第二遍畫影子。
Shader "Zhanguo/RealmTown"
{
    Properties
    {
        _MainTex ("圖集", 2D) = "white" {}
        _Grain ("法線", 2D) = "bump" {}
        _Dye ("國色", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            Stencil { Ref 1 Pass Replace }      // 城裡的影子已經算在頂點裡，畫影子時跳過城自己，才不會暗兩次

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Realm.cginc"

            sampler2D _MainTex;
            sampler2D _Grain;
            float4 _Dye;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 uv : TEXCOORD2;
                float4 color : COLOR;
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

            fixed4 frag(v2f i) : SV_Target
            {
                float3 m = normalize(i.n), skin, k;
                UNITY_BRANCH
                if (abs(i.uv.z - 3) < .5)
                {
                    // 田：圖集裡四季各一列，換季時慢慢疊過去
                    float2 dx = ddx(i.uv.xy), dy = ddy(i.uv.xy);
                    skin = k = float3(0, 0, 0);
                    for (int q = 0; q < 4; q++)
                    {
                        float2 at = i.uv.xy + float2(0, .046875 * float(q));
                        skin += tex2Dgrad(_MainTex, at, dx, dy).rgb * _RSeason[q];
                        k += tex2Dgrad(_Grain, at, dx, dy).rgb * _RSeason[q];
                    }
                }
                else { skin = tex2D(_MainTex, i.uv.xy).rgb; k = tex2D(_Grain, i.uv.xy).rgb; }
                k = k * 2 - 1;
                // 圖集的左右、上下在這個面上各朝哪邊：不是平放的面，上就是往上；平放的面，上是朝北
                float3 T = abs(m.y) < .98 ? normalize(float3(-m.z, .0001, m.x)) : float3(1, 0, 0);
                float3 B = normalize(abs(m.y) < .98 ? float3(0, 1, 0) - m * m.y : float3(0, 0, 1));
                float3 n = normalize(T * k.x + B * k.y + m * max(k.z, .2));
                float3 c = pow(i.color.rgb * skin * lerp(float3(1, 1, 1), _Dye.rgb * 1.25, step(abs(i.uv.z - 6), .5)), 2.2);
                if (abs(i.uv.z - 2) < .5) return fixed4(RTone(RHaze(c * 3.2, i.w)), 1);
                float4 s = tex2D(_RShade, RUv(i.w.xz));
                c = lerp(c, float3(.60, .65, .75), RSnow(i.w.xz, i.w.y + 1 + 3 * _RSeason.w + (RN(i.w.xz * 1.7) - .5) * 7) * smoothstep(.5, .75, m.y) * .9);      // 屋頂和路面上的雪，看面朝哪裡，不看瓦壟
                float3 light = R_SUN * max(dot(n, _RSun.xyz), 0) * s.r * i.color.a + lerp(float3(.34, .29, .23), float3(.52, .66, .90), n.y * .5 + .5) * .9;
                return fixed4(RTone(RHaze(c * light * .8, i.w)), 1);
            }
            ENDCG
        }

        // 影子，和 RealmThing 一樣。爐火、田、貼地的面不投影子，會把自己蓋黑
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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.w = RCast(float3(w.x, w.y, -w.z));
                o.pos = distance(o.w, REye()) > 420 || abs(v.uv.z - 3) < 1.5 ? 0 : mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target { return RShadow(i.w, 420); }
            ENDCG
        }
    }
}
