using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 大地圖地面用的雜訊，開大地圖時在背景先算成可以無縫接起來的貼圖。
    /// 以前每個像素現疊，一個像素要查七十二次貼圖；先疊好以後一次就拿到四種。
    /// </summary>
    public static class RealmNoise
    {
        public const int Size = 1024;
        /// <summary>Waves 一張貼圖有幾格最粗的雜訊；Bumps 一張蓋幾公里、最高的起伏是多少。著色器裡的倍率照這幾個數字。</summary>
        public const int Cells = 64, Span = 32;
        public const double Top = 1.03;

        private static uint Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ h >> 13) * 1274126177; h ^= h >> 16; return h * 2246822519; } }

        private static int Floor(double v) { int i = (int)v; return v < i ? i - 1 : i; }

        /// <summary>
        /// 四種互不相干的雲紋（RGBA）。五層，一層比一層細一倍、淡一半；每層轉不同的角度，才看不出格子。
        /// 轉過的格子要接得起來，邊長取勾股數：一張圖往右走剛好是 (a, b) 格。
        /// </summary>
        public static byte[] Waves()
        {
            var o = new byte[Size * Size * 4];
            (int A, int B)[] turn = { (Cells, 0), (104, 78), (70, 240), (408, -306), (1000, 0) };
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    double r = 0, g = 0, b = 0, a = 0, k = .5;
                    for (int l = 0; l < turn.Length; l++, k *= .5)
                    {
                        (int p, int q) = turn[l];
                        double u = (p * (x + .5) - q * (y + .5)) / Size, v = (q * (x + .5) + p * (y + .5)) / Size;
                        int i = Floor(u), j = Floor(v);
                        double s = u - i, t = v - j, all = (double)p * p + (double)q * q;
                        for (int c = 0; c < 4; c++)
                        {
                            int ii = i + (c & 1), jj = j + (c >> 1);
                            // 退回同一張圖裡的那一格
                            int m = Floor((ii * (double)p + jj * (double)q) / all + 1e-9), n = Floor((jj * (double)p - ii * (double)q) / all + 1e-9);
                            uint h = Hash(ii - m * p + n * q, jj - m * q - n * p, l);
                            double w = k * ((c & 1) == 0 ? 1 - s : s) * ((c >> 1) == 0 ? 1 - t : t);
                            r += w * (h & 255); g += w * (h >> 8 & 255); b += w * (h >> 16 & 255); a += w * (h >> 24);
                        }
                    }
                    int at = (y * Size + x) * 4;
                    o[at] = (byte)(r + .5); o[at + 1] = (byte)(g + .5); o[at + 2] = (byte)(b + .5); o[at + 3] = (byte)(a + .5);
                }
            });
            return o;
        }

        /// <summary>地面的細小起伏，兩個一組：草地圓圓的、岩石有稜的。六層，最細的一格約四十公尺；65535 是 Top。</summary>
        public static ushort[] Bumps()
        {
            var o = new ushort[Size * Size * 2];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    double soft = 0, sharp = 0, k = .5, f = .55 * Span;
                    for (int l = 0; l < 6; l++, k *= .52, f *= 2.1)
                    {
                        int n = (int)Math.Round(f);
                        // 每層錯開一點，格線才不會全部疊在接縫上
                        double u = (x + .5) * n / Size + .2 + .37 * l, v = (y + .5) * n / Size + .6 + .23 * l;
                        int i = (int)u, j = (int)v;
                        double s = u - i, t = v - j;
                        i %= n; j %= n;
                        int i1 = (i + 1) % n, j1 = (j + 1) % n;
                        double Get(int a, int b) => (Hash(a, b, 40 + l) >> 8 & 0xffff) / 65535.0;
                        double z = (Get(i, j) * (1 - s) + Get(i1, j) * s) * (1 - t) + (Get(i, j1) * (1 - s) + Get(i1, j1) * s) * t;
                        soft += k * z; sharp += k * (1 - Math.Abs(z * 2 - 1));
                    }
                    int at = (y * Size + x) * 2;
                    o[at] = (ushort)(soft / Top * 65535 + .5); o[at + 1] = (ushort)(sharp / Top * 65535 + .5);
                }
            });
            return o;
        }

        /// <summary>
        /// 田：一排排的地，每塊再切成長條，一張蓋 Span 公里、可以無縫接起來。
        /// R 是不是另一種作物、G 是不是剛翻的土、B 明暗（田埂暗、作物一行一行）、A 每塊地的亂數，拿來決定這塊有沒有開墾。
        /// </summary>
        public static byte[] Fields()
        {
            var o = new byte[Size * Size * 4];
            var d = new Random(77);
            // 從 0 切到 Size，每份 low 到 high 個像素
            List<int> Cut(int low, int high)
            {
                var at = new List<int> { 0 };
                while (Size - at[at.Count - 1] > high * 2) at.Add(at[at.Count - 1] + d.Next(low, high + 1));
                int left = Size - at[at.Count - 1];
                if (left > high) at.Add(at[at.Count - 1] + left / 2);
                at.Add(Size);
                return at;
            }
            List<int> rows = Cut(22, 46);
            for (int r = 0; r + 1 < rows.Count; r++)
            {
                List<int> cols = Cut(36, 92);
                int push = d.Next(Size), z0 = rows[r], tall = rows[r + 1] - z0;
                for (int c = 0; c + 1 < cols.Count; c++)
                {
                    int x0 = cols[c], wide = cols[c + 1] - x0, own = d.Next(256);
                    bool along = d.NextDouble() < .6 ? wide > tall : wide <= tall;      // 長條順著哪一邊
                    int across = along ? tall : wide, n = Math.Max(2, (int)Math.Round(across / (6.5 + d.NextDouble() * 5)));
                    double first = d.NextDouble(), lean = d.NextDouble();      // 這塊地多半種什麼
                    var crop = new (double Other, double Soil, double Lit)[n];
                    for (int k = 0; k < n; k++)
                    {
                        double roll = d.NextDouble() * .55 + lean * .45;
                        crop[k] = (roll > .6 ? .75 + .25 * d.NextDouble() : .2 * d.NextDouble(), d.NextDouble() < .1 + .22 * first ? .8 : 0, .5 + (d.NextDouble() - .5) * .22);
                    }
                    for (int z = 0; z < tall; z++)
                        for (int x = 0; x < wide; x++)
                        {
                            double at = (along ? z + .5 : x + .5) * n / across, off = Math.Abs(at - Math.Round(at)) * across / n, rim = Math.Min(Math.Min(x + .5, wide - x - .5), Math.Min(z + .5, tall - z - .5));
                            (double other, double soil, double lit) = crop[Math.Min(n - 1, (int)at)];
                            lit += .05 * Math.Sin((along ? z : x) * 2.1) - .16 * Math.Max(0, 1 - off / 1.1) - .2 * Math.Max(0, 1 - rim / 1.7);
                            int i = ((z0 + z) * Size + (x0 + x + push) % Size) * 4;
                            o[i] = (byte)(other * 255); o[i + 1] = (byte)(soil * 255); o[i + 2] = (byte)(M.Clamp(lit, 0, 1) * 255); o[i + 3] = (byte)own;
                        }
                }
            }
            return o;
        }

        /// <summary>遠看用的小圖：每次縮一半、四點平均，一直縮到一點。v 是正方形，每點 ch 個數字。</summary>
        public static List<ushort[]> Shrink(ushort[] v, int size, int ch)
        {
            var all = new List<ushort[]> { v };
            for (int n = size / 2; n > 0; n /= 2)
            {
                ushort[] a = all[all.Count - 1], b = new ushort[n * n * ch];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        for (int c = 0; c < ch; c++)
                        {
                            int i = (y * 4 * n + x * 2) * ch + c, down = n * 2 * ch;
                            b[(y * n + x) * ch + c] = (ushort)((a[i] + a[i + ch] + a[i + down] + a[i + down + ch] + 2) / 4);
                        }
                all.Add(b);
            }
            return all;
        }
    }
}
