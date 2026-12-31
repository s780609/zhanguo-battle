// 地面。頂點顏色是底色，a 是草有多密（0 是泥土）。草、土、岩層的細紋都是算出來的，遠了就淡掉，不會閃。
Shader "Zhanguo/Ground"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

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

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR0;
                float4 world : TEXCOORD0;      // w 是霧
                float4 normal : TEXCOORD1;     // w 是離鏡頭的深度
                SHADOW_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.world = float4(mul(unity_ObjectToWorld, v.vertex).xyz, ZgFogAt(o.pos));
                o.normal = float4(UnityObjectToWorldNormal(v.normal), o.pos.w);
                TRANSFER_SHADOW(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal.xyz), c = i.color.rgb;
                float2 p = i.world.xz;
                UNITY_BRANCH
                if (_ZgRich > .5)      // 低畫質不畫細紋
                {
                    float close = 1 - smoothstep(30, 110, i.normal.w), mid = 1 - smoothstep(150, 380, i.normal.w);
                    float2 q = float2(p.x * .82 - p.y * .57, p.x * .57 + p.y * .82);      // 轉個角度，雜訊的格子才不會和世界軸對齊
                    float field = ZgNoise(p * .11), clump = ZgNoise(q * .42 + 13), rough = ZgNoise(p * 1.1 + 7) * .55 + ZgNoise(q * 2.3 + 21) * .45, fine = ZgNoise(q * 3.7 + 3);
                    float2 bend = p + (float2(rough, fine) - .5) * .9;

                    // 草和土的交界參差不齊；草地裡也有幾塊禿的
                    float bald = smoothstep(.56, .74, ZgNoise(p * .075 + 40) * .7 + clump * .3) * .8;
                    float green = smoothstep(.25, .75, i.color.a - bald + ((rough - .5) * .7 + (fine - .5) * .25) * mid);
                    float3 grass = c * lerp(float3(.84, .91, .80), float3(1.12, 1.07, 1.0), field) * (1 + (clump - .5) * .2);
                    float blade = ZgNoise(float2(q.x * 12 + rough * 4, q.y * 7)) - .5, tuft = fine - .5;
                    grass *= 1 + (blade * .24 + tuft * .16) * close + ((rough - .5) * .26 - ZgDots(bend * .75, .55) * .13) * mid;

                    float3 dirt = c * lerp(float3(.97, .92, .86), float3(1.1, 1.03, .96), field);
                    float grit = ZgNoise(q * 9.0), pebble = ZgDots(q * 4.7, .3) - ZgDots(q * 4.7 + float2(.1, .12), .3);
                    dirt *= 1 + ((grit - .5) * .18 + tuft * .14 + pebble * .16) * close + (rough - .5) * .22 * mid;
                    c = lerp(dirt, grass, green);

                    // 陡的地方露出岩層：一層厚一層薄，深淺不同，層和層之間有陰影
                    float cliff = smoothstep(.86, .66, n.y);
                    float layer = i.world.y * .62 + (ZgNoise(p * .16) * 1.5 + ZgNoise(p * .9) * .22), step1 = frac(layer);
                    float tone = frac(sin(floor(layer) * 12.9898) * 43758.5453);
                    float gap = smoothstep(.16, .02, step1) * smoothstep(.25, .6, ZgNoise(p * .5 + floor(layer) * 7));
                    c *= lerp(1, (.86 + tone * .26) * (1 - gap * .3 * mid) * (1 + (fine - .5) * .22 * close + (rough - .5) * .2 * mid), cliff);
                }

                float3 light = ZgAmbient(n, i.world.xyz) + ZgSunLight(n) * (SHADOW_ATTENUATION(i) * ZgCloud(i.world.xyz));
                return fixed4(lerp(c * light, _ZgFog.rgb, i.world.w), 1);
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
            };

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert(appdata v)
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
