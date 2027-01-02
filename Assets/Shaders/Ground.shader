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
                float3 n = normalize(i.normal.xyz), c = i.color.rgb, lit = n;
                float2 p = i.world.xz;
                UNITY_BRANCH
                if (_ZgRich > .5)      // 低畫質不畫細紋
                {
                    float away = i.normal.w, near = 1 - smoothstep(10, 40, away), close = 1 - smoothstep(30, 120, away), mid = 1 - smoothstep(60, 240, away), wide = 1 - smoothstep(220, 560, away);
                    float2 q = float2(p.x * .82 - p.y * .57, p.x * .57 + p.y * .82);      // 轉個角度，雜訊的格子才不會和世界軸對齊
                    float3 lump = ZgNoiseD(q * .42 + 13), rough = ZgNoiseD(p * 1.1 + 7), tuft = ZgNoiseD(q * 3.7 + 3);

                    // 草和土的交界參差不齊；草地裡也有幾塊禿的
                    float bald = smoothstep(.60, .78, ZgNoise(p * .075 + lump.x * .3 + 40) * .7 + lump.x * .3) * .75;
                    float green = smoothstep(.28, .72, i.color.a - bald + ((rough.x - .5) * .7 + (tuft.x - .5) * .3) * mid);

                    float3 grass = c * ZgTurf(p, n.y, (lump.x - .5) * .16);
                    float blade = ZgNoise(float2(q.x * 13 + rough.x * 5, q.y * 4.5 + tuft.x)) - .5, hair = ZgNoise(float2(p.x * 31 + tuft.x * 4, p.y * 11)) - .5;
                    grass *= 1 + (lump.x - .5) * .20 * wide + (rough.x - .5) * .34 * mid + ((tuft.x - .5) * .34 + blade * .34) * close + hair * .34 * near;
                    grass = lerp(grass, grass * float3(1.18, 1.10, .74), smoothstep(.62, .9, tuft.x * .6 + blade + .3) * .5 * close);      // 草尖偏黃

                    // 土：踩實的淺、縫裡的深，混著小石子
                    float grit = ZgNoise(q * 9.0), pebble = ZgDots(q * 3.9, .45) - ZgDots(q * 3.9 + float2(.09, .11), .45);
                    float3 dirt = c * lerp(float3(.90, .86, .80), float3(1.10, 1.05, .98), smoothstep(.3, .7, ZgNoise(p * .06 + 21) * .5 + lump.x * .5));
                    dirt *= 1 + (rough.x - .5) * .30 * mid + ((grit - .5) * .24 + (tuft.x - .5) * .18 + pebble * .3) * close;
                    c = lerp(dirt, grass, green);

                    // 小起伏受光：草叢一蓬一蓬、土塊一塊一塊
                    float2 a = lump.yz * .42 * .55, b = tuft.yz * 3.7 * lerp(.018, .05, green) * close;
                    float2 slope = float2(a.x * .82 + a.y * .57, a.y * .82 - a.x * .57) + float2(b.x * .82 + b.y * .57, b.y * .82 - b.x * .57) + rough.yz * 1.1 * lerp(.12, .26, green);

                    // 陡的地方露出岩層：一層厚一層薄，深淺不同，層和層之間有陰影，直的裂縫切過去
                    float cliff = smoothstep(.86, .70, n.y + (rough.x - .5) * .10 + (lump.x - .5) * .08);
                    float2 along = abs(n.x) > abs(n.z) ? float2(p.y, i.world.y) : float2(p.x, i.world.y);
                    float layer = i.world.y * .55 + (ZgNoise(p * .13) * 1.7 + ZgNoise(p * .9) * .25), step1 = frac(layer), id = floor(layer);
                    float tone = frac(sin(id * 12.9898) * 43758.5453);
                    float gap = smoothstep(.18, .02, step1) * smoothstep(.2, .55, ZgNoise(p * .5 + id * 7)), lip = smoothstep(.8, .97, step1);
                    float crack = 1 - smoothstep(.0, .07, abs(ZgNoise(float2(along.x * .55 + id * 5.3, along.y * .12)) - .5));
                    float3 stone = c * lerp(1, float3(.96, 1.0, 1.06), tone) * (.80 + tone * .34) * (1 - gap * .42 * mid) * (1 + lip * .16) * (1 - crack * .30 * mid) * (1 + (tuft.x - .5) * .26 * close + (rough.x - .5) * .26 * mid);
                    c = lerp(c, stone, cliff);
                    slope *= 1 - cliff * .45;
                    lit = normalize(float3(n.x * 1.5, n.y, n.z * 1.5) - float3(slope.x, 0, slope.y) * lerp(.25, 1, mid) * wide);
                }

                float3 light = ZgAmbient(lit, i.world.xyz) + ZgSunLight(lit) * (SHADOW_ATTENUATION(i) * ZgCloud(i.world.xyz));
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
