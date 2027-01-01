using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 大地圖的地面一塊一塊畫。頂點在哪裡由著色器查高度貼圖，這裡只排三角形的順序，所有的塊共用三份。
    /// 一塊有 Points 個點，編號再往後一輪是裙邊：同一個位置往下垂，粗細不同的兩塊接起來才不會露縫。
    /// </summary>
    public static class RealmMesh
    {
        public const int Cols = 92, Rows = 120, Points = (Cols + 1) * (Rows + 1);      // 剛好整除 1840 × 1560
        /// <summary>近、中、遠各隔幾點取一點。</summary>
        public static readonly int[] Every = { 1, 2, 4 };

        /// <summary>離鏡頭 far 公里的地面用第幾級，大約都是一格五個像素以上：明暗另外照坡向貼圖算，格子粗一點看不出來，再細只是白畫。</summary>
        public static int Level(double far) => far < 200 ? 0 : far < 600 ? 1 : 2;

        public static ushort[] Weave(int every)
        {
            var o = new List<ushort>();
            const int w = Cols + 1;
            void Add(int a, int b, int c) { o.Add((ushort)a); o.Add((ushort)b); o.Add((ushort)c); }
            for (int j = 0; j < Rows; j += every)
                for (int i = 0; i < Cols; i += every)
                {
                    int a = j * w + i, b = a + every, c = a + every * w, d = c + every;
                    // 兩種斜法交錯，山脊才不會全往同一邊斜
                    if ((i / every + j / every) % 2 == 0) { Add(a, b, d); Add(a, d, c); } else { Add(a, b, c); Add(b, d, c); }
                }
            void Hang(int left, int right) { Add(left, right, right + Points); Add(left, right + Points, left + Points); }      // 從外面看，左到右
            for (int i = 0; i < Cols; i += every) { Hang(i + every, i); Hang(Rows * w + i, Rows * w + i + every); }
            for (int j = 0; j < Rows; j += every) { Hang(j * w, (j + every) * w); Hang((j + every) * w + Cols, j * w + Cols); }
            return o.ToArray();
        }
    }

    /// <summary>
    /// 大地圖的樹照遠近變疏。每棵有一個先後，拉遠了從後面的開始收，留下來的長大一點補滿；
    /// 先後和距離在著色器（RealmTree.cginc）裡也算一次，兩邊要一致。
    /// </summary>
    public static class RealmWoods
    {
        /// <summary>開始變疏、最疏、開始縮小、完全不見的距離（公里），和最疏時留下多少。</summary>
        public const float Near = 130, Thin = 330, Fade = 480, Gone = 600, Least = .36f;
        /// <summary>畫質低的時候，上面的距離都乘上這個。</summary>
        public const float Light = .55f;
        private const double Gap = .56, Lone = .7;

        public static float Order(float seed) { float v = seed * 17.77f; return v - (float)Math.Floor(v); }

        /// <summary>一塊地上的樹，先收的排在後面。</summary>
        public static RealmLand.Tree[] Plant(RealmLand land, double x0, double z0, double size)
        {
            RealmLand.Tree[] t = land.Trees(x0, z0, size, Gap).ToArray();
            var order = new float[t.Length];
            for (int i = 0; i < t.Length; i++)
            {
                int c = (int)Math.Round(t[i].Z / RealmLand.Step / 2) * land.CoverW + (int)Math.Round(t[i].X / RealmLand.Step / 2);
                // 林子外面、禿山坡上零星的樹，拉遠了只剩一粒黑點，排到最後面去
                if (land.Cover[c * 4] < 130) { float at = (float)(Lone + (1 - Lone) * Order(t[i].Seed)); t[i].Seed = (float)((Math.Floor(t[i].Seed * 17) + at) / 17.77); }
                order[i] = Order(t[i].Seed);
            }
            Array.Sort(order, t);
            return t;
        }

        /// <summary>離鏡頭 far 公里時留下多少；比 1 多一點，最近的才不會有樹正在縮小。</summary>
        public static double Keep(double far) => M.Mix(1.09, Least, M.Smooth(Near, Thin, far));

        /// <summary>這一塊最近的地方離鏡頭 far 公里，畫前面幾棵就夠。</summary>
        public static int Upto(RealmLand.Tree[] trees, double far)
        {
            if (far >= Gone) return 0;
            double keep = Keep(far);
            int lo = 0, hi = trees.Length;
            while (lo < hi) { int m = (lo + hi) / 2; if (Order(trees[m].Seed) < keep) lo = m + 1; else hi = m; }
            return lo;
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
}
