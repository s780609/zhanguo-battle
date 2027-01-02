// 共用的光線、霧和士兵動作。光線數值由 FieldView.cs 依地圖設定，算法和網頁版（three.js Lambert）相同。
#ifndef ZHANGUO_INCLUDED
#define ZHANGUO_INCLUDED

#include "UnityCG.cginc"

float4 _ZgSun;          // 太陽方向
float4 _ZgSunColor;
float4 _ZgSky;          // 天光
float4 _ZgGround;       // 地面反光
float4 _ZgFog;
float4 _ZgFogRange;     // x 起點、y 終點
float4 _ZgFire;         // 火把位置，w 是亮度
float4 _ZgFireColor;
float _ZgTime;
float _ZgRich;          // 1 是高畫質

float3 ZgAmbient(float3 n, float3 world)
{
    float3 c = lerp(_ZgGround.rgb, _ZgSky.rgb, .5 * n.y + .5);
    float3 to = _ZgFire.xyz - world;
    float d = length(to);
    return c + _ZgFireColor.rgb * (_ZgFire.w * saturate(dot(n, to) / max(d, .01)) * pow(saturate(1 - d / 60), 1.6));
}

float3 ZgSunLight(float3 n)
{
    return _ZgSunColor.rgb * saturate(dot(n, _ZgSun.xyz));
}

// 1 是完全沒入霧裡。clip.w 就是離鏡頭的深度
float ZgFogAt(float4 clip)
{
    return smoothstep(_ZgFogRange.x, _ZgFogRange.y, clip.w);
}

// 平滑的雜訊，0 到 1
float ZgHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * .1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float ZgNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(ZgHash(i), ZgHash(i + float2(1, 0)), f.x), lerp(ZgHash(i + float2(0, 1)), ZgHash(i + float2(1, 1)), f.x), f.y);
}

// 雜訊和它的坡度：x 是值，yz 是往 x、y 走每單位升多少，用來讓地面的小起伏受光
float3 ZgNoiseD(float2 p)
{
    float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f), v = 6 * f * (1 - f);
    float a = ZgHash(i), b = ZgHash(i + float2(1, 0)), c = ZgHash(i + float2(0, 1)), d = ZgHash(i + 1), k = a - b - c + d;
    return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, v * (float2(b - a, c - a) + k * u.yx));
}

// 草色的大片變化，乘在底色上：低窪和背陰處潤綠，高處枯黃。地面和草叢用同一個，草才像長在地上。up 是地面朝上的程度，more 是細一級的雜訊
float3 ZgTurf(float2 p, float up, float more)
{
    float2 warp = float2(ZgNoise(p * .021 + 3), ZgNoise(p * .021 + 50)) * 36, q = float2(p.x * .82 - p.y * .57, p.x * .57 + p.y * .82);
    float dry = ZgNoise((p + warp) * .019) * .62 + ZgNoise((q + warp) * .052 + 9) * .38 + (up - .97) * -1.2 + more;
    return lerp(lerp(float3(.80, .88, .74), 1, smoothstep(.22, .55, dry)), float3(1.13, 1.05, .86), smoothstep(.5, .85, dry));
}

// 散落的圓點（草叢、石子），每格最多一顆，大小、位置隨機；中心 1、邊緣 0
float ZgDots(float2 p, float many)
{
    float2 i = floor(p), at = .5 + (float2(ZgHash(i + 3.7), ZgHash(i + 19.1)) - .5) * .5;
    float r = .16 + .3 * ZgHash(i + 41.3), k = ZgHash(i + 71.9);
    return (1 - smoothstep(r * .35, r, length(p - i - at))) * step(k, many);
}

// 雲影：一大片一大片慢慢飄過戰場，乘在陽光上。地面、草木、士兵用同一個，影子才對得上
float ZgCloud(float3 world)
{
    float2 p = world.xz * .0125 + float2(-_ZgTime * .018, _ZgTime * .007);
    return 1 - .36 * smoothstep(.5, .72, ZgNoise(p) * .72 + ZgNoise(p * 2.7 + 5) * .28);
}

// 風：一陣一陣掃過戰場，still 是頂點顏色的 a，1 不動
float3 ZgWind(float3 world, float still)
{
    float t = _ZgTime, gust = .55 + .45 * sin(t * .5 - world.x * .03 + world.z * .02);
    float k = (1 - still) * gust;
    return float3(sin(t * 1.7 - world.x * .16 + world.z * .1) + .35 * sin(t * 4.1 + world.x * .9 + world.y), 0, .6 * sin(t * 1.3 + world.z * .19)) * k * .3;
}

// ---- 士兵動作。座標：x 向前、y 向上、z 向右手邊 ----
float3 ZgPitch(float3 p, float2 c, float a)
{
    float k = cos(a), s = sin(a);
    p.xy -= c;
    return float3(k * p.x - s * p.y + c.x, s * p.x + k * p.y + c.y, p.z);
}

float3 ZgYaw(float3 p, float2 c, float a)
{
    float k = cos(a), s = sin(a);
    p.x -= c.x;
    p.z -= c.y;
    return float3(k * p.x + s * p.z + c.x, p.y, -s * p.x + k * p.z + c.y);
}

// y、z 平面上轉，正的把頭頂往右手邊倒
float3 ZgRoll(float3 p, float2 c, float a)
{
    float k = cos(a), s = sin(a);
    p.yz -= c;
    return float3(p.x, k * p.y - s * p.z + c.x, s * p.y + k * p.z + c.y);
}

float ZgBump(float a, float b, float c, float d, float t)
{
    return smoothstep(a, b, t) * (1 - smoothstep(c, d, t));
}

// 騎兵倒下時的騎手：六成摔出去，和馬分開躺；其餘被馬壓住一條腿，上半身癱在馬背旁。
// 馬側躺後，地面就是模型的 x、y 平面，所以在這個平面裡轉和移，人就貼著地。髖和膝的位置要和 tools/models 的坐姿一致
float3 ZgUnseat(float3 p, float4 joint, int P, float3 n, float k, float seed, float4 r, bool arm, inout float sink)
{
    float4 q = frac(seed * float4(53.7, 17.3, 91.1, 67.9) + float4(.21, .43, .67, .05));
    bool off = q.x < .6;
    float up = n.z < 0 ? -1 : 1, side = P == 21 || P == 23 ? -1 : 1;
    float roll = off ? (q.y < .5 ? -1 : 1) * (.5 + q.z * 1.3) : (q.y - .5) * .7;      // 趴、仰還是側
    float2 J = joint.xy, hip = float2(.032, 1.504);
    if (arm)
    {
        sink = smoothstep(.3, .8, distance(p, joint.xyz));
        if (P == 7) p = ZgPitch(p, J, (r.x - .2) * 1.4 * k);
        if (P == 9) p = ZgPitch(p, J, (-.9 + r.x * .5) * k);
        if (off) p = ZgPitch(p, J, (r.z - .4) * 1.6 * k);
        p = ZgYaw(p, float2(J.x, joint.z), -roll * k);      // 身體翻過去，兵器還是平放
    }
    else if (P > 20)
    {
        bool trapped = !off && side * up < 0;      // 壓在馬下面的那條腿不動
        if (!trapped)
        {
            float loose = off ? 1 - .5 * frac(q.w * (side + 3.3)) : .25;      // 從跨坐伸直多少
            if (P > 22) p = ZgPitch(p, float2(.358, 1.304), 1.2 * loose * k);
            p = ZgPitch(p, hip, (off ? -1.02 * loose : .35 + .8 * q.z) * k);
            p = ZgRoll(p, float2(hip.y, side * .09), side * (off ? .3 : .75) * k);
        }
    }
    p = ZgYaw(p, float2(hip.x, 0), roll * k);
    float turn = off ? (q.w - .5) * 5.4 : r.z < .65 ? .6 + r.w * .6 : -.55 - r.w * .5;      // 被壓住的多半往後癱
    if (off || P <= 20) p = ZgPitch(p, hip, turn * k);
    if (off)
    {
        float2 to = q.z < .7 ? float2((r.w - .4) * 2.2, .9 + r.y * .9) : float2(1.9 + r.w * .5, -.5 + r.y * .8);      // 摔到馬背後面，或從馬頭前面翻出去
        p.xy += to * k;
        p += n * (.35 * sin(k * 3.14159) - .1 * k);
    }
    else p += n * .06 * k;
    return p;
}

// 倒在地上的人、馬、車。身體的方向由矩陣決定（Figure.Lay），這裡讓手腳鬆開、兵器攤平，最後把鑽進地裡的壓回地面。
// lie.xyz：地面的正上方在模型裡的方向；lie.w：倒下多少，負的是戰車。seed：每個人不同的亂數
float3 ZgFallen(float3 p, float4 joint, int P, float4 lie, float seed, float rider)
{
    float k = abs(lie.w), floorAt = 0;
    float4 r = frac(seed * float4(7.13, 13.7, 29.3, 41.9) + float4(.13, .57, .31, .79));
    float2 J = joint.xy, K = joint.xy - float2(0, joint.w);
    float3 n = normalize(lie.xyz);
    float sink = 0, flat = -1;      // 離身體遠的兵器要落到地上；flat 是整面平放的東西該離地多高
    bool arm = P == 3 || P == 7 || P == 8 || P == 9 || P == 10 || P == 14 || P == 19;
    if (lie.w < 0)
    {
        float s = lie.x < 0 ? -1 : 1, at = joint.x > 1.2 ? joint.z : p.z;
        n = float3(0, 1, 0);
        if ((p.x > 1.15 && abs(p.z) > .12 || joint.x > 1.2) && P != 6)      // 四匹馬：外側兩匹往外翻，中間兩匹跪倒
        {
            float mid = (abs(at) > .87 ? 1.31 : .43) * (at < 0 ? -1 : 1), front = joint.x > 2.2 ? 1 : -1, out4 = step(1, abs(mid));
            bool shin = P == 15 || P == 16;
            if (shin) p = ZgPitch(p, K, -lerp(2.5, .5 + r.y, out4) * k);
            if (shin || P == 4 || P == 5) p = ZgPitch(p, J, lerp(1.35, (r.x - .3) * front, out4) * k);
            if (P == 13) p = ZgPitch(p, J, -lerp(.75 + r.z * .3, .5 * r.w, out4) * k);
            if (out4 > .5) { p = ZgRoll(p, float2(0, mid), (mid < 0 ? -1.45 : 1.45) * k); p.y += .29 * k; }
            else p.y -= .6 * k;
        }
        else      // 車翻到側面，車上的人和傘甩在地上
        {
            float high = smoothstep(1.3, 1.9, p.y);
            p = ZgRoll(p, float2(0, s), s * 1.5 * k);
            p.y -= high * max(0, p.y - .3) * .75 * k;
        }
    }
    else
    {
        float up = n.x < 0 ? -1 : 1;
        floorAt = rider > .5 ? -.29 * k : -.2 * k;
        if (rider > .5)
        {
            bool shin = P == 15 || P == 16;
            if (shin) p = ZgPitch(p, K, -(.15 + 1.1 * (P == 15 ? r.x : r.y)) * k);
            if (shin || P == 4 || P == 5) p = ZgPitch(p, J, ((P == 4 || P == 15 ? r.y : r.z) - .4) * 1.1 * k);
            if (P == 13) p = ZgPitch(p, J, (r.w * .7 - .55) * k);
            if (arm || P >= 20) p = ZgUnseat(p, joint, P, n, k, seed, r, arm, sink);
        }
        else
        {
            // 側躺的人，手腳照樣攤在地面上：先把側過去的角度轉回來
            float roll = atan2(-n.z * up, max(.001, n.x * up)), bend = (r.y - .5) * .55 * k;
            if (P == 14 && joint.w > .5)      // 持盾的前臂：盾脫手，手臂留在身上垂下來
            {
                p = ZgPitch(p, J, -.8 * k);
                p = ZgRoll(p, float2(J.y, joint.z), (.1 + r.z * .9) * k);
                p = ZgRoll(p, float2(1.0, 0), bend);
                sink = .3;
            }
            else if (arm)
            {
                bool shield = P == 14;
                if (shield) flat = up > 0 ? p.x - .17 : .38 - p.x;      // 盾不能一點一點往下壓，不然正反兩面會疊在一起
                float side = shield || joint.z < -.01 ? -1 : 1;
                if (shield) J = float2(0, 1.35);
                float2 at = float2(J.x, shield ? -.18 : joint.z);
                p = ZgYaw(p, at, roll);
                if (P == 7 || P == 8) p = ZgYaw(p, at, -1.5 * k);                 // 劍身放平
                if (P == 9) p = ZgPitch(p, J, -1.25 * k);
                float open = P == 3 ? r.x * .9 - .2 : P == 10 ? .3 + r.z * 1.9 : P == 9 ? (r.x - .5) * 1.3 : shield ? r.z * .7 : P == 19 ? .2 + r.z * .5 : .25 + r.x * 1.5;
                p = ZgRoll(p, float2(J.y, at.y), -side * open * k);
                if (shield) p.z -= r.w * .3 * k;
                sink = P == 10 ? .3 : smoothstep(.35, .7, distance(p, float3(J.x, J.y, at.y)));
            }
            else if (P == 1 || P == 2 || P == 11 || P == 12 || P == 17 || P == 18)
            {
                bool left = P == 1 || P == 11 || P == 17;
                float side = left ? -1 : 1, a = left ? r.x : r.w, flat4 = 1 - min(1, abs(roll) * 1.2);
                float knee = lerp(.4 + a * 1.2, up > 0 ? max(0, a - .55) * 3 : a * .3, flat4);      // 側躺蜷著腿；仰躺偶爾一腳屈膝
                p = ZgYaw(p, float2(0, 0), roll * .5);
                if (P == 11 || P == 12) p = ZgPitch(p, K, -knee * k);
                p = ZgPitch(p, J, knee * (P > 16 ? .25 : .55) * k);
                p = ZgRoll(p, float2(J.y, joint.z), -side * (.04 + .38 * frac(a * 5.3)) * k);
            }
            if (P != 14 || joint.w < .5) p = ZgRoll(p, float2(1.0, 0), bend * (arm ? 1 : smoothstep(.9, 1.35, p.y)));      // 腰往一邊彎
        }
    }
    float h = dot(n, p) - floorAt;
    h -= sink * max(0, h - .06) * .8 * k;
    h = max(h, .02 + (h - .02) * .05);
    if (flat > -1) h = flat;
    return lerp(p, p + n * (h + floorAt - dot(n, p)), k);
}

// 馬的步伐，和 Hooves.cs、Pace.Stance 是同一套算式，要改就兩邊一起改
float2 ZgPace(float mv) { return smoothstep(float2(.35, .65), float2(.55, .95), mv); }      // x 小跑、y 奔跑各佔多少

float ZgBob(float t, float mv, float2 g)
{
    float two = lerp(.01, .028, g.x) * cos(12.566371 * (t - .46)), one = .06 * cos(6.2831853 * (t - .87));
    return (lerp(two, one, g.y) - lerp(lerp(.02, .03, g.x), .025, g.y)) * min(1, mv / .06);
}

// 一條馬腿：先決定蹄子在哪裡（著地時釘在地上），再反算上下兩段的角度。t 是這匹馬走到一步的幾分之幾，pitch、bob 是身體的起伏
float3 ZgHorse(float3 p, float4 joint, bool shin, bool pair, float t, float mv, float pitch, float bob)
{
    bool fore = joint.x > (joint.x > 1.2 ? 2.2 : 0);
    float2 g = ZgPace(mv);
    float on = min(1, mv / .06), duty = lerp(lerp(.62, .42, g.x), .23, g.y), half_ = lerp(.33 * (.45 + .55 * min(1, mv / .35)) + .05 * g.x, .4, g.y);
    float late = fore ? (pair ? lerp(lerp(.25, .5, g.x), .36, g.y) : lerp(lerp(.75, 1, g.x), .5, g.y)) : (pair ? lerp(.5, .12, g.y) : 0);      // pair：左前右後
    float u = frac(t - late), s = saturate((u - duty) / (1 - duty)), q = fore ? s * (1.35 - .35 * s) : s * (.35 + .65 * s);
    float x = on * half_ * (u < duty ? 1 - 2 * u / duty : (s * s * (6 - 4 * s) - 1) - (fore ? 1.2 : 1.7) * (1 - duty) / duty * s * (1 - s) * (1 - 2 * s));
    float y = on * lerp(lerp(.11, .17, g.x) * (fore ? 1 : .6), fore ? .42 : .26, g.y) * max(0, sin(3.14159265 * q));
    float at = fore ? .47 : -.57, w = fore ? .41 : .34, toe = fore ? .07 : -.04, side = fore ? 1 : -1, low = .84 - w, l2 = sqrt(low * low + toe * toe);
    float sa = sin(pitch), ca = cos(pitch);
    float2 hip = float2(.3 * x + (ca - 1) * at + sa * .26, 1.1 + sa * at - ca * .26 + bob), d = float2(x - hip.x, hip.y - y);
    float l = max(.3, length(d)), r = min(l, (w + l2) * .999);
    float upper = atan2(d.x, d.y) + side * acos(clamp((w * w + r * r - l2 * l2) / (2 * w * r), -1, 1));
    float2 knee = hip + float2(sin(upper), -cos(upper)) * w;
    float lower = (atan2(x - knee.x, knee.y - y) - atan2(toe, low)) * on;
    upper *= on;
    float3 body = ZgPitch(p, float2(joint.x - at, 1.1), pitch) + float3(0, bob, 0);
    float skin = 1 - smoothstep(.62, .93, p.y);      // 大腿根連著身體的地方跟著轉得少，皮才不會翹起來
    if (shin) p = ZgPitch(p, joint.xy - float2(0, w), lower - upper);
    p = ZgPitch(p, joint.xy, upper);
    p.xy += hip - float2(0, .84);
    if (shin) p.xy += float2(d.x, -d.y) / l * (l - r) * on;      // 伸直了還差一點，由膝蓋補
    return shin ? p : lerp(body, p, skin);
}

// ---- 弩兵裝填。整套動作由 u（0 剛射完，1 裝好）決定：放低弩、腳踩弩弓、兩手把弦拉上弩機、提到腰間、從箭箙抽箭放上、舉起瞄準 ----
#define ZG_LATCHED .36
#define ZG_NUT float3(big > .5 ? .567 : .473, 1.35, .112)      // 弩機在端平時的位置；勁弩（big）比較長

// a 轉到 b 的方向（都是單位長），v 跟著轉
float3 ZgSwing(float3 v, float3 a, float3 b)
{
    float3 c = cross(a, b), d = cross(c, v);
    return v + d + cross(c, d) / max(.05, 1 + dot(a, b));
}

// x 弩立在地上、y 弩在腰間（其餘是端平）、z 彎腰、w 弦拉開多少
float4 ZgLoading(float u)
{
    float b = smoothstep(.38, .5, u), pull = smoothstep(.23, ZG_LATCHED, u);
    return float4(smoothstep(.04, .15, u) * (1 - b), b * (1 - smoothstep(.76, .89, u)), smoothstep(.05, .18, u) * (1 - smoothstep(.36, .5, u)) * (1 - .3 * pull), pull);
}

// 上身從腰彎下去，像脊椎一節一節彎；人往下蹲、屁股往後坐
float3 ZgStoop(float3 p, float bend)
{
    const float a = .88, b = 1.12;
    float s = clamp(p.y - a, 0, b - a), k = max(1.2 * bend / (b - a), .001), f = k * s, c = cos(f), n = sin(f);
    p.xy = float2(0, a) + float2(1 - c, n) / k + (p.y - a - s) * float2(n, c) + p.x * float2(c, -n);
    return p + float3(-.14, -.22, 0) * bend;
}

// 弩身：轉多少（ang）、弩機在哪裡（at）
void ZgStock(float4 L, float rise, float kick, float nose, float big, float deep, out float ang, out float3 at)
{
    float3 nut = ZG_NUT;
    float up = rise + kick * .16;
    float3 hold = ZgPitch(nut, float2(0, 1.395), up) + float3(-kick * .1, .03, 0);
    float low = lerp(-.75, -1.4, step(.9, deep));
    float2 rel = ZgPitch(float3(nose - nut.x, -.02, 0), float2(0, 0), low).xy;
    float3 ground = float3(.34 - rel.x, .03 - rel.y, .02), waist = float3(.34, 1.08, .1);
    if (deep < .9) ground = float3(.3, .98, .13);      // 武卒不踩弩，頂在腰前拉
    ang = up * (1 - L.x - L.y) + low * L.x - .22 * L.y;
    at = hold * (1 - L.x - L.y) + ground * L.x + waist * L.y;
}

float3 ZgOn(float3 p, float3 nut, float ang, float3 at) { return ZgPitch(p - nut, float2(0, 0), ang) + at; }

// 右手（握弩的）和左手現在要到哪裡
float3 ZgGrasp(float u, float4 L, bool right, float3 nut, float ang, float3 at)
{
    float3 cord = nut + float3(.2 * (1 - L.w), -.012, right ? .07 : -.07);
    if (!right) return ZgOn(lerp(float3(.49, 1.314, .119), cord, smoothstep(.1, .21, u) * (1 - smoothstep(.37, .46, u))), nut, ang, at);
    float quiver = smoothstep(.39, .51, u) * (1 - smoothstep(.56, .67, u)), lay = smoothstep(.56, .67, u) * (1 - smoothstep(.71, .8, u));
    float3 grip = ZgOn(lerp(float3(.337, 1.31, .119), cord, smoothstep(.1, .21, u) * (1 - smoothstep(.36, .44, u))), nut, ang, at);
    float3 box = ZgStoop(float3(-.15, 1.25, .27), L.z), on = ZgOn(nut + float3(.02, .03, .01), nut, ang, at);
    float3 to = grip * (1 - quiver - lay) + box * quiver + on * lay;
    to.z += .16 * (1 - abs(2 * quiver - 1)) * step(.001, quiver);      // 繞過身體外側
    return to;
}

// 手臂：肩膀跟著身體，手到指定的地方，手肘反算
float3 ZgArm(float3 p, bool right, bool fore, float u, float4 L, float bend, float3 to)
{
    float3 S = float3(0, 1.395, right ? .185 : -.185), E = right ? float3(.13, 1.142, .278) : float3(.215, 1.234, -.053), W = right ? float3(.34, 1.236, .157) : float3(.424, 1.268, .099);
    float3 G = right ? float3(.337, 1.31, .119) : float3(.49, 1.314, .119), d1 = normalize(E - S), d2 = normalize(W - E), s = ZgStoop(S, bend), now = d2, e = E;
    float3 pole = normalize(lerp(right ? float3(-.33, -.79, .54) : float3(-.13, -.95, -.2), float3(-.35, -.3, right ? 1 : -1), min(1, L.x + L.y)));
    if (right) pole = normalize(pole + float3(-1.6, .1, -.2) * smoothstep(.4, .52, u) * (1 - smoothstep(.56, .67, u)));      // 往後抽箭：手肘朝後
    for (int i = 0; i < 3; i++)      // 手掌跟著前臂轉，多算幾次才對得準
    {
        float3 d = to - ZgSwing(G - W, d2, now) - s;
        float l = clamp(length(d), .08, .557), a = (.0224 + l * l) / (2 * l);
        d = normalize(d);
        e = s + d * a + normalize(pole - d * dot(pole, d)) * sqrt(max(0, .09 - a * a));
        now = normalize(s + d * l - e);
    }
    float3 U = s + ZgSwing(p - S, d1, normalize(e - s)), F = e + ZgSwing(p - E, d2, now);
    if (fore) return lerp(F, U, .5 * (1 - smoothstep(-.15, .2, dot(p - E, d2) / .26)));      // 手肘、肩膀的皮由兩段平分，才不會裂開
    float t = dot(p - S, d1) / .3;
    return lerp(ZgStoop(p, bend), lerp(U, F, .5 * smoothstep(.75, 1.15, t)), smoothstep(-.15, .3, t));
}

// 蹲下時的腿：胯跟著身體，腳踩在 foot，膝蓋反算。part 0 大腿、1 小腿、2 腿裙
float3 ZgSquat(float3 p, float z, int part, float bend, float2 foot, float side)
{
    float2 hip = float2(-.14 * bend, .895 - .22 * bend), d;
    d = float2(foot.x - hip.x, hip.y - foot.y);
    float l = min(length(d), .8049), up = atan2(d.x, d.y) + acos(clamp((.1739 + l * l - .1505) / (.834 * l), -1, 1));
    float2 knee = hip + float2(sin(up), -cos(up)) * .417;
    float low = atan2(foot.x - knee.x, knee.y - foot.y);
    if (part == 1)
    {
        p = ZgPitch(p, float2(0, .09), -low * (1 - smoothstep(.08, .18, p.y)));      // 腳掌保持平的
        p = ZgPitch(p, float2(0, .478), low - up);
    }
    if (part == 0) p = ZgPitch(p, float2(0, .478), (low - up) * .6 * (1 - smoothstep(.46, .6, p.y)));      // 褲口跟著膝蓋彎
    p = ZgPitch(p, float2(0, .895), part == 2 ? up * .75 : up);
    p.xy += hip - float2(0, .895);
    p.z += side * (1 - smoothstep(.1, .8, p.y));
    return p;
}

// 裝填中的樣子。Q 是零件編號（25 以上是弩兵專用的），p 是模型原本的位置（端平、裝好箭）
float3 ZgReload(float3 p, float4 joint, int Q, float u, float deep, float rise, float kick)
{
    float4 L = ZgLoading(u);
    float bend = L.z * deep, nose = Q >= 25 ? abs(joint.w) : .954, big = step(1.03, nose), ang;
    float3 nut = ZG_NUT, at;
    if (Q == 19 || Q == 10) nut = float3(.47, 1.36, .25);
    ZgStock(L, rise, kick, nose, big, deep, ang, at);
    if (Q == 25 || Q == 26) return ZgOn(p, nut, ang, at);
    if (Q == 27)
    {
        float3 tail = nut + float3(0, .012, 0), hand = ZgGrasp(u, L, true, nut, ang, at);
        float in_ = smoothstep(.62, .68, u);
        return ZgPitch(p - tail, float2(0, 0), lerp(-1.9, ang, smoothstep(.56, .66, u))) + lerp(hand, ZgOn(tail, nut, ang, at), in_);
    }
    if (Q >= 28) return ZgArm(p, joint.w > 0, Q == 29, u, L, bend, ZgGrasp(u, L, joint.w > 0, nut, ang, at));
    if (Q == 19) return ZgOn(ZgPitch(p, float2(.02, .76), .3) + float3(.42, .6, -.16), nut, ang, at + float3(0, 0, .13));
    float3 shoulder = float3(0, 1.395, 0), moved = ZgStoop(shoulder, bend) - shoulder;
    if (Q == 10)      // 武卒的右手：拉弦、往背後抽箭、放上
    {
        float back = smoothstep(.4, .52, u) * (1 - smoothstep(.56, .68, u));
        return ZgPitch(p, joint.xy, lerp((1.35 + rise) * (1 - L.x - L.y) + (1.0 - .35 * L.w) * L.x + 1.05 * L.y, -.5, back)) + moved;
    }
    if (Q == 3) return p + float3(moved.x, 0, 0);
    if (Q == 1 || Q == 2 || Q == 11 || Q == 12 || Q == 17 || Q == 18)
    {
        bool right = Q == 2 || Q == 12 || Q == 18;
        float on = smoothstep(.07, .16, u) * (1 - smoothstep(.4, .51, u)) * step(.9, deep);
        float2 foot = right ? float2(.27 * on, .09 + .05 * on + .24 * on * (1 - on)) : float2(-.04 * bend, .09);
        return ZgSquat(p, joint.z, Q > 16 ? 2 : Q > 10 ? 1 : 0, bend, foot, right ? -.08 * on : 0);
    }
    if (Q == 0)
    {
        float3 q = ZgStoop(p, bend);
        float down = 1 - smoothstep(.7, .9, p.y);
        q.x += bend * down * (p.x > 0 ? .22 : .06) * smoothstep(.9, .5, p.y);      // 前襬被膝蓋頂開
        return q;
    }
    return p;
}

// ---- 步兵跑步，和 Strides.cs 是同一套算式，要改就兩邊一起改。t 是走到一步的幾分之幾 ----
#define ZG_RUN_DUTY .3
#define ZG_RUN_FRONT .2
#define ZG_RUN_BACK .447      // 2π × 著地的比例 ÷ Pace.RunBeat ÷ 1.12 − ZG_RUN_FRONT
#define ZG_RUN_LEAN .24

float ZgRunRise(float t) { return -.06 - .045 * cos(12.566371 * (t - .25 - ZG_RUN_DUTY * .5)); }

// 手臂往前擺多少，和同一邊的腿相反
float ZgRunArm(float side, float t) { return -side * .62 * cos(6.2831853 * (t - .58)) - .2; }

// 一條腿：x 大腿、y 小腿往前轉多少，z 腳掌對小腿轉多少。先定腳踝在哪裡，再反算
float3 ZgRunLeg(bool left, float t, float rise)
{
    float u = frac(t - (left ? .25 : .75)), x, y, foot = 0, turn = 0, down = step(u, ZG_RUN_DUTY);
    if (down > .5)
    {
        float w = u / ZG_RUN_DUTY, off = .87 * smoothstep(.5, 1, w);
        x = lerp(ZG_RUN_FRONT, -ZG_RUN_BACK, w);
        y = .09 + .13 * sin(off);
        foot = .12 * (1 - smoothstep(0, .3, w)) - off;
    }
    else
    {
        float s = (u - ZG_RUN_DUTY) / (1 - ZG_RUN_DUTY), keep = (ZG_RUN_FRONT + ZG_RUN_BACK) * (1 - ZG_RUN_DUTY) / ZG_RUN_DUTY;
        x = lerp(-ZG_RUN_BACK, ZG_RUN_FRONT, s * s * (3 - 2 * s)) - keep * (s < .5 ? 1 : .6) * s * (1 - s) * (1 - 2 * s);
        y = .09 + .13 * sin(.87) * (1 - s) * (1 - s) + .37 * sin(3.14159265 * s * (1.45 - .45 * s));
        turn = lerp(-.06, .04, s) - .45 * sin(3.14159265 * s);
    }
    float hy = .895 + rise, l = max(.1, length(float2(x, hy - y))), r = min(l, .805 * .9995);
    float upper = atan2(x, hy - y) + acos(clamp((.173889 + r * r - .150544) / (.834 * r), -1, 1));
    float lower = atan2(x - sin(upper) * .417, hy - cos(upper) * .417 - y);
    return float3(upper, lower, down > .5 ? foot - lower : turn);
}

// 跑步的樣子。p 是站著的位置，P 是零件編號，gd 是舉起兵器的程度，aim 是正在瞄準
float3 ZgRun(float3 p, float4 joint, int P, float t, float gd, float aim)
{
    float2 J = joint.xy;
    float rise = ZgRunRise(t), side = joint.z < 0 ? 1 : -1, free = (1 - gd) * (1 - aim);
    bool shin = P == 11 || P == 12;
    if (P == 1 || P == 2 || shin || P == 17 || P == 18)
    {
        float3 leg = ZgRunLeg(P == 1 || P == 11 || P == 17, t, rise);
        if (shin)
        {
            p = ZgPitch(p, float2(0, .09), leg.z * (1 - smoothstep(.07, .16, p.y)));
            p = ZgPitch(p, J - float2(0, joint.w), leg.y - leg.x);
        }
        else if (P < 17) p = ZgPitch(p, float2(0, .478), (leg.y - leg.x) * .5 * (1 - smoothstep(.46, .6, p.y)));      // 褲口跟著膝蓋彎
        p = ZgPitch(p, J, P > 16 ? leg.x * (leg.x > 0 ? .85 : .45) : leg.x);
        p.y += rise;
        return p;
    }
    float beat = cos(6.2831853 * (t - .58)), bounce = cos(12.566371 * (t - .1)), twist = -.16 * beat, high = p.y;
    if (P == 0)
    {
        float hem = 1 - smoothstep(.62, .95, p.y);      // 袍子下襬：前面被抬起的大腿頂起來，後面被往後蹬的腿帶開
        if (hem > 0)
        {
            float2 a = float2(ZgRunLeg(true, t, rise).x, ZgRunLeg(false, t, rise).x);
            float near = p.z < 0 ? a.x : a.y, far = p.z < 0 ? a.y : a.x, k = lerp(near, far, .5 * (1 - smoothstep(0, .14, abs(p.z))));
            float front = smoothstep(-.06, .1, p.x);
            p = ZgPitch(p, float2(0, .9), hem * lerp(min(k, 0) * .5, max(k, 0) * .7 + ZG_RUN_LEAN, front));
        }
        twist *= smoothstep(.9, 1.15, high) * (1 - smoothstep(1.42, 1.55, high));      // 肩膀跟著手擺，頭一直朝前
    }
    else if (P == 10)      // 空著的手：手肘彎起來，前後擺
    {
        float a = ZgRunArm(side, t) * free, k = side > 0 ? 1 : .35;      // 武卒右手提著弩，只輕輕擺
        p = ZgPitch(p, J - float2(0, .3), (1.45 - .3 * side * beat) * free * step(0, side) * smoothstep(.06, -.08, p.y - J.y + .3));
        p = ZgPitch(p, J, a * k + gd * .85 + 1.35 * aim);
    }
    else if (P == 3) { p = ZgPitch(p, J, lerp(-.64 + .08 * beat, -1.15, gd)); p.x += .05 * beat * free; p.y += .1 * free; }      // 長兵：矛頭朝前斜著提起來
    else if (P == 7) p = ZgPitch(p, J, lerp(.1 + .5 * beat, .45, gd));
    else if (P == 8) p = ZgPitch(p, J, lerp(.55 + .28 * beat, -.15, gd));      // 長劍扛在肩上
    else if (P == 9) p = ZgPitch(p, J, lerp(-.5 + .07 * bounce, .06, gd) * (1 - aim));
    else if (P == 19) p = ZgPitch(p, J, ZgRunArm(-1, t) * .35);
    else if (P == 14) { p.y += gd * .13 + .05 + .025 * bounce; p.x += gd * .07 - .06 * beat * free; p.z += gd * .1; }
    p = ZgYaw(p, float2(0, 0), twist);
    p = ZgPitch(p, float2(0, .9), -ZG_RUN_LEAN * (1 - .4 * smoothstep(1.5, 1.6, high) * step(P, .5)));      // 上身前傾，頭抬一點看前面
    p.y += rise;
    return p;
}

// ---- 待命：每個人要怎麼站、兵器怎麼拿由 Idle.cs 決定，這裡反算手肘和膝蓋。關節的位置兩邊要一致 ----
// left、right：握點（全 0 是不動）；left.w 是手往前轉多少，right.w 是走路時多擺多少，加 2 是劍在鞘裡；blade：兵器的旋轉（四元數）
// body：重心、轉頭、低頭、衣甲深淺；feet：兩腳往前踏多少、換腳抬多高、劍身露出多少（長兵是手比平常握高多少，弩兵是弩往上抬多少）
// form：結陣的姿勢（Stance.cs），x 蹲多低，y 做到幾成，備戰時手的動作就不疊上去；持盾的人 left 是盾的握點和往上翻多少；z 腰往左轉多少、w 近戰的動作做到幾成（Duel.cs），舊的手勢就不疊上去
struct ZgRest { float4 left, right, blade, body, feet, form; };

#define ZG_GUARD .08      // 護手離握點多遠
#define ZG_SEAT float3(.21295, 1.0383, -.238)      // 劍收好時握點的位置
#define ZG_DOWN float3(-.8195, -.573, 0)      // 往鞘裡的方向
#define ZG_WIDE float3(-.573, .8195, 0)      // 鞘的寬邊
#define ZG_OUT float3(-.45, -.25, -.8)      // 左手肘平常往外、往後撐
#define ZG_UNDER float3(-.05, -1, -.7)      // 手抬到臉旁邊時往下垂

float3 ZgSpin(float4 q, float3 v) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

// 一隻手：握點到 to、手和兵器轉 q，手腕、手肘跟著反算。S、E、W、G 是平常的肩、肘、腕、握點；out_ 是手肘朝哪裡
float3 ZgReach(float3 p, float3 S, float3 E, float3 W, float3 G, float3 to, float4 q, float3 out_)
{
    float3 hand = to + ZgSpin(q, p - G), w = to + ZgSpin(q, W - G), d1 = E - S, d2 = W - E, d = w - S, line_ = normalize(W - S);
    float a0 = length(d1), b0 = length(d2), far = length(d), l = clamp(far, .08, a0 + b0 - .0005), a = (a0 * a0 - b0 * b0 + l * l) / (2 * l);
    float3 shrug = d / max(far, .001) * clamp(far - l, 0, .06);      // 搆不到的時候肩膀往前送
    d /= max(far, .001);
    d1 /= a0;
    d2 /= b0;
    float3 rest = normalize(d1 - line_ * dot(d1, line_));
    float3 pole = normalize(lerp(rest, normalize(out_), smoothstep(.02, .3, distance(w, W))));
    float3 e = S + shrug + d * a + normalize(pole - d * dot(pole, d)) * sqrt(max(0, a0 * a0 - a * a)), tip = S + shrug + d * l;
    hand += tip - w;      // 還是搆不到就整隻手拉回來
    float3 u = normalize(e - S - shrug), U = S + shrug + ZgSwing(p - S, d1, u), F = e + ZgSwing(ZgSwing(p - E, d1, u), ZgSwing(d2, d1, u), normalize(tip - e));
    float along = dot(p - S, d1) / a0;
    float3 r = lerp(U, F, smoothstep(-.06, .1, dot(p - E, d2)) * smoothstep(.6, .85, along));
    r = lerp(r, hand, smoothstep(-.03, .03, dot(p - W, normalize(G - W))) * smoothstep(.6, .85, along));
    return lerp(p, r, smoothstep(-.15, .3, along));      // 肩膀的皮跟著身體
}

// 出手、走路之前先擺好待命的姿勢。P 會改成 0：收在鞘裡的劍跟著身體走
float3 ZgIdle(float3 p, float4 joint, inout int P, bool sleeve, float rider, ZgRest r)
{
    float b = r.form.x * (1 - rider);
    float3 moved = b > 0 ? ZgStoop(float3(0, 1.395, 0), b) - float3(0, 1.395, 0) : 0;      // 蹲下、前傾，肩膀跟著移
    if ((P == 14 || sleeve) && rider < .5 && abs(r.left.x) + abs(r.left.y) > 0)      // 盾牆：盾立在身前，或舉過頭
    {
        float3 G = float3(.24, .85, -.29);
        float4 q = float4(0, 0, sin(r.left.w * .5), cos(r.left.w * .5));
        if (P == 14 && joint.w < .5) return r.left.xyz + ZgSpin(q, p - G);
        return ZgReach(p, float3(0, 1.395, -.185), float3(.029, 1.106, -.26), float3(.199, .914, -.304), G, r.left.xyz - moved, q, float3(.3, -.5, -.8)) + moved;
    }
    if ((P == 3 || P == 7 || P == 8) && rider < .5 && abs(r.right.x) + abs(r.right.y) > 0)
    {
        float3 S = float3(0, 1.395, .185), E, W, G, A;
        if (joint.z < 0)      // 武卒：戟在左手，沒有另外標記，用和戟桿的距離分
        {
            G = float3(.276, 1.17, -.373);
            if (distance(p.xz, G.xz) < .06 || p.y > 1.55 || p.y < .9) 
            {
                float3 held = r.right.xyz + ZgSpin(r.blade, p - G);      // 打的時候跟著手，平常戈柄末端頂在地上
                G.y = 0;
                return lerp(G + ZgSpin(r.blade, p - G), held, r.form.w);
            }
            return ZgReach(p, float3(0, 1.395, -.185), float3(-.035, 1.107, -.26), float3(.192, 1.166, -.352), G, r.right.xyz - moved, r.blade, float3(-.45, -.35, -.7)) + moved;
        }
        if (P == 3) { E = float3(.177, 1.167, .265); W = float3(.364, 1.338, .322); G = float3(.446, 1.338, .31); A = float3(0, 1, 0); }
        else if (P == 7) { E = float3(.006, 1.104, .255); W = float3(.258, 1.072, .308); G = float3(.332, 1.037, .29); A = float3(.4230, .9059, -.02); }
        else { E = float3(.058, 1.107, .243); W = float3(.315, 1.134, .216); G = float3(.38, 1.11, .169); A = float3(.3811, .9232, .05); }
        if (joint.w > .5)      // 兵器
        {
            if (P == 3) return r.right.xyz + ZgSpin(r.blade, p - G - float3(0, r.feet.w, 0));
            p -= A * max(0, dot(p - G, A) - ZG_GUARD - r.feet.w);      // 進了鞘的那一段看不到
            if (r.right.w < 1.5) return r.right.xyz + ZgSpin(r.blade, p - G);
            float3 wide = normalize(float3(0, 0, 1) - A * A.z), v = p - G;
            P = 0;
            return ZG_SEAT + ZG_DOWN * dot(v, A) + ZG_WIDE * dot(v, wide) + cross(ZG_DOWN, ZG_WIDE) * dot(v, cross(A, wide));
        }
        return ZgReach(p, S, E, W, G, r.right.xyz - moved, r.blade, float3(-.45, -.35, .7)) + moved;
    }
    if (P == 10 && joint.z < 0 && rider < .5 && abs(r.left.x) + abs(r.left.y) > 0)
        return ZgReach(p, float3(0, 1.395, -.185), float3(-.006, 1.1, -.235), float3(.025, .843, -.263), float3(.016, .765, -.236), r.left.xyz - moved, float4(0, 0, sin(r.left.w * .5), cos(r.left.w * .5)), lerp(ZG_OUT, ZG_UNDER, max(r.form.y, smoothstep(1.05, 1.45, r.left.y)))) + moved;
    if (P == 9 && rider < .5 && r.feet.w < 5) return ZgPitch(p, joint.xy, r.feet.w);      // 弩：抬高、放低
    if (rider < .5 && abs(r.feet.x) + abs(r.feet.y) + b > 0)
    {
        float bend = max(b, 2.8 * max(r.feet.x * r.feet.x, r.feet.y * r.feet.y));      // 腳踏開，胯就低一點
        bool a = P == 1 || P == 11 || P == 17;
        if (a || P == 2 || P == 12 || P == 18)
            return ZgSquat(p, joint.z, P > 16 ? 2 : P > 10 ? 1 : 0, bend, float2(a ? r.feet.x : r.feet.y, .09 + max(0, a ? r.feet.z : -r.feet.z)), 0);
        float3 drop = float3(-.14, -.22, 0) * (bend - b);
        if (b <= 0) return p + drop;
        if (P != 0) return p + moved + drop;
        float3 q = ZgStoop(p, b) + drop;
        q.x += b * (1 - smoothstep(.7, .9, p.y)) * (p.x > 0 ? .22 : .06) * (1 - smoothstep(.5, .9, p.y));      // 前襬被膝蓋頂開
        return q;
    }
    return p;
}

// 轉腰：腳不動，胯以上跟著轉，手和兵器整個帶過去
float3 ZgTwist(float3 p, int P, bool sleeve, bool leg, float a)
{
    if (a == 0 || leg) return p;
    return ZgYaw(p, float2(0, 0), a * (P == 0 && !sleeve ? smoothstep(.86, 1.2, p.y) : 1));
}

// 最後才加的：轉頭、低頭，胯往承重的那隻腳移、肩膀往另一邊斜
float3 ZgSway(float3 p, float4 joint, int P, bool leg, float rider, ZgRest r)
{
    float neck = rider > .5 ? 2.09 : 1.47;
    if ((P == 0 && rider < .5 || P == 20) && p.y > neck - .03)
    {
        float k = smoothstep(neck - .03, neck + .05, p.y);
        float2 c = float2(rider > .5 ? .03 : -.012, neck);
        p = ZgPitch(p, c, -r.body.z * k);
        p = ZgYaw(p, float2(c.x, 0), r.body.y * k);
    }
    float w = r.body.x;
    if (rider > .5 || w == 0) return p;
    if (P == 3 && (joint.w > .5 || joint.z < 0 && (distance(p.xz, float2(.276, -.373)) < .2 || p.y > 1.55 || p.y < .9))) return p + float3(0, 0, .036 * w * p.y);      // 戟：下端不動，整支斜過去
    bool soft = P == 0 || leg;
    p = ZgRoll(p, float2(1, 0), -.05 * w * (soft ? smoothstep(.9, 1.2, p.y) : 1));
    p.z += .04 * w * (soft ? smoothstep(0, .9, p.y) : 1);
    return p;
}

// joint：關節位置和膝蓋距離（步兵手上的兵器是 1）。anim：x 步伐相位、y 移動量（負的是騎馬，戰車再減 2）、z 出手（1 到 0）、w 戒備。lie.w 是 0 時 lie.x 是腿往哪邊邁，0 是正前方（戰車是輪子滾了多少），lie.y 是弩裝填到幾成，lie.z 是裝填時彎腰多深，0 是不用弩的人；不是 0 就是倒地的人，見 ZgFallen，這時 anim.z 是亂數。part 見 Soldiers.cs
float3 ZgAnimate(float3 p, float4 joint, float part, float4 anim, float4 lie, ZgRest rest)
{
    float seed = anim.z, way = lie.x, load = lie.y, deep = lie.z;
    if (lie.w != 0) { anim.z = 0; way = deep = load = 0; }
    p.z = -p.z;      // Unity 的 z 和模型相反，算完再轉回去
    float ph = anim.x, car = step(anim.y, -1.5), mv = abs(anim.y) - 2 * car, rider = step(anim.y, -.0001), gd = saturate(anim.w), gu = saturate(anim.w - 1), aim = saturate(-anim.w), rise = saturate(-anim.w - 1) * .42, t = 1 - anim.z, hit = step(.001, anim.z);
    float wind = hit * ZgBump(0, .2, .26, .46, t), strike = hit * ZgBump(.26, .46, .62, 1, t);      // 蓄力，然後出手
    float sw = sin(ph) * mv * .75, kn = cos(ph) * mv * 1.5, br = sin(_ZgTime * 1.7 + ph * 2.3) * (1 - min(1, mv * 4));
    float2 J = joint.xy, K = joint.xy - float2(0, joint.w);
    int P = (int)(part + .5);
    bool sleeve = P == 30;      // 持盾的上臂，只有結盾牆時和身體分開
    if (sleeve) P = 0;
    int Q = P;
    float hold = rest.form.y * (1 - step(anim.y, -.0001)), duel = rest.form.w * (1 - rider), slung = gd;
    gd *= 1 - duel; gu *= 1 - duel; strike *= 1 - duel; wind *= 1 - duel;      // 手要去哪裡已經由 Duel.cs 決定
    float reload = aim * (1 - rider) * step(.001, deep);
    if (P >= 25) P = 9;      // 弩兵的手和弩，不裝填時一起動
    if (Q == 26) p.x += .2 * (1 - smoothstep(.23, ZG_LATCHED, load)) * saturate(1 - abs(p.z - .112) / .1);      // 弦放開了
    float3 whole = p;
    int limb = P;
    float arm = (joint.z < 0 ? -sw : sw) * (1 - .7 * duel);      // 手和同一邊的腳反方向擺
    if (car < .5) p = ZgIdle(p, joint, P, sleeve, rider, rest);
    float loose = rest.right.w - 2 * step(1.5, rest.right.w);      // 兵器垂著或收著，走路時手臂擺得開一點
    bool leg = P == 1 || P == 2 || P == 11 || P == 12 || P == 17 || P == 18;
    // 馬：這匹走到一步的幾分之幾（拉車的四匹各差一點）、身體起伏
    bool hoof = P == 4 || P == 5 || P == 15 || P == 16, pair = P == 4 || P == 15;
    float2 g = ZgPace(mv);
    float mate = joint.z;
    if (hoof) mate += (pair ? 1 : -1) * (joint.x > (joint.x > 1.2 ? 2.2 : 0) ? .15 : -.17);
    float t0 = ph / 6.2831853, step_ = t0 + car * mate * .19, bob = ZgBob(step_, mv, g), tip = .115 * g.y * cos(6.2831853 * (step_ - .1)) * (1 - car);
    if (leg) { p = ZgYaw(p, float2(J.x, joint.z), way); kn *= max(.35, cos(way)); }      // 橫著踏步：先轉到移動的方向再擺腿
    float run = smoothstep(.53, .65, mv) * (1 - rider);      // 跑步是另一套動作，見 ZgRun
    if (P == 1) p = ZgPitch(p, J, sw);                                      // 大腿
    else if (P == 2) p = ZgPitch(p, J, -sw);
    else if (P == 11) { p = ZgPitch(p, K, -max(0, kn)); p = ZgPitch(p, J, sw); }      // 小腿：往前擺時彎膝
    else if (P == 12) { p = ZgPitch(p, K, -max(0, -kn)); p = ZgPitch(p, J, -sw); }
    else if (P == 17) p = ZgPitch(p, J, sw * .5);                            // 腿裙：跟著大腿擺一半
    else if (P == 18) p = ZgPitch(p, J, -sw * .5);
    else if (P == 3) { p = ZgPitch(p, J, (-gd * 1.15 + gu * .5 - strike * .22 + arm * .12 * (1 - gd)) * (1 - hold)); p.x += strike * .7 - wind * .22; }      // 長兵：放平、前刺
    else if (P == 7) { p = ZgPitch(p, J, gd * .45 + gu * .6 + wind * 1.2 - strike + arm * (.35 + .25 * loose) * (1 - gd)); p.x += strike * .22; }      // 劍：舉起、劈下
    else if (P == 8) { p = ZgPitch(p, J, lerp(.45, -.15, gd) * (1 - duel) + gu * .7 + wind * .45 - strike * .85); p = ZgYaw(p, float2(J.x, joint.z), strike * 1.25 - wind); }      // 雙手長劍：橫掃
    else if (P == 9)                                                         // 弩、弓：平端放箭、後座，後排抬高；步兵被近身時斜舉在胸前，用弩身砸下去
    {
        float club = gd * (1 - rider), hold = max(aim, gd * rider), k = hit * (1 - club) * ZgBump(0, .08, .15, .6, t);
        p = ZgPitch(p, J, -.55 * (1 - hold) * (1 - club) + rise + k * .16 + club * (.6 + gu * .4 + wind * .5 - strike * 1.15));
        p.x += strike * club * .08 - k * .1; p.y += hold * .06;
    }
    else if (P == 19)                                                        // 武卒的弩：提在手上、端平放箭、近戰時揹在背後
    {
        float3 q = p - float3(.2, .7, .41);
        float kick = hit * aim * ZgBump(0, .08, .15, .6, t);
        float3 hand = p, back = float3(-.34 - q.y, 1.16 + q.x, q.z), up = ZgPitch(ZgPitch(p, float2(.02, .76), .3) + float3(.42 - kick * .1, .6 + kick * .04, -.16), J, rise);
        hand = ZgPitch(hand, J, arm * 1.1 * (1 - gd));
        p = lerp(lerp(hand, up, aim), back, smoothstep(.2, .9, slung));
    }
    else if (P == 10) { p = ZgPitch(p, J, lerp(arm * 1.1 + gd * .85, 1.35 + rise, aim) * (1 - hold)); p.x += (strike * .7 - wind * .22) * hold; }      // 空著的手：反向擺，戒備時前伸；架戟時握在戟上
    else if (P == 14) { float k = 1 - .75 * hold; p.y += (gd * .13 + gu * .2) * k + abs(sw) * .04; p.x += (gd * .07 + gu * .12) * k; p.z += gd * .1 * k; }      // 盾：戒備時舉高護身，擋下一擊時再往上頂
    else if (P == 13 && joint.x < (joint.x > 1.2 ? 2.2 : 0))                 // 馬尾：跑起來往後飄，一步起伏一次，越到尾端晚得越多
    {
        float down = distance(p.xy, J), ends = smoothstep(0, .9, down);
        p = ZgPitch(p, J, -(g.x * .35 + g.y * .85) * (1 - .4 * ends) + ends * ((.05 + .2 * g.y) * sin(6.2831853 * step_ - down * 2.6) * min(1, mv / .06) + br * .05));
    }
    else if (P == 13) p = ZgPitch(p, J, lerp(lerp(.05, .012, g.x) * sin(12.566371 * step_), -.13 * cos(6.2831853 * (step_ - .5)) - .2 * (1 - car), g.y) * min(1, mv / .06));      // 馬頸：走步一步點兩次頭，奔跑時脖子前伸，前腳落地就低頭
    else if (hoof) p = ZgHorse(p, joint, P > 5, pair, step_, mv, tip, bob * (car > .5 ? .35 : 1));
    else if (P == 6) p = ZgPitch(p, J, -way);                               // 車輪
    if (leg) p = ZgYaw(p, float2(J.x, joint.z), -way);
    if (reload > 0) p = lerp(p, ZgReload(whole, joint, Q, load, deep, rise, hit * aim * ZgBump(0, .08, .15, .6, t)), reload);
    if (Q == 27 && load < .54) p = joint.xyz;      // 箭射出去了，還沒拿新的
    if (rider > .5 && car < .5 && (P == 3 || P == 7 || P == 9 || P == 10 || P == 20))      // 騎手：奔馳時上身前傾，馬前後搖，人用腰吸收掉大半
        p = ZgPitch(p, float2(.032, 1.5), -(.2 * g.y + tip * .7) * (P == 20 ? smoothstep(1.45, 1.68, p.y) : 1));
    if (rider > .5) { if (!hoof && P != 6) { p = ZgPitch(p, float2(0, 1.1), tip); p.y += car > .5 ? ZgBob(t0, mv, g) * .35 : bob; } }      // 奔馳時前後起伏
    else
    {
        p.y -= (1 - cos(sw)) * .9;      // 走路步幅大時身體下沉，後腳才踩得到地
        if (P != 1 && P != 2 && P != 11 && P != 12) p.y += br * .006;
        if (run > 0)
        {
            float3 q = whole;
            if (leg) q = ZgYaw(q, float2(J.x, joint.z), way);
            q = ZgRun(q, joint, limb, t0, gd, aim);
            if (leg) q = ZgYaw(q, float2(J.x, joint.z), -way);
            p = lerp(p, q, run * (1 - hit * (leg || P == 0 ? 0 : 1)));      // 出手的時候手照原來的動作
        }
    }
    if (duel > 0 && lie.w == 0) p = ZgTwist(p, P, sleeve, leg, rest.form.z);
    if (car < .5) p = ZgSway(p, joint, P, leg, rider, rest);
    if (lie.w != 0) p = ZgFallen(p, joint, P, lie, seed, rider);
    p.z = -p.z;
    return p;
}

#endif
