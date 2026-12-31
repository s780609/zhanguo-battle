// 樹上的字板：貼圖、正反面都受光。_Glow 讓背光的那面不會全黑。軍旗是 Flag.shader。
Shader "Zhanguo/Cloth"
{
    Properties
    {
        _MainTex ("圖", 2D) = "white" {}
        _Glow ("自發光", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        CGINCLUDE
        #include "Zhanguo.cginc"
        ENDCG

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            fixed4 _Glow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 ambient : TEXCOORD1;
                float4 sun : TEXCOORD2;      // w 是霧
                SHADOW_COORDS(3)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz, n = UnityObjectToWorldNormal(v.normal);
                n *= dot(n, _WorldSpaceCameraPos - world) < 0 ? -1 : 1;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.ambient = ZgAmbient(n, world);
                o.sun = float4(ZgSunLight(n), ZgFogAt(o.pos));
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb * (i.ambient + i.sun.rgb * SHADOW_ATTENUATION(i)) + _Glow.rgb;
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

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
