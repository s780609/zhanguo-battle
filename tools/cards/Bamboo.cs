using System;
using Zhanguo.Art;
using static Shapes;

/// <summary>主選單的竹簡：一支一支的簡、編繩、還捲著的那一段的簡背、掛著的木楬。單位是成品像素，畫面上的兩倍大。</summary>
internal static class Bamboo
{
    public const int Wide = 120, High = 1560, Pitch = 128;

    private static double N(double x, double y, int s) => Relief.Noise(x, y, s);
    private static double Bell(double x, double w) => Math.Exp(-x * x / (w * w));

    /// <summary>一支竹簡。seed 不同，深淺、竹節高低、纖維都不同；back 是簡背（竹青那一面），比較亮、偏綠。</summary>
    public static void Slip(Relief r, double ox, double oy, int seed, bool back)
    {
        var dice = new Random(seed * 7919 + 3);
        double R() => dice.NextDouble();
        double value = .95 + .1 * R(), warm = R(), lean = (R() - .5) * .05, lean2 = (R() - .5) * .06, first = 700 + (R() - .5) * 84, second = R() < .6 ? 1512 + (R() - .5) * 34 : 9999, split = 14 + R() * 92, far = R() < .45 ? 50 + R() * 90 : 0;
        Rgb dark = new Rgb(back ? 0x80551f : 0xa26d35), mid = new Rgb(back ? 0xb18137 : 0xcf9a57).Lerp(new Rgb(back ? 0xa9873f : 0xdaab69), warm), light = new Rgb(back ? 0xd9b368 : 0xefcd92);
        r.Each((i, x, y) =>
        {
            double u = x - ox, v = y - oy;
            if (u < 0 || u > Wide || v < 0 || v > High) return;
            // 外形：刀削的邊不會筆直，兩頭切得略斜
            double left = 1.2 + 2.4 * N(v * .007, seed, 11) + .9 * N(v * .08, seed, 12), right = Wide - 1.2 - 2.4 * N(v * .006, seed, 13) - .9 * N(v * .09, seed, 14);
            double top = 3 + (u - 60) * lean + 2.4 * N(u * .16, seed, 15), low = High - 3 - (u - 60) * lean2 - 2.6 * N(u * .15, seed, 16);
            double a = Math.Min(u - left, right - u), b = Math.Min(v - top, low - v), d = a < 5 && b < 5 ? 5 - Hyp(5 - a, 5 - b) : Math.Min(a, b);
            if (d <= 0) return;
            // 竹節：一道淺溝，下緣鼓起來，附近的纖維會扭
            double bow = 3.4 * (1 - Math.Pow((u - 60) / 60, 2)), t1 = v - first - bow, t2 = v - second - bow, t = Math.Abs(t1) < Math.Abs(t2) ? t1 : t2, near = Bell(t, 22);
            double w = u + near * 3.2 * Math.Sin(u * .31 + seed) + 1.5 * (N(v * .004, seed, 17) - .5) + seed * 211;
            double fine = N(w * .52, v * .0062, 21), broad = N(w * .19, v * .0036, 22), hair = N(w * 1.05, v * .016, 23);
            double f = Math.Max(0, Math.Min(1, .5 + ((.42 * fine + .36 * broad + .22 * hair) - .5) * 1.3));
            Rgb c = f < .5 ? dark.Lerp(mid, f * 2) : mid.Lerp(light, f * 2 - 1);
            // 維管束：一短截一短截的深色細線
            double dash = Relief.Smooth(.8, .9, N(w * .8 + 40, v * .02, 24)) * Relief.Smooth(.3, .7, N(w * .12, v * .009, 25));
            c = c.Lerp(new Rgb(0x6f4623), dash * (back ? .2 : .32));
            c = c * (value * (.84 + .32 * Relief.Fbm(u * .011 + seed * 3.7, v * .0042, 31, 4)));
            // 用久了：兩頭和邊緣比較深
            double age = .42 * Math.Exp(-(v - top) / 46) + .5 * Math.Exp(-(low - v) / 62) + .3 * Math.Exp(-a / 5.5);
            c = c.Lerp(new Rgb(0x5a371b), Math.Min(.75, age * (.55 + .8 * N(u * .06, v * .03, 26 + seed))));
            double groove = Bell(t, 2.3), ridge = Bell(t - 8.5, 6);
            c = c.Lerp(new Rgb(0x57351a), .72 * groove + .2 * Bell(t - 1, 9)).Lerp(light, .34 * ridge);
            double z = 5.2 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 7), 2)) + (back ? 6.5 : 3.2) * (1 - Math.Pow((u - 60) / 60, 2)) + (f - .5) * (back ? .35 : .8) - dash * .35 - 2 * groove + 1.9 * ridge;
            // 有些簡從頭裂了一小段
            double gap = far <= 0 || v > far ? 0 : Relief.Smooth(1.5 * (1 - v / far) + .5, .2, Math.Abs(u - split - 2 * (N(v * .05, seed, 27) - .5)));
            z -= 3 * gap; c = c.Lerp(new Rgb(0x24140a), .85 * gap);
            r.A[i] = Math.Max(r.A[i], (float)Relief.Smooth(0, 1, d)); r.Z[i] = (float)z; r.Paint[i] = 1; r.Matte[i] = back ? .55f : 1; r.Tint[i] = c;
        });
    }

    /// <summary>
    /// 編繩：兩股朱絲在簡與簡的縫裡交叉，一上一下把簡夾住。一格 Pitch 寬，可以一直接下去。
    /// x0 是第一條縫，y0 是中線。
    /// </summary>
    public static void Cord(Relief r, double x0, double y0)
    {
        const double thick = 5.6, swing = 6.2, twist = 12.8;
        r.Each((i, x, y) =>
        {
            double t = (x - x0) / Pitch, wave = Math.Sin(Math.PI * t), slope = swing * Math.PI / Pitch * Math.Cos(Math.PI * t), best = -1;
            wave = Math.Sign(wave) * Math.Pow(Math.Abs(wave), .55);
            double gap = Bell((t - Math.Round(t)) * Pitch, 10);
            for (int s = -1; s <= 1; s += 2)
            {
                double q = (y - y0 - s * swing * wave) / Math.Sqrt(1 + slope * slope), fat = thick + .7 * (N(x * .16, s * 9 + 40, 41) - .5) + .5 * (N(x * .9, y * .9, 42) - .5);
                if (Math.Abs(q) >= fat) continue;
                double k = q / fat, body = Math.Sqrt(1 - k * k), ply = Math.Abs(Math.Sin(Math.PI * (x / twist + k * .62 * s + (s > 0 ? .3 : 0)))), yarn = N(x * .5 + k * 5, k * 4 + s * 7, 43);
                double z = 4 + body * thick * 1.25 - 1.9 * (1 - ply) * (1 - ply) + 3.4 * s * Math.Cos(Math.PI * t) * gap - 2.4 * gap;
                if (z <= best) continue;
                best = z;
                r.A[i] = (float)Relief.Smooth(0, .9, fat - Math.Abs(q)); r.Z[i] = (float)z; r.Paint[i] = 1; r.Matte[i] = .8f;
                r.Tint[i] = new Rgb(0x4a130c).Lerp(new Rgb(0xb23b25), ply * (.55 + .45 * yarn)) * (1.12 - .42 * gap);
            }
        });
    }

    public const int TagWide = 132, TagHigh = 276;

    /// <summary>木楬：掛在編繩上的木籤，圓頭塗著網格，寫開關用。最後一個字是開或關，開的時候用朱砂寫。</summary>
    public static void Tag(Relief r, double ox, double oy, Glyph font, string text, bool on)
    {
        const double hx = TagWide / 2.0, hy = 34, size = 50;
        const int n = 70 * Relief.Fine;
        float[][] words = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(text, c => font.Set(c, n, size * Relief.Fine)));
        r.Each((i, x, y) =>
        {
            double u = x - ox, v = y - oy, wob = 1.5 * (N(u * .04, v * .04, 71) - .5) + .7 * (N(u * .3, v * .3, 72) - .5);
            double low = -Box(u, v, hx, TagHigh / 2.0 + 30, hx - 3, TagHigh / 2.0 - 33, 5), head = 63 - Hyp(u - hx, v - 66), d = Math.Max(Math.Min(low, v - 60), v < 66 ? head : -9) + wob;
            if (v >= 60 && v <= 72) d = Math.Max(d, Math.Min(u - 3, TagWide - 3 - u) + wob);
            double hole = Hyp(u - hx, v - hy) - 8;
            d = Math.Min(d, hole);
            if (d <= 0) return;
            // 木紋：寬的山形紋加細絲
            double ring = N(u * .045 + 3 * N(v * .004, 5, 73), v * .006, 74), f = .5 + .5 * Math.Sin(ring * 34 + u * .05), hair = N(u * .8, v * .012, 75);
            Rgb c = new Rgb(0xa97a48).Lerp(new Rgb(0xdcb67f), .3 + .4 * f + .3 * hair) * (.88 + .24 * Relief.Fbm(u * .02, v * .02, 76, 3));
            c = c.Lerp(new Rgb(0x5a371b), .5 * Math.Exp(-d / 6) * (.5 + N(u * .1, v * .1, 77)));
            double ink = 0;
            if (v < 74)      // 圓頭的網格和底下的一道墨線
            {
                double a = (u + v) / 17.0, b = (u - v) / 17.0;
                ink = Math.Max(Relief.Smooth(.2, .1, Math.Abs(a - Math.Round(a))), Relief.Smooth(.2, .1, Math.Abs(b - Math.Round(b)))) * Relief.Smooth(74, 71, v);
                ink *= Relief.Smooth(9, 12, hole + 8);
            }
            ink = Math.Max(ink, Relief.Smooth(3.4, 2.2, Math.Abs(v - 77)));
            c = c.Lerp(new Rgb(0x1d130c), ink * (.72 + .28 * N(u * .4, v * .4, 78)));
            for (int k = 0; k < words.Length; k++)
            {
                bool last = k == words.Length - 1;
                int px = (int)((u - hx + 35) * Relief.Fine), py = (int)((v - 87 - k * 52 - (last ? 9 : 0)) * Relief.Fine);
                if (px < 0 || py < 0 || px >= n || py >= n) continue;
                c = c.Lerp(new Rgb(!last ? 0x1d130c : on ? 0xb02210 : 0x43301f), Brush.Wet(words[k][py * n + px] / Relief.Fine, u, v, 79) * (last && !on ? .72 : .95));
            }
            r.A[i] = Math.Max(r.A[i], (float)Relief.Smooth(0, 1, d)); r.Z[i] = (float)(6 * Math.Sqrt(1 - Math.Pow(1 - Math.Min(1, d / 7), 2)) + .5 * hair); r.Paint[i] = 1; r.Matte[i] = 1; r.Tint[i] = c;
        });
    }

    /// <summary>一段垂著的編繩，直的，給木楬用。</summary>
    public static void String(Relief r, double cx, double y0, double y1)
    {
        r.Each((i, x, y) =>
        {
            if (y < y0 || y > y1) return;
            double at = cx + 1.6 * Math.Sin(y * .045), fat = 4.4 + .5 * (N(x * .5, y * .16, 81) - .5), k = (x - at) / fat;
            if (Math.Abs(k) >= 1) return;
            double ply = Math.Abs(Math.Sin(Math.PI * (y / 10.5 + k * .6)));
            r.A[i] = (float)Relief.Smooth(0, .9, fat * (1 - Math.Abs(k))); r.Z[i] = (float)(8 + Math.Sqrt(1 - k * k) * 6 - 1.8 * (1 - ply) * (1 - ply)); r.Paint[i] = 1; r.Matte[i] = .8f;
            r.Tint[i] = new Rgb(0x4a130c).Lerp(new Rgb(0xb23b25), ply * (.55 + .45 * N(y * .5, k * 4, 82)));
        });
    }
}
