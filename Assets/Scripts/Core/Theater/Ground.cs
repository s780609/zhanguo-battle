using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Zhanguo.Core.Theater
{
    /// <summary>一條河：中線（公里）、半寬（公尺）、哪幾處是淺灘。</summary>
    public sealed class Water
    {
        public readonly string Name;
        public readonly double Half;
        /// <summary>都換成了這塊地上的公尺。</summary>
        public readonly (double X, double Z)[] Line, Fords;

        internal Water(string name, double half, (double, double)[] fords, (double, double)[] line)
        {
            Name = name; Half = half;
            Line = Ground.Curve(line.Select(p => Ground.At(p.Item1, p.Item2)).ToArray(), 8);
            Fords = fords.Select(p => Ground.At(p.Item1, p.Item2)).Select(f => Line.OrderBy(q => M.Hyp(q.X - f.X, q.Z - f.Z)).First()).ToArray();
        }
    }

    /// <summary>
    /// 一張天下的地：秦魏交界，從大地圖的地形放大來的。規則和畫面都看這一份，士兵踩的就是看到的地。
    /// 一格四公尺先算好；城的那幾塊整平成高度 0，城牆的高低才對得上。
    /// </summary>
    public sealed class Ground
    {
        /// <summary>一公里畫成幾公尺。要整個天下更大或更小，改這個數字。</summary>
        public const double PerKm = 20;
        /// <summary>這塊地的正中央在大地圖的哪裡（公里），和從中央到邊界多遠（公尺）。</summary>
        public const double MidX = 655, MidZ = 742, WideX = 2800, WideZ = 1850;
        /// <summary>界外還畫多遠，鏡頭才不會看到地的邊。</summary>
        public const double Skirt = 400;
        public const int Step = 4;
        /// <summary>大地圖的高度一單位是這裡的幾公尺；大地圖的平地是多高；水面多高。</summary>
        private const double Rise = 7, Plain = .25;
        public const double Level = -.45;

        public readonly int W, H;
        private readonly float[] high;
        private readonly byte[] deep, wood, road, damp;
        public readonly Map Map;
        public readonly Fort[] Forts;
        /// <summary>城和城之間的路。</summary>
        public readonly List<(double X, double Z)[]> Roads = new List<(double X, double Z)[]>();
        public readonly Ways Ways;

        public static (double X, double Z) At(double kx, double kz) => ((kx - MidX) * PerKm, (kz - MidZ) * PerKm);

        public static readonly Water[] Waters =
        {
            new Water("黃河", 15, new[] { (685.2, 674.0), (677.2, 740.0), (716.0, 771.2), (757.0, 784.0) },
                new[] { (689.0, 640.0), (689.7, 644.1), (689.0, 648.0), (687.7, 652.0), (687.0, 656.0), (686.3, 660.0), (686.1, 664.0), (686.3, 668.0), (685.7, 672.0), (684.8, 676.0), (683.7, 680.0), (682.9, 684.0), (682.0, 688.0), (681.2, 692.0), (681.0, 696.0), (680.8, 700.0), (680.3, 704.0), (679.8, 708.0), (678.9, 712.0), (678.1, 716.0), (677.7, 720.0), (676.9, 724.0), (676.2, 728.0), (676.0, 732.0), (676.3, 736.0), (677.3, 740.0), (677.9, 744.0), (678.0, 748.0), (678.2, 752.0), (679.1, 756.0), (681.4, 760.0), (684.9, 764.0), (688.4, 767.9), (692.1, 770.7), (696.0, 771.7), (700.0, 771.6), (704.0, 771.6), (708.0, 771.6), (712.0, 771.2), (716.0, 771.2), (720.0, 771.7), (724.0, 772.0), (728.0, 771.8), (732.0, 771.3), (736.0, 770.9), (740.0, 770.1), (744.0, 769.6), (748.0, 769.8), (752.0, 770.5), (755.3, 772.5), (756.8, 776.0), (757.0, 780.0), (757.0, 784.0), (756.7, 788.0), (756.3, 792.0), (756.6, 796.0), (757.4, 800.0), (758.0, 804.0), (758.7, 808.0), (761.2, 811.8), (765.0, 814.1), (769.0, 814.1), (773.0, 812.8), (777.0, 810.8), (781.0, 808.9), (785.0, 808.1), (789.0, 807.5), (793.0, 806.4), (797.0, 805.0), (800.7, 802.7), (804.2, 799.7), (807.9, 797.6), (812.0, 795.0) }),
            new Water("渭水", 10, new[] { (523.0, 799.2), (561.0, 791.5), (619.0, 778.4), (661.0, 768.0) },
                new[] { (503.0, 798.0), (507.1, 799.0), (511.0, 799.8), (515.0, 800.0), (519.0, 799.7), (523.0, 799.2), (527.0, 798.7), (531.0, 797.6), (535.0, 796.0), (539.0, 795.6), (543.0, 796.6), (547.0, 797.0), (551.0, 795.6), (555.0, 793.6), (559.0, 792.0), (563.0, 791.1), (567.0, 790.7), (571.0, 789.7), (575.0, 788.1), (579.0, 787.2), (583.0, 786.3), (587.0, 784.5), (591.0, 783.3), (595.0, 783.5), (599.0, 783.5), (603.0, 783.1), (607.0, 782.6), (611.0, 781.6), (615.0, 780.2), (619.0, 778.4), (623.0, 776.0), (627.0, 773.6), (631.0, 772.1), (635.0, 771.2), (639.0, 770.9), (643.0, 770.6), (647.0, 769.9), (651.0, 768.9), (655.0, 768.1), (659.0, 768.0), (663.0, 768.1), (667.0, 768.9), (671.0, 770.2), (675.0, 770.9), (679.0, 771.0), (683.0, 770.8), (686.4, 769.5), (688.0, 768.0) }),
            new Water("汾水", 7, new[] { (754.0, 666.8), (728.0, 679.5), (704.0, 684.3) },
                new[] { (780.0, 640.0), (776.0, 642.9), (772.6, 646.1), (769.4, 650.0), (766.3, 654.0), (763.2, 658.0), (759.8, 661.9), (756.0, 665.4), (752.0, 668.2), (748.0, 670.8), (744.0, 672.7), (740.0, 674.2), (736.0, 675.9), (732.0, 677.6), (728.0, 679.5), (724.0, 682.0), (720.0, 683.7), (716.0, 684.5), (712.0, 685.1), (708.0, 684.7), (704.0, 684.3), (700.0, 683.8), (696.0, 682.0), (692.0, 679.3), (688.0, 677.8), (684.7, 679.4), (683.1, 683.0), (682.4, 686.5), (682.0, 688.0) }),
            new Water("涇水", 6, new[] { (504.0, 734.0), (538.3, 772.0), (557.5, 791.0) },
                new[] { (511.0, 700.0), (508.8, 704.1), (508.1, 708.0), (508.0, 712.0), (507.8, 716.0), (506.3, 720.0), (503.3, 724.0), (501.4, 728.0), (502.5, 732.0), (505.2, 736.0), (507.1, 739.9), (509.3, 743.6), (512.6, 747.1), (515.9, 751.0), (519.3, 755.0), (523.0, 758.6), (527.0, 761.1), (530.9, 763.3), (534.2, 766.2), (537.2, 770.0), (539.4, 774.0), (541.1, 777.6), (544.1, 779.9), (548.0, 781.1), (552.0, 782.8), (555.9, 786.1), (558.1, 789.7), (556.8, 792.5), (553.0, 794.0) })
        };

        /// <summary>rise、trees 是大地圖在某一點（公里）的高度和樹林（0 到 1）；forts 是要整平的城。</summary>
        public Ground(Func<double, double, double> rise, Func<double, double, double> trees, params Fort[] forts)
        {
            Forts = forts;
            W = (int)((WideX + Skirt) * 2 / Step) + 1; H = (int)((WideZ + Skirt) * 2 / Step) + 1;
            high = new float[W * H]; deep = new byte[W * H]; wood = new byte[W * H]; road = new byte[W * H]; damp = new byte[W * H];
            var shore = new float[W * H]; var ford = new float[W * H];
            for (int c = 0; c < shore.Length; c++) { shore[c] = 1e6f; ford[c] = 1e6f; }
            foreach (Water r in Waters)
            {
                Trace(shore, r.Line, 90, r.Half);
                foreach ((double x, double z) in r.Fords) Trace(ford, new[] { (x, z), (x + .1, z) }, 60, 0);
            }
            // 大地圖一公里一點，放大以後先磨圓，不然會看到一格一格的摺痕
            int kw = (int)((WideX + Skirt) * 2 / PerKm) + 4, kh = (int)((WideZ + Skirt) * 2 / PerKm) + 4;
            double kx0 = MidX - (WideX + Skirt) / PerKm - 1, kz0 = MidZ - (WideZ + Skirt) / PerKm - 1;
            var coarse = new double[kw * kh]; var leaves = new double[kw * kh];
            for (int j = 0; j < kh; j++) for (int i = 0; i < kw; i++) { coarse[j * kw + i] = Math.Max(0, rise(kx0 + i, kz0 + j) - Plain); leaves[j * kw + i] = trees(kx0 + i, kz0 + j); }
            Parallel.For(0, H, j =>
            {
                for (int i = 0; i < W; i++)
                {
                    int c = j * W + i;
                    double x = X(i), z = Z(j), u = x / PerKm + MidX - kx0, v = z / PerKm + MidZ - kz0, h = Spline(coarse, kw, kh, u, v);
                    double far = 1e9;
                    foreach (Fort f in forts) far = Math.Min(far, Apron(f, x, z));
                    double flat = M.Smooth(0, 130, far), hill = M.Smooth(.6, 3.5, h), bank = M.Smooth(4, 70, shore[c]);
                    double y = (h * Rise + Noise(x / 170, z / 170, 3) * 1.6 + Noise(x / 47, z / 47, 5) * .5 + hill * (Noise(x / 95, z / 95, 7) * 13 + Noise(x / 38, z / 38, 9) * 4)) * flat * (.12 + .88 * bank);
                    y += Noise(x / 13, z / 13, 11) * .1 * flat;
                    y = Math.Max(y, .05 * flat - .02);
                    double bed = 1 - M.Smooth(-5, 7, shore[c]), shoal = 1 - M.Smooth(14, 24, ford[c]);
                    y = y * (1 - bed) - bed * (2.2 - 1.35 * shoal);
                    high[c] = (float)y;
                    deep[c] = B((1 - M.Smooth(-3, 1, shore[c])) * (1 - shoal));
                    damp[c] = B(1 - M.Smooth(0, 60, shore[c]));
                    double w = Spline(leaves, kw, kh, u, v), grow = w * 1.15 + Noise(x / 60, z / 60, 21) * .38 + Noise(x / 21, z / 21, 23) * .12 + hill * .08 + Math.Max(0, Noise(x / 130, z / 130, 25) - .22) * 1.15;      // 大地圖太小看不到的雜木林
                    wood[c] = B(M.Smooth(.5, .64, grow) * M.Smooth(8, 20, shore[c]) * M.Smooth(30, 60, far));
                }
            });
            Map = new Map
            {
                Id = "world", Key = "world", Name = "秦魏之間", Woods = Array.Empty<Grove>(), HasRiver = true, Fords = Array.Empty<double>(), Stream = _ => 1e6, Track = _ => 1e6,
                Height = Height, Forest = (x, z) => Of(wood, x, z), Depth = (x, z) => Of(deep, x, z),
            };
            Ways = new Ways(this);
            for (int a = 0; a < forts.Length; a++)
                for (int b = a + 1; b < forts.Length; b++)
                {
                    int a1 = a, b1 = b;
                    List<(double X, double Z)> line = Ways.Find(forts[a].Gate, forts[a].ZOf(105), forts[b].Gate, forts[b].ZOf(105));      // 先直直走過兵營和市，再分路
                    line.RemoveAll(p => M.Hyp(p.X - forts[a1].Gate, p.Z - forts[a1].ZOf(105)) < 80 || M.Hyp(p.X - forts[b1].Gate, p.Z - forts[b1].ZOf(105)) < 80);      // 格子中心不在門的正前方，路會扭一下
                    line.Insert(0, (forts[a].Gate, forts[a].ZOf(Stem))); line.Add((forts[b].Gate, forts[b].ZOf(Stem)));
                    // 門口那段是筆直的，不能一起拿去做曲線：一長一短接在一起，曲線會甩過頭
                    List<(double X, double Z)> whole = Curve(line.ToArray(), 8).ToList();
                    for (double o = Stem - 8; o > -Fort.Block; o -= 8) { whole.Insert(0, (forts[a].Gate, forts[a].ZOf(o))); whole.Add((forts[b].Gate, forts[b].ZOf(o))); }
                    Roads.Add(whole.ToArray());
                }
            var tread = new float[W * H];
            for (int c = 0; c < tread.Length; c++) tread[c] = 1e6f;
            foreach ((double X, double Z)[] r in Roads) Trace(tread, r, 24, 0);
            for (int c = 0; c < tread.Length; c++)
            {
                double near = 1 - M.Smooth(3.2, 6.5, tread[c]);
                road[c] = B(near);
                if (tread[c] < 20) wood[c] = (byte)(wood[c] * M.Smooth(9, 18, tread[c]));
            }
            Ways.Pave();
        }

        private static byte B(double v) => (byte)(M.Clamp(v, 0, 1) * 255 + .5);

        public double X(int i) => i * Step - WideX - Skirt;
        public double Z(int j) => j * Step - WideZ - Skirt;

        /// <summary>路從城門口直直出來多長才分路。</summary>
        private const double Stem = 70;

        /// <summary>離城腳下那塊平地多遠。城門外留得寬，大軍才擺得開；西邊有農田和市。</summary>
        private static double Apron(Fort f, double x, double z)
        {
            double o = f.O(z), a = Math.Max(f.West - 190 - x, x - f.East - 30), b = Math.Max(-Fort.Back - 25 - o, o - 210);
            return a > 0 && b > 0 ? M.Hyp(a, b) : Math.Max(a, b);
        }

        /// <summary>每格離一條線多遠，只記 reach 以內的；half 是線的半寬，線裡面是負的。</summary>
        private void Trace(float[] to, (double X, double Z)[] line, double reach, double half)
        {
            double r = reach + half;
            for (int k = 1; k < line.Length; k++)
            {
                (double ax, double az) = line[k - 1]; (double bx, double bz) = line[k];
                double dx = bx - ax, dz = bz - az, l = Math.Max(1e-9, dx * dx + dz * dz);
                int i0 = Math.Max(0, I(Math.Min(ax, bx) - r)), i1 = Math.Min(W - 1, I(Math.Max(ax, bx) + r) + 1), j0 = Math.Max(0, J(Math.Min(az, bz) - r)), j1 = Math.Min(H - 1, J(Math.Max(az, bz) + r) + 1);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = X(i), z = Z(j), t = M.Clamp(((x - ax) * dx + (z - az) * dz) / l, 0, 1);
                        float d = (float)(M.Hyp(x - ax - dx * t, z - az - dz * t) - half);
                        if (d < to[j * W + i]) to[j * W + i] = d;
                    }
            }
        }

        private static int I(double x) => (int)Math.Floor((x + WideX + Skirt) / Step);
        private static int J(double z) => (int)Math.Floor((z + WideZ + Skirt) / Step);

        /* ---- 查 ---- */

        public double Height(double x, double z)
        {
            double u = M.Clamp((x + WideX + Skirt) / Step, 0, W - 1.001), v = M.Clamp((z + WideZ + Skirt) / Step, 0, H - 1.001);
            int i = (int)u, j = (int)v, c = j * W + i;
            u -= i; v -= j;
            return (high[c] * (1 - u) + high[c + 1] * u) * (1 - v) + (high[c + W] * (1 - u) + high[c + W + 1] * u) * v;
        }

        private double Of(byte[] from, double x, double z)
        {
            double u = M.Clamp((x + WideX + Skirt) / Step, 0, W - 1.001), v = M.Clamp((z + WideZ + Skirt) / Step, 0, H - 1.001);
            int i = (int)u, j = (int)v, c = j * W + i;
            if (from[c] == 0 && from[c + 1] == 0 && from[c + W] == 0 && from[c + W + 1] == 0) return 0;
            u -= i; v -= j;
            return ((from[c] * (1 - u) + from[c + 1] * u) * (1 - v) + (from[c + W] * (1 - u) + from[c + W + 1] * u) * v) / 255;
        }

        /// <summary>樹林、深水、路、離水多近，都是 0 到 1。</summary>
        public double Wood(double x, double z) => Of(wood, x, z);
        public double Deep(double x, double z) => Of(deep, x, z);
        public double Road(double x, double z) => Of(road, x, z);
        public double Damp(double x, double z) => Of(damp, x, z);

        public double Steep(double x, double z) => M.Hyp(Height(x + 4, z) - Height(x - 4, z), Height(x, z + 4) - Height(x, z - 4)) / 8;

        /// <summary>在哪一座城的城圈裡，沒有就是 null。</summary>
        public static Fort Within(IEnumerable<Fort> all, double x, double z)
        {
            foreach (Fort f in all) if (!f.Beyond(x, z) && f.O(z) <= 0) return f;
            return null;
        }

        /* ---- 小工具 ---- */

        /// <summary>把折線變圓，大約 gap 公尺一點。</summary>
        internal static (double X, double Z)[] Curve((double X, double Z)[] p, double gap)
        {
            var o = new List<(double X, double Z)>();
            for (int i = 0; i + 1 < p.Length; i++)
            {
                (double X, double Z) a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Length - 1, i + 2)];
                int n = Math.Max(1, (int)(M.Hyp(c.X - b.X, c.Z - b.Z) / gap));
                for (int k = 0; k < n; k++)
                {
                    double t = k / (double)n, t2 = t * t, t3 = t2 * t;
                    double Mid(double q, double r, double s, double u) => .5 * (2 * r + (s - q) * t + (2 * q - 5 * r + 4 * s - u) * t2 + (3 * r - q - 3 * s + u) * t3);
                    o.Add((Mid(a.X, b.X, c.X, d.X), Mid(a.Z, b.Z, c.Z, d.Z)));
                }
            }
            o.Add(p[p.Length - 1]);
            return o.ToArray();
        }

        private static double Spline(double[] g, int w, int h, double u, double v)
        {
            int i = (int)u, j = (int)v;
            double a = u - i, b = v - j, sum = 0;
            for (int n = -1; n <= 2; n++)
            {
                double kb = Bell(n - b);
                int y = Math.Max(0, Math.Min(h - 1, j + n)) * w;
                for (int m = -1; m <= 2; m++) sum += g[y + Math.Max(0, Math.Min(w - 1, i + m))] * Bell(m - a) * kb;
            }
            return sum;
        }

        private static double Bell(double t)
        {
            t = Math.Abs(t);
            return t < 1 ? (4 - 6 * t * t + 3 * t * t * t) / 6 : t < 2 ? (2 - t) * (2 - t) * (2 - t) / 6 : 0;
        }

        /// <summary>-1 到 1 的平滑雜訊。</summary>
        public static double Noise(double x, double z, int seed)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            double u = x - i, v = z - j;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            return (Dice(i, j, seed) * (1 - u) + Dice(i + 1, j, seed) * u) * (1 - v) + (Dice(i, j + 1, seed) * (1 - u) + Dice(i + 1, j + 1, seed) * u) * v;
        }

        private static double Dice(int i, int j, int seed)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + j * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16;
                return h / 2147483647.5 - 1;
            }
        }
    }
}
