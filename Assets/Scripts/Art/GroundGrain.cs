using System;
using System.Threading.Tasks;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 地面近看的質感：草、土、岩三張可以四邊相接的貼圖，一筆一筆畫出來的。貼圖有 mip，遠看自然變平，不會閃也不會糊成一團。
    /// 每一格四個數：r 明暗（128 是不加不減）、g b 朝哪裡傾斜（128 是朝正上方）、a 高低（草蓋過土的時候，高的草先蓋上去）。
    /// </summary>
    public static class GroundGrain
    {
        public const int Size = 1024;
        /// <summary>一張貼圖是幾公尺見方，和 Ground 著色器一樣。</summary>
        public const double Turf = 6, Soil = 5, Rock = 7;

        private sealed class Sheet
        {
            public readonly float[] High = new float[Size * Size], Tone = new float[Size * Size];
            public static int At(int x, int y) => (x & Size - 1) + (y & Size - 1) * Size;
        }

        /// <summary>草：一蓬一蓬，葉子從中心往外倒，互相蓋住；蓬和蓬之間比較暗。</summary>
        public static byte[] Grass()
        {
            const double px = Size / Turf;
            var s = new Sheet();
            var rnd = new Lehmer(20231);
            for (int i = 0; i < s.Tone.Length; i++) s.Tone[i] = .2f;
            const int clumps = 560;
            for (int c = 0; c < clumps; c++)
            {
                double cx = rnd.Next() * Size, cy = rnd.Next() * Size, big = .6 + rnd.Next() * .8, lean = rnd.Next() * 7, tone = (rnd.Next() - .5) * .22, lift = rnd.Next() * .35;
                int n = (int)(95 * big);
                for (int k = 0; k < n; k++)
                {
                    double a = rnd.Next() * Math.PI * 2, q = Math.Sqrt(rnd.Next()) * .16 * big * px, len = (.12 + rnd.Next() * .2) * (.7 + big * .4) * px, bend = (rnd.Next() - .5) * 1.1;
                    double x = cx + Math.Cos(a) * q, y = cy + Math.Sin(a) * q, dir = a + (rnd.Next() - .5) * 1.5 + Math.Sin(lean) * .5, base0 = lift + rnd.Next() * .35, shade = tone + (rnd.Next() - .5) * .24, wide = 1.3 + rnd.Next() * .9;
                    for (double t = 0; t < len; t += .7)
                    {
                        double u = t / len, d = dir + bend * u;
                        x += Math.Cos(d) * .7; y += Math.Sin(d) * .7;
                        double w = wide * (1 - u * u * .8), h = base0 + .32 * Math.Sin(Math.Min(1, u * 1.25) * Math.PI * .62);
                        for (int o = (int)Math.Floor(-w); o <= w; o++)
                        {
                            int at = Sheet.At((int)Math.Floor(x - Math.Sin(d) * o), (int)Math.Floor(y + Math.Cos(d) * o));
                            double hh = h - Math.Abs(o) * .03;
                            if (hh <= s.High[at]) continue;
                            s.High[at] = (float)hh;
                            s.Tone[at] = (float)(.27 + u * .42 + shade + (o < 0 ? .04 : -.03));      // 根暗尖亮，葉脈兩側一明一暗
                        }
                    }
                }
            }
            return Pack(s, 2.2, .9);
        }

        /// <summary>土：踩實的表面、細碎的土塊，夾著大大小小有稜角的石子。</summary>
        public static byte[] Dirt()
        {
            const double px = Size / Soil;
            var s = new Sheet();
            var rnd = new Lehmer(7331);
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    double a = Wave(x, y, 5, 1), b = Wave(x, y, 16, 2), c = Wave(x, y, 52, 3), d = Wave(x, y, 170, 4);
                    double h = a * .16 + b * .16 + c * .12 + d * .07;
                    s.High[x + y * Size] = (float)h;
                    s.Tone[x + y * Size] = (float)(.5 + (a - .5) * .16 + (b - .5) * .18 + (c - .5) * .2 + (d - .5) * .2);
                }
            });
            for (int i = 0; i < 1500; i++)
            {
                double cx = rnd.Next() * Size, cy = rnd.Next() * Size, r = (.008 + Math.Pow(rnd.Next(), 5) * .05) * px, squash = .6 + rnd.Next() * .4, turn = rnd.Next() * 7, tone = .56 + rnd.Next() * .26, nx = (rnd.Next() - .5) * .7, ny = (rnd.Next() - .5) * .7;
                double co = Math.Cos(turn), si = Math.Sin(turn), foot = s.High[Sheet.At((int)cx, (int)cy)];
                int e = (int)Math.Ceiling(r * 1.5);
                for (int oy = -e; oy <= e; oy++)
                    for (int ox = -e; ox <= e; ox++)
                    {
                        double u = (ox * co + oy * si) / r, v = (oy * co - ox * si) / (r * squash), q = Math.Max(Math.Max(Math.Abs(u), Math.Abs(v)), (Math.Abs(u) + Math.Abs(v)) * .74);
                        int at = Sheet.At((int)Math.Floor(cx + ox), (int)Math.Floor(cy + oy));
                        if (q < 1)
                        {
                            double h = foot + Math.Min(.3, r * .03) * Math.Min(1, (1 - q) * 2.6) + (u * nx + v * ny) * .04;
                            if (h > s.High[at]) { s.High[at] = (float)h; s.Tone[at] = (float)(tone + (u * nx + v * ny) * .25); }
                        }
                        else if (q < 1.35) s.Tone[at] *= (float)(.72 + .28 * (q - 1) / .35);      // 石子邊的陰影
                    }
            }
            return Pack(s, 2.6, .8);
        }

        /// <summary>岩：一面一面的斷面，交界有裂縫。橫向長，像一層一層的岩。</summary>
        public static byte[] Stone()
        {
            const int nx = 9, ny = 22;
            var s = new Sheet();
            var cell = new (double X, double Y, double Tone, double Tx, double Ty, double High)[nx * ny];
            var rnd = new Lehmer(99173);
            for (int i = 0; i < cell.Length; i++) cell[i] = ((i % nx + rnd.Next() * .9) / nx, (i / nx + rnd.Next() * .9) / ny, rnd.Next(), rnd.Next() - .5, rnd.Next() - .5, rnd.Next());
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    double u = (x + (Wave(x, y, 14, 5) - .5) * 26) / Size, v = (y + (Wave(x, y, 12, 6) - .5) * 20) / Size, one = 9, two = 9, du = 0, dv = 0;
                    int best = 0, cu = (int)Math.Floor(u * nx), cv = (int)Math.Floor(v * ny);
                    for (int j = -2; j <= 2; j++)
                        for (int i = -2; i <= 2; i++)
                        {
                            int a = cu + i, b = cv + j, k = (a % nx + nx) % nx + (b % ny + ny) % ny * nx;
                            double px = cell[k].X + Math.Floor(a / (double)nx) - u, py = cell[k].Y + Math.Floor(b / (double)ny) - v, d = Math.Sqrt(px * px * nx * nx * .8 + py * py * ny * ny) + cell[k].High * .35;
                            if (d < one) { two = one; one = d; best = k; du = px * nx; dv = py * ny; } else if (d < two) two = d;
                        }
                    double open = Wave(x, y, 11, 9), crack = (1 - M.Smooth(.0, .05 + open * .14, two - one)) * M.Smooth(.25, .6, open), fine = Wave(x, y, 60, 7), rough = Wave(x, y, 180, 8);
                    var c = cell[best];
                    s.High[x + y * Size] = (float)(.35 + c.High * .22 + (du * c.Tx + dv * c.Ty) * .5 - crack * .3 + fine * .07 + rough * .03);
                    s.Tone[x + y * Size] = (float)((.40 + c.Tone * .26 + (fine - .5) * .2 + (rough - .5) * .16) * (1 - crack * .5));
                }
            });
            return Pack(s, 5, .8);
        }

        /// <summary>四邊相接的平滑亂數，0 到 1；n 是一邊幾格。</summary>
        private static double Wave(int x, int y, int n, int seed)
        {
            double u = x * n / (double)Size, v = y * n / (double)Size;
            int a = (int)u, b = (int)v;
            double f = u - a, g = v - b;
            f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g);
            double R(int i, int j)
            {
                uint h = (uint)((i % n) * 374761393 + (j % n) * 668265263 + seed * 974634777);
                h = (h ^ h >> 13) * 1274126177;
                return ((h ^ h >> 16) & 0xffff) / 65535.0;
            }
            return (R(a, b) * (1 - f) + R(a + 1, b) * f) * (1 - g) + (R(a, b + 1) * (1 - f) + R(a + 1, b + 1) * f) * g;
        }

        /// <summary>把高低換成傾斜，明暗調到平均剛好是中間，這樣遠看不會整片變亮或變暗。</summary>
        private static byte[] Pack(Sheet s, double steep, double spread)
        {
            double mean = 0, high = 0, most = 0;
            foreach (float t in s.Tone) mean += t;
            foreach (float h in s.High) { high += h; most = Math.Max(most, h); }
            mean /= s.Tone.Length; high /= s.High.Length;
            var o = new byte[Size * Size * 4];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    float H(int a, int b) => s.High[Sheet.At(x + a, y + b)];
                    double gx = (H(1, 0) - H(-1, 0)) * 2 + H(1, 1) - H(-1, 1) + H(1, -1) - H(-1, -1), gy = (H(0, 1) - H(0, -1)) * 2 + H(1, 1) - H(1, -1) + H(-1, 1) - H(-1, -1);
                    int i = (x + y * Size) * 4;
                    o[i] = B(.5 + (s.Tone[x + y * Size] - mean) * spread);
                    o[i + 1] = B(.5 + gx * steep * .1); o[i + 2] = B(.5 + gy * steep * .1);
                    o[i + 3] = B(.5 + (s.High[x + y * Size] - high) / Math.Max(.01, most) * .8);
                }
            });
            return o;
        }

        private static byte B(double v) => (byte)Math.Round(M.Clamp(v, 0, 1) * 255);
    }
}
