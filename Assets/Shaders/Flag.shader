// 戰場上的軍旗。布怎麼飄、畫什麼在 Flag.cginc，這裡只算光：布很薄，逆光時會透過來。
// 每面旗的顏色、字、風由 FlagView 用 MaterialPropertyBlock 填。
Shader "Zhanguo/Flag"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        CGINCLUDE
        #include "Flag.cginc"
        ENDCG

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            AlphaToMask On      // 剪出來的燕尾和破口沒有這個會是鋸齒

            CGPROGRAM
            #pragma target 3.5
            #pragma require 2darray
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "AutoLight.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 on : TEXCOORD0;
                float4 n : TEXCOORD1;      // w 是霧
                float4 world : TEXCOORD2;      // w 是 1 就看到背面
                SHADOW_COORDS(3)
            };

            v2f vert(FgIn v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                float3 p, n;
                FgPlace(v, p, n, o.on);
                v.vertex = float4(p, 1);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = float4(UnityObjectToWorldNormal(n), ZgFogAt(o.pos));
                o.world = float4(mul(unity_ObjectToWorld, v.vertex).xyz, FgBack());
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float cut = FgCut(i.on), cover = saturate(cut / max(fwidth(cut), 1e-5) + .5);
                clip(cover - .02);
                float3 n = normalize(i.n.xyz);
                n *= dot(n, _WorldSpaceCameraPos - i.world.xyz) < 0 ? -1 : 1;
                float d = dot(n, _ZgSun.xyz);
                float3 light = ZgAmbient(n, i.world.xyz) + _ZgSky.rgb * .28 + _ZgSunColor.rgb * (max(d, -.62 * d) * ZgCloud(i.world.xyz) * SHADOW_ATTENUATION(i));
                float3 c = FgPaint(i.on, i.world.w) * light + float3(.024, .020, .020);
                return fixed4(lerp(c, _ZgFog.rgb, i.n.w), cover);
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

            struct v2f { V2F_SHADOW_CASTER; float4 on : TEXCOORD1; };

            v2f vert(FgIn v)
            {
                v2f o;
                float3 p, n;
                FgPlace(v, p, n, o.on);
                v.vertex = float4(p, 1);
                // 影子要往布的背光面讓，不然薄薄一層布會被自己的影子蓋住
                v.normal = dot(UnityObjectToWorldNormal(n), _ZgSun.xyz) < 0 ? -n : n;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target { clip(FgCut(i.on)); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
