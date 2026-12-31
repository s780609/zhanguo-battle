using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Art;
using static Shapes;

/// <summary>破損：裂縫、缺角、漆剝落，最後斷成兩截。同一個種子每次都裂得一樣。</summary>
internal static class Ruin
{
    private sealed class Dice { private uint s; public Dice(int seed) { s = (uint)seed * 2654435761 + 12345; } public double Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xffffff) / 16777216.0; } public double In(double a, double b) => a + (b - a) * Next(); }

    /// <summary>從 a 裂到 b：中點一直往旁邊偏，越細偏得越少。</summary>
    private static List<(double X, double Y)> Jag(Dice d, (double X, double Y) a, (double X, double Y) b, double rough)
    {
        var l = new List<(double X, double Y)> { a, b };
        for (int k = 0; k < 4; k++, rough *= .62)
            for (int i = l.Count - 2; i >= 0; i--)
            {
                (double X, double Y) p = l[i], q = l[i + 1];
                double off = (d.Next() - .5) * 2 * rough, len = Hyp(q.X - p.X, q.Y - p.Y) + 1e-9, t = d.In(.38, .62);
                l.Insert(i + 1, (p.X + (q.X - p.X) * t - (q.Y - p.Y) / len * off, p.Y + (q.Y - p.Y) * t + (q.X - p.X) / len * off));
            }
        return l;
    }

    private struct Crack
    {
        public (double X, double Y)[] P; public double From, To;
        private double x0, x1, y0, y1;
        public Crack Bound() { Crack c = this; c.x0 = P.Min(p => p.X) - 14; c.x1 = P.Max(p => p.X) + 14; c.y0 = P.Min(p => p.Y) - 14; c.y1 = P.Max(p => p.Y) + 14; return c; }
        /// <summary>離這條裂縫太遠的點不用算。</summary>
        public bool Near(double x, double y) => x > x0 && x < x1 && y > y0 && y < y1;
    }

    /// <summary>一條主裂縫加上幾條分岔。</summary>
    private static List<Crack> Tree(Dice d, (double X, double Y) a, (double X, double Y) b, double wide, int twigs)
    {
        List<(double X, double Y)> main = Jag(d, a, b, 13);
        var all = new List<Crack> { new Crack { P = main.ToArray(), From = wide, To = wide * .55 } };
        double way = Math.Atan2(b.Y - a.Y, b.X - a.X);
        for (int i = 0; i < twigs; i++)
        {
            (double X, double Y) p = main[(int)(main.Count * (i + .6) / (twigs + .4))];
            double turn = way + (i % 2 == 0 ? 1 : -1) * d.In(.55, 1.15), len = d.In(26, 52);
            all.Add(new Crack { P = Jag(d, p, (p.X + Math.Cos(turn) * len, p.Y + Math.Sin(turn) * len), 6).ToArray(), From = wide * .7, To = .3 });
        }
        return all;
    }

    private static void Carve(Relief r, List<Crack> all, double flake, int seed)
    {
        Crack[] cracks = all.Select(c => c.Bound()).ToArray();
        r.Each((i, x, y) =>
        {
            if (r.A[i] <= 0) return;
            double cut = 0, near = 1e9;
            foreach (Crack c in cracks)
            {
                if (!c.Near(x, y)) continue;
                double q = Line(c.P, x, y, false, out double t), w = c.From + (c.To - c.From) * t;
                cut = Math.Max(cut, Relief.Smooth(w, w * .25, q) * (2.2 + w * 2.2));
                near = Math.Min(near, q - w);
            }
            // 裂縫旁邊的漆和金會剝落
            double loose = Relief.Fbm(x * .11, y * .11, 70 + seed, 3);
            if (near < flake * (loose - .32) * 3) { r.Paint[i] = 0; r.Gold[i] *= .15f; r.Dirt[i] = Math.Max(r.Dirt[i], .5f); if (r.Skin[i] <= 0) r.Z[i] -= .5f; }
            if (near < 1.4) r.Raw[i] = Math.Max(r.Raw[i], (float)(.75 * Relief.Smooth(1.4, 0, near)));
            if (cut > 0) { r.Z[i] -= (float)cut; r.Gold[i] = 0; r.Paint[i] = 0; r.Raw[i] = (float)Math.Max(0, r.Raw[i] - cut * .5); r.Skin[i] *= (float)Math.Max(0, 1 - cut * .4); }
        });
    }

    /// <summary>缺一塊：圓心、半徑，邊緣是崩掉的斜面。</summary>
    private static void Chip(Relief r, double cx, double cy, double rx, double ry, int seed)
    {
        r.Each((i, x, y) =>
        {
            if (r.A[i] <= 0 || Math.Abs(x - cx) > rx * 1.7 || Math.Abs(y - cy) > ry * 1.7) return;
            double a = Math.Atan2((y - cy) / ry, (x - cx) / rx), q = Hyp((x - cx) / rx, (y - cy) / ry), edge = 1 + .34 * (Relief.Noise(Math.Cos(a) * 2.6 + 9, Math.Sin(a) * 2.6 + 9, seed) - .5) + .2 * (Relief.Noise(x * .3, y * .3, seed + 5) - .5);
            double d = (q - edge) * Math.Min(rx, ry);
            r.A[i] *= (float)Relief.Smooth(-.6, .3, d);
            if (d < 4.5) { double k = Relief.Smooth(4.5, 0, d); r.Z[i] -= (float)(k * 5 + k * 2.2 * (Relief.Noise(x * .5, y * .5, seed + 8) - .5)); r.Raw[i] = Math.Max(r.Raw[i], (float)Relief.Smooth(4.5, 3, d)); r.Gold[i] = 0; r.Paint[i] = 0; }
        });
    }

    /// <summary>動搖（1）和快要潰逃（2）的樣子。</summary>
    public static void Damage(Relief r, int stage, int seed)
    {
        var d = new Dice(seed * 7 + 3);
        bool left = seed % 2 == 0;
        double X(double x) => left ? x : 192 - x;
        var c = new List<Crack>();
        c.AddRange(Tree(d, (X(178), d.In(104, 122)), (X(20), d.In(196, 222)), stage > 1 ? 2.7 : 2.1, stage > 1 ? 4 : 3));
        c.AddRange(Tree(d, (d.In(96, 112), 14), (d.In(84, 118), 96), stage > 1 ? 2.1 : 1.5, 1));
        if (stage > 1) { c.AddRange(Tree(d, (X(58), 98), (X(d.In(96, 126)), 280), 2.2, 3)); c.AddRange(Tree(d, (X(186), 214), (X(108), 262), 1.8, 1)); }
        Carve(r, c, stage > 1 ? 7 : 3.6, seed);
        Chip(r, X(183), 97, 13, 11, seed);
        Chip(r, X(12), 283, 12, 13, seed + 1);
        if (stage > 1) { Chip(r, X(184), 268, 27, 24, seed + 2); Chip(r, 184, 26, 16, 26, seed + 3); Chip(r, X(10), 178, 9, 15, seed + 4); }
        float dull = stage > 1 ? .22f : .1f;
        for (int i = 0; i < r.Dirt.Length; i++) r.Dirt[i] += dull;
    }

    /// <summary>斷成兩截：上半歪向一邊，下半掉下去一點。</summary>
    public static Relief Snap(Relief r, int seed)
    {
        var d = new Dice(seed * 11 + 5);
        bool left = seed % 2 == 0;
        double y0 = d.In(150, 166), y1 = d.In(176, 194);
        if (!left) (y0, y1) = (y1, y0);
        (double X, double Y)[] line = Jag(d, (-8, y0), (200, y1), 15).ToArray();
        double Cut(double x)      // 斷口在這個 x 的高度
        {
            for (int i = 0; i + 1 < line.Length; i++) if (line[i].X <= x && line[i + 1].X >= x) return line[i].Y + (line[i + 1].Y - line[i].Y) * (x - line[i].X) / (line[i + 1].X - line[i].X + 1e-9);
            return x < line[0].X ? line[0].Y : line[line.Length - 1].Y;
        }
        for (int i = 1; i < line.Length; i++) if (line[i].X <= line[i - 1].X) line[i].X = line[i - 1].X + .01;      // 不能往回折
        var o = new Relief(r.W, r.H);
        int F = Relief.Fine;
        foreach (bool top in new[] { true, false })
        {
            double a = (top ? -.085 : .07) * (left ? 1 : -1), px = 96, py = top ? 100 : 232, dx = (top ? -2.5 : 2.5) * (left ? 1 : -1), dy = top ? -2 : 3, k = .95, c = Math.Cos(a), n = Math.Sin(a);
            o.Each((i, x, y) =>
            {
                double u = (x - px - dx) / k, v = (y - py - dy) / k, sx = u * c + v * n + px, sy = -u * n + v * c + py;
                if (sx < 0 || sy < 0 || sx >= r.W || sy >= r.H) return;
                int j = (int)(sy * F) * r.Nw + (int)(sx * F);
                double fx = Math.Max(0, Math.Min(r.Nw - 1.001, sx * F - .5)), fy = Math.Max(0, Math.Min(r.Nh - 1.001, sy * F - .5)); int bx = (int)fx, by = (int)fy, q0 = by * r.Nw + bx; fx -= bx; fy -= by;
                double flat = Relief.Mix(Relief.Mix(r.Z[q0], r.Z[q0 + 1], fx), Relief.Mix(r.Z[q0 + r.Nw], r.Z[q0 + r.Nw + 1], fx), fy);
                if (r.A[j] <= 0) return;
                double e = (top ? 1 : -1) * (Cut(sx) - sy) - 1.2 + 1.6 * (Relief.Noise(sx * .45, sy * .45, seed + 30) - .5);
                if (e <= 0) return;
                double b = Relief.Smooth(5, 0, e);
                o.A[i] = Math.Max(o.A[i], r.A[j] * (float)Relief.Smooth(0, .7, e));
                o.Z[i] = (float)flat - (float)(b * 5 + b * 2.4 * (Relief.Noise(sx * .5, sy * .5, seed + 31) - .5));
                o.Gold[i] = b > .1 ? 0 : r.Gold[j]; o.Paint[i] = b > .1 ? 0 : r.Paint[j]; o.Skin[i] = r.Skin[j] * (float)(1 - b); o.Tint[i] = r.Tint[j]; o.Dirt[i] = r.Dirt[j] + .1f;
                o.Raw[i] = Math.Max(r.Raw[j], (float)Relief.Smooth(5, 3.4, e));
                V3 q = r.N[j]; o.N[i] = new V3(q.X * c + q.Y * n, -q.X * n + q.Y * c, q.Z);
            });
        }
        return o;
    }
}
