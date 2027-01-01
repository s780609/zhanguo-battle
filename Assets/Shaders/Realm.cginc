// 大地圖共用的貼圖、光線、霧。位置都用公里，z 向南（Unity 的 z 取負）。
// 亮度在這裡自己算成線性，最後由 RTone 壓回螢幕，所以不用專案的色彩設定。
#ifndef REALM_INCLUDED
#define REALM_INCLUDED

#include "UnityCG.cginc"

sampler2D_float _RHigh;      // 高度
sampler2D _RCover;           // 樹林、農田、乾旱、路
sampler2D _RShade;           // 日照、凹處、高低、多濕
sampler2D _RBorder;          // 國色，全黑是荒野；a 是離國界多近
sampler2D _RNoise;           // 256 格亂數，靠 mip 變平滑，遠看不會閃
sampler2D _RWave;            // 疊好的雲紋，四種互不相干（Art/RealmNoise.cs）
sampler2D _RBump;            // 疊好的細小起伏：r 草地、g 岩石
sampler2D _RSlope;           // 每一點左右、上下鄰居差多高（RealmLand.Slopes）
sampler2D _RField;           // 田（RealmNoise.Fields）：r 另一種作物、g 剛翻的土、b 明暗、a 每塊地的亂數
sampler2D _RDetail;          // 空照的明暗：r 草、g 岩壁、b 土、a 碎石坡，.5 是不加不減
float4 _RSize;               // 點數（寬、高）、一點幾公里、時間
float4 _RSun;                // 太陽方向（z 向南）
float4 _RHaze;               // x 霧多遠
sampler2D _RReach;           // 選到的軍隊走得到哪裡：r 走得到，g 會被攔下，128 是邊線
float4 _RTint;               // x 國色多濃、y 要不要畫移動範圍
float4 _RSeason;             // 春、夏、秋、冬各佔多少，加起來是 1，換季時慢慢變（Art/RealmSites.cs 的 RealmYear）

// 陽光：夏天白亮，秋天偏金，冬天冷而淡
#define R_SUN (float3(3.3, 2.75, 2.05) * (_RSeason.x + _RSeason.y * float3(1.02, 1.05, 1.10) + _RSeason.z * float3(1.10, .99, .84) + _RSeason.w * float3(.84, .90, 1.06)))

float2 RUv(float2 p) { return (p / _RSize.z + .5) / _RSize.xy; }
float2 RCv(float2 p) { return (p / (_RSize.z * 2) + .5) / ((_RSize.xy + 1) / 2); }      // _RCover 一格兩個點
float RHigh(float2 p) { return tex2D(_RHigh, RUv(p)).r; }
float RHash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float RN(float2 p) { return tex2D(_RNoise, (p + .5) / 256).r; }

float2 RLean(float2 p) { return (tex2D(_RSlope, RUv(p)).rg - .5) * 64; }
// 雲紋，f 是一公里幾格；四種一次拿到
float4 RWave(float2 p, float f) { return tex2D(_RWave, p * f / 64); }

// 雲的影子慢慢飄過地面，1 是沒有遮到
float RCloud(float2 p)
{
    float2 q = p - _RSize.w * float2(1.1, .35);
    float4 a = RWave(q, .011), b = RWave(float2(q.x * .8 - q.y * .6, q.x * .6 + q.y * .8), .031);
    return 1 - .42 * smoothstep(.50, .66, a.b * .72 + b.a * .28);
}

// 由北到南，0 到 1
float RSouth(float2 p) { return saturate(p.y / ((_RSize.y - 1) * _RSize.z)); }
// 平放的東西上有沒有雪。雪線平常在高山上，冬天越往北降得越低：北邊一片白，中原一塊一塊，江南沒有；high 是高度加上一點雜訊，邊緣才不會整齊
float RSnow(float2 p, float high)
{
    float low = 19 + 5 * _RSeason.y - 22 * _RSeason.w * (1 - smoothstep(.22, .80, RSouth(p)));
    return smoothstep(low, low + 7 - 4 * _RSeason.w, high);
}
// 草木枯黃了多少，秋天一半、冬天全部；南方常綠
float RWither(float2 p) { return (_RSeason.z * .6 + _RSeason.w) * smoothstep(1, .45, RSouth(p)); }

float3 REye() { return float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, -_WorldSpaceCameraPos.z); }

float3 RSky(float3 dir) { return lerp(float3(.43, .55, .69), float3(.92, .76, .55), pow(max(dot(dir, _RSun.xyz), 0), 5)); }

float3 RHaze(float3 c, float3 w)
{
    float3 to = w - REye();
    float d = length(to), f = 1 - exp(-pow(d / _RHaze.x, 1.6));
    f *= lerp(1, .45, saturate(w.y / 22));
    c = lerp(c, RSky(to / d), saturate(f * .93));
    // 地圖的邊沒入雲海：雲的邊一團一團的，慢慢飄
    float2 size = (_RSize.xy - 1) * _RSize.z, rim = min(w.xz, size - w.xz);
    float off = min(rim.x, rim.y);
    UNITY_BRANCH
    if (off < 130)
    {
        float2 q = w.xz - _RSize.w * float2(.9, .3);
        float4 a = tex2Dlod(_RWave, float4(q * .011 / 64, 0, 1)), b = tex2Dlod(_RWave, float4(float2(q.x * .8 - q.y * .6, q.x * .6 + q.y * .8) * .034 / 64, 0, 1));
        float puff = a.r * .68 + b.g * .32;
        c = lerp(c, lerp(float3(.40, .47, .56), float3(.98, .94, .86), smoothstep(.34, .62, puff + (b.r - .484) * .25)), 1 - min(smoothstep(-6, 46, off + (puff - .484) * 210), smoothstep(2, 40, off)));      // 雲再薄，最外面四十公里也要蓋住，不然會看到地圖被切齊
    }
    return c;
}

// 水色：北方的河帶泥沙，越往南越清；海邊混濁，越深越藍。sea 是有多像海，small 是水波的雲紋
float RSea(float deep) { return smoothstep(.95, 2.2, deep); }
float3 RBrine(float2 p, float deep, float small)
{
    float sea = RSea(deep), silt = (1 - smoothstep(.40, .60, RSouth(p))) * (1 - sea);
    float3 body = lerp(lerp(float3(.034, .066, .054), float3(.078, .070, .046), silt), float3(.010, .040, .060), sea) * (.75 + .5 * small);
    return lerp(body, body * float3(1.6, 1.5, 1.25), smoothstep(.5, .1, deep) * (1 - sea));
}
// 水面受的光；拉遠了河只剩一條線，帶一點藍才認得出是水
float3 RLitten(float shade, float cloud) { return R_SUN * .62 * cloud * lerp(shade, 1, .3) + float3(.30, .38, .50); }
float3 RBlue(float3 c, float px, float deep) { return lerp(c, float3(.085, .135, .165), smoothstep(.35, 1.1, px) * .55 * (1 - RSea(deep))); }

// 樹和房子的影子：順著陽光壓到地面上，稍微抬高才不會和地面打架
float RStand(float2 p) { return max(0, tex2Dlod(_RHigh, float4(RUv(p), 0, 0)).r); }
float3 RCast(float3 w)
{
    float2 along = _RSun.xz / _RSun.y, p = w.xz;
    p = w.xz - along * max(0, w.y - RStand(p));
    p = w.xz - along * max(0, w.y - RStand(p));
    return float3(p.x, RStand(p) + .03 + distance(w, REye()) * .0004, p.y);
}
// 影子乘上去的顏色，越遠越淡，near 是到多遠完全沒有。本來就在山影裡的不再加深；
// 背著太陽的坡只照到一點陽光，影子也只有淡淡一層，不然陡坡上會像掛著一塊塊灰石板
fixed4 RShadow(float3 w, float near)
{
    float2 lean = RLean(w.xz);
    float facing = max(0, dot(normalize(float3(lean.x, 2 * _RSize.z, lean.y)), _RSun.xyz));
    float lit = tex2D(_RShade, RUv(w.xz)).r * smoothstep(near, near * .55, distance(w, REye())) * saturate(1.386 * facing / (facing + .22));      // 平地剛好是 1
    return fixed4(lerp(1, float3(.50, .54, .62), lit), 1);
}

float3 RTone(float3 c)
{
    c *= .68;
    c = max(lerp(dot(c, float3(.3, .6, .1)), c, 1.12), 0);
    c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14);
    return pow(saturate(c), 1 / 2.2);
}

// 四個格子的中心各查一次：跟自己同國的算正、不同國的算負，接起來剛好是 0 的地方就是國界
float3 Realm(float3 col, float2 at, float4 own, float px, float grey)
{
    float2 size = _RSize.xy * _RSize.z / 2.5 + .001, q = at * floor(size) - .5, ip = floor(q), fp = q - ip;
    float2 one = 1 / floor(size), c = (ip + .5) * one;
    float4 a = tex2Dlod(_RBorder, float4(c, 0, 0)), b = tex2Dlod(_RBorder, float4(c + float2(one.x, 0), 0, 0)), d = tex2Dlod(_RBorder, float4(c + float2(0, one.y), 0, 0)), e = tex2Dlod(_RBorder, float4(c + one, 0, 0));
    float4 me = fp.x < .5 ? (fp.y < .5 ? a : d) : (fp.y < .5 ? b : e);
    #define SIDE(k) (distance(k.rgb, me.rgb) < .004 ? 1 - k.a : k.a - 1)
    float off = lerp(lerp(SIDE(a), SIDE(b), fp.x), lerp(SIDE(d), SIDE(e), fp.x), fp.y) * 30;      // 公里，負的是已經在鄰國那邊
    float4 mine = off >= 0 ? me : (distance(a.rgb, me.rgb) > .004 ? a : distance(b.rgb, me.rgb) > .004 ? b : distance(d.rgb, me.rgb) > .004 ? d : e);
    if (mine.r + mine.g + mine.b < .01) return col;      // 荒野那一邊不畫
    off = abs(off);
    float3 dye = pow(mine.rgb, 2.2);
    float wide = max(.55, px * 2.6), edge = smoothstep(wide, wide * .55, off), near = saturate(1 - off / 30);
    col = lerp(col, dye * (.35 + grey * 1.6), saturate((near * near * .5 + .16) * _RTint.x));
    return lerp(col, dye * (.5 + grey * 1.3), edge * (.55 + .35 * _RTint.x));
}

#endif
