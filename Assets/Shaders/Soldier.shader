// 士兵：GPU instancing，每個人一組動作參數 _Anim，和 _Lie（腿邁的方向，或倒地的姿勢）。頂點色的 alpha 是零件編號，uv 是關節。
Shader "Zhanguo/Soldier"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        CGINCLUDE
        #include "Zhanguo.cginc"

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Anim)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Lie)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Left)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Right)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Blade)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Body)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Feet)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Form)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Input3
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 Pose(Input3 v)
        {
            ZgRest r;
            r.left = UNITY_ACCESS_INSTANCED_PROP(Props, _Left);
            r.right = UNITY_ACCESS_INSTANCED_PROP(Props, _Right);
            r.blade = UNITY_ACCESS_INSTANCED_PROP(Props, _Blade);
            r.body = UNITY_ACCESS_INSTANCED_PROP(Props, _Body);
            r.feet = UNITY_ACCESS_INSTANCED_PROP(Props, _Feet);
            r.form = UNITY_ACCESS_INSTANCED_PROP(Props, _Form);
            return ZgAnimate(v.vertex.xyz, v.texcoord, v.color.a * 255, UNITY_ACCESS_INSTANCED_PROP(Props, _Anim), UNITY_ACCESS_INSTANCED_PROP(Props, _Lie), r);
        }
        ENDCG

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 color : COLOR0;
                float3 ambient : TEXCOORD0;
                float4 sun : TEXCOORD1;      // w 是霧
                SHADOW_COORDS(2)
            };

            v2f vert(Input3 v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_SETUP_INSTANCE_ID(v);
                v.vertex.xyz = Pose(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                o.color = v.color.rgb * (1 + UNITY_ACCESS_INSTANCED_PROP(Props, _Body).w);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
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
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_shadowcaster

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert(Input3 v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                v.vertex.xyz = Pose(v);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
