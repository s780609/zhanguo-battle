using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>
    /// 大地圖的立體地形，從 realm.bytes 讀（tools/campaign 的 relief 產生）。
    /// 一單位一公里，x 向東、z 向南；高度刻意拉高約十倍。只跟畫面有關，走不走得過去看 Core 的 Terrain。
    /// </summary>
    public sealed class RealmLand
    {
        public const double Step = 1;
        public readonly int W, H;
        /// <summary>樹林、農田這些一格兩個點就夠，寬和高各幾格。</summary>
        public readonly int CoverW, CoverH;
        /// <summary>每點的高度，水面是 0。</summary>
        public readonly float[] High;
        /// <summary>每格四個位元組：樹林、農田、乾旱、路。</summary>
        public readonly byte[] Cover;
        /// <summary>每格多濕：水匯過來的谷底高，山脊低。</summary>
        public readonly byte[] Damp;
        /// <summary>每條路的線，一公里一點。</summary>
        public readonly List<(float X, float Z)[]> Roads = new List<(float X, float Z)[]>();
        public double Wide => (W - 1) * Step;
        public double Deep => (H - 1) * Step;

        /// <summary>陽光從哪裡來（x 東、y 上、z 南）。影子先算好放進貼圖，改了要一起變。</summary>
        public static readonly V3 Sun = new V3(-.62, .52, -.42).Normalized;

        public RealmLand(byte[] file)
        {
            W = file[0] | file[1] << 8; H = file[2] | file[3] << 8;
            CoverW = (W + 1) / 2; CoverH = (H + 1) / 2;
            int n = W * H, m = CoverW * CoverH, at = 4 + n * 2;
            if (file.Length < at + m * 5 + 2) throw new ArgumentException("大地圖地形檔的長度不對");
            High = new float[n]; Cover = new byte[m * 4]; Damp = new byte[m];
            for (int i = 0; i < n; i++) High[i] = (file[4 + i * 2] | file[5 + i * 2] << 8) / 65535f * 50 - 6;
            for (int i = 0; i < m; i++) for (int k = 0; k < 4; k++) Cover[i * 4 + k] = file[at + m * k + i];
            Array.Copy(file, at + m * 4, Damp, 0, m);
            at += m * 5;
            int Next() { at += 2; return file[at - 2] | file[at - 1] << 8; }
            for (int r = Next(); r > 0; r--)
            {
                var line = new (float X, float Z)[Next()];
                for (int i = 0; i < line.Length; i++) line[i] = (Next() / 32f, Next() / 32f);
                Roads.Add(line);
            }
            if (at != file.Length) throw new ArgumentException("大地圖地形檔的長度不對");
        }

        private float At(int i, int j) => High[(j < 0 ? 0 : j >= H ? H - 1 : j) * W + (i < 0 ? 0 : i >= W ? W - 1 : i)];

        public double Height(double x, double z)
        {
            x = M.Clamp(x / Step, 0, W - 1); z = M.Clamp(z / Step, 0, H - 1);
            int i = (int)x, j = (int)z;
            double u = x - i, v = z - j;
            return (At(i, j) * (1 - u) + At(i + 1, j) * u) * (1 - v) + (At(i, j + 1) * (1 - u) + At(i + 1, j + 1) * u) * v;
        }

        /// <summary>站在上面的高度：水上是水面。</summary>
        public double Stand(double x, double z) => Math.Max(0, Height(x, z));

        /// <summary>Slopes 裡整個範圍是多少高度，正中間是一樣高。</summary>
        public const float Lean = 64;

        /// <summary>每點兩個數字：西邊比東邊高多少、北邊比南邊高多少。顯示卡查一次就知道坡朝哪裡，不用自己查四次高度。</summary>
        public ushort[] Slopes()
        {
            var o = new ushort[W * H * 2];
            ushort Pack(float d) => (ushort)(M.Clamp(d / Lean + .5, 0, 1) * 65535 + .5);
            Parallel.For(0, H, j =>
            {
                for (int i = 0; i < W; i++)
                {
                    int c = (j * W + i) * 2;
                    o[c] = Pack(At(i - 1, j) - At(i + 1, j));
                    o[c + 1] = Pack(At(i, j - 1) - At(i, j + 1));
                }
            });
            return o;
        }

        /// <summary>每點四個位元組：照不照得到太陽、凹處多暗、比四周高還是低、多濕。</summary>
        public byte[] Shade()
        {
            float[] near = Blur(High, 5), wide = Blur(High, 20);
            var o = new byte[W * H * 4];
            double flat = M.Hyp(Sun.X, Sun.Z), dx = Sun.X / flat, dz = Sun.Z / flat, rise = Sun.Y / flat;
            Parallel.For(0, H, j =>
            {
                for (int i = 0; i < W; i++)
                {
                    int c = j * W + i;
                    double lit = 1, y = High[c] + .05;
                    for (int s = 1; s < 42 && lit > 0; s++)
                    {
                        double t = s * .9 + s * s * .013, high = At((int)Math.Round(i + dx * t), (int)Math.Round(j + dz * t));
                        lit = Math.Min(lit, 1 + (y + t * Step * rise - high) * 1.1);
                    }
                    o[c * 4] = B(lit);
                    o[c * 4 + 1] = B(M.Clamp(1 - (near[c] - High[c]) * .16 - (wide[c] - High[c]) * .05, .25, 1));
                    o[c * 4 + 2] = B(.5 + (High[c] - near[c]) * .25);
                    int a = i / 2, b = j / 2, a1 = Math.Min(CoverW - 1, a + i % 2), b1 = Math.Min(CoverH - 1, b + j % 2);
                    o[c * 4 + 3] = (byte)((Damp[b * CoverW + a] + Damp[b * CoverW + a1] + Damp[b1 * CoverW + a] + Damp[b1 * CoverW + a1]) / 4);
                }
            });
            return o;
        }

        private static byte B(double v) => (byte)(M.Clamp(v, 0, 1) * 255 + .5);

        private float[] Blur(float[] from, int r)
        {
            var t = new float[from.Length]; var o = new float[from.Length];
            int In(int v, int n) => v < 0 ? 0 : v >= n ? n - 1 : v;
            Parallel.For(0, H, j =>
            {
                double s = 0;
                for (int i = -r; i <= r; i++) s += from[j * W + In(i, W)];
                for (int i = 0; i < W; i++) { t[j * W + i] = (float)(s / (2 * r + 1)); s += from[j * W + In(i + r + 1, W)] - from[j * W + In(i - r, W)]; }
            });
            Parallel.For(0, W, i =>
            {
                double s = 0;
                for (int j = -r; j <= r; j++) s += t[In(j, H) * W + i];
                for (int j = 0; j < H; j++) { o[j * W + i] = (float)(s / (2 * r + 1)); s += t[In(j + r + 1, H) * W + i] - t[In(j - r, H) * W + i]; }
            });
            return o;
        }

        public struct Tree { public float X, Y, Z, Seed; }

        /// <summary>城和資源地，樹不能長在裡面：中心和從中心到邊多遠。</summary>
        private static readonly (double X, double Z, double R)[] Cleared = Atlas.Places.Where(p => p.Town).Select(p => (p.X, p.Z, RealmProps.TownWide(p.Kind == PlaceKind.Capital)))
            .Concat(Atlas.Sites.Values.Select(s => (s.X, s.Z, RealmProps.SiteWide))).ToArray();

        /// <summary>一塊地上的樹。樹林裡密，別處偶爾一棵；城、資源地和路上留空。</summary>
        public List<Tree> Trees(double x0, double z0, double size, double gap)
        {
            var o = new List<Tree>();
            (double X, double Z, double R)[] bare = Cleared.Where(c => c.X + c.R > x0 - gap && c.X - c.R < x0 + size + gap && c.Z + c.R > z0 - gap && c.Z - c.R < z0 + size + gap).ToArray();
            var d = new Random(unchecked((int)(x0 * 7919 + z0 * 104729) + 350));
            for (double z = z0; z < z0 + size && z < Deep; z += gap)
                for (double x = x0; x < x0 + size && x < Wide; x += gap)
                {
                    double px = M.Clamp(x + (d.NextDouble() - .5) * gap * 1.6, 0, Wide), pz = M.Clamp(z + (d.NextDouble() - .5) * gap * 1.6, 0, Deep), roll = d.NextDouble(), seed = d.NextDouble();
                    int c = (int)Math.Round(pz / Step / 2) * CoverW + (int)Math.Round(px / Step / 2);
                    double wood = Cover[c * 4] / 255.0;
                    if ((wood < .2 || roll > wood * 1.2) && !(roll < .003)) continue;
                    if (Cover[c * 4 + 3] > 150 || bare.Any(b => Math.Abs(px - b.X) < b.R && Math.Abs(pz - b.Z) < b.R)) continue;
                    double y = Height(px, pz);
                    if (y < .25) continue;
                    o.Add(new Tree { X = (float)px, Y = (float)y - .06f, Z = (float)pz, Seed = (float)seed });
                }
            return o;
        }
    }

    /// <summary>路：貼著地面的長條。寬度和高低由著色器決定，這裡只給中線、往哪邊展開、走了多遠。</summary>
    public static class RealmRoads
    {
        public struct Edge { public float X, Z, Dx, Dz, Side, Far; }

        /// <summary>每條路每一點兩個頂點，左 -1 右 1；from 是每條路從第幾個頂點開始，最後多一個總數。</summary>
        public static Edge[] Strips(List<(float X, float Z)[]> roads, out int[] from)
        {
            var o = new List<Edge>(); var starts = new List<int>();
            foreach ((float X, float Z)[] r in roads)
            {
                starts.Add(o.Count);
                float far = 0;
                for (int i = 0; i < r.Length; i++)
                {
                    (float X, float Z) a = r[Math.Max(0, i - 1)], b = r[Math.Min(r.Length - 1, i + 1)];
                    double dx = b.X - a.X, dz = b.Z - a.Z, l = Math.Max(1e-6, M.Hyp(dx, dz));
                    if (i > 0) far += (float)M.Hyp(r[i].X - r[i - 1].X, r[i].Z - r[i - 1].Z);
                    for (int s = -1; s <= 1; s += 2) o.Add(new Edge { X = r[i].X, Z = r[i].Z, Dx = (float)(-dz / l), Dz = (float)(dx / l), Side = s, Far = far });
                }
            }
            starts.Add(o.Count);
            from = starts.ToArray();
            return o.ToArray();
        }
    }

    /// <summary>
    /// 國界的貼圖。規則的一格是十公里，直接畫會是鋸齒，所以先把各國的地暈開、再看哪一國最濃，邊界就圓順了。
    /// </summary>
    public static class RealmBorder
    {
        /// <summary>一格切成幾份。</summary>
        public const int Fine = 4;
        private const double Fade = 30;      // 顏色從邊界往裡淡掉的距離（公里）

        /// <summary>owner 是每格歸哪一國的編號，-1 是荒野；color 是各國的顏色。回傳每點 RGBA，A 是離國界多近，0 是荒野。</summary>
        public static byte[] Paint(int[] owner, int w, int h, int[] color, out int wide, out int high)
        {
            int W = wide = w * Fine, H = high = h * Fine, n = color.Length;
            var who = new sbyte[W * H];
            var lead = new float[W * H];      // 贏第二名多少，剛好在國界上是 0
            Parallel.For(0, H, () => new double[n + 1], (y, _, sum) =>
            {
                for (int x = 0; x < W; x++)
                {
                    Array.Clear(sum, 0, sum.Length);
                    double cx = (x + .5) / Fine - .5, cz = (y + .5) / Fine - .5;
                    int i0 = (int)Math.Round(cx), j0 = (int)Math.Round(cz);
                    for (int j = j0 - 2; j <= j0 + 2; j++)
                        for (int i = i0 - 2; i <= i0 + 2; i++)
                        {
                            if (i < 0 || j < 0 || i >= w || j >= h) continue;
                            double d = (i - cx) * (i - cx) + (j - cz) * (j - cz);
                            sum[owner[j * w + i] + 1] += Math.Exp(-d * .9);
                        }
                    int best = 0;
                    for (int k = 1; k <= n; k++) if (sum[k] > sum[best]) best = k;
                    double next = 0;
                    for (int k = 0; k <= n; k++) if (k != best && sum[k] > next) next = sum[k];
                    who[y * W + x] = (sbyte)(best - 1); lead[y * W + x] = (float)((sum[best] - next) / (sum[best] + next));
                }
                return sum;
            }, _ => { });
            // 每點離別國多遠，來回掃兩遍
            var far = new float[W * H];
            for (int c = 0; c < far.Length; c++) far[c] = 1e6f;
            void Look(int c, int x, int y, int dx, int dy, float step)
            {
                int a = x + dx, b = y + dy;
                if (a < 0 || b < 0 || a >= W || b >= H) return;
                int o = b * W + a;
                float v = who[o] != who[c] ? step * lead[c] / Math.Max(1e-4f, lead[c] + lead[o]) : far[o] + step;
                if (v < far[c]) far[c] = v;
            }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int c = y * W + x; Look(c, x, y, -1, 0, 1); Look(c, x, y, 0, -1, 1); Look(c, x, y, -1, -1, 1.414f); Look(c, x, y, 1, -1, 1.414f); }
            for (int y = H - 1; y >= 0; y--) for (int x = W - 1; x >= 0; x--) { int c = y * W + x; Look(c, x, y, 1, 0, 1); Look(c, x, y, 0, 1, 1); Look(c, x, y, 1, 1, 1.414f); Look(c, x, y, -1, 1, 1.414f); }
            var o4 = new byte[W * H * 4];
            for (int c = 0; c < far.Length; c++)
            {
                if (who[c] < 0) continue;
                int col = color[who[c]];
                o4[c * 4] = (byte)(col >> 16); o4[c * 4 + 1] = (byte)(col >> 8); o4[c * 4 + 2] = (byte)col;
                o4[c * 4 + 3] = (byte)(1 + 254 * M.Clamp(1 - far[c] * Zhanguo.Core.Campaign.Terrain.Cell / Fine / Fade, 0, 1));
            }
            return o4;
        }

        /// <summary>河的格子不歸任何城，照畫會變成夾在兩岸中間的空白帶：分給最近的那一岸（三格以內）。</summary>
        public static int[] Banks(int[] owner, bool[] river, int w, int h)
        {
            var o = (int[])owner.Clone();
            for (int c = 0; c < o.Length; c++)
            {
                if (owner[c] >= 0 || !river[c]) continue;
                int x = c % w, y = c / w, best = 10;
                for (int j = Math.Max(0, y - 3); j <= Math.Min(h - 1, y + 3); j++)
                    for (int i = Math.Max(0, x - 3); i <= Math.Min(w - 1, x + 3); i++)
                    {
                        int d = (i - x) * (i - x) + (j - y) * (j - y);
                        if (owner[j * w + i] >= 0 && d < best) { best = d; o[c] = owner[j * w + i]; }
                    }
            }
            return o;
        }

        /// <summary>移動範圍的圖，每點兩個位元組：走得到多少、會被攔下多少，128 是邊線。on 每格 0 走不到、1 走得到、2 走得到但會被攔下。</summary>
        public static byte[] Reach(byte[] on, int w, int h)
        {
            int W = w * Fine;
            var o = new byte[W * h * Fine * 2];
            int i0 = w, i1 = -1, j0 = h, j1 = -1;
            for (int c = 0; c < on.Length; c++) if (on[c] > 0) { i0 = Math.Min(i0, c % w); i1 = Math.Max(i1, c % w); j0 = Math.Min(j0, c / w); j1 = Math.Max(j1, c / w); }
            for (int y = Math.Max(0, j0 - 2) * Fine; y < Math.Min(h, j1 + 3) * Fine; y++)
                for (int x = Math.Max(0, i0 - 2) * Fine; x < Math.Min(w, i1 + 3) * Fine; x++)
                {
                    double cx = (x + .5) / Fine - .5, cz = (y + .5) / Fine - .5, all = 0, yes = 0, stop = 0;
                    int a = (int)Math.Round(cx), b = (int)Math.Round(cz);
                    for (int j = b - 2; j <= b + 2; j++)
                        for (int i = a - 2; i <= a + 2; i++)
                        {
                            double k = Math.Exp(-((i - cx) * (i - cx) + (j - cz) * (j - cz)) * 1.2);
                            all += k;
                            if (i < 0 || j < 0 || i >= w || j >= h) continue;
                            byte v = on[j * w + i];
                            if (v > 0) yes += k;
                            if (v == 2) stop += k;
                        }
                    o[(y * W + x) * 2] = (byte)(yes / all * 255); o[(y * W + x) * 2 + 1] = (byte)(stop / all * 255);
                }
            return o;
        }
    }
}
