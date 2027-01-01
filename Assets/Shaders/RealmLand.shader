// 大地圖的地面：草、土、田、樹林、岩壁、雪、沙灘、路和國界。顏色算出來，近看的紋理是空照的明暗（tools/campaign/detail.py）。
// 整個螢幕都是它，一個像素少查幾次貼圖就差很多：雜訊、起伏、坡向都先算好放在貼圖裡，現在平地查十四次、岩石上十九次，遠處多一次。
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

            float4 _RSlab;      // 這塊地西北角是第幾點

            // 一塊地 93 × 121 個點，高度自己查；編號再往後一輪是裙邊，同一個位置往下垂（Art/RealmMesh.cs）
            v2f vert(uint id : SV_VertexID)
            {
                v2f o;
                uint n = 93u * 121u, k = id % n;
                float2 p = (_RSlab.xy + float2(k % 93u, k / 93u)) * _RSize.z;
                o.w = float3(p.x, tex2Dlod(_RHigh, float4(RUv(p), 0, 0)).r - (id < n ? 0 : 4), p.y);
                o.pos = mul(UNITY_MATRIX_VP, float4(o.w.x, o.w.y, -o.w.z, 1));
                return o;
            }

            // 地面的細小起伏，rock 越高越有稜角
            float Bump(float2 p, float rock)
            {
                float2 b = tex2D(_RBump, p / 32).rg * 1.03;
                return lerp(b.x, b.y, rock);
            }

            // 岩壁上照片的明暗，一張蓋 k 公里
            float Wall(float2 p, float2 dx, float2 dy, float k) { return tex2Dgrad(_RDetail, float2(p.x, -p.y) / k, float2(dx.x, -dx.y) / k, float2(dy.x, -dy.y) / k).g - .5; }

            // 田：事先切好的長條，兩個方向各查一次，一大片一大片地換方向，才不會整個平原都朝同一邊
            float4 Plots(float2 p, float4 some, float which)
            {
                float2 q = p + (some.ba - .5) * 3;
                float4 a = tex2D(_RField, q / 32), b = tex2D(_RField, float2(q.x * .82 - q.y * .57, q.x * .57 + q.y * .82) / 32 + .37);
                return lerp(a, b, smoothstep(.485, .515, which));
            }

            // 春天是新綠和剛翻的土，夏天一片深綠，秋天金黃，冬天只剩麥茬；南方的冬天還有綠的
            float3 Crops(float4 f, float dry, float bare)
            {
                float own = frac(f.a * 5.3), late = smoothstep(.62, .70, own), cut = 1 - smoothstep(.26, .34, own);      // 這塊地收得早還是晚
                float3 ripe = lerp(lerp(float3(.228, .164, .058), float3(.215, .172, .102), cut), float3(.108, .112, .042), late);
                float3 a = _RSeason.x * float3(.078, .108, .030) + _RSeason.y * float3(.052, .082, .024) + _RSeason.z * ripe + _RSeason.w * lerp(float3(.080, .092, .040), float3(.150, .120, .080), bare);
                float3 b = _RSeason.x * float3(.125, .125, .045) + _RSeason.y * float3(.088, .100, .030) + _RSeason.z * ripe * float3(.78, .88, .96) + _RSeason.w * lerp(float3(.110, .105, .055), float3(.185, .150, .102), bare);
                float3 c = lerp(a, b, f.r);
                c = lerp(c, float3(.165, .118, .072), f.g * (1 - .6 * _RSeason.y));
                return lerp(c, c * float3(1.22, 1.06, .84), dry) * (f.b * 2);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 w = i.w;
                float2 p = w.xz, uv = RUv(p);
                float px = distance(w, REye()) * .0011;
                float4 m = tex2D(_RCover, RCv(p)), s = tex2D(_RShade, uv);
                float2 lean = RLean(p);
                float3 n = normalize(float3(lean.x, 2 * _RSize.z, lean.y));
                // 每種雲紋各轉一個角度查，才看不出是同一張圖
                float4 vast = RWave(p, .009), some = RWave(float2(p.x * .8 - p.y * .6, p.x * .6 + p.y * .8) + 90, .075), tiny = RWave(float2(p.x * .6 - p.y * .8, p.x * .8 + p.y * .6) + 20, .55);
                float big = vast.r, mid = some.r, fine = tiny.r;
                float slope = 1 - n.y, rock = smoothstep(.20, .40, slope + (mid - .5) * .14 + (s.b - .5) * .12 + (w.y - 10) * .005 + m.b * .05);

                float d = max(.12, px * .9), b0 = Bump(p, rock), bx = Bump(p + float2(d, 0), rock), bz = Bump(p + float2(0, d), rock);
                float3 nn = normalize(n + float3(b0 - bx, 0, b0 - bz) * lerp(.4, 2.3, rock) * saturate(.55 / d) * 1.1);

                // 真照片的明暗：兩種大小疊起來才看不出重複，遠了 mip 自己淡成不加不減
                float4 t1 = tex2D(_RDetail, p / 9) - .5, t2 = tex2D(_RDetail, float2(p.x * .8 - p.y * .6, p.x * .6 + p.y * .8) / 31) - .5, photo = 1 + t1 * 1.5 + t2 * 1.5;

                float dry = saturate(m.b * 1.15 + (big - .5) * .7 - (s.a - .32) * .9), bare = RWither(p), pale = saturate(dry + bare * .62 - _RSeason.y * .14 - _RSeason.x * .03);
                float3 grass = lerp(float3(.066, .086, .030), float3(.190, .158, .084), pale);
                grass *= lerp(1, float3(.98, 1.08, .80), _RSeason.x * (1 - dry * .6)) * lerp(1, float3(1.10, .98, .78), _RSeason.z * bare) * lerp(1, float3(.94, .90, .98), _RSeason.w * bare);
                grass = lerp(grass, grass * float3(1.3, 1.17, .95), smoothstep(.45, .75, mid)) * (.78 + .5 * fine) * lerp(photo.r, photo.a, smoothstep(.02, .12, slope) * .7);
                float3 soil = lerp(float3(.23, .165, .10), float3(.42, .325, .20), dry) * photo.b;
                grass = lerp(grass, soil, smoothstep(.55, .72, some.g * .75 + fine * .3 + slope * 2) * .5);
                grass = lerp(grass, lerp(float3(.045, .068, .020), float3(.095, .070, .034), bare), smoothstep(.56, .66, tiny.g) * .55 * (1 - dry * .5));
                grass = lerp(dot(grass, float3(.3, .6, .1)), grass, .84);
                float3 col = grass;

                float4 field = Plots(p, some, vast.b);
                float soft = .05 + saturate(px * 2) * .4, farm = smoothstep(-soft, soft, m.g * 1.25 - .08 - field.a) * (1 - rock);
                col = lerp(col, Crops(field, dry, bare) * lerp(1, photo.b, .6) * (.85 + .3 * fine), farm);
                // 江南的水田：春天灌滿水映著天，夏天長滿秧，秋冬放乾
                float paddy = farm * smoothstep(.56, .68, RSouth(p)) * smoothstep(.35, .5, frac(field.a * 7.3)) * smoothstep(.30, .42, field.b) * (1 - step(.3, field.g)) * (_RSeason.x * .85 + _RSeason.y * .3);
                col = lerp(col, float3(.055, .085, .090) + .05 * field.r, paddy * .8);

                // 樹林：一棵棵的樹只種在近處，遠的靠這裡畫出一球一球的樹冠。秋天紅黃交雜，冬天是光禿的枝子
                float woods = smoothstep(.2, .6, m.r + (fine - .5) * .4);
                UNITY_BRANCH
                if (woods > .01)
                {
                    float e = max(.14, px * .8), c0 = tex2D(_RBump, p / 21).r, cx = tex2D(_RBump, (p + float2(e, 0)) / 21).r, cz = tex2D(_RBump, (p + float2(0, e)) / 21).r;
                    nn = normalize(lerp(nn, n + float3(c0 - cx, 0, c0 - cz) * (1.5 / max(e, .14)), woods));
                    float3 wood = lerp(float3(.030, .050, .018), float3(.055, .064, .026), dry) * lerp(1, float3(.8, .95, 1.15), smoothstep(.4, .65, mid));
                    wood *= lerp(1, float3(1.25, 1.35, .95), _RSeason.x);
                    wood = lerp(wood, lerp(float3(.150, .085, .024), float3(.130, .110, .030), some.g), _RSeason.z * bare * 1.25);
                    wood = lerp(wood, float3(.088, .073, .055), _RSeason.w * bare * .75) * (.25 + 1.5 * c0);
                    col = lerp(col, wood, woods);
                }

                // 路：黃土壓出來的一條，中間淺、兩旁雜草
                float out1 = smoothstep(.3, .6, px), way = smoothstep(lerp(.72, .62, out1), lerp(1, .86, out1), m.a + (fine - .5) * .22);      // 近處另外有一條一條的路（RealmRoad），這裡只留路邊和村子裡踩禿的地
                col = lerp(col, soil * (.75 + .5 * fine), way * .8 * (1 - rock * .5));

                float near = saturate(1 - px * 2.2);
                col *= 1 + near * (RWave(p, 5).b - .484) * 1.1;

                // 岩壁從三個方向貼，陡坡才不會拉長。只有岩石上才查，分支裡查貼圖要自己給變化率
                float stone = 1;
                float3 wx = ddx(w), wy = ddy(w);
                UNITY_BRANCH
                if (rock > .004)
                {
                    float3 face = pow(abs(n), 3);
                    face /= face.x + face.y + face.z;
                    float side = Wall(w.zy, wx.zy, wy.zy, 13), front = Wall(w.xy, wx.xy, wy.xy, 13), skew = Wall(float2(w.x + w.z, w.y * 1.4), float2(wx.x + wx.z, wx.y * 1.4), float2(wy.x + wy.z, wy.y * 1.4), 41);
                    stone = max(.15, 1 + 1.7 * (side * face.x + front * face.z + t1.a * face.y) + 1.2 * skew);
                    float strata = tex2Dgrad(_RWave, float2(w.y * 1.3 + mid * 3, (w.x + w.z) * .05) / 64, float2(wx.y * 1.3, (wx.x + wx.z) * .05) / 64, float2(wy.y * 1.3, (wy.x + wy.z) * .05) / 64).a;
                    float3 rk = lerp(float3(.115, .100, .082), float3(.25, .215, .17), strata) * (.65 + .7 * b0) * stone;
                    rk = lerp(rk, rk * float3(1.15, .98, .76), dry);
                    float2 split = float2(1.17, .455) / 256;      // 裂縫：橫的密、直的疏
                    float crack = 1 - abs(2 * tex2Dgrad(_RNoise, float2(w.x + w.z * .444, w.y) * split + mid / 128, float2(wx.x + wx.z * .444, wx.y) * split, float2(wy.x + wy.z * .444, wy.y) * split).r - 1);
                    rk *= .90 + .16 * smoothstep(0, .9, 1 - crack * crack);
                    rk = lerp(rk, grass * .8, smoothstep(.62, .85, n.y + (fine - .5) * .35) * .6);
                    col = lerp(col, rk, rock * (1 - .75 * woods));
                }

                float snow = RSnow(p, w.y + (mid - .5) * 9 + (fine - .5) * 9 * _RSeason.w + (1 - slope * 3) * 2) * (1 - .45 * _RSeason.w * smoothstep(.2, .6, m.r));
                // 平地的雪薄，底下的田埂、草叢還看得出來
                float under = clamp(dot(col, float3(.3, .6, .1)) * 8, .45, 1.2), thin = _RSeason.w * saturate(1 - w.y / 9);
                float3 white = lerp(float3(.80, .84, .90), float3(.44, .47, .53) * lerp(1, under, .55) * (.62 + .5 * tiny.b + .4 * (some.r - .3)), thin) * (.78 + .3 * b0);
                col = lerp(col, white * lerp(1, stone, .18), snow * (1 - .1 * thin) * (1 - smoothstep(.25, .5, slope)));
                float shore = smoothstep(.42, .02, w.y + (fine - .5) * .3) * step(-.2, w.y);
                col = lerp(col, float3(.19, .158, .098) * (.7 + .6 * fine), shore * (1 - farm * .6) * .75);
                col *= lerp(.74, 1.26, s.b) * (.82 + .34 * smoothstep(.3, .7, vast.g));

                float cloud = RCloud(p);
                float3 light = R_SUN * max(dot(nn, _RSun.xyz), 0) * lerp(s.r, 1, .04) * cloud + lerp(float3(.30, .26, .21), float3(.52, .66, .90), nn.y * .5 + .5) * s.g * .95;
                col *= light;

                // 遠處的地面兩、四公里才一點，窄的河床會被跳過，河就斷成一截一截：照真正的高度，該是水的地方直接塗成水
                UNITY_BRANCH
                if (px > .18)
                {
                    float deep = -tex2Dlod(_RHigh, float4(uv, 0, 0)).r;
                    col = lerp(col, RBlue(RBrine(p, deep, .5) * RLitten(s.r, cloud) + float3(.024, .030, .037), px, deep), smoothstep(-.02, .08, deep));
                }

                // 國界：一條細線，兩邊各是自己的國色，往裡慢慢淡掉。拉得越遠越濃，拉近看風景時只剩線
                float2 at = p / ((_RSize.xy - 1) * _RSize.z);
                float4 own = tex2D(_RBorder, at);
                float grey = dot(col, float3(.3, .6, .1));
                UNITY_BRANCH
                if (own.a > .004) col = Realm(col, at, own, px, grey);

                // 移動範圍：裡面微亮，邊上一條金線；會被敵人攔下的地方偏紅
                float2 go = tex2D(_RReach, at).rg;
                float wide = max(fwidth(go.r) * 2.6, .05), rim = saturate(1 - abs(go.r - .5) / wide), inside = smoothstep(.42, .58, go.r);
                float3 glow = lerp(float3(1.5, 1.05, .42), float3(1.6, .30, .14), smoothstep(.35, .6, go.g));
                col = lerp(col, glow * (.25 + grey * .8), _RTint.y * saturate(inside * .38 + rim));

                return fixed4(RTone(RHaze(col, w)), 1);
            }
            ENDCG
        }
    }
}
