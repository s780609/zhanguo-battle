using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Art;
using static Shapes;

/// <summary>伏著的青銅虎，頭朝左、尾巴往上捲，身上錯金虎紋。照戰國虎符的側面，單位：身長約 200，y 向上，腳底在 0。</summary>
internal static class Tiger
{
    private static (double, double)[] P(params double[] v) => Enumerable.Range(0, v.Length / 2).Select(i => (v[2 * i], v[2 * i + 1])).ToArray();

    private static readonly (double X, double Y)[] Body = Curve(P(
        2, 62, 4, 69, 13, 73, 21, 78, 28, 87, 37, 92, 43, 93, 45, 100, 50, 103, 56, 100, 58, 91, 67, 86, 80, 81, 97, 72, 116, 68, 134, 70, 152, 76, 168, 74, 180, 64, 187, 50, 189, 34, 188, 17, 185, 4, 176, 0,
        150, 0, 124, 0, 115, 3, 115, 10, 121, 15, 118, 21, 104, 21, 91, 20, 85, 14, 77, 6, 66, 0, 40, 0, 17, 0, 9, 3, 9, 10, 16, 15, 32, 16, 46, 18, 54, 25, 57, 33, 50, 34, 43, 33, 36, 36, 28, 37, 18, 36, 10, 39, 9, 46, 13, 49, 27, 53, 14, 56, 5, 56), true, 8);
    private static readonly (double X, double Y)[] Tail = Curve(P(180, 44, 189, 45, 197, 53, 199, 67, 194, 81, 184, 88, 174, 85, 171, 77, 177, 72), false, 10);
    private static readonly (double X, double Y)[] Fore = Curve(P(76, 40, 72, 24, 62, 11, 44, 8, 20, 7.5), false, 8), Hind = Curve(P(158, 34, 160, 16, 148, 8, 126, 7), false, 8);
    private static readonly (double X, double Y)[] Jaw = Curve(P(24, 53, 30, 54.5, 35, 59), false, 8), Ruff = Curve(P(57, 90, 60, 76, 58, 60, 52, 47, 44, 38), false, 8), Cheek = Curve(P(46, 72, 47, 60, 41, 50), false, 8), Lip = Curve(P(5, 63, 13, 62, 22, 60, 29, 58), false, 8);

    /// <summary>虎紋：中間粗、兩頭尖的葉子。</summary>
    private static readonly ((double X, double Y)[] Line, double Wide)[] Stripes = new[]
    {
        (P(97, 67, 102, 55, 100, 42, 93, 33), 2.7), (P(108, 65.5, 114, 54, 113, 41, 106, 28), 3.1), (P(120, 66, 127, 55, 127, 43, 122, 32), 2.9), (P(132, 68, 138, 60, 139, 52), 2.3),
        (P(68, 84, 69, 74, 66, 63, 61, 53), 2.5), (P(86, 76, 92, 66, 92, 54), 2.5),
        (P(38, 91, 43, 84, 43, 76), 2), (P(29, 87, 34, 81, 35, 75), 1.7), (P(54, 78, 53, 68, 49, 59), 1.9), (P(50, 52, 44, 45, 36, 41), 1.8), (P(40, 60, 37, 54, 33, 50), 1.4), (P(176, 62, 179, 52, 178, 42), 2.2), (P(183, 40, 184, 30, 181, 20), 1.8),
    }.Select(s => (Curve(s.Item1, false, 6), s.Item2)).ToArray();

    private static (double X, double Y)[] Spiral(double cx, double cy, double r0, double r1, double from, double turns, bool left)
    {
        var o = new List<(double, double)>();
        for (int i = 0; i <= 46; i++)
        {
            double t = i / 46.0, a = from + (left ? 1 : -1) * t * turns * 2 * Math.PI, r = r0 + (r1 - r0) * Math.Pow(t, .8);
            o.Add((cx + Math.Cos(a) * r, cy + Math.Sin(a) * r * 1.08));
        }
        return o.ToArray();
    }

    private static readonly (double X, double Y)[] Thigh = Spiral(154, 40, 2.5, 22, 2.6, 1.55, false), Blade = Spiral(74, 45, 2, 15, 2.2, 1.35, false);

    private static double Dome(double d, double r) { if (d <= 0) return 0; double k = Math.Min(1, d / r); return Math.Sqrt(1 - (1 - k) * (1 - k)); }
    private static double Egg(double x, double y, double cx, double cy, double rx, double ry) { double e = 1 - (x - cx) * (x - cx) / rx / rx - (y - cy) * (y - cy) / ry / ry; return e <= 0 ? 0 : Math.Sqrt(e); }
    private static double Max(double a, double b, double k) { double h = Math.Max(0, k - Math.Abs(a - b)) / k; return Math.Max(a, b) + h * h * k * .25; }

    /// <summary>左下角（腳底）放在成品座標 (ox, oy)，放大 s 倍，浮起 lift。gilt 是主將的：整隻鎏金，虎紋反過來是銅的。</summary>
    public static void Put(Relief r, double ox, double oy, double s, double lift, bool gilt)
    {
        r.Each((i, x, y) =>
        {
            double u = (x - ox) / s, v = (oy - y) / s;
            if (u < -4 || u > 208 || v < -4 || v > 106) return;
            double d = -Area(Body, u, v), td = Line(Tail, u, v, false, out double along);
            double tw = 5.6 - 1.6 * along + (along > .93 ? (along - .93) * 16 : 0);
            double t = tw - td;
            if (d <= 0 && t <= 0 && !(u > 5 && u < 18 && v > 46 && v < 58)) return;
            double z = Dome(d, 17) * 13;
            // 肩、後腿、頭這些鼓起來的肉
            z = Max(z, Egg(u, v, 75, 45, 20, 29) * 17.5, 2.5);
            z = Max(z, Egg(u, v, 155, 39, 29, 33) * 19, 2.5);
            z = Max(z, Egg(u, v, 35, 64, 25, 29) * 19, 2);
            z = Max(z, Egg(u, v, 14, 63, 14, 9.5) * 20, 2);
            z = Max(z, Egg(u, v, 21, 44, 16, 9) * 16, 2);
            // 腿
            double f = Line(Fore, u, v, false, out double fa), b = Line(Hind, u, v, false, out double ba);
            z = Max(z, Dome(9.5 - fa * 2 - f, 8) * (15 + fa * 1.5), 2);
            z = Max(z, Dome(9.5 - ba * 2 - b, 8) * (16 + ba), 2);
            if (d <= 0) z = 0;
            if (t > 0) z = Math.Max(z, Dome(t, tw) * 9 + 1);
            // 刻線：嘴、鬃、爪、耳窩
            double cut = 0;
            void Groove((double X, double Y)[] l, double wide, double deep) { double q = Line(l, u, v, false, out _); cut = Math.Max(cut, deep * Relief.Smooth(wide, 0, q)); }
            Groove(Jaw, 1.9, 5); Groove(Ruff, 1.8, 3.4); Groove(Cheek, 1.3, 1.6); Groove(Lip, 1, 1.2);
            foreach (double c in new[] { 13.0, 18, 23 }) cut = Math.Max(cut, 2.6 * Relief.Smooth(1, 0, Math.Abs(u - c - (v - 4) * .25)) * (v < 9 ? 1 : 0));
            foreach (double c in new[] { 119.0, 124, 129 }) cut = Math.Max(cut, 2.6 * Relief.Smooth(1, 0, Math.Abs(u - c - (v - 4) * .25)) * (v < 8.5 ? 1 : 0));
            cut = Math.Max(cut, 3.4 * Relief.Smooth(0, .5, Egg(u, v, 50.5, 96, 4, 4.6)));
            z -= cut;
            // 眼：一顆珠子，外面一圈金
            double ex = u - 25, ey = v - 70, er = Hyp(ex, ey * 1.25);
            if (er < 5.2) z += 1.6 * Math.Sqrt(1 - er * er / 27.1);
            double gold = Relief.Smooth(5.6, 5, er) * Relief.Smooth(2.4, 3, er);
            if (er < 2.4) z -= 1.5;
            // 錯金
            foreach (var (line, wide) in Stripes)
            {
                double q = Line(line, u, v, false, out double a), w = wide * Math.Pow(Math.Sin(Math.PI * Math.Min(1, a * .93 + .07)), .7);
                gold = Math.Max(gold, Relief.Smooth(.35, -.35, q - w));
            }
            double th = Line(Thigh, u, v, false, out double ta), bl = Line(Blade, u, v, false, out double la);
            gold = Math.Max(gold, Relief.Smooth(.35, -.35, th - (1.1 + 1.5 * Math.Sin(Math.PI * Math.Min(1, ta + .05)))));
            gold = Math.Max(gold, Relief.Smooth(.35, -.35, bl - (.9 + 1.2 * Math.Sin(Math.PI * Math.Min(1, la + .05)))));
            if (t > 0 && d < 3 && along > .18) gold = Math.Max(gold, Relief.Smooth(.1, .2, Math.Sin(along * 40)) * (t > .8 ? 1 : 0));
            if (gilt) gold = (1 - gold) * .92;
            if (cut > .8) gold = 0;
            // 上下兩對犬齒
            double Tooth(double x0, double y0, double wide, double y1) { double k2 = (v - y0) / (y1 - y0); return k2 < 0 || k2 > 1 ? -1 : wide * (1 - k2) - Math.Abs(u - x0 - k2 * 1.2); }
            double tooth = Math.Max(Tooth(9, 57, 2.4, 49), Tooth(13.5, 47, 2.1, 54));
            if (tooth > 0) { gold = 1; z = Math.Max(z, 9 + tooth * 2); d = Math.Max(d, tooth); }
            if (d <= 0 && t <= 0) return;
            double a0 = Relief.Smooth(0, .8 / s, Math.Max(d, t));
            r.A[i] = Math.Max(r.A[i], (float)a0);
            float height = (float)(z * s * .62 + lift);
            if (height > r.Z[i] || r.A[i] < 1) { r.Z[i] = Math.Max(r.Z[i], height); r.Gold[i] = (float)gold; r.Paint[i] = 0; r.Dirt[i] = .5f; }
        });
    }
}
