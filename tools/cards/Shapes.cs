using System;
using System.Collections.Generic;

/// <summary>平面圖形的距離：裡面是負的，單位是座標的單位。</summary>
internal static class Shapes
{
    public static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

    /// <summary>點列（封閉）繞成平滑的曲線。</summary>
    public static (double X, double Y)[] Curve((double X, double Y)[] p, bool closed, int per = 10)
    {
        var o = new List<(double, double)>();
        int n = p.Length;
        (double X, double Y) At(int i) => closed ? p[(i % n + n) % n] : p[Math.Max(0, Math.Min(n - 1, i))];
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            (double X, double Y) a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            for (int k = 0; k < per; k++)
            {
                double t = k / (double)per, u = t * t, v = u * t;
                double F(double w, double x, double y, double z) => .5 * (2 * x + (y - w) * t + (2 * w - 5 * x + 4 * y - z) * u + (3 * x - w - 3 * y + z) * v);
                o.Add((F(a.X, b.X, c.X, d.X), F(a.Y, b.Y, c.Y, d.Y)));
            }
        }
        if (!closed) o.Add(p[n - 1]);
        return o.ToArray();
    }

    /// <summary>到折線最近的距離，和那一點在全長的哪裡（0 到 1）。</summary>
    public static double Line((double X, double Y)[] p, double x, double y, bool closed, out double along)
    {
        double best = 1e18; along = 0;
        int n = p.Length, m = closed ? n : n - 1;
        for (int i = 0; i < m; i++)
        {
            (double ax, double ay) = p[i]; (double bx, double by) = p[(i + 1) % n];
            double vx = bx - ax, vy = by - ay, t = Math.Max(0, Math.Min(1, ((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy + 1e-12))), dx = x - ax - vx * t, dy = y - ay - vy * t, d = dx * dx + dy * dy;
            if (d < best) { best = d; along = (i + t) / m; }
        }
        return Math.Sqrt(best);
    }

    public static bool Inside((double X, double Y)[] p, double x, double y)
    {
        bool on = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            if (p[i].Y > y != p[j].Y > y && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) on = !on;
        return on;
    }

    public static double Area((double X, double Y)[] p, double x, double y) { double d = Line(p, x, y, true, out _); return Inside(p, x, y) ? -d : d; }

    public static double Box(double x, double y, double cx, double cy, double hw, double hh, double r)
    {
        double qx = Math.Abs(x - cx) - hw + r, qy = Math.Abs(y - cy) - hh + r;
        return Hyp(Math.Max(qx, 0), Math.Max(qy, 0)) + Math.Min(0, Math.Max(qx, qy)) - r;
    }
}
