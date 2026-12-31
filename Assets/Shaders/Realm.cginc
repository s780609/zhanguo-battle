// 大地圖共用的貼圖、光線、霧。位置都用公里，z 向南（Unity 的 z 取負）。
// 亮度在這裡自己算成線性，最後由 RTone 壓回螢幕，所以不用專案的色彩設定。
#ifndef REALM_INCLUDED
#define REALM_INCLUDED

#include "UnityCG.cginc"

sampler2D_float _RHigh;      // 高度
sampler2D _RCover;           // 樹林、農田、乾旱、路
sampler2D _RShade;           // 日照、凹處、高低
sampler2D _RBorder;          // 國色，a 是離國界多近
sampler2D _RNoise;           // 256 格亂數，靠 mip 變平滑，遠看不會閃
sampler2D _RWave;            // 疊好的雲紋，四種互不相干（Art/RealmNoise.cs）
sampler2D _RBump;            // 疊好的細小起伏：r 草地、g 岩石
sampler2D _RSlope;           // 每一點左右、上下鄰居差多高（RealmLand.Slopes）
sampler2D _RDetail;          // 空照的明暗：r 草、g 岩壁、b 土、a 碎石坡，.5 是不加不減
float4 _RSize;               // 點數（寬、高）、一點幾公里、時間
float4 _RSun;                // 太陽方向（z 向南）
float4 _RHaze;               // x 霧多遠
sampler2D _RReach;           // 選到的軍隊走得到哪裡：r 走得到，g 會被攔下，128 是邊線
float4 _RTint;               // x 國色多濃、y 要不要畫移動範圍
float4 _RSeason;             // 春、夏、秋、冬各佔多少，加起來是 1，換季時慢慢變（Art/RealmSites.cs 的 RealmYear）

#define R_SUN float3(3.3, 2.75, 2.05)

float2 RUv(float2 p) { return (p / _RSize.z + .5) / _RSize.xy; }
float RHigh(float2 p) { return tex2D(_RHigh, RUv(p)).r; }
float RHash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float RN(float2 p) { return tex2D(_RNoise, (p + .5) / 256).r; }

float2 RLean(float2 p) { return (tex2D(_RSlope, RUv(p)).rg - .5) * 64; }
// 雲紋，f 是一公里幾格；四種一次拿到
float4 RWave(float2 p, float f) { return tex2D(_RWave, p * f / 64); }

// 由北到南，0 到 1
float RSouth(float2 p) { return saturate(p.y / ((_RSize.y - 1) * _RSize.z)); }
// 平放的東西上有沒有雪。雪線平常在高山上，冬天越往北降得越低：北邊一片白，中原一塊一塊，江南沒有；high 是高度加上一點雜訊，邊緣才不會整齊
float RSnow(float2 p, float high)
{
    float low = 23 + 4 * _RSeason.y - 26 * _RSeason.w * (1 - smoothstep(.22, .80, RSouth(p)));
    return smoothstep(low, low + 7 - 4 * _RSeason.w, high);
}
// 草木枯黃了多少，秋天一半、冬天全部；南方常綠
float RWither(float2 p) { return (_RSeason.z * .6 + _RSeason.w) * smoothstep(1, .45, RSouth(p)); }

float3 REye() { return float3(_WorldSpaceCameraPos.x, _WorldSpaceCameraPos.y, -_WorldSpaceCameraPos.z); }

float3 RSky(float3 dir) { return lerp(float3(.50, .60, .70), float3(.92, .76, .55), pow(max(dot(dir, _RSun.xyz), 0), 5)); }

float3 RHaze(float3 c, float3 w)
{
    float3 to = w - REye();
    float d = length(to), f = 1 - exp(-pow(d / _RHaze.x, 1.6));
    f *= lerp(1, .45, saturate(w.y / 22));
    float2 size = (_RSize.xy - 1) * _RSize.z, rim = min(w.xz, size - w.xz);      // 地圖的邊隱沒在霧裡
    f = max(f, (1 - smoothstep(4, 60, min(rim.x, rim.y))) / .93);
    return lerp(c, RSky(to / d), saturate(f * .93));
}

// 樹和房子的影子：順著陽光壓到地面上，稍微抬高才不會和地面打架
float RStand(float2 p) { return max(0, tex2Dlod(_RHigh, float4(RUv(p), 0, 0)).r); }
float3 RCast(float3 w)
{
    float2 along = _RSun.xz / _RSun.y, p = w.xz;
    p = w.xz - along * max(0, w.y - RStand(p));
    p = w.xz - along * max(0, w.y - RStand(p));
    return float3(p.x, RStand(p) + .03 + distance(w, REye()) * .0004, p.y);
}
// 影子乘上去的顏色：本來就在山影裡的不再加深，越遠越淡，near 是到多遠完全沒有
fixed4 RShadow(float3 w, float near)
{
    float lit = tex2D(_RShade, RUv(w.xz)).r * smoothstep(near, near * .55, distance(w, REye()));
    return fixed4(lerp(1, float3(.50, .56, .68), lit), 1);
}

float3 RTone(float3 c)
{
    c *= .68;
    c = max(lerp(dot(c, float3(.3, .6, .1)), c, 1.12), 0);
    c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14);
    return pow(saturate(c), 1 / 2.2);
}

#endif
