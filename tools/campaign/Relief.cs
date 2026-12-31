using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

/// <summary>
/// 算大地圖的立體地形，存成 Assets/Resources/Art/realm.bytes，遊戲裡直接讀。
/// 山照 Atlas 的山脊、丘陵和河道長出來，再用水滴沖刷出稜線和沖溝。只跟畫面有關，走不走得過去仍看 Terrain。
/// </summary>
internal sealed class Relief
{
    /// <summary>一格幾公里；高度也用公里當單位，但山刻意拉高約十倍，遠看才有起伏。</summary>
    public const double Step = 2;
    public readonly int W, H;
    public readonly float[] High;
    /// <summary>樹林、農田、乾旱、路各佔多少，0 到 1。Flow 是離水多近，只在算的時候用。</summary>
    public readonly float[] Wood, Farm, Dry, Way, Flow;

    private readonly Terrain t = Terrain.Shared;

    /// <summary>只是好看的支流，走得過去。</summary>
    private static readonly (double, double)[][] Streams =
    {
        new[] { (104.3, 35), (105.7, 34.6), (107.2, 34.35), (108.7, 34.42), (109.9, 34.65), (110.4, 34.65) },      // 渭
        new[] { (112.1, 38.7), (112.4, 37.8), (111.8, 36.9), (111.45, 36), (111.1, 35.6), (110.5, 35.4) },          // 汾
        new[] { (107.4, 36.6), (107.9, 35.4), (108.9, 34.5) },                                                    // 涇
        new[] { (110.6, 34), (111.7, 34.4), (112.7, 34.65), (113.1, 34.85) },                                     // 洛
        new[] { (111.6, 26.9), (112.6, 27.7), (112.9, 28.4), (112.9, 29.3) },                                     // 湘
        new[] { (115, 27), (115.8, 28.6), (116.1, 29.7) },                                                       // 贛
        new[] { (113.2, 34.4), (114.6, 33.9), (115.7, 33), (116.6, 32.6) },                                       // 潁
        new[] { (117.4, 35.6), (117, 34.9), (117.8, 34), (118.6, 33.4) },                                         // 泗
        new[] { (113, 39.6), (114.6, 40), (115.8, 40.2), (116.6, 39.6), (117.3, 39.1) },                          // 桑乾
        new[] { (104.3, 32.6), (105.6, 31.9), (106.3, 30.4), (106.6, 29.6) },                                     // 嘉陵
    };

    private struct Wet { public double X0, Z0, X1, Z1, Wide; }

    public Relief()
    {
        W = (int)(t.W * Terrain.Cell / Step) + 1; H = (int)(t.H * Terrain.Cell / Step) + 1;
        High = new float[W * H]; Wood = new float[W * H]; Farm = new float[W * H]; Dry = new float[W * H]; Way = new float[W * H]; Flow = new float[W * H];
        var ridges = Atlas.Ridges.Select(r => (r.Half, Line: r.Line.Select(q => Atlas.Km(q.Lon, q.Lat)).ToArray())).ToArray();
        var hills = Atlas.Hills.Select(h => (At: Atlas.Km(h.Lon, h.Lat), h.R)).ToArray();
        var wets = new List<Wet>();
        void River((double, double)[] line, double wide)
        {
            (double X, double Z)[] p = Smooth(line.Select(q => Atlas.Km(q.Item1, q.Item2)).ToArray());
            for (int i = 1; i < p.Length; i++) wets.Add(new Wet { X0 = p[i - 1].X, Z0 = p[i - 1].Z, X1 = p[i].X, Z1 = p[i].Z, Wide = wide });
        }
        foreach (var r in Atlas.Rivers) River(r, 3.4);
        foreach (var r in Streams) River(r, 1.5);
        var roads = Atlas.Roads.Select(r => (A: Atlas.Places[r.A], B: Atlas.Places[r.B])).ToArray();
        (double X, double Z)[] sea = Atlas.Sea.Select(q => Atlas.Km(q.Lon, q.Lat)).ToArray(), shore = Atlas.Liaodong.Select(q => Atlas.Km(q.Lon, q.Lat)).ToArray();

        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                double x = i * Step, z = j * Step;
                // 座標先扭一扭，山脈和海岸才不會是直直的一條
                double wx = x + 11 * Noise(x * .021, z * .021, 1) + 4 * Noise(x * .07, z * .07, 2), wz = z + 11 * Noise(x * .021, z * .021, 3) + 4 * Noise(x * .07, z * .07, 4);
                double peak = 0;
                foreach (var r in ridges) { double d = Near(r.Line, wx, wz); if (d < r.Half * 5) { double k = 1 - d / (r.Half * 5); peak = Math.Max(peak, (.45 * k * k + .55 * Ease(1 - d / (r.Half * 2.4))) * (.72 + r.Half / 50)); } }
                double hill = 0;
                foreach (var h in hills) { double d = M.Hyp(wx - h.At.X, wz - h.At.Z) / (h.R * 1.15); if (d < 1) hill = Math.Max(hill, Ease(Math.Min(1, (1 - d) * 2.2))); }
                double west = Ease(M.Clamp((260 - x) / 260, 0, 1)), loess = Bump(x, z, 108.6, 36.6, 330) + .7 * Bump(x, z, 112, 37.4, 230);
                double high = .8 + .5 * Fbm(x * .02, z * .02, 5, 7) + 2.2 * Math.Min(1, loess) + 3 * west;
                high += hill * (1.2 + 5.2 * Ridged(x * .031, z * .031, 5, 11));
                high += peak * (3 + 27 * (.65 * Ridged(wx * .024, wz * .024, 6, 17) + .35 * Ridged(x * .062, z * .062, 5, 19)));
                high += .9 * Math.Max(0, Fbm(x * .035, z * .035, 5, 37) + .1) * (1 + 1.2 * west);      // 平原上的緩坡
                high += Math.Min(1, loess) * 1.6 * Ridged(x * .06, z * .06, 4, 23);      // 黃土高原的溝壑
                // 路壓過的山口：兩山之間的低口
                double road = 1e9, sx = x + 4 * Noise(x * .035, z * .035, 71) + 2 * Noise(x * .09, z * .09, 72), sz = z + 4 * Noise(x * .035, z * .035, 73) + 2 * Noise(x * .09, z * .09, 74);
                foreach (var r in roads) { double d = Segment(sx, sz, r.A.X, r.A.Z, r.B.X, r.B.Z); if (d < road) road = d; }
                double gap = Ease(M.Clamp((road - 3) / 15, 0, 1));
                high = Math.Min(high, 1.3 + west + loess * .8 + .25 * Fbm(x * .05, z * .05, 3, 29) + (high - 1.3) * gap);
                foreach (Place p in Atlas.Places) { double d = M.Hyp(x - p.X, z - p.Z); if (p.Town && d < 26) high = M.Mix(1.2 + west + loess * .8, high, Ease(M.Clamp((d - 7) / 19, 0, 1))); }
                // 海岸
                double coast = Shore(sea, shore, wx * .5 + x * .5, wz * .5 + z * .5);
                high = coast > 0 ? high * M.Clamp(coast / 26, .25, 1) + .12 : M.Clamp(coast * .16, -4, -.12);
                High[j * W + i] = (float)high;
            }
        });
        Erode(900000);
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                int c = j * W + i;
                double x = i * Step, z = j * Step, mx = x + 5 * Noise(x * .045, z * .045, 41) + 2 * Noise(x * .13, z * .13, 43), mz = z + 5 * Noise(x * .045, z * .045, 42) + 2 * Noise(x * .13, z * .13, 44);
                double dry = 0;      // 城的周圍不讓河淹到
                foreach (Place p in Atlas.Places) if (p.Town) dry = Math.Max(dry, Ease((9 - M.Hyp(x - p.X, z - p.Z)) / 4));
                float land = High[c];
                foreach (Wet r in wets)
                {
                    if (Math.Min(r.X0, r.X1) - 40 > mx || Math.Max(r.X0, r.X1) + 40 < mx || Math.Min(r.Z0, r.Z1) - 40 > mz || Math.Max(r.Z0, r.Z1) + 40 < mz) continue;
                    double d = Segment(mx, mz, r.X0, r.Z0, r.X1, r.Z1), w = r.Wide;
                    // 河床在水面下，兩岸慢慢升上去；山裡是峽谷
                    double cap = d < w ? -.9 * (1 - d / w * .85) : .1 + (d - w) * (.045 + .012 * (d - w));
                    if (cap < High[c]) High[c] = (float)cap;
                    if (d < w * 5) Flow[c] = Math.Max(Flow[c], (float)(1 - d / (w * 5)));
                }
                High[c] = (float)M.Mix(High[c], Math.Max(High[c], Math.Min(land, .7)), dry);
            }
        });
        Cover();
    }

    /// <summary>樹林、農田和乾旱的分佈。</summary>
    private void Cover()
    {
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                int c = j * W + i;
                double x = i * Step, z = j * Step, slope = Slope(i, j), h = High[c];
                double jag = Terrain.Cell * .9, wood = 0;
                for (int k = 0; k < 6; k++) { double a = k * Math.PI / 3 + Noise(x * .2, z * .2, 50) * 3; int at = t.At(Math.Max(0, x + jag * Math.Cos(a)), Math.Max(0, z + jag * Math.Sin(a))); if (t.Wood[at]) wood += 1 / 6.0; }
                wood = M.Clamp(wood * 1.5 + .9 * Fbm(x * .09, z * .09, 4, 53) - .35, 0, 1);
                wood = Math.Max(wood, M.Clamp((Fbm(x * .06, z * .06, 4, 57) - .27) * 2.2, 0, .55));      // 別處零星的小樹叢
                double road = 1e9, sx = x + 4 * Noise(x * .035, z * .035, 71) + 2 * Noise(x * .09, z * .09, 72), sz = z + 4 * Noise(x * .035, z * .035, 73) + 2 * Noise(x * .09, z * .09, 74);
                foreach (var r in Atlas.Roads) road = Math.Min(road, Segment(sx, sz, Atlas.Places[r.A].X, Atlas.Places[r.A].Z, Atlas.Places[r.B].X, Atlas.Places[r.B].Z));
                double farm = 0; foreach (Place p in Atlas.Places) if (p.Town) farm = Math.Max(farm, 1 - M.Hyp(x - p.X, z - p.Z) / (p.Kind == PlaceKind.Capital ? 95 : 68));
                farm = Math.Max(farm, Flow[c] * .5);
                farm = M.Clamp(farm * 1.5 + 1.1 * Fbm(x * .05, z * .05, 4, 59), 0, 1) * M.Clamp(1 - slope * 2.6, 0, 1) * M.Clamp(1 - (h - 3) / 3, 0, 1);
                Way[c] = (float)M.Clamp(1 - road / 3.2, 0, 1);
                if (h < .15 || road < 1.6) wood = 0;
                Wood[c] = (float)(wood * M.Clamp(2.4 - slope * 1.2, 0, 1) * M.Clamp((17 - h) / 5, 0, 1));
                Farm[c] = (float)(h < .12 ? 0 : farm * (1 - Wood[c]));
                (double lon, double lat) = (Atlas.West + x / 90.93, Atlas.North - z / 111);
                Dry[c] = (float)M.Clamp((lat - 33.2) / 6 + (111 - lon) / 13 + .25 * Fbm(x * .012, z * .012, 3, 61), 0, 1);
            }
    }

    private double Slope(int i, int j)
    {
        int l = Math.Max(0, i - 1), r = Math.Min(W - 1, i + 1), u = Math.Max(0, j - 1), d = Math.Min(H - 1, j + 1);
        return M.Hyp((High[j * W + r] - High[j * W + l]) / ((r - l) * Step), (High[d * W + i] - High[u * W + i]) / ((d - u) * Step));
    }

    /// <summary>一滴一滴的水往低處流，陡的地方帶走土，緩的地方放下。山才會有稜線和沖溝。</summary>
    private void Erode(int drops)
    {
        var d = new Dice(350);
        const double keep = .08, capacity = 3.2, pick = .32, drop = .28, dry = .018;
        for (int n = 0; n < drops; n++)
        {
            double x = 1 + d.Next() * (W - 3), z = 1 + d.Next() * (H - 3), dx = 0, dz = 0, speed = 1, water = 1, load = 0;
            if (High[(int)z * W + (int)x] < 1.6 && d.Next() < .8) continue;
            for (int life = 0; life < 46; life++)
            {
                int i = (int)x, j = (int)z, c = j * W + i;
                double u = x - i, v = z - j, a = High[c], b = High[c + 1], e = High[c + W], f = High[c + W + 1];
                double gx = (b - a) * (1 - v) + (f - e) * v, gz = (e - a) * (1 - u) + (f - b) * u, old = (a * (1 - u) + b * u) * (1 - v) + (e * (1 - u) + f * u) * v;
                dx = dx * keep - gx * (1 - keep); dz = dz * keep - gz * (1 - keep);
                double len = M.Hyp(dx, dz);
                if (len < 1e-6) break;
                dx /= len; dz /= len; x += dx; z += dz;
                if (x < 1 || z < 1 || x >= W - 2 || z >= H - 2) break;
                int i2 = (int)x, j2 = (int)z, c2 = j2 * W + i2;
                double u2 = x - i2, v2 = z - j2, now = (High[c2] * (1 - u2) + High[c2 + 1] * u2) * (1 - v2) + (High[c2 + W] * (1 - u2) + High[c2 + W + 1] * u2) * v2, fall = now - old;
                if (now < .1) break;
                double room = Math.Max(-fall, .01) * speed * water * capacity, move;
                if (load > room || fall > 0) { move = fall > 0 ? Math.Min(fall, load) : (load - room) * drop; load -= move; }
                else { move = -Math.Min((room - load) * pick, -fall * .5); load -= move; }
                High[c] += (float)(move * (1 - u) * (1 - v)); High[c + 1] += (float)(move * u * (1 - v)); High[c + W] += (float)(move * (1 - u) * v); High[c + W + 1] += (float)(move * u * v);
                speed = Math.Sqrt(Math.Max(.01, speed * speed - fall * .6)); water *= 1 - dry;
            }
        }
    }

    /// <summary>檔案：寬、高（各兩位元組），接著每點高度（ushort，-6 到 44）、樹林、農田、乾旱、路各一位元組。</summary>
    public void Write(string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write((ushort)W); w.Write((ushort)H);
        foreach (float h in High) w.Write((ushort)Math.Round(M.Clamp((h + 6) / 50, 0, 1) * 65535));
        foreach (float[] m in new[] { Wood, Farm, Dry, Way }) foreach (float v in m) w.Write((byte)Math.Round(M.Clamp(v, 0, 1) * 255));
    }

    /* ---- 數學 ---- */

    private static double Ease(double k) { k = M.Clamp(k, 0, 1); return k * k * (3 - 2 * k); }
    private static double Bump(double x, double z, double lon, double lat, double r) { (double a, double b) = Atlas.Km(lon, lat); return Ease(1 - M.Hyp(x - a, z - b) / r); }

    private static (double X, double Z)[] Smooth((double X, double Z)[] p)
    {
        var o = new List<(double, double)>();
        for (int i = 0; i + 1 < p.Length; i++)
            for (int k = 0; k < 8; k++)
            {
                var a = p[Math.Max(0, i - 1)]; var b = p[i]; var c = p[i + 1]; var d = p[Math.Min(p.Length - 1, i + 2)];
                double u = k / 8.0, u2 = u * u, u3 = u2 * u;
                double Of(double A, double B, double C, double D) => .5 * (2 * B + (C - A) * u + (2 * A - 5 * B + 4 * C - D) * u2 + (3 * B - A - 3 * C + D) * u3);
                o.Add((Of(a.X, b.X, c.X, d.X), Of(a.Z, b.Z, c.Z, d.Z)));
            }
        o.Add(p[p.Length - 1]);
        return o.ToArray();
    }

    private static double Segment(double x, double z, double ax, double az, double bx, double bz)
    {
        double dx = bx - ax, dz = bz - az, k = M.Clamp(((x - ax) * dx + (z - az) * dz) / Math.Max(1e-9, dx * dx + dz * dz), 0, 1);
        return M.Hyp(x - ax - dx * k, z - az - dz * k);
    }

    private static double Near((double X, double Z)[] line, double x, double z)
    {
        double best = 1e9;
        for (int i = 1; i < line.Length; i++) best = Math.Min(best, Segment(x, z, line[i - 1].X, line[i - 1].Z, line[i].X, line[i].Z));
        return best;
    }

    /// <summary>離海岸多遠，陸地是正的。</summary>
    private static double Shore((double X, double Z)[] sea, (double X, double Z)[] land, double x, double z)
    {
        bool In((double X, double Z)[] p) { bool s = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i].Z > z != p[j].Z > z && x < (p[j].X - p[i].X) * (z - p[i].Z) / (p[j].Z - p[i].Z) + p[i].X) s = !s; return s; }
        double d = Math.Min(Near(sea, x, z), Near(land, x, z));
        return In(sea) && !In(land) ? -d : d;
    }

    private static double Hash(int x, int z, int s)
    {
        unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + s * 982451653); h = (h ^ h >> 13) * 1274126177; h ^= h >> 16; return h / 4294967295.0 * 2 - 1; }
    }

    /// <summary>平滑雜訊，-1 到 1。</summary>
    private static double Noise(double x, double z, int s)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
        double u = x - i, v = z - j;
        double G(int a, int b) { double r = Hash(i + a, j + b, s) * Math.PI; return Math.Cos(r) * (u - a) + Math.Sin(r) * (v - b); }
        double p = u * u * u * (u * (u * 6 - 15) + 10), q = v * v * v * (v * (v * 6 - 15) + 10);
        return M.Mix(M.Mix(G(0, 0), G(1, 0), p), M.Mix(G(0, 1), G(1, 1), p), q) * 1.5;
    }

    private static double Fbm(double x, double z, int octaves, int s) { double v = 0, a = .5; for (int i = 0; i < octaves; i++) { v += a * Noise(x, z, s + i); x = x * 2.03 + 17; z = z * 2.03 - 9; a *= .5; } return v; }

    /// <summary>尖稜的雜訊，0 到 1。</summary>
    private static double Ridged(double x, double z, int octaves, int s)
    {
        double v = 0, a = .55, w = 1;
        for (int i = 0; i < octaves; i++) { double n = 1 - Math.Abs(Noise(x, z, s + i)); n *= n * w; w = M.Clamp(n * 1.8, 0, 1); v += a * n; x = x * 2.05 + 31; z = z * 2.05 - 13; a *= .5; }
        return M.Clamp(v, 0, 1);
    }
}
