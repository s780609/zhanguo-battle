// 樹石、旗桿、營寨。_Up 為 1 時法線一律朝上（草叢用，受光才會和地面一致）。
Shader "Zhanguo/Lit"
{
    Properties
    {
        _Up ("法線朝上", Range(0, 1)) = 0
        _Cull ("剔除", Float) = 2
        _Carpet ("密草：x 是 1，y 到 z 之間縮進地裡", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "Zhanguo.cginc"
            #include "AutoLight.cginc"

            float _Up;
            float4 _Carpet;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 color : COLOR0;
                float3 ambient : TEXCOORD0;
                float4 sun : TEXCOORD1;      // w 是霧
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                v.vertex.xyz += ZgWind(mul(unity_ObjectToWorld, v.vertex).xyz, v.color.a);      // 用世界座標錯開，每面旗的纓才不會一起擺
                UNITY_BRANCH
                if (_Carpet.x > .5)      // a 記的是離地多高，照距離縮短，走近時像從地裡長出來
                {
                    float gone = smoothstep(_Carpet.y, _Carpet.z, distance(mul(unity_ObjectToWorld, v.vertex).xyz, _WorldSpaceCameraPos));
                    v.vertex.y -= (1 - v.color.a) * 1.15 * gone;
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = normalize(lerp(UnityObjectToWorldNormal(v.normal), float3(0, 1, 0), _Up));
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color.rgb;
                if (_Up + _Carpet.x > .5) o.color *= ZgTurf(world.xz, 1, 0);
                o.ambient = ZgAmbient(n, world);
                o.sun = float4(ZgSunLight(n) * ZgCloud(world), ZgFogAt(o.pos));
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 c = i.color * (i.ambient + i.sun.rgb * SHADOW_ATTENUATION(i));
                return fixed4(lerp(c, _ZgFog.rgb, i.sun.w), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "Zhanguo.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert(appdata v)
            {
                v2f o;
                v.vertex.xyz += ZgWind(mul(unity_ObjectToWorld, v.vertex).xyz, v.color.a);      // 要和上面一樣，影子才跟得上
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
