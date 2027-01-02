using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>一塊會擋路的大岩石。擋路的範圍是一條膠囊：中心往長軸兩邊各 Half 公尺，粗 R 公尺。</summary>
    public readonly struct Rock
    {
        /// <summary>Kind：0 扁石、1 立石、2 圓石、3 一堆，4 寬岩壁、5 高岩壁、6 斜岩壁。畫的時候照同一個樣子。</summary>
        public readonly double X, Z, Size, Turn, Ax, Az, Half, R;
        public readonly int Kind;

        // 每一種樣子（大小 1 時）的長軸半長和粗細，配合 Art/Scenery.cs 的模型
        private static readonly double[] Long = { .25, 0, 0, .25, 1.75, .85, 1.6 }, Thick = { .95, .75, .9, .95, 1.4, 1.42, 1.48 };

        public Rock(double x, double z, double size, double turn, int kind)
        {
            X = x; Z = z; Size = size; Turn = turn; Kind = kind;
            Ax = Math.Cos(turn); Az = -Math.Sin(turn);
            Half = Long[kind] * size; R = Thick[kind] * size;
        }

        /// <summary>離石頭表面多遠，在裡面是負的。</summary>
        public double Gap(double x, double z)
        {
            double k = M.Clamp((x - X) * Ax + (z - Z) * Az, -Half, Half);
            return M.Hyp(x - X - Ax * k, z - Z - Az * k) - R;
        }

        /// <summary>從 a 直走到 b，途中最靠近時離表面多遠（取樣估計）。</summary>
        internal double Pass(double ax, double az, double bx, double bz)
        {
            double least = 1e9;
            int n = 2 + (int)(M.Hyp(bx - ax, bz - az) / .7);
            for (int i = 1; i <= n; i++) least = Math.Min(least, Gap(ax + (bx - ax) * i / n, az + (bz - az) * i / n));
            return least;
        }
    }

    /// <summary>佈置大岩石，還有遇到石頭怎麼繞。規則和畫面用同一份，看到的石頭就是擋路的石頭。</summary>
    public sealed partial class Map
    {
        private const double RockCell = 8, Berth = 6, Lane = 5.4;      // Berth：離石頭多近就開始繞；Lane：兩塊之間戰車要過得去

        private Rock[] rocks;
        private Dictionary<(int, int), List<int>> near;
        private readonly object making = new object();

        /// <summary>會擋路的大岩石。馬陵的伏兵要從坡上直衝下來，不放。</summary>
        public Rock[] Rocks { get { Scatter(); return rocks; } }

        private double Steep(double x, double z) => M.Hyp(Height(x + 1, z) - Height(x - 1, z), Height(x, z + 1) - Height(x, z - 1)) / 2;

        private void Scatter()
        {
            if (rocks != null) return;
            lock (making)
            {
                if (rocks != null) return;
                List<Rock> all = Id == "maling" || Forest != null ? new List<Rock>() : Strew();
                near = new Dictionary<(int, int), List<int>>();
                for (int i = 0; i < all.Count; i++)
                {
                    Rock r = all[i];
                    double w = Math.Abs(r.Ax) * r.Half + r.R + Berth, d = Math.Abs(r.Az) * r.Half + r.R + Berth;
                    for (int a = Tile(r.X - w); a <= Tile(r.X + w); a++)
                        for (int b = Tile(r.Z - d); b <= Tile(r.Z + d); b++)
                        {
                            if (!near.TryGetValue((a, b), out List<int> l)) near[(a, b)] = l = new List<int>();
                            l.Add(i);
                        }
                }
                rocks = all.ToArray();      // 最後才放上去：別的執行緒看到 rocks 有東西時，near 已經好了
            }
        }

        private static int Tile(double v) => (int)Math.Floor(v / RockCell);

        /// <summary>一次放一對，繞戰場中心轉半圈對稱，兩軍遇到的石頭才一樣。</summary>
        private List<Rock> Strew()
        {
            var all = new List<Rock>();
            long s = (Seed + 77L) * 48271 % 2147483646 + 1;
            double Next() => (s = s * 16807 % 2147483647) / 2147483647.0;
            for (int i = 0; i < 5; i++) Next();
            bool Add(double x, double z, double size, double turn, int kind)
            {
                Rock a = new Rock(x, z, size, turn, kind), b = new Rock(-x, -z, size, turn + Math.PI, kind);
                if (!Free(a) || !Free(b) || Between(a, b) < Lane) return false;
                foreach (Rock o in all) if (Between(a, o) < Lane) return false;
                all.Add(a); all.Add(b);
                return true;
            }
            if (Fort != null)      // 攻城：只在城外兩側放，不對稱也沒關係，攻守本來就不一樣
            {
                for (int i = 0; i < 300 && all.Count < 7; i++)
                {
                    var r = new Rock((Next() < .5 ? -1 : 1) * (70 + Next() * 50), Fort.ZOf(48 + Next() * 130), .8 + Next() * Next() * 1.5, Next() * 7, (int)(Next() * 4));
                    if (Math.Abs(r.X) + r.Half + r.R > Fort.Edge - 3 || Math.Abs(Track(r.Z) - r.X) < 9 || Woods.Any(g => M.Hyp((r.X - g.X) / (g.Rx + 3), (r.Z - g.Z) / (g.Rz + 3)) < 1) || all.Any(o => Between(r, o) < Lane)) continue;
                    all.Add(r);
                }
                return all;
            }
            if (Id == "pass")      // 山壁上的岩層，順著坡面
                for (int i = 0, n = 0; i < 3000 && n < 22; i++)
                {
                    double x = (Next() * 2 - 1) * (FieldX - 12), z = Ridge(x) + (Next() * 2 - 1) * 60, size = 1 + Next() * 1.2;
                    if (Steep(x, z) < .5 || Steep(-x, -z) < .4) continue;
                    double turn = Math.Atan2(Height(x - 1, z) - Height(x + 1, z), Height(x, z - 1) - Height(x, z + 1)) + (Next() - .5) * .4;      // 正面朝下坡
                    if (Add(x, z, size, turn, 4 + (int)(Next() * 3))) n++;
                }
            for (int i = 0, n = 0; i < 1500 && n < (Id == "plain" ? 9 : 14); i++)
            {
                double x = (Next() * 2 - 1) * (FieldX - 8), z = (Next() * 2 - 1) * (FieldZ - 8), size = .8 + Next() * Next() * 1.6, turn = Next() * 7;
                if (Id == "river") z = River(x) + (Next() < .5 ? -1 : 1) * (10 + Next() * 5);
                else if (Id == "pass") z = Ridge(x) + (Next() * 2 - 1) * 48;
                else if (Math.Abs(x) < 95 && Math.Abs(z) < 175) continue;      // 平原中間留給兩軍擺陣
                if (Id == "pass" && Steep(x, z) < .18) continue;
                if (Add(x, z, size, turn, (int)(Next() * 4))) n++;
            }
            return all;
        }

        private static double Between(Rock a, Rock b)
        {
            double least = 1e9;
            for (double k = -1; k <= 1; k += .125) least = Math.Min(least, a.Gap(b.X + b.Ax * b.Half * k, b.Z + b.Az * b.Half * k) - b.R);
            return least;
        }

        /// <summary>起始位置、路、淺灘、樹林、界線邊都要空著。</summary>
        private bool Free(Rock r)
        {
            double w = r.Half + r.R;
            if (Math.Abs(r.X) + w > FieldX - 3 || Math.Abs(r.Z) + w > FieldZ - 3) return false;
            if (Math.Abs(r.X) - w < 96 && Math.Abs(r.Z) + w > 50 && Math.Abs(r.Z) - w < 176) return false;
            for (double at = r.Z - w; at <= r.Z + w; at += 1.5) if (Math.Abs(Track(at) - r.X) < w + 6) return false;
            if (HasRiver) foreach (double f in Fords) if (Math.Abs(r.X - f) < w + 18) return false;
            if (Gaps != null) foreach (double g in Gaps) if (Math.Abs(r.X - g) < w + 9) return false;
            foreach (Grove g in Woods) if (M.Hyp((r.X - g.X) / (g.Rx + w), (r.Z - g.Z) / (g.Rz + w)) < 1.08) return false;
            return true;
        }

        private List<int> RocksBy(double x, double z)
        {
            Scatter();
            if (rocks.Length == 0) return null;
            return near.TryGetValue((Tile(x), Tile(z)), out List<int> l) ? l : null;
        }

        /// <summary>落在石頭裡就推到石頭邊。body 是身體的半徑。有推就回傳 true。</summary>
        public bool Clear(ref double x, ref double z, double body)
        {
            List<int> l = RocksBy(x, z);
            if (l == null) return false;
            bool moved = false;
            foreach (int i in l)
            {
                Rock r = rocks[i];
                double k = M.Clamp((x - r.X) * r.Ax + (z - r.Z) * r.Az, -r.Half, r.Half), dx = x - r.X - r.Ax * k, dz = z - r.Z - r.Az * k, d = M.Hyp(dx, dz), want = r.R + body;
                if (d >= want) continue;
                if (d < 1e-6) { dx = -r.Az; dz = r.Ax; d = 1; }      // 正好在中線上，往側面推
                x = r.X + r.Ax * k + dx / d * want; z = r.Z + r.Az * k + dz / d * want;
                moved = true;
            }
            return moved;
        }

        /// <summary>要去 (tx, tz) 但前面有石頭：改成先走到石頭較近的一角。</summary>
        public void Around(double x, double z, ref double tx, ref double tz, double body)
        {
            List<int> l = RocksBy(x, z);
            if (l == null) return;
            foreach (int i in l)
            {
                Rock r = rocks[i];
                double far = M.Hyp(tx - x, tz - z), see = 2 * (r.Half + r.R + Berth), cut = far > see ? see / far : 1;
                if (r.Pass(x, z, x + (tx - x) * cut, z + (tz - z) * cut) >= body - .05) continue;
                double q = r.R + body + .25, best = 1e9, bx = tx, bz = tz;
                for (int c = 0; c < 4; c++)
                {
                    double a = (c < 2 ? 1 : -1) * (r.Half + q), b = (c % 2 == 0 ? 1 : -1) * q, kx = r.X + r.Ax * a - r.Az * b, kz = r.Z + r.Az * a + r.Ax * b, go = M.Hyp(kx - x, kz - z);
                    if (go < .4 || r.Pass(x, z, kx, kz) < body - .05) continue;
                    double way = go + M.Hyp(tx - kx, tz - kz) + (r.Pass(kx, kz, tx, tz) < body - .05 ? r.R * 2 : 0);
                    if (way < best) { best = way; bx = kx; bz = kz; }
                }
                tx = bx; tz = bz;
                return;
            }
        }
    }
}
