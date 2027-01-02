using System;
using System.Collections.Generic;
using System.IO;

/// <summary>讀 TrueType 字型的外框，算出每個取樣點離筆畫邊緣多遠（裡面是正的），寫字、錯金用。</summary>
internal sealed class Glyph
{
    /// <summary>佑字墨日（Yuji Boku），毛筆寫的，OFL 授權。沒有的話從 Google Fonts 抓，存在暫存資料夾。</summary>
    public static Glyph Boku()
    {
        string path = Path.Combine(Path.GetTempPath(), "YujiBoku-Regular.ttf");
        if (!File.Exists(path))
        {
            using var web = new System.Net.Http.HttpClient();
            File.WriteAllBytes(path, web.GetByteArrayAsync("https://raw.githubusercontent.com/google/fonts/main/ofl/yujiboku/YujiBoku-Regular.ttf").Result);
        }
        return new Glyph(path);
    }

    /// <summary>這套字型沒有的字，用別的字的筆畫拼。Rings 是第幾圈外框，空的就是全部；K 是縮放，再移動 X、Y（一個字高是 1，y 向上）。</summary>
    private struct Part { public char From; public int[] Rings; public double K, X, Y; }

    private static readonly Dictionary<char, Part[]> made = new Dictionary<char, Part[]>
    {
        ['說'] = new[] { new Part { From = '説', K = 1 } },
        ['廄'] = new[] { new Part { From = '廏', K = 1 } },
        ['臏'] = new[] { new Part { From = '胸', Rings = new[] { 0, 3, 4 }, K = 1 }, new Part { From = '繽', Rings = new[] { 0, 2, 3, 7, 8 }, K = 1, X = .03 } },
        ['龐'] = new[] { new Part { From = '店', Rings = new[] { 1 }, K = 1 }, new Part { From = '龍', K = .73, X = .26, Y = -.015 } },
    };

    private readonly byte[] b;
    private readonly Dictionary<string, int> table = new Dictionary<string, int>();
    private readonly bool wide;
    private readonly int em;

    public Glyph(string path)
    {
        b = File.ReadAllBytes(path);
        for (int i = 0, n = U2(4); i < n; i++) table[System.Text.Encoding.ASCII.GetString(b, 12 + i * 16, 4)] = (int)U4(12 + i * 16 + 8);
        em = U2(table["head"] + 18);
        wide = U2(table["head"] + 50) == 1;
    }

    private int U2(int o) => b[o] << 8 | b[o + 1];
    private int S2(int o) => (short)U2(o);
    private uint U4(int o) => (uint)(U2(o) << 16 | U2(o + 2));

    private int Index(int c)
    {
        int cmap = table["cmap"];
        for (int i = 0, n = U2(cmap + 2); i < n; i++)
        {
            int s = cmap + (int)U4(cmap + 4 + i * 8 + 4), kind = U2(s);
            if (kind == 12)
                for (int g = 0, m = (int)U4(s + 12); g < m; g++)
                {
                    uint from = U4(s + 16 + g * 12), to = U4(s + 20 + g * 12);
                    if (c >= from && c <= to) return (int)(U4(s + 24 + g * 12) + (c - from));
                }
            if (kind != 4) continue;
            int seg = U2(s + 6) / 2;
            for (int g = 0; g < seg; g++)
            {
                int end = U2(s + 14 + g * 2), start = U2(s + 16 + (seg + g) * 2), delta = U2(s + 16 + (2 * seg + g) * 2), at = s + 16 + (3 * seg + g) * 2, off = U2(at);
                if (c < start || c > end) continue;
                int id = off == 0 ? c + delta & 0xffff : U2(at + off + (c - start) * 2);
                return off != 0 && id != 0 ? id + delta & 0xffff : id;
            }
        }
        return 0;
    }

    /// <summary>外框的線段，一圈一串，單位是 em，y 向上。</summary>
    private void Outline(int id, double ax, double ay, double k, List<List<(double X0, double Y0, double X1, double Y1)>> all)
    {
        int loca = table["loca"], from = wide ? (int)U4(loca + id * 4) : U2(loca + id * 2) * 2, to = wide ? (int)U4(loca + id * 4 + 4) : U2(loca + id * 2 + 2) * 2;
        if (from == to) return;
        int g = table["glyf"] + from, rings = S2(g), p = g + 10;
        if (rings < 0)
        {
            for (int flag = 0x20; (flag & 0x20) != 0;)
            {
                flag = U2(p); int part = U2(p + 2); p += 4;
                double dx, dy;
                if ((flag & 1) != 0) { dx = S2(p); dy = S2(p + 2); p += 4; } else { dx = (sbyte)b[p]; dy = (sbyte)b[p + 1]; p += 2; }
                if ((flag & 8) != 0) p += 2; else if ((flag & 0x40) != 0) p += 4; else if ((flag & 0x80) != 0) p += 8;
                Outline(part, ax + dx * k, ay + dy * k, k, all);
            }
            return;
        }
        var ends = new int[rings];
        for (int i = 0; i < rings; i++) ends[i] = U2(p + i * 2);
        int count = ends[rings - 1] + 1;
        p += rings * 2; p += 2 + U2(p);
        var flags = new byte[count];
        for (int i = 0; i < count;) { byte f = b[p++]; flags[i++] = f; if ((f & 8) != 0) for (int r = b[p++]; r > 0; r--) flags[i++] = f; }
        var x = new double[count]; var y = new double[count];
        int v = 0;
        for (int i = 0; i < count; i++) { if ((flags[i] & 2) != 0) v += (flags[i] & 16) != 0 ? b[p++] : -b[p++]; else if ((flags[i] & 16) == 0) { v += S2(p); p += 2; } x[i] = ax + v * k; }
        v = 0;
        for (int i = 0; i < count; i++) { if ((flags[i] & 4) != 0) v += (flags[i] & 32) != 0 ? b[p++] : -b[p++]; else if ((flags[i] & 32) == 0) { v += S2(p); p += 2; } y[i] = ay + v * k; }
        for (int r = 0, s = 0; r < rings; s = ends[r++] + 1)
        {
            int n = ends[r] - s + 1;
            var o = new List<(double X0, double Y0, double X1, double Y1)>();
            all.Add(o);
            if (n < 2) continue;
            var q = new List<(double X, double Y, bool On)>();
            for (int i = 0; i < n; i++)      // 兩個控制點中間補一個線上的點
            {
                int a = s + i, c = s + (i + 1) % n;
                q.Add((x[a], y[a], (flags[a] & 1) != 0));
                if ((flags[a] & 1) == 0 && (flags[c] & 1) == 0) q.Add(((x[a] + x[c]) / 2, (y[a] + y[c]) / 2, true));
            }
            int first = q.FindIndex(e => e.On);
            (double X, double Y) at = (q[first].X, q[first].Y);
            for (int i = 1; i <= q.Count; i++)
            {
                var e = q[(first + i) % q.Count];
                if (e.On) { o.Add((at.X, at.Y, e.X, e.Y)); at = (e.X, e.Y); continue; }
                var z = q[(first + ++i) % q.Count];
                for (int t = 1; t <= 8; t++)
                {
                    double w = t / 8.0, m = 1 - w, nx = m * m * at.X + 2 * m * w * e.X + w * w * z.X, ny = m * m * at.Y + 2 * m * w * e.Y + w * w * z.Y, pw = (t - 1) / 8.0, pm = 1 - pw;
                    o.Add((pm * pm * at.X + 2 * pm * pw * e.X + pw * pw * z.X, pm * pm * at.Y + 2 * pm * pw * e.Y + pw * pw * z.Y, nx, ny));
                }
                at = (z.X, z.Y);
            }
        }
    }

    private List<(double X0, double Y0, double X1, double Y1)> Lines(char ch)
    {
        var l = new List<(double X0, double Y0, double X1, double Y1)>();
        foreach (Part p in made.TryGetValue(ch, out Part[] parts) ? parts : new[] { new Part { From = ch, K = 1 } })
        {
            int id = Index(p.From);
            if (id == 0) throw new ArgumentException($"字型裡沒有「{p.From}」");
            var rings = new List<List<(double X0, double Y0, double X1, double Y1)>>();
            Outline(id, 0, 0, 1.0 / em, rings);
            for (int r = 0; r < rings.Count; r++)
                if (p.Rings == null || Array.IndexOf(p.Rings, r) >= 0) foreach (var e in rings[r]) l.Add((e.X0 * p.K + p.X, e.Y0 * p.K + p.Y, e.X1 * p.K + p.X, e.Y1 * p.K + p.Y));
        }
        return l;
    }

    /// <summary>把一個字畫成 w × h 的距離圖，字的外框置中、最長邊佔 fill。回傳離邊緣多少格，裡面是正的。</summary>
    public float[] Draw(char ch, int w, int h, double fill = 1)
    {
        var l = Lines(ch);
        double x0 = 9, x1 = -9, y0 = 9, y1 = -9;
        foreach (var e in l) { x0 = Math.Min(x0, e.X0); x1 = Math.Max(x1, e.X0); y0 = Math.Min(y0, e.Y0); y1 = Math.Max(y1, e.Y0); }
        return Raster(l, w, h, fill * Math.Min(w / (x1 - x0), h / (y1 - y0)), (x0 + x1) / 2, (y0 + y1) / 2);
    }

    /// <summary>照字型原來的位置畫在 n × n 的格子裡，一個字高 size 格。排成一行時用這個，大小字的重心才對。</summary>
    public float[] Set(char ch, int n, double size) => Raster(Lines(ch), n, n, size, .5, .436);

    private static float[] Raster(List<(double X0, double Y0, double X1, double Y1)> l, int w, int h, double k, double cx, double cy)
    {
        var on = new bool[w * h];
        for (int y = 0; y < h; y++)
        {
            double v = cy - (y + .5 - h / 2.0) / k;
            var cross = new List<(double X, int Way)>();
            foreach (var e in l) if (e.Y0 <= v != e.Y1 <= v) cross.Add((((v - e.Y0) / (e.Y1 - e.Y0) * (e.X1 - e.X0) + e.X0 - cx) * k + w / 2.0, e.Y1 > e.Y0 ? 1 : -1));
            cross.Sort((a, c) => a.X.CompareTo(c.X));
            int wind = 0, at = 0;
            for (int x = 0; x < w; x++) { while (at < cross.Count && cross[at].X <= x + .5) wind += cross[at++].Way; on[y * w + x] = wind != 0; }
        }
        float[] inside = Far(on, w, h, false), outside = Far(on, w, h, true);
        for (int i = 0; i < inside.Length; i++) inside[i] = on[i] ? inside[i] - .5f : .5f - outside[i];
        return inside;
    }

    /// <summary>每一格到最近的「值等於 to」的格子多遠。</summary>
    public static float[] Far(bool[] on, int w, int h, bool to)
    {
        const double big = 1e12;
        var d = new double[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = on[i] == to ? 0 : big;
        void Pass(int n, int start, int step)
        {
            var f = new double[n]; var v = new int[n]; var z = new double[n + 1];
            for (int i = 0; i < n; i++) f[i] = d[start + i * step];
            int k = 0; z[0] = -big; z[1] = big;
            for (int q = 1; q < n; q++)
            {
                double s;
                do { int r = v[k]; s = (f[q] + (double)q * q - f[r] - (double)r * r) / (2.0 * q - 2.0 * r); } while (s <= z[k] && --k >= 0);
                k++; v[k] = q; z[k] = s; z[k + 1] = big;
            }
            for (int q = 0, j = 0; q < n; q++) { while (z[j + 1] < q) j++; d[start + q * step] = Math.Min(big, (q - v[j]) * (double)(q - v[j]) + f[v[j]]); }
        }
        for (int x = 0; x < w; x++) Pass(h, x, w);
        for (int y = 0; y < h; y++) Pass(w, y * w, 1);
        var o = new float[d.Length];
        for (int i = 0; i < o.Length; i++) o[i] = (float)Math.Sqrt(d[i]);
        return o;
    }
}
