// 大地圖的地面：草、土、田、樹林、岩壁、雪、沙灘、路和國界。顏色算出來，近看的紋理是空照的明暗（tools/campaign/detail.py）。
Shader "Zhanguo/RealmLand"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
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
                o.pos = UnityObjectToClipPos(vertex);
                o.w = float3(vertex.x, vertex.y, -vertex.z);
                return o;
            }

            // 地面的細小起伏。px 是一個像素幾公里，太細的就不算
            float Bump(float2 p, float rock, float px)
            {
                float v = 0, a = .5, f = .55;
                for (int i = 0; i < 6; i++)
                {
                    float k = saturate(1.6 - px * f * 1.1), n = RN(p * f + i * 13.1);
                    v += a * k * lerp(n, 1 - abs(n * 2 - 1), rock);
                    f *= 2.1; a *= .52;
                }
                return v;
            }

            // 一塊一塊大小不一的田
            float3 Fields(float2 p, float2 bend, float px, float dry, float fine)
            {
                float2 q = p * .62 + bend * 1.6, ip = floor(q), fp = frac(q), id = ip;
                float d1 = 9, d2 = 9;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 c = float2(x, y), o = c + .5 + (float2(RHash(ip + c + .7), RHash(ip + c + 5.3)) - .5) * .62 - fp;
                        float d = max(abs(o.x), abs(o.y)) * .7 + length(o) * .3;
                        if (d < d1) { d2 = d1; d1 = d; id = ip + c; } else if (d < d2) d2 = d;
                    }
                float r = RHash(id + 3), r2 = RHash(id + 8), turn = r2 * 3.1;
                float3 crop = r < .28 ? float3(.200, .175, .060) : r < .62 ? float3(.085, .120, .034) : r < .82 ? float3(.235, .185, .085) : float3(.135, .090, .050);
                crop *= .8 + .4 * r2;
                crop = lerp(crop, crop * float3(1.25, 1.05, .8), dry);
                crop *= .84 + .3 * lerp(.5, .5 + .5 * sin(dot(p, float2(cos(turn), sin(turn))) * 34), saturate(1 - px * 9));
                return lerp(float3(.060, .075, .024), crop * (.8 + .4 * fine), smoothstep(.01, .03 + max(.05, px * .5), d2 - d1));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 w = i.w;
                float2 p = w.xz, uv = RUv(p);
                float px = distance(w, REye()) * .0011;
                float4 m = tex2D(_RCover, uv), s = tex2D(_RShade, uv);
                float2 e = float2(_RSize.z, 0);
                float3 n = normalize(float3(RHigh(p - e) - RHigh(p + e), 2 * _RSize.z, RHigh(p - e.yx) - RHigh(p + e.yx)));
                float big = RFbm(p * .012), mid = RFbm(p * .06 + 3), fine = RFbm(p * .45 + 9);
                float rock = smoothstep(.10, .30, 1 - n.y + (mid - .5) * .12 + (s.b - .5) * .10 + (w.y - 8) * .006), slope = 1 - n.y;

                float d = max(.12, px * .9), b0 = Bump(p, rock, px), bx = Bump(p + float2(d, 0), rock, px), bz = Bump(p + float2(0, d), rock, px);
                float3 nn = normalize(n + float3(b0 - bx, 0, b0 - bz) * lerp(.4, 2.3, rock) * saturate(.55 / d) * 1.1);

                // 真照片的明暗：兩種大小疊起來才看不出重複，遠了 mip 自己淡成不加不減。岩壁從三個方向貼，陡坡才不會拉長
                float4 t1 = tex2D(_RDetail, p / 9) - .5, t2 = tex2D(_RDetail, float2(p.x * .8 - p.y * .6, p.x * .6 + p.y * .8) / 31) - .5, photo = 1 + t1 * 1.5 + t2 * 1.5;
                float3 face = pow(abs(n), 3);
                face /= face.x + face.y + face.z;
                float stone = max(.15, 1 + 1.7 * ((tex2D(_RDetail, float2(p.y, -w.y) / 13).g - .5) * face.x + (tex2D(_RDetail, float2(p.x, -w.y) / 13).g - .5) * face.z + t1.a * face.y) + 1.2 * (tex2D(_RDetail, float2(p.x + p.y, -w.y * 1.4) / 41).g - .5));

                float dry = saturate(m.b * 1.15 + (big - .5) * .7);
                float3 grass = lerp(float3(.080, .112, .030), float3(.225, .185, .090), dry);
                grass = lerp(grass, grass * float3(1.3, 1.17, .95), smoothstep(.45, .75, mid)) * (.78 + .5 * fine) * lerp(photo.r, photo.a, smoothstep(.02, .12, slope) * .7);
                float3 soil = lerp(float3(.23, .165, .10), float3(.42, .325, .20), dry) * photo.b;
                grass = lerp(grass, soil, smoothstep(.55, .72, RFbm(p * .11 + 40) * .75 + fine * .3 + slope * 2) * .5);
                grass = lerp(grass, float3(.045, .068, .020), smoothstep(.56, .66, RFbm(p * .8 + 70)) * .55 * (1 - dry * .5));
                grass = lerp(dot(grass, float3(.3, .6, .1)), grass, .84);
                float3 col = grass;

                float farm = smoothstep(.28, .62, m.g + (fine - .5) * .5) * (1 - rock) * .92;
                float2 bend = float2(RN(p * .09), RN(p * .09 + 9));      // 查貼圖要放在分支外面
                UNITY_BRANCH
                if (farm > .01) col = lerp(col, Fields(p, bend, px, dry, fine) * lerp(1, photo.b, .8), farm);

                float3 wood = lerp(float3(.040, .066, .022), float3(.075, .085, .032), dry) * (.7 + .6 * fine);
                col = lerp(col, wood, smoothstep(.2, .6, m.r + (fine - .5) * .4));

                // 路：黃土壓出來的一條，中間淺、兩旁雜草
                float way = smoothstep(.62, .86, m.a + (fine - .5) * .16);
                col = lerp(col, soil * (.75 + .5 * fine), way * .8 * (1 - rock * .5));

                float near = saturate(1 - px * 2.2);
                col *= 1 + near * ((RN(p * 3.1) - .5) * .35 + (RN(p * 9) - .5) * .35 + (RN(p * 27) - .5) * .3 * saturate(1 - px * 7));

                float strata = RFbm(float2(w.y * 1.3 + mid * 3, p.x * .05 + p.y * .05));
                float3 rk = lerp(float3(.115, .100, .082), float3(.25, .215, .17), strata) * (.65 + .7 * b0) * stone;
                rk = lerp(rk, rk * float3(1.15, .98, .76), dry);
                float crack = 1 - abs(2 * RN(float2(p.x * .9 + p.y * .4, w.y * .35) * 1.3 + mid * 2) - 1);
                rk *= .90 + .16 * smoothstep(0, .9, 1 - crack * crack);
                rk = lerp(rk, grass * .8, smoothstep(.62, .85, n.y + (fine - .5) * .35) * .6);
                col = lerp(col, rk, rock * (1 - .45 * m.r));

                float snow = smoothstep(23, 30, w.y + (mid - .5) * 9 + (1 - slope * 3) * 2);
                col = lerp(col, float3(.80, .84, .90) * (.86 + .2 * b0) * lerp(1, stone, .18), snow * (1 - smoothstep(.25, .5, slope)));
                float shore = smoothstep(.42, .02, w.y + (fine - .5) * .3) * step(-.2, w.y);
                col = lerp(col, float3(.19, .158, .098) * (.7 + .6 * fine), shore * (1 - farm * .6) * .75);
                col *= lerp(.74, 1.26, s.b) * (.82 + .34 * smoothstep(.3, .7, RFbm(p * .0065 + 2)));

                float3 light = R_SUN * max(dot(nn, _RSun.xyz), 0) * lerp(s.r, 1, .04) + lerp(float3(.30, .26, .21), float3(.52, .66, .90), nn.y * .5 + .5) * s.g * .95;
                col *= light;

                // 國界：邊上一條國色的線，往裡慢慢淡掉。拉得越遠越濃，拉近看風景時幾乎看不到
                float4 own = tex2D(_RBorder, p / ((_RSize.xy - 1) * _RSize.z));
                float3 dye = pow(own.rgb, 2.2);
                float edge = smoothstep(.86, .97, own.a), fill = own.a * own.a * .55 + .16 * step(.003, own.a);
                float grey = dot(col, float3(.3, .6, .1));
                col = lerp(col, dye * (.35 + grey * 1.6), saturate(fill * _RTint.x + edge * (.35 + .5 * _RTint.x)));

                // 移動範圍：裡面微亮，邊上一條金線；會被敵人攔下的地方偏紅
                float2 go = tex2D(_RReach, p / ((_RSize.xy - 1) * _RSize.z)).rg;
                float wide = max(fwidth(go.r) * 2.6, .05), rim = saturate(1 - abs(go.r - .5) / wide), inside = smoothstep(.42, .58, go.r);
                float3 glow = lerp(float3(1.5, 1.05, .42), float3(1.6, .30, .14), smoothstep(.35, .6, go.g));
                col = lerp(col, glow * (.25 + grey * .8), _RTint.y * saturate(inside * .38 + rim));

                return fixed4(RTone(RHaze(col, w)), 1);
            }
            ENDCG
        }
    }
}
