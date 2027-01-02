using System;
using System.Collections.Generic;

namespace Zhanguo.Core.Theater
{
    /// <summary>找路：二十公尺一格，繞開城和深水，少爬陡坡、少鑽樹林，有路就走路。</summary>
    public sealed class Ways
    {
        private const double Cell = 20;
        private readonly Ground land;
        private readonly int w, h;
        /// <summary>走過一格要多費幾倍的力；0 是過不去。</summary>
        private readonly float[] toll;
        private readonly float[] cost;
        private readonly int[] from, stamp;
        private int round;
        private readonly List<(float Key, int At)> heap = new List<(float, int)>();

        internal Ways(Ground ground)
        {
            land = ground;
            w = (int)(Ground.WideX * 2 / Cell); h = (int)(Ground.WideZ * 2 / Cell);
            toll = new float[w * h]; cost = new float[w * h]; from = new int[w * h]; stamp = new int[w * h];
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) toll[j * w + i] = Toll(X(i), Z(j));
        }

        /// <summary>鋪好路以後，走在路上比較省力。</summary>
        internal void Pave()
        {
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) if (toll[j * w + i] > 0 && toll[j * w + i] < 10 && land.Road(X(i), Z(j)) > .1) toll[j * w + i] *= .75f;
        }

        private float Toll(double x, double z)
        {
            foreach (Fort f in land.Forts) if (f.Off(x, z) < Clear) return 0;
            // 田、兵營、市的地繞過去
            bool built = false;
            foreach (Fort f in land.Forts) for (int k = 0; k < 3; k++) { var p = City.Plot(f, (Work)k); built |= Math.Abs(x - p.X) < p.Rx + 10 && Math.Abs(z - p.Z) < p.Rz + 10; }
            double wet = land.Deep(x, z);
            foreach ((double dx, double dz) in Around) wet = Math.Max(wet, land.Deep(x + dx, z + dz));
            double steep = land.Steep(x, z);
            return (float)(1 + steep * 3 + Math.Max(0, steep - .5) * 14 + land.Wood(x, z) * .5 + (wet > .4 ? 30 : 0) + (built ? 6 : 0));
        }

        private static readonly (double, double)[] Around = { (-8, 0), (8, 0), (0, -8), (0, 8) };
        /// <summary>離城牆至少多遠。</summary>
        public const double Clear = 18;

        private double X(int i) => (i + .5) * Cell - Ground.WideX;
        private double Z(int j) => (j + .5) * Cell - Ground.WideZ;
        private int I(double x) => Math.Max(0, Math.Min(w - 1, (int)((x + Ground.WideX) / Cell)));
        private int J(double z) => Math.Max(0, Math.Min(h - 1, (int)((z + Ground.WideZ) / Cell)));

        private float At(double x, double z) => toll[J(z) * w + I(x)];

        /// <summary>直直走過去就好：沒有城、深水擋著，也不會特別難走。</summary>
        public bool Straight(double ax, double az, double bx, double bz)
        {
            double d = M.Hyp(bx - ax, bz - az), worst = Math.Max(2.2, Math.Max(At(ax, az), At(bx, bz)) + .3);
            int n = (int)(d / 8) + 1;
            for (int k = 1; k < n; k++)
            {
                double x = ax + (bx - ax) * k / n, z = az + (bz - az) * k / n;
                float t = At(x, z);
                if (t > worst || land.Deep(x, z) > .4 || t == 0) return false;
            }
            return true;
        }

        /// <summary>從 a 走到 b 要經過的點，最後一點就是 b。</summary>
        public List<(double X, double Z)> Find(double ax, double az, double bx, double bz)
        {
            var path = new List<(double X, double Z)>();
            if (M.Hyp(bx - ax, bz - az) < 400 && Straight(ax, az, bx, bz)) { path.Add((bx, bz)); return path; }
            int start = Open(ax, az), goal = Open(bx, bz);
            if (!Search(start, goal)) { path.Add((bx, bz)); return path; }
            var cells = new List<int>();
            for (int c = goal; c != start; c = from[c]) cells.Add(c);
            cells.Reverse();
            // 拉直：一路看得到多遠就跳到多遠
            double x = ax, z = az;
            for (int i = 0; i < cells.Count;)
            {
                int far = i;
                for (int k = Math.Min(cells.Count - 1, i + 24); k > i; k--) if (Straight(x, z, X(cells[k] % w), Z(cells[k] / w))) { far = k; break; }
                x = X(cells[far] % w); z = Z(cells[far] / w);
                path.Add((x, z));
                i = far + 1;
            }
            if (path.Count > 0) path[path.Count - 1] = (bx, bz); else path.Add((bx, bz));
            return path;
        }

        /// <summary>沿路走有多遠。</summary>
        public double Long(double ax, double az, double bx, double bz)
        {
            double d = 0;
            foreach ((double x, double z) in Find(ax, az, bx, bz)) { d += M.Hyp(x - ax, z - az); ax = x; az = z; }
            return d;
        }

        /// <summary>這一點所在的格子；落在過不去的地方就找最近走得通的。</summary>
        private int Open(double x, double z)
        {
            int i = I(x), j = J(z);
            if (toll[j * w + i] > 0) return j * w + i;
            for (int r = 1; r < 24; r++)
            {
                int best = -1;
                double least = 1e9;
                for (int b = Math.Max(0, j - r); b <= Math.Min(h - 1, j + r); b++)
                    for (int a = Math.Max(0, i - r); a <= Math.Min(w - 1, i + r); a++)
                    {
                        double d = M.Hyp(X(a) - x, Z(b) - z);
                        if (toll[b * w + a] > 0 && d < least) { least = d; best = b * w + a; }
                    }
                if (best >= 0) return best;
            }
            return j * w + i;
        }

        private bool Search(int start, int goal)
        {
            round++;
            heap.Clear();
            cost[start] = 0; stamp[start] = round; from[start] = start;
            int gi = goal % w, gj = goal / w;
            float Guess(int c) { int a = Math.Abs(c % w - gi), b = Math.Abs(c / w - gj); return (Math.Max(a, b) + .414f * Math.Min(a, b)) * .75f; }
            Push(Guess(start), start);
            while (heap.Count > 0)
            {
                (float key, int c) = Pop();
                if (c == goal) return true;
                if (key > cost[c] + Guess(c) + 1e-3f) continue;
                int ci = c % w, cj = c / w;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int i = ci + di, j = cj + dj;
                        if (di == 0 && dj == 0 || i < 0 || j < 0 || i >= w || j >= h) continue;
                        int n = j * w + i;
                        if (toll[n] == 0) continue;
                        if (di != 0 && dj != 0 && (toll[cj * w + i] == 0 || toll[j * w + ci] == 0)) continue;      // 不從牆角斜切過去
                        float to = cost[c] + (di != 0 && dj != 0 ? 1.414f : 1) * (toll[c] + toll[n]) / 2;
                        if (stamp[n] == round && cost[n] <= to) continue;
                        stamp[n] = round; cost[n] = to; from[n] = c;
                        Push(to + Guess(n), n);
                    }
            }
            return false;
        }

        private void Push(float key, int at)
        {
            heap.Add((key, at));
            int i = heap.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (heap[p].Key <= heap[i].Key) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; }
        }

        private (float, int) Pop()
        {
            (float, int) top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last]; heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int a = i * 2 + 1, b = a + 1, k = i;
                if (a < last && heap[a].Key < heap[k].Key) k = a;
                if (b < last && heap[b].Key < heap[k].Key) k = b;
                if (k == i) break;
                (heap[k], heap[i]) = (heap[i], heap[k]); i = k;
            }
            return top;
        }
    }
}
