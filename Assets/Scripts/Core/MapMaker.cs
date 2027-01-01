using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>
    /// 隨機產生自由會戰的地圖。小丘、樹林、河道、淺灘、山口的位置和大小由種子決定；
    /// 全部繞戰場中心轉半圈對稱，兩軍面對的地形才會一樣。
    /// </summary>
    internal sealed class MapMaker
    {
        /// <summary>兩軍起始的地方（半寬、最近、最遠）：不長樹，也不放小丘。</summary>
        private const double CampX = 88, CampNear = 54, CampFar = 172;

        private struct Hill { public double X, Z, R, H; }

        private long s;
        private readonly Map map;
        private readonly List<Hill> hills = new List<Hill>();
        private readonly List<Grove> woods = new List<Grove>();

        private double Next() => (s = s * 16807 % 2147483647) / 2147483647.0;
        private double Any(double a, double b) => a + Next() * (b - a);
        private int Side => Next() < .5 ? -1 : 1;

        public static Map Make(string kind, int[] of) => kind == "siege" ? Siege(of[0], of[1], of.Length > 2 ? of[2] : 1) : new MapMaker(kind, of[0]).map;

        private MapMaker(string kind, int seed)
        {
            s = Math.Abs((long)seed) * 48271 % 2147483646 + 1;
            for (int i = 0; i < 4; i++) Next();      // 相近的種子一開始抽到的數字也相近
            double which = Next();
            if (kind == "any") kind = Map.Fields[(int)(which * 3)];
            map = new Map { Id = kind, Name = Map.All[kind].Name, Seed = seed, Key = $"{kind}:{seed}" };
            if (kind == "pass") Pass(); else if (kind == "river") River(); else Plain();
            map.Woods = woods.ToArray();
        }

        /* ---- 攻城 ---- */

        private MapMaker(int seed)
        {
            s = Math.Abs((long)seed) * 48271 % 2147483646 + 1;
            for (int i = 0; i < 4; i++) Next();
            map = new Map { Id = "siege", Name = "攻城", Seed = seed };
        }

        /// <summary>城外的樹林、緩丘和路由種子決定。守方換邊就整張圖轉半圈。</summary>
        private static Map Siege(int seed, int level, int holder)
        {
            var k = new MapMaker(seed);
            Map map = k.map;
            Fort f = map.Fort = new Fort(level, holder, k.Any(-30, 30));
            map.Key = $"siege:{seed}:{level}:{holder}";
            double bend = k.Any(6, 16), turn = k.Any(-1.2, 1.2), swell = k.Any(.5, .8);
            // 路從城門直直出來，離開弩的射程才開始彎
            map.Track = z => f.Gate + f.Out * bend * (M.Sin(f.O(z) / 46 + turn) - M.Sin(40 / 46.0 + turn)) * M.Smooth(40, 90, f.O(z));
            map.Road = _ => f.Gate;
            void Grow(double x, double o, double rx, double ro)
            {
                x = M.Clamp(x, -Fort.Edge - 20, Fort.Edge + 20);
                double z = f.ZOf(o);
                if (Math.Abs(x * f.Out - map.Track(z)) < rx + 7 || k.woods.Any(g => M.Hyp((g.X - x * f.Out) / (g.Rx + rx + 5), (g.Z - z) / (g.Rz + ro + 5)) < 1)) return;
                k.woods.Add(new Grove(x * f.Out, z, rx, ro));
            }
            for (int i = 0; i < 9; i++) Grow(k.Side * k.Any(82, 128), k.Any(70, 190), k.Any(13, 22), k.Any(14, 30));      // 兩側的樹林，攻方可以藏人
            for (int i = 0; i < 2; i++) Grow(k.Any(-70, 70), k.Any(66, 84), k.Any(8, 12), k.Any(6, 9));      // 中間的小樹叢
            map.Woods = k.woods.ToArray();
            for (int i = 2 + (int)(k.Next() * 2); i > 0; i--) k.hills.Add(new Hill { X = k.Side * k.Any(70, 118), Z = f.ZOf(k.Any(95, 170)), R = k.Any(38, 56), H = k.Any(2.5, 4.5) });
            Hill[] up = k.hills.ToArray();
            map.Height = (x, z) =>
            {
                double o = f.O(z), far = Math.Max(Math.Abs(x) - Fort.Edge, o - (Fort.Start + 80));
                return (Swell(x * .6, z * .6) * swell + Lift(up, x, z)) * M.Smooth(14, 46, o) + M.Smooth(6, 90, far) * M.Smooth(16, 60, o) * (15 + Swell(x, z) * 4);
            };
            string tall = level == 1 ? "牆不高" : level == 2 ? "牆高七公尺半" : "牆高十公尺";
            map.Text = $"{tall}，正面一道城門。衝車撞門，雲梯上牆；守住牆頭和城門，或撐到攻方退兵。";
            return map;
        }

        /// <summary>地面的細微起伏。只用餘弦，轉半圈後完全相同。</summary>
        private static double Swell(double x, double z) => M.Cos(x * .07 + z * .05) + M.Cos(x * .13 - z * .09) * .6 + M.Cos(z * .21 + x * .03) * .3;

        private static double Lift(Hill[] all, double x, double z)
        {
            double h = 0;
            foreach (Hill k in all)
            {
                double dx = x - k.X, dz = z - k.Z, d = dx * dx + dz * dz;
                if (d < k.R * k.R) h += k.H * (1 - M.Smooth(0, k.R, Math.Sqrt(d)));
            }
            return h;
        }

        /// <summary>路在戰場外要接到固定的城門和營寨。</summary>
        private static double Home(double x, double home, double z) => x + (home - x) * M.Smooth(190, 290, Math.Abs(z));

        private static string Count(int n) => "零一二三四五六七八九十"[Math.Min(n, 10)].ToString();

        /* ---- 三種地形 ---- */

        private void Plain()
        {
            double bend = Any(4, 16), k = Any(34, 60), turn = Any(-1.2, 1.2);
            map.Track = z => Home(bend * M.Sin(z / k + turn), 0, z);
            bool crown = Next() < .3;      // 正中央一座高地，兩軍搶著上
            if (crown) Raise(0, 0, Any(38, 46));
            int near = crown ? 0 : 1 + (int)(Next() * 2);
            for (int i = 0; i < near; i++) Try(() => Raise(Any(34, 104) * Side, Any(-16, 16), Any(32, 44)));
            for (int i = 2 + (int)(Next() * 3); i > 0; i--) Outer(0);
            Thickets((int)(Next() * 3), 1 + (int)(Next() * 2));
            Hill[] up = hills.ToArray();
            double swell = Any(.55, .95);
            map.Height = (x, z) => Swell(x * .6, z * .6) * swell + Lift(up, x, z) + Map.Rim(x, z) * (16 + Swell(x, z) * 4);
            int inner = hills.Count(h => Math.Abs(h.Z) < 30 && Math.Abs(h.X) < 130), copse = Copses;
            map.Text = (crown ? "正中央有一座高地，先佔住的有利" : inner > 0 ? $"中間有{Count(inner)}座小丘，佔高處有利" : "中間一片開闊") + (copse > 0 ? $"；戰線上有{Count(copse)}片小樹林。" : "；樹林都在兩側。");
        }

        private void Pass()
        {
            double wide = Any(12, 26), bend = Any(2, 7), k = Any(18, 30), thick = Any(27, 40), curve = Any(0, 16) * Side, long1 = Any(60, 105), tall = Any(12, 15);
            double[] far = Next() < .4 ? new[] { Any(98, 126), Any(192, 216) } : new[] { Any(135, 212) };
            map.Gaps = far.SelectMany(g => new[] { -g, g }).ToArray();
            map.Track = z => Home(bend * M.Sin(z / k), 0, z);
            map.Ridge = x => curve * M.Sin(x / long1);
            for (int i = 1 + (int)(Next() * 3); i > 0; i--) Outer(82);
            Thickets(0, 1 + (int)(Next() * 2));
            Hill[] up = hills.ToArray();
            double[] gaps = map.Gaps;
            map.Height = (x, z) =>
            {
                double q = (z - map.Ridge(x)) / thick, r = M.Exp(-(q * q)), gap = 1;
                foreach (double g in gaps) gap *= M.Smooth(10, 26, Math.Abs(x - g));
                return Swell(x, z) * .25 + r * gap * M.Smooth(wide, wide + 19, Math.Abs(x - bend * M.Sin(z / k))) * (tall + Swell(x, z) * 1.3) + Lift(up, x, z) + Map.Rim(x, z) * 20;
            };
            map.Text = $"中間兩山夾一口，山口{(wide < 16 ? "很窄" : wide < 21 ? "不寬" : "較寬")}；兩側離中路約 {Math.Round(far[0] / 10) * 10:0} 公尺處" + (far.Length > 1 ? "和更遠處各有缺口，可以繞過去。" : "各有一個缺口，繞得過去但很遠。");
        }

        private void River()
        {
            double a = Any(4, 10), k = Any(Math.Max(32, a * 3.8), 62), b = Any(0, 4), l = Any(75, 115);
            int s1 = Side, s2 = Side;
            map.HasRiver = true;
            map.Stream = x => (s1 * a * M.Sin(x / k) + s2 * b * M.Sin(x / l)) * (1 - .6 * M.Smooth(170, 250, Math.Abs(x)));
            bool centre = Next() < .35;
            double near = centre ? Any(86, 118) : Any(27, 70), edge = centre ? Any(186, 212) : Any(142, 200);
            map.Fords = centre ? new[] { 0, -near, near, -edge, edge } : new[] { -near, near, -edge, edge };
            // 南北兩條路各走一處淺灘。南路走河道偏南的那一處，兩條路才不會在同一段重疊
            double road = centre ? 0 : map.River(near) >= 0 ? near : -near, bank = map.River(road), home = Math.Sign(road) * 44, sway = Any(2, 6), w = Any(20, 32);
            map.Track = z => z >= bank ? Home(road + sway * M.Sin((z - bank) / w), home, z) : z <= -bank ? Home(-road + sway * M.Sin((z + bank) / w), -home, z) : 1e4;
            for (int i = 1 + (int)(Next() * 3); i > 0; i--) Outer(34);
            Thickets((int)(Next() * 2), 1 + (int)(Next() * 2));
            Hill[] up = hills.ToArray();
            map.Height = (x, z) =>
            {
                double r = 1 - M.Smooth(6, 13, Math.Abs(z - map.River(x)));
                return (Swell(x * .7, z * .7) * .4 + .5 + Lift(up, x, z)) * (1 - r) - r * (2 - 1.2 * map.FordAt(x)) + Map.Rim(x, z) * (14 + Swell(x, z) * 4);
            };
            int high = hills.Count;
            map.Text = (centre ? "正中央有一處淺灘，兩側還有四處" : $"中間有兩處淺灘，相隔約 {Math.Round(near / 5) * 10:0} 公尺，兩側遠處還有兩處") + $"；兩岸有{Count(high)}座高地。在深水裡很吃虧。";
        }

        /* ---- 小丘和樹林 ---- */

        private void Try(Func<bool> one) { for (int i = 0; i < 60; i++) if (one()) return; }

        /// <summary>放一座小丘和對面的另一座。太靠近別座就不放。</summary>
        private bool Raise(double x, double z, double r)
        {
            bool alone = x == 0 && z == 0;
            if (!alone && M.Hyp(x, z) * 2 < r * 1.7) return false;
            if (hills.Any(h => M.Hyp(h.X - x, h.Z - z) < (h.R + r) * .85)) return false;
            var one = new Hill { X = x, Z = z, R = r, H = r * .135 };
            hills.Add(one);
            if (!alone) hills.Add(new Hill { X = -x, Z = -z, R = r, H = one.H });
            return true;
        }

        /// <summary>兩側或背後的高地，離中線至少 clear。</summary>
        private void Outer(double clear) => Try(() =>
        {
            double r = Any(46, 64);
            bool rear = Next() < .4;
            double x = (rear ? Any(0, 200) : Any(150, 205)) * Side, z = (rear ? CampFar + r + Any(-14, 20) : Any(clear > 0 ? clear + r : 0, 225)) * Side;
            if (Math.Abs(x) + r > Map.FieldX + 6 || Math.Abs(z) + r > Map.FieldZ + 6) return false;
            return Raise(x, z, r);
        });

        private int Copses => woods.Count(g => Math.Abs(g.X) < 80 && Math.Abs(g.Z) < CampNear);

        /// <summary>兩側的長林最先放，一定有；再來是中間的小樹林，最後是遠處。</summary>
        private void Thickets(int middle, int flank)
        {
            for (int i = 0; i < flank; i++) Try(() => Plant(Any(104, 128), Any(-105, 105), Any(14, 22), i == 0 ? Any(34, 56) : Any(18, 34)));
            for (int i = 0; i < middle; i++) Try(() => Plant(Any(18, 66) * Side, Any(6, 40) * Side, Any(11, 20), Any(8, 13)));
            for (int i = 2 + (int)(Next() * 2); i > 0; i--) Try(() => Plant(Any(170, 225), Any(-225, 225), Any(20, 32), Any(28, 46)));
            for (int i = 1 + (int)(Next() * 2); i > 0; i--) Try(() => Plant(Any(10, 170) * Side, Any(206, 262), Any(26, 40), Any(14, 22)));
        }

        /// <summary>種一片樹林和對面的另一片。擋到起始位置、路、河、山口就不種。</summary>
        private bool Plant(double x, double z, double rx, double rz)
        {
            if (Math.Abs(x) + rx > Map.FieldX - 8 || Math.Abs(z) + rz > Map.FieldZ - 8) return false;
            if (Math.Abs(x) - rx < CampX && Math.Abs(z) + rz > CampNear && Math.Abs(z) - rz < CampFar) return false;
            var one = new Grove(x, z, rx, rz);
            var two = new Grove(-x, -z, rx, rz);
            bool Apart(Grove p, Grove q) => Math.Abs(p.X - q.X) > (p.Rx + q.Rx) * .95 || Math.Abs(p.Z - q.Z) > (p.Rz + q.Rz) * .95;
            if (!Apart(one, two) || woods.Any(g => !Apart(one, g))) return false;
            foreach (Grove g in new[] { one, two })
                for (double at = g.Z - g.Rz * 1.1; at <= g.Z + g.Rz * 1.1; at += 3)
                    if (Math.Abs(map.Track(at) - g.X) < g.Rx * 1.1 + 5) return false;
            if (map.HasRiver) for (double at = x - rx * 1.1; at <= x + rx * 1.1; at += 3) if (Math.Abs(z - map.River(at)) < rz * 1.1 + 15) return false;
            if (map.Gaps != null && Math.Abs(z) - rz < 62) foreach (double g in map.Gaps) if (Math.Abs(x - g) < rx + 18) return false;
            woods.Add(one); woods.Add(two);
            return true;
        }
    }
}
