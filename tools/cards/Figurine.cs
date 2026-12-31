using System;
using System.Linq;
using Zhanguo.Art;

/// <summary>把遊戲裡的士兵模型變成鑄在牌上的青銅浮雕。</summary>
internal static class Figurine
{
    /// <summary>看哪一點、一公尺多少像素、從右前方幾度看、那一點放在牌上哪裡。</summary>
    public struct Shot { public V3 At; public double Scale, Yaw, Pitch, X, Y; }

    public static void Put(Relief r, MeshData m, Shot s, Func<double, double, double> window, double lift, double thick)
    {
        int w = r.Nw, h = r.Nh, F = Relief.Fine;
        var to = new V3(Math.Cos(s.Pitch) * Math.Cos(s.Yaw), Math.Sin(s.Pitch), Math.Cos(s.Pitch) * Math.Sin(s.Yaw));
        V3 right = V3.Cross(new V3(0, 1, 0), to).Normalized, up = V3.Cross(to, right);
        var depth = new double[w * h]; var norm = new V3[w * h]; var own = new Rgb[w * h];
        Array.Fill(depth, double.NegativeInfinity);
        double far = 260 / s.Scale * 2.6;
        (double X, double Y, double D) Flat(V3 p)
        {
            V3 q = p - s.At;
            double d = V3.Dot(q, to), near = far / (far - d) * s.Scale;
            return ((s.X + V3.Dot(q, right) * near) * F, (s.Y - V3.Dot(q, up) * near) * F, d);
        }
        for (int i = 0; i + 2 < m.P.Count; i += 3)
        {
            var a = Flat(m.P[i]); var b = Flat(m.P[i + 1]); var c = Flat(m.P[i + 2]);
            double area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(area) < 1e-9) continue;
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(w - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)) + 1);
            int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(h - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) + 1);
            V3 n0 = m.N[i].Normalized, n1 = m.N[i + 1].Normalized, n2 = m.N[i + 2].Normalized;
            if (V3.Dot(n0, to) < -.05) continue;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + .5, py = y + .5, u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area, v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area, q = 1 - u - v;
                    if (u < 0 || v < 0 || q < 0) continue;
                    double d = a.D * u + b.D * v + c.D * q;
                    int at = y * w + x;
                    if (d <= depth[at]) continue;
                    V3 n = (n0 * u + n1 * v + n2 * q).Normalized;
                    depth[at] = d; norm[at] = new V3(V3.Dot(n, right), V3.Dot(n, up), Math.Max(.05, V3.Dot(n, to))); own[at] = m.C[i];
                }
        }
        // 低多邊形的面太碎，附近同一層的法線平均一下，看起來才像鑄出來的
        var soft = new V3[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int at = y * w + x;
                if (double.IsNegativeInfinity(depth[at])) continue;
                var sum = new V3(0, 0, 0);
                for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++)
                    {
                        int xx = x + i, yy = y + j, k = yy * w + xx;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || Math.Abs(depth[k] - depth[at]) > .05) continue;
                        sum = sum + norm[k];
                    }
                soft[at] = sum.Normalized;
            }
        norm = soft;
        // 劍、戈、矛這些細的東西常常側著背光，糊成一條黑線：讓它們的面轉向光，才看得出拿著什麼
        float[] full = Relief.Blur(depth.Select(d => double.IsNegativeInfinity(d) ? 0f : 1f).ToArray(), w, h, F * 2);
        var glint = new V3(-.42, .5, .76);
        for (int i = 0; i < norm.Length; i++)
            if (!double.IsNegativeInfinity(depth[i])) norm[i] = (norm[i] + glint * (2.2 * Relief.Smooth(.62, .4, full[i]))).Normalized;
        double min = double.MaxValue, max = double.MinValue;
        foreach (double d in depth) if (!double.IsNegativeInfinity(d)) { min = Math.Min(min, d); max = Math.Max(max, d); }
        r.Each((i, x, y) =>
        {
            if (double.IsNegativeInfinity(depth[i])) return;
            double keep = window(x, y);
            if (keep <= 0) return;
            double k = (depth[i] - min) / Math.Max(.01, max - min);
            float z = (float)(lift + 2 + thick * k);
            if (z < r.Z[i]) return;
            r.Z[i] = z; r.N[i] = norm[i]; r.Skin[i] = (float)keep; r.Tint[i] = own[i]; r.Gold[i] = 0; r.Paint[i] = 0; r.A[i] = 1;
        });
    }
}
