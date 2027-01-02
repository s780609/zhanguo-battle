// 地面。頂點顏色是底色，a 是草有多密（0 是泥土）。草、土、岩的質感是貼圖，遠了照 mip 變平，不會閃。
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

            sampler2D _ZgTurfTex, _ZgSoilTex, _ZgRockTex;      // 一筆一筆畫的草、土、岩（Art/GroundGrain.cs）：r 明暗、g b 傾斜、a 高低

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
                float3 n = normalize(i.normal.xyz), c = i.color.rgb, lit = n;
                float bare = 0;
                float2 p = i.world.xz;
                UNITY_BRANCH
                if (_ZgRich > .5)      // 低畫質不畫細紋
                {
                    float away = i.normal.w, near = 1 - smoothstep(8, 45, away), mid = 1 - smoothstep(60, 240, away), wide = 1 - smoothstep(220, 560, away);
                    float2 q = float2(p.x * .82 - p.y * .57, p.x * .57 + p.y * .82);      // 轉個角度再貼一次，疊起來才看不出重複
                    float3 lump = ZgNoiseD(q * .42 + 13), rough = ZgNoiseD(p * 1.1 + 7);
                    float4 g0 = tex2D(_ZgTurfTex, p / 6), g1 = tex2D(_ZgTurfTex, q / 15.7 + .37), d0 = tex2D(_ZgSoilTex, p / 5), d1 = tex2D(_ZgSoilTex, q / 13.3);

                    // 草和土的交界：高的草先蓋過來，邊緣是一根一根的，不是抹開的。草地裡也有幾塊禿的
                    float bald = smoothstep(.60, .78, ZgNoise(p * .075 + lump.x * .3 + 40) * .7 + lump.x * .3) * .75;
                    float green = i.color.a - bald + (rough.x - .5) * .5 * mid + (g0.a - .5) * .9 * mid + (g1.a - .5) * .5;
                    green = smoothstep(.34, .60, green);

                    float3 grass = c * ZgTurf(p, n.y, (lump.x - .5) * .16);
                    float blade = (g0.r - .5) * 1.5 + (g1.r - .5) * .95;
                    grass *= 1 + (lump.x - .5) * .24 * wide + blade;
                    grass = lerp(grass, grass * float3(1.16, 1.08, .74), saturate(blade * 1.6) * .55);      // 草尖偏黃

                    float3 dirt = c * lerp(float3(.88, .85, .80), float3(1.10, 1.05, .98), smoothstep(.3, .7, ZgNoise(p * .06 + 21) * .5 + lump.x * .5));
                    dirt *= 1 + (d0.r - .5) * 1.25 + (d1.r - .5) * .9 + (rough.x - .5) * .14 * mid;
                    c = lerp(dirt, grass, green);

                    // 小起伏受光：草叢一蓬一蓬、土塊一塊一塊
                    float2 a = lump.yz * .20, t0 = lerp(d0.gb, g0.gb, green) - .5, t1 = lerp(d1.gb, g1.gb, green) - .5;
                    float2 slope = float2(a.x * .82 + a.y * .57, a.y * .82 - a.x * .57) + rough.yz * .10 + t0 * 1.5 + float2(t1.x * .82 + t1.y * .57, t1.y * .82 - t1.x * .57) * .9;

                    // 陡的地方露出岩層：從側面貼，石面一塊一塊；大的岩層一層厚一層薄，深淺不同，層和層之間有陰影
                    float cliff = smoothstep(.87, .74, n.y + (rough.x - .5) * .08 + (lump.x - .5) * .08 + (g1.a - .5) * .1);
                    UNITY_BRANCH
                    if (cliff > 0)
                    {
                        float side = smoothstep(.35, .65, abs(n.x) / (abs(n.x) + abs(n.z) + .001));
                        float warp = ZgNoise(p * .13) * 1.7 + ZgNoise(p * .9) * .25, tilt = i.world.y + warp * .5;
                        float4 r0 = lerp(tex2D(_ZgRockTex, float2(p.x, tilt) / 7), tex2D(_ZgRockTex, float2(p.y, tilt) / 7), side), r1 = lerp(tex2D(_ZgRockTex, float2(p.x, tilt) / 2.9 + .31), tex2D(_ZgRockTex, float2(p.y, tilt) / 2.9 + .31), side);
                        float layer = i.world.y * .42 + warp, step1 = frac(layer), id = floor(layer), tone = frac(sin(id * 12.9898) * 43758.5453);
                        float gap = smoothstep(.16, .02, step1) * smoothstep(.2, .55, ZgNoise(p * .5 + id * 7)), lip = smoothstep(.8, .97, step1);
                        float3 stone = c * 0 + i.color.rgb * lerp(float3(1.04, 1, .95), float3(.95, 1.0, 1.07), tone) * (.88 + tone * .30) * (1 - gap * .40 * mid) * (1 + lip * .16);
                        stone *= 1 + (r0.r - .5) * 1.7 + (r1.r - .5) * .9;
                        stone = lerp(stone, grass * .8, smoothstep(.62, .8, r0.a + (n.y - .6) * .5) * .55);      // 石縫和平台上長草
                        c = lerp(c, stone, cliff);
                        bare = cliff;
                        float2 into = lerp(float2(r0.g - .5, 0), float2(0, r0.g - .5), side) * 1.6 + lerp(float2(r1.g - .5, 0), float2(0, r1.g - .5), side) * .8;
                        slope = lerp(slope, into + n.xz * ((r0.b - .5) * 2.2 + (r1.b - .5) * 1.2), cliff);
                    }
                    lit = normalize(float3(n.x * 1.5, n.y, n.z * 1.5) - float3(slope.x, 0, slope.y) * lerp(.45, 1, mid));
                }

                float3 light = ZgAmbient(lit, i.world.xyz) + ZgSunLight(lit) * (SHADOW_ATTENUATION(i) * ZgCloud(i.world.xyz));
                light += bare * (1 - saturate(dot(lit, _WorldSpaceLightPos0.xyz))) * float3(.30, .255, .20);      // 背光的岩壁：對面地上反射過來的光，才不會黑成一塊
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
