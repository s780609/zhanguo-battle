using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

/// <summary>
/// 算大地圖的立體地形，存成 Assets/Resources/Art/realm.bytes，遊戲裡直接讀。
/// 哪裡抬得快照 Atlas 的山脊和丘陵，水往哪裡流照河道和海岸，山谷和稜線由 Uplift 切出來。只跟畫面有關，走不走得過去仍看 Terrain。
/// </summary>
internal sealed class Relief
{
    /// <summary>一格幾公里；高度也用公里當單位，但山刻意拉高約十倍，遠看才有起伏。</summary>
    public const double Step = 1;
    public readonly int W, H;
    public readonly float[] High;
    /// <summary>樹林、農田、乾旱、路、多濕，0 到 1，一格兩個點。Flow 是離水多近，只在算的時候用。</summary>
    public readonly float[] Wood, Farm, Dry, Way, Damp, Flow;
    private readonly int cw, ch;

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

    /// <summary>河不是筆直的，左右彎來彎去。函谷關在黃河南岸，河到那一帶往北讓開，關才不會立在水裡。</summary>
    private static (double X, double Z) Stray(double x, double z)
    {
        double near = M.Hyp(x - Gate.X, z - Gate.Z) / 17;
        return (x + 5 * Noise(x * .045, z * .045, 41) + 2 * Noise(x * .13, z * .13, 43), z + 5 * Noise(x * .045, z * .045, 42) + 2 * Noise(x * .13, z * .13, 44) + 9 * Math.Exp(-near * near));
    }
    private static readonly Place Gate = Atlas.Of("函谷");

    public Relief()
    {
        W = (int)(t.W * Terrain.Cell / Step) + 1; H = (int)(t.H * Terrain.Cell / Step) + 1;
        cw = (W + 1) / 2; ch = (H + 1) / 2;
        High = new float[W * H]; Flow = new float[W * H]; Wood = new float[cw * ch]; Farm = new float[cw * ch]; Dry = new float[cw * ch]; Way = new float[cw * ch]; Damp = new float[cw * ch];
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

        // 座標先扭一扭，山脈和海岸才不會是直直的一條；海岸再加幾層小的，才有海灣和岬角
        (double X, double Z) Warp(double x, double z) => (x + 15 * Noise(x * .017, z * .017, 1) + 6 * Noise(x * .06, z * .06, 2), z + 15 * Noise(x * .017, z * .017, 3) + 6 * Noise(x * .06, z * .06, 4));
        double Coast(double x, double z)
        {
            (double wx, double wz) = Warp(x, z);
            double d = Shore(sea, shore, wx * .5 + x * .5, wz * .5 + z * .5);
            return Math.Abs(d) > 20 ? d : d + 5 * Noise(x * .055, z * .055, 81) + 3 * Noise(x * .13, z * .13, 82) + 1.2 * Noise(x * .31, z * .31, 83);
        }
        // 每一點抬多快、坡多陡、土多軟、是不是水。三種粗細都要算，所以寫成函式
        (float Rise, float Steep, float Soft, float Weak, float Still) Site(double x, double z, double step)
        {
            if (Coast(x, z) <= 0) return (0, 1, 1, 1, 0);
            (double wx, double wz) = Warp(x, z);
            double peak = 0, foot = 0;
            foreach (var r in ridges) { double d = Near(r.Line, wx, wz); foot = Math.Max(foot, Ease(1 - d / (r.Half * 4 + 24))); if (d < r.Half * 5) { double k = 1 - d / (r.Half * 5); peak = Math.Max(peak, (.35 * k * k + .65 * Ease(1 - d / (r.Half * 2.4))) * (.66 + r.Half / 44)); } }
            double hill = 0;
            foreach (var h in hills) { double d = M.Hyp(wx - h.At.X, wz - h.At.Z) / (h.R * 1.15); if (d < 1) hill = Math.Max(hill, Ease(Math.Min(1, (1 - d) * 2.2))); }
            double west = Ease(M.Clamp((260 - x) / 260, 0, 1)), loess = Math.Min(1, Bump(x, z, 108.6, 36.6, 330) + .7 * Bump(x, z, 112, 37.4, 230));
            double big = M.Clamp(.5 + .9 * Fbm(x * .014, z * .014, 3, 17), 0, 1), mid = M.Clamp(.5 + .9 * Fbm(x * .045, z * .045, 3, 23), 0, 1), crest = Ridged(x * .03 + 7, z * .03, 3, 27);
            double rise = .05 + .30 * mid * mid * big + peak * peak * (.6 + 1.6 * big + 4.2 * crest) + peak * .3 + foot * (.18 + 2.1 * big * (.35 + .65 * crest)) + hill * (.22 + 1.5 * big * mid) + loess * (.14 + .8 * mid * mid) + west * .4;
            double weak = Math.Exp(1.3 * Fbm(x * .028, z * .028, 2, 31) + 1.5 * Fbm(x * .085, z * .085, 2, 33));
            // 路經過的地方抬得慢，水自己切出一條谷，就成了山口
            double road = 1e9, sx = x + 4 * Noise(x * .035, z * .035, 71) + 2 * Noise(x * .09, z * .09, 72), sz = z + 4 * Noise(x * .035, z * .035, 73) + 2 * Noise(x * .09, z * .09, 74);
            foreach (var r in roads) { double d = Segment(sx, sz, r.A.X, r.A.Z, r.B.X, r.B.Z); if (d < road) road = d; }
            double free = Ease(M.Clamp((road - 2.5) / 13, 0, 1));
            foreach (Place p in Atlas.Places) if (p.Town) free = Math.Min(free, Ease(M.Clamp((M.Hyp(x - p.X, z - p.Z) - 7) / 19, 0, 1)));
            foreach (var s in Atlas.Sites.Values) free = Math.Min(free, Ease(M.Clamp((M.Hyp(x - s.X, z - s.Z) - 4) / 9, 0, 1)));
            rise = M.Mix(Math.Min(rise, .05), rise, free);
            double water = 1e9; (double mx, double mz) = Stray(x, z);
            foreach (Wet r in wets)
            {
                if (Math.Min(r.X0, r.X1) - 20 > wx || Math.Max(r.X0, r.X1) + 20 < wx || Math.Min(r.Z0, r.Z1) - 20 > wz || Math.Max(r.Z0, r.Z1) + 20 < wz) continue;
                water = Math.Min(water, Segment(mx, mz, r.X0, r.Z0, r.X1, r.Z1) - r.Wide);
            }
            bool edge = x < step || z < step || x > (W - 1) * Step - step || z > (H - 1) * Step - step;
            return ((float)rise, (float)(.3 + .95 * Math.Min(1, peak * 1.2) + .35 * hill), (float)(1 - .85 * Math.Min(1, peak * 1.6)), (float)weak, water < step * .5 ? 0 : edge ? (float)(.8 + 2 * west) : 99);
        }
        Uplift up = null;
        foreach ((double step, int rounds, double dt) in new[] { (8.0, 30, .8), (4, 24, .5), (2, 14, .4), (1, 8, .4) })
        {
            int w = (int)((W - 1) * Step / step) + 1, h = (int)((H - 1) * Step / step) + 1;
            var rise = new float[w * h]; var steep = new float[w * h]; var soft = new float[w * h]; var weak = new float[w * h]; var high = new float[w * h]; var still = new bool[w * h];
            Parallel.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    int c = j * w + i;
                    double x = i * step, z = j * step;
                    float fix;
                    (rise[c], steep[c], soft[c], weak[c], fix) = Site(x, z, step);
                    still[c] = fix < 90;
                    if (still[c]) { high[c] = fix; continue; }
                    if (up == null) { high[c] = .4f + (float)(.35 * Noise(x * .05, z * .05, 90)); continue; }
                    // 水只會往八個方向流，粗格子切出來的溝多半橫平豎直；換到細格子時把座標扭一扭，溝就彎了
                    double k = up.Step, bx = k * (1.1 * Noise(x / k * .21, z / k * .21, 92) + .7 * Noise(x / k * .47, z / k * .47, 93)), bz = k * (1.1 * Noise(x / k * .21, z / k * .21, 94) + .7 * Noise(x / k * .47, z / k * .47, 95));
                    high[c] = Of(up, x + bx, z + bz) + (float)(.05 * Noise(x * .31, z * .31, 91));
                }
            });
            up = new Uplift(w, h, step, high, rise, steep, soft, weak, still);
            up.Age(rounds, dt);
        }
        Parallel.For(0, High.Length, c =>
        {
            double coast = Coast(c % W * Step, c / W * Step);
            High[c] = coast > 0 ? up.High[c] + .15f : (float)Math.Max(-4, coast * .34 - .12);
        });
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                int c = j * W + i;
                double x = i * Step, z = j * Step; (double mx, double mz) = Stray(x, z);
                double dry = 0;      // 城和關的周圍不讓河淹到
                foreach (Place p in Atlas.Places) dry = Math.Max(dry, Ease(((p.Town ? 9 : 5) - M.Hyp(x - p.X, z - p.Z)) / (p.Town ? 4 : 2)));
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
        foreach (var s in Atlas.Sites.Values) Level(s.X, s.Z, 5, 4);
        Cover(up);
    }

    /// <summary>蓋東西的地方墊平一點，也不要泡在水裡：半徑 r 以內最平，再往外 soft 公里接回原來的地面。</summary>
    private void Level(double x, double z, double r, double soft)
    {
        double sum = 0; int n = 0;
        void Each(Action<int, double> f)
        {
            for (int j = Math.Max(0, (int)(z - r - soft)); j <= Math.Min(H - 1, (int)(z + r + soft) + 1); j++)
                for (int i = Math.Max(0, (int)(x - r - soft)); i <= Math.Min(W - 1, (int)(x + r + soft) + 1); i++) f(j * W + i, M.Hyp(i * Step - x, j * Step - z));
        }
        Each((c, d) => { if (d < r) { sum += High[c]; n++; } });
        double flat = Math.Max(.45, sum / n);
        Each((c, d) => High[c] = (float)M.Mix(High[c], M.Mix(flat, Math.Max(.35, High[c]), .35), Ease((r + soft - d) / soft)));
    }

    /// <summary>樹林、農田、乾旱和濕地的分佈。</summary>
    private void Cover(Uplift up)
    {
        Parallel.For(0, ch, j2 =>
        {
            for (int i2 = 0; i2 < cw; i2++)
            {
                int o = j2 * cw + i2, i = i2 * 2, j = j2 * 2, c = j * W + i;
                double x = i * Step, z = j * Step, slope = Slope(i, j), h = High[c];
                (double lon, double lat) = (Atlas.West + x / 90.93, Atlas.North - z / 111);
                double arid = (lat - 33.2) / 6 + (111 - lon) / 13, dry = M.Clamp(arid + .25 * Fbm(x * .012, z * .012, 3, 61), 0, 1);
                // 規則裡的樹林是一格一格的：邊緣扭一扭、往外散開，裡面有疏有密，還有幾塊空地
                double jag = Terrain.Cell * .9, wood = 0, fx = x + 11 * Noise(x * .034, z * .034, 54) + 5 * Noise(x * .09, z * .09, 55), fz = z + 11 * Noise(x * .034, z * .034, 56) + 5 * Noise(x * .09, z * .09, 58);
                for (int k = 0; k < 6; k++) { double a = k * Math.PI / 3 + Noise(x * .2, z * .2, 50) * 3; int at = t.At(Math.Max(0, fx + jag * Math.Cos(a)), Math.Max(0, fz + jag * Math.Sin(a))); if (t.Wood[at]) wood += 1 / 6.0; }
                wood = M.Clamp(wood * 1.3 + 1.9 * Fbm(x * .075, z * .075, 5, 53) - .36, 0, 1);
                wood = Math.Max(wood, M.Clamp((Fbm(x * .06, z * .06, 4, 57) - .27) * 2.2, 0, .55));      // 別處零星的小樹叢
                // 山上：南方和谷裡整片都是，北方只長在背陽的坡和溝裡；太高太陡的地方長不住
                double shade = M.Clamp(.5 - (High[Math.Min(H - 1, j + 2) * W + i] - High[Math.Max(0, j - 2) * W + i]) / (4 * Step) * -.6, 0, 1);
                double green = Ease((h - 2.2) / 3.5) * M.Clamp((1.25 - .55 * dry) - .62 * dry * (1 - shade) + .9 * Fbm(x * .07, z * .07, 4, 63), 0, 1);
                wood = Math.Max(wood, green);
                double road = 1e9, sx = x + 4 * Noise(x * .035, z * .035, 71) + 2 * Noise(x * .09, z * .09, 72), sz = z + 4 * Noise(x * .035, z * .035, 73) + 2 * Noise(x * .09, z * .09, 74);
                foreach (var r in Atlas.Roads) road = Math.Min(road, Segment(sx, sz, Atlas.Places[r.A].X, Atlas.Places[r.A].Z, Atlas.Places[r.B].X, Atlas.Places[r.B].Z));
                double farm = 0; foreach (Place p in Atlas.Places) if (p.Town) farm = Math.Max(farm, 1 - M.Hyp(x - p.X, z - p.Z) / (p.Kind == PlaceKind.Capital ? 95 : 68));
                farm = Math.Max(farm, Flow[c] * .5);
                farm = M.Clamp(farm * 1.5 + 1.1 * Fbm(x * .05, z * .05, 4, 59), 0, 1) * M.Clamp(1 - slope * 2.6, 0, 1) * M.Clamp(1 - (h - 3) / 3, 0, 1) * (1 - Ease((arid - .95) / .35));      // 西北是牧人的草原，沒有田
                double yard = 0; foreach (Place p in Atlas.Places) if (p.Town) yard = Math.Max(yard, M.Clamp(((p.Kind == PlaceKind.Capital ? 8.2 : 6.2) - M.Hyp(x - p.X, z - p.Z)) / 3.4, 0, 1));
                Way[o] = (float)Math.Max(M.Clamp(1 - road / 3.2, 0, 1), yard * .9);
                if (h < .15 || road < 1.6) wood = 0;
                Wood[o] = (float)(wood * M.Clamp(3.3 - slope * 2, 0, 1) * M.Clamp((21 + 3 * Noise(x * .1, z * .1, 65) - h) / 5, 0, 1));
                Farm[o] = (float)(h < .12 ? 0 : farm * (1 - Wood[o]));
                Dry[o] = (float)dry;
                Damp[o] = (float)M.Clamp(Math.Log10(Math.Max(1, Of(up, up.Flow, x, z))) / 3.2, 0, 1);
            }
        });
    }

    private static float Of(Uplift u, double x, double z) => Of(u, u.High, x, z);
    private static float Of(Uplift u, float[] v, double x, double z)
    {
        x = M.Clamp(x / u.Step, 0, u.W - 1.001); z = M.Clamp(z / u.Step, 0, u.H - 1.001);
        int i = (int)x, j = (int)z, c = j * u.W + i;
        double a = x - i, b = z - j;
        return (float)((v[c] * (1 - a) + v[c + 1] * a) * (1 - b) + (v[c + u.W] * (1 - a) + v[c + u.W + 1] * a) * b);
    }

    private double Slope(int i, int j)
    {
        int l = Math.Max(0, i - 1), r = Math.Min(W - 1, i + 1), u = Math.Max(0, j - 1), d = Math.Min(H - 1, j + 1);
        return M.Hyp((High[j * W + r] - High[j * W + l]) / ((r - l) * Step), (High[d * W + i] - High[u * W + i]) / ((d - u) * Step));
    }

    /// <summary>檔案：寬、高（各兩位元組），接著每點高度（ushort，-6 到 44），再來一格兩個點的樹林、農田、乾旱、路、多濕，各一位元組；最後是每條路的點（1/32 公里）。</summary>
    public void Write(string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write((ushort)W); w.Write((ushort)H);
        foreach (float h in High) w.Write((ushort)Math.Round(M.Clamp((h + 6) / 50, 0, 1) * 65535));
        foreach (float[] m in new[] { Wood, Farm, Dry, Way, Damp }) foreach (float v in m) w.Write((byte)Math.Round(M.Clamp(v, 0, 1) * 255));
        List<(double X, double Z)[]> roads = Roads();
        w.Write((ushort)roads.Count);
        foreach (var r in roads) { w.Write((ushort)r.Length); foreach ((double x, double z) in r) { w.Write((ushort)Math.Round(M.Clamp(x, 0, 2040) * 32)); w.Write((ushort)Math.Round(M.Clamp(z, 0, 2040) * 32)); } }
    }

    /// <summary>路的樣子，一公里一點。地形上的路是把座標扭一扭再量直線，這裡倒過來找扭過以後的線在哪裡，兩邊才對得上。</summary>
    private static List<(double X, double Z)[]> Roads()
    {
        var all = new List<(double, double)[]>();
        foreach (var r in Atlas.Roads)
        {
            Place a = Atlas.Places[r.A], b = Atlas.Places[r.B];
            int n = (int)M.Hyp(b.X - a.X, b.Z - a.Z) + 1;
            var line = new (double, double)[n + 1];
            for (int k = 0; k <= n; k++)
            {
                double tx = M.Mix(a.X, b.X, k / (double)n), tz = M.Mix(a.Z, b.Z, k / (double)n), x = tx, z = tz;
                for (int i = 0; i < 24; i++)
                {
                    double nx = tx - 4 * Noise(x * .035, z * .035, 71) - 2 * Noise(x * .09, z * .09, 72), nz = tz - 4 * Noise(x * .035, z * .035, 73) - 2 * Noise(x * .09, z * .09, 74);
                    x = (x + nx) / 2; z = (z + nz) / 2;
                }
                line[k] = (x, z);
            }
            all.Add(Even(line));
        }
        return all;
    }

    /// <summary>扭過以後有的地方拉長了，重新照一公里一點排好。</summary>
    private static (double X, double Z)[] Even((double X, double Z)[] p)
    {
        double all = 0;
        for (int i = 1; i < p.Length; i++) all += M.Hyp(p[i].X - p[i - 1].X, p[i].Z - p[i - 1].Z);
        int n = Math.Max(1, (int)Math.Round(all)), k = 1;
        var o = new (double, double)[n + 1];
        double past = 0;
        for (int i = 0; i <= n; i++)
        {
            double at = all * i / n, l;
            while ((l = M.Hyp(p[k].X - p[k - 1].X, p[k].Z - p[k - 1].Z)) < at - past && k < p.Length - 1) { past += l; k++; }
            double u = M.Clamp((at - past) / Math.Max(1e-9, l), 0, 1);
            o[i] = (M.Mix(p[k - 1].X, p[k].X, u), M.Mix(p[k - 1].Z, p[k].Z, u));
        }
        return o;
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
