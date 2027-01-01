// 軍旗：旗布怎麼飄、上面畫什麼。戰場（Flag.shader）和大地圖（RealmFlag.shader）共用，光線各算各的。
// 旗面的座標是公尺：x 從旗杆往外、y 向上、z 是鼓起來的方向，原點在旗杆上、旗面的上緣。尺寸和格子見 Assets/Scripts/Art/FlagArt.cs。
#ifndef FLAG_INCLUDED
#define FLAG_INCLUDED

#include "Zhanguo.cginc"

float4 _Form;       // 旗面寬、高、飄帶多長、亂數（每面旗破得不一樣）
float4 _Air;        // 鼓得多滿（0 到 1）、波浪走到哪裡（弧度）、躺平多少、破多少
float4 _Mark;       // 第幾個字、第幾個旗徽（都是 -1 就不畫）、字級、字的中心離上緣多遠
float4 _Cloth, _Dark, _Trim, _Ink;

UNITY_DECLARE_TEX2DARRAY(_ZgGlyphs);      // 毛筆字，一格是字級的 1.12 倍
UNITY_DECLARE_TEX2DARRAY(_ZgMarks);       // 七個旗徽，第八張是一個雲紋，上下相接

struct FgIn
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 at : TEXCOORD0;      // U、V、第幾條飄帶（0 是旗面）、飄帶接在多高
    float2 tail : TEXCOORD1;      // 飄帶的半寬、長度倍數
};

// ---- 破旗 ----
// 位置都是 0 到 1：x 從旗杆往外、y 由下往上。k 是破的程度，s 讓每面破得不一樣

float2 FgSeed() { return float2(_Form.w * 17.3, _Form.w * 5.1); }

// 外緣還剩幾成寬：撕成一條一條
float FgFray(float y, float k, float2 s) { return 1 - k * (.03 + .34 * ZgNoise(float2(y * 5, 1) + s) + .10 * ZgNoise(float2(y * 24, 9) + s)); }

// 還有沒有布，小於 0 就是破了：外緣撕成條、下緣參差、從外緣往裡裂開幾道縫、中間幾個洞。
// 洞要比兩道縫的距離小、縫不能裂在下緣附近，不然會有碎布懸在半空
float FgTorn(float2 p, float k, float2 s)
{
    if (k <= 0) return 1;
    float foot = p.y - k * (.20 * ZgNoise(float2(p.x * 4, 3) + s) + .07 * ZgNoise(float2(p.x * 22, 5) + s) - .04);
    float row = p.y * 3.3 + s.y + .16 * ZgNoise(float2(p.x * 6, 2) + s);
    float wide = k * .09 * smoothstep(.42, 1, p.x + .25 * ZgHash(float2(floor(row), 6) + s)) * step(.92, floor(row) + .5 - s.y);
    float slit = abs(frac(row) - .5) - wide + .06 * (1 - smoothstep(0, .02, wide));      // 還沒裂到的地方不能留一條黑線
    float2 q = p * float2(3, 4) + s, i = floor(q), at = q - i - .5 - (float2(ZgHash(i + 3.7), ZgHash(i + 19.1)) - .5) * .4;
    float hole = length(at) - k * (.10 + .12 * ZgHash(i + 41.3)) * step(ZgHash(i + 7.9), .5) * (.6 + .8 * ZgNoise(q * 4));
    return min(min(FgFray(p.y, k, s) - p.x, foot), min(slit, hole));
}

// ---- 形狀 ----
// 波浪的「時間」是 _Air.y，會從 20π 繞回 0，所以這裡乘的倍數都要是 .1 的倍數

// 旗面上的一點。s 離杆、down 離上緣幾公尺：上緣綁在橫木上，越往下、越往外鼓得越高
float3 FgBody(float s, float down)
{
    float free = (1 - exp(-2.4 * s)) * (.16 + .84 * pow(max(down, 0) / _Form.y, .8));
    float th = 3.5 * s + 1.3 * down - _Air.y, full = min(.3 + 1.15 * _Air.x, 1.35 - .5 * _Air.x) * (1 - .9 * _Air.z);      // 沒風就貼著，風太大又被扯平
    return float3(s * (1 - .025 * free), -down + .035 * s + .02 * free * sin(.7 * th + 1.3), full * free * (.18 * sin(th) + .058 * sin(1.9 * th + 2 * down)));
}

// 飄帶離根部 q 公尺的地方：往哪個方向走、寬往哪個方向攤。越往外擺得越大，還會扭；沒風就垂下來
void FgTail(float q, float len, float j, out float3 way, out float3 wide)
{
    float k = saturate(q / len), p = 1.1 * j + .7 * fmod(j, 2), up = 1 - _Air.z;
    float dip = .30 * sin(2.9 * q - 1.1 * _Air.y + p) * pow(k, .7) * up - (1 - .92 * min(1, 1.15 * _Air.x)) * (1 - exp(-1.4 * q));
    float yaw = .72 * sin(2.45 * q - _Air.y + 1.3 * p) * pow(k, .6) * up;
    float roll = .75 * sin(1.9 * q - .5 * _Air.y + 2 * p) * pow(k, .8) * up;
    way = float3(cos(dip) * cos(yaw), sin(dip), cos(dip) * sin(yaw));
    wide = float3(-sin(dip) * cos(roll), cos(dip) * cos(roll), sin(roll));
}

// 一個頂點在哪裡、法線朝哪邊（正反不分）。on 交給下面兩個函式：旗面是（離杆、離上緣、0、0）公尺，飄帶是（離尾端幾公尺、寬的 -1 到 1、第幾條、半寬）
void FgPlace(FgIn v, out float3 p, out float3 n, out float4 on)
{
    float torn = _Air.w;
    if (v.at.z < .5)
    {
        float s = v.at.x * _Form.x, down = (1 - v.at.y) * _Form.y;
        p = FgBody(s, down);
        n = cross(FgBody(s, down - .02) - p, FgBody(s + .02, down) - p);
        on = float4(s, down, 0, 0);
    }
    else
    {
        // 破了：外緣往裡縮，飄帶跟著縮進去；大半掉光，剩下的變短
        float edge = torn > 0 ? FgFray(v.at.w, torn, FgSeed()) - .03 * torn : 1, luck = ZgHash(float2(v.at.z * 3.7, _Form.w * 7.1 + 2));
        bool stays = torn <= 0 || luck > .5 && FgTorn(float2(edge - .02, v.at.w), torn, FgSeed()) > .01;
        float len = max(_Form.z * v.tail.y * (stays ? 1 - torn * (1.1 - luck) : 1 - torn), .001), q = v.at.x * len, half0 = v.tail.x * _Form.y, wing = half0 * (1 - .38 * v.at.x);
        float s = edge * _Form.x, down = (1 - v.at.w) * _Form.y;
        float3 root = FgBody(s, down), way, wide;
        p = root;
        for (int i = 0; i < 8; i++) { FgTail((i + .5) / 8 * q, len, v.at.z - 1, way, wide); p += way * (q / 8); }
        FgTail(q, len, v.at.z - 1, way, wide);
        // 根部順著旗面的外緣，離開一點以後才自己扭
        float3 side = lerp(FgBody(s, down - v.at.y * wing) - root, wide * (v.at.y * wing), smoothstep(0, .25, q));
        p += side;
        n = cross(way, side * v.at.y);
        on = float4(len - q, v.at.y, v.at.z, half0);
    }
    n = normalize(n);
}

// ---- 布上的花樣 ----

// 還有沒有布：小於 0 的地方剪掉了
float FgCut(float4 on)
{
    if (on.z < .5) return FgTorn(float2(on.x / _Form.x, 1 - on.y / _Form.y), _Air.w, FgSeed());
    float notch = 1.04 * on.w * (1 - abs(on.y)), rag = _Air.w * (.06 + .3 * ZgNoise(float2(on.y * 3 + on.z * 5, _Form.w)));      // 剪成燕尾；破了就參差不齊
    return on.x - max(notch, rag);
}

// a 到 b 的一條帶子蓋住這個像素幾成。比像素細的線會變淡，不會閃
float FgBand(float x, float a, float b, float w) { return saturate((x - a) / w + .5) - saturate((x - b) / w + .5); }

// 靠得很近時，把圖放大後的糊邊收緊。w 是一個像素、texel 是圖上一點，都是公尺
float FgSharp(float a, float texel, float w) { return saturate((a - .5) * max(1, texel / w) + .5); }

// 旗布的顏色。flip 是 1 就把字翻過來：旗子往畫面左邊飄時看到的是背面
float3 FgPaint(float4 on, float flip)
{
    float2 w = max(fwidth(on.xy), 1e-5);
    float x = on.x, y = on.y, wide = _Form.x, high = _Form.y, mid = (.115 + wide - .04) / 2, cell = _Mark.z * 1.12, marked = step(0, _Mark.y);
    float2 at = float2((x - mid) * (1 - 2 * flip), _Mark.w - y) / cell + .5, em = float2(x - mid, .79 * high - y) / .727 + .5;
    float ink = FgSharp(UNITY_SAMPLE_TEX2DARRAY(_ZgGlyphs, float3(at, max(_Mark.x, 0))).r, cell / 128, w.x) * step(0, _Mark.x);
    float mark = UNITY_SAMPLE_TEX2DARRAY(_ZgMarks, float3(em, max(_Mark.y, 0))).r * marked * step(max(abs(em.x - .5), abs(em.y - .5)), .5);
    float scroll = UNITY_SAMPLE_TEX2DARRAY(_ZgMarks, float3((x - .015) / .085, y / .191, 7)).r * FgBand(x, .015, .1, w.x);

    // 旗面：靠杆一條深邊，裡面是雲紋；其他三邊鑲金線；字和旗徽中間隔一道細線
    float3 body = lerp(_Cloth.rgb, _Dark.rgb, FgBand(x, -1, .115, w.x));
    float hem = max(FgBand(x, .115, .129, w.x) + FgBand(x, wide - .04, wide + 1, w.x), (FgBand(y, -1, .04, w.y) + FgBand(y, high - .04, high + 1, w.y)) * FgBand(x, .115, wide + 1, w.x));
    float rule = marked * .78 * FgBand(y, .598 * high, .598 * high + .012, w.y) * FgBand(x, .235, wide - .14, w.x);
    body = lerp(body, _Trim.rgb, saturate(max(max(scroll, hem), max(rule, mark))));
    body = lerp(body, _Ink.rgb, ink);

    // 飄帶：一條金、一條深，兩邊各一道對比色的線。第幾條要先取整數：內插出來是 1.9999 的話，顏色會整個跑掉
    float gold = frac(floor(on.z + .5) * .5) * 2;
    float3 tail = lerp(lerp(_Dark.rgb, _Trim.rgb, gold), lerp(_Trim.rgb, lerp(_Dark.rgb, _Cloth.rgb, .2), gold), FgBand(abs(y), .70, .86, w.y));

    // 染布深淺不勻，旗面的下緣沾了灰；破了的旗子又髒，破口的邊更深
    float isTail = step(.5, on.z);
    float2 q = lerp(on.xy, float2(x, y * on.w + on.z * 3), isTail) + _Mark.x * 2.3;
    float n = ZgNoise(q * 4) * .6 + ZgNoise(q * 15) * .4;
    float3 c = lerp(body, tail, isTail) * (1 - .20 * saturate(n - .35)) * (1 + .06 * saturate(.4 - n)) * .97;
    c *= 1 - (1 - isTail) * .14 * saturate((y / high - .8) * 5) * (.5 + n);
    return c * (1 - _Air.w * (.22 + .4 * (1 - smoothstep(0, .06, FgCut(on)))));
}

// 旗杆的 x 朝畫面左邊，看到的就是背面
float FgBack() { return dot(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)), UNITY_MATRIX_V[0].xyz) < 0 ? 1 : 0; }

#endif
