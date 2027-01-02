using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Core
{
    /// <summary>攻城時的三個地方。</summary>
    public enum Ward { Out, Wall, In }

    /// <summary>上牆的路：雲梯或馬道，是一條從下到上的折線。走在上面的人掛在線上，不和別人擠。</summary>
    public sealed class Stair
    {
        public readonly bool Ladder;
        /// <summary>幾個人並排。</summary>
        public readonly int Lanes;
        /// <summary>折線的點，和到每一點為止走了多長。</summary>
        public readonly (double X, double Z, double H)[] Path;
        private readonly double[] sum;
        public readonly double Long;
        /// <summary>正在上面的人。</summary>
        public readonly List<Man> On = new List<Man>();

        internal Stair(bool ladder, int lanes, params (double X, double Z, double H)[] path)
        {
            Ladder = ladder; Lanes = lanes; Path = path; sum = new double[path.Length];
            for (int i = 1; i < path.Length; i++) { double dx = path[i].X - path[i - 1].X, dz = path[i].Z - path[i - 1].Z, dh = path[i].H - path[i - 1].H; sum[i] = sum[i - 1] + Math.Sqrt(dx * dx + dz * dz + dh * dh); }
            Long = sum[path.Length - 1];
        }

        /// <summary>同一條路，上面沒有人。每場戰鬥用自己的一份。</summary>
        internal Stair Copy() => new Stair(Ladder, Lanes, Path);

        /// <summary>牆上那一頭在哪裡。</summary>
        public double X => Path[Path.Length - 1].X;
        public (double X, double Z) Foot => (Path[0].X, Path[0].Z);
        public (double X, double Z) Top => (Path[Path.Length - 1].X, Path[Path.Length - 1].Z);

        /// <summary>走了 s 公尺的地方。</summary>
        public void At(double s, out double x, out double z, out double h)
        {
            int i = 1;
            while (i < Path.Length - 1 && s > sum[i]) i++;
            double k = M.Clamp((s - sum[i - 1]) / (sum[i] - sum[i - 1]), 0, 1);
            x = M.Mix(Path[i - 1].X, Path[i].X, k); z = M.Mix(Path[i - 1].Z, Path[i].Z, k); h = k >= 1 ? Path[i].H : M.Mix(Path[i - 1].H, Path[i].H, k);
        }
    }

    /// <summary>
    /// 一座城：直牆橫過整個戰場，中間一道城門；牆後是馬路和廣場，其他地方是民居。規則和畫面用同一份。
    /// 位置用沿牆的 x 和離牆中線的 o（城外是正的）說。尺寸見 docs/siege/models.md。
    /// </summary>
    public sealed class Fort
    {
        /// <summary>牆的半厚、城門臺的半厚和半寬、門洞的半寬、門板的位置；走道的內外緣。</summary>
        public const double Half = 4, Block = 5, GateHalf = 10, Door = 3.2, Leaf = 1.5, WalkIn = -2.7, WalkOut = 2.5;
        /// <summary>敵樓的半寬和往外凸到哪裡；馬道的外緣。</summary>
        public const double TowerHalf = 5, TowerOut = 7, RampOut = 7;
        /// <summary>牆後馬路的寬度、廣場的半寬、城內多深；戰場左右的邊界。</summary>
        public const double Street = 24, Plaza = 64, Rear = 114, Edge = 124;
        /// <summary>牆離戰場中心多遠，攻方離牆多遠開始。</summary>
        public const double Away = 60, Start = 130;
        private static readonly double[] Tops = { 0, 5, 7.5, 10 };

        public readonly int Level, Holder, Out;
        public readonly double Z, Top, Gate;
        /// <summary>城的中線在哪個 x。單獨一場攻城戰永遠是 0。</summary>
        public readonly double Mid;
        /// <summary>單獨立在野外的城（一張天下）：四面都是牆，可以繞到旁邊和背後。平常的攻城戰，牆一路延伸到戰場邊上。</summary>
        public readonly bool Alone;
        /// <summary>單獨立著的城，外牆面在哪裡：左、右的 x，和正面牆往後多深。</summary>
        public readonly double West, East;
        public const double Back = 165;
        /// <summary>沿牆排開的零件（wall、wallgap、gate、tower）和中心的位置。</summary>
        public readonly (string Kind, double X)[] Pieces;
        public readonly double[] Towers;
        public readonly Stair[] Ramps;

        internal Fort(int level, int holder, double gate) : this(level, holder, gate, holder == 1 ? 1 : -1, 0, -Away * (holder == 1 ? 1 : -1), false) { }

        /// <summary>立在野外的城。@out 是城門朝哪邊，1 朝南，-1 朝北；mid、z 是正面那道牆的中點。</summary>
        public static Fort Stand(int level, int holder, int @out, double mid, double z) => new Fort(level, holder, 0, @out, mid, z, true);

        /// <summary>同一座城換人守，或牆升了一級。</summary>
        public Fort Turn(int holder, int? level = null) => new Fort(level ?? Level, holder, 0, (int)Out, Mid, Z, true);

        private Fort(int level, int holder, double gate, int @out, double mid, double z, bool alone)
        {
            Level = level; Holder = holder; Out = @out; Z = z; Top = Tops[level]; Gate = mid + gate * Out; Mid = mid; Alone = alone;
            var all = new List<(string, double)> { ("gate", Gate) };
            foreach (int way in new[] { -1, 1 })
            {
                double at = Gate + GateHalf * way;
                for (int i = 0; Math.Abs(at - mid) < 172 || (at - mid) * way < 0; i++)      // 城門旁一段牆就是敵樓，之後每三段牆一座
                {
                    bool tower = i % 4 == 1;
                    double half = tower ? TowerHalf : 6;
                    all.Add((tower ? "tower" : "wall", at + half * way));
                    at += half * 2 * way;
                }
            }
            West = all.Min(p => p.Item2 - Joint(p.Item1)) - 10; East = all.Max(p => p.Item2 + Joint(p.Item1)) + 10;      // 城角再多十公尺
            // 馬道往外走上去，頂上的平臺正對著走道內側有缺口的那一段牆
            double[] gaps = { Gate - 84, Gate - 38, Gate + 38, Gate + 84 };
            Pieces = all.Select(p => gaps.Any(g => Math.Abs(g - p.Item2) < .01) ? ("wallgap", p.Item2) : p).ToArray();
            Towers = Pieces.Where(p => p.Kind == "tower").Select(p => p.X).ToArray();
            Ramps = gaps.Select(g =>
            {
                int way = g < Gate ? -1 : 1;
                return new Stair(false, 3, (g - (2 * Top + 1.5) * way, ZOf(-5.5), 0), (g - 1.5 * way, ZOf(-5.5), Top), (g, ZOf(-5.5), Top), (g, ZOf(-1.8), Top));
            }).ToArray();
        }

        private static double Joint(string kind) => kind == "gate" ? GateHalf : kind == "tower" ? TowerHalf : 6;

        public double O(double z) => (z - Z) * Out;

        /// <summary>在城外的地上。野外的城，左右和背後也是城外。</summary>
        public bool Beyond(double x, double z)
        {
            double o = O(z);
            return o > 0 || Alone && (o < -Rear - 10 || Math.Abs(x - Mid) > Edge + 10);
        }

        /// <summary>這一點在哪一座城的城圈裡（but 那一座不算），沒有就是 null。</summary>
        internal static Fort In(List<Fort> all, Fort but, double x, double z)
        {
            foreach (Fort f in all) if (f != but && f.O(z) <= 0 && !f.Beyond(x, z)) return f;
            return null;
        }

        /// <summary>離城的外牆多遠，在城裡是負的。</summary>
        public double Off(double x, double z) { double o = O(z); return Math.Max(Math.Max(West - x, x - East), Math.Max(-Back - o, o - Block)); }
        public double ZOf(double o) => Z + o * Out;

        /// <summary>朝城外的方向。</summary>
        public double Facing => Out * Math.PI / 2;

        /// <summary>旗臺。</summary>
        public double FlagX => Gate;
        public double FlagZ => ZOf(-70);

        /// <summary>戰場的界線。</summary>
        public Bounds2 Bounds { get { double a = ZOf(-Rear), b = ZOf(Start + 80); return new Bounds2(Mid - Edge, Mid + Edge, Math.Min(a, b), Math.Max(a, b)); } }

        public bool InDoor(double x) => Math.Abs(x - Gate) < Door;

        /// <summary>地上的這一點在哪裡；牆的範圍算牆上，門洞不算。</summary>
        public Ward At(double x, double z)
        {
            double o = O(z);
            if (Alone && (x < West || x > East || o < 0 && Beyond(x, z))) return Ward.Out;
            return Math.Abs(o) < (Math.Abs(x - Gate) < GateHalf ? Block : Half) && !InDoor(x) ? Ward.Wall : o > 0 ? Ward.Out : Ward.In;
        }

        /// <summary>從上面往下看，這一點的牆頂或馬道有多高；不在牆上就是 null。</summary>
        public double? Deck(double x, double z)
        {
            double o = O(z);
            if (Math.Abs(x - Mid) > Edge + 2) return null;
            if (Math.Abs(o) <= (Math.Abs(x - Gate) < GateHalf ? Block : Half)) return Top;
            if (o > 0) { if (o <= TowerOut) foreach (double t in Towers) if (Math.Abs(x - t) <= TowerHalf) return Top; return null; }
            if (o < -RampOut) return null;
            foreach (Stair r in Ramps)
            {
                double way = Math.Sign(r.X - r.Path[0].X), up = (x - r.Path[0].X) * way, far = Math.Abs(r.X - r.Path[0].X) + 1.5;
                if (up >= 0 && up <= far) return Math.Min(Top, up / 2);
            }
            return null;
        }

        /// <summary>點在城門的正面或背面，不是城門臺上面。</summary>
        public bool AtGate(double x, double z) => Math.Abs(x - Gate) < Door + 1.5 && Math.Abs(O(z)) > Block - .8 && Math.Abs(O(z)) < Block + .8;

        /// <summary>離 x 最近、可以架雲梯的地方：避開城門臺和敵樓。</summary>
        public double Hook(double x)
        {
            double best = x, least = 1e9;
            bool Good(double v)
            {
                if (Math.Abs(v - Mid) > Edge - 3 || Math.Abs(v - Gate) < GateHalf + 1.5) return false;
                foreach (double t in Towers) if (Math.Abs(v - t) < TowerHalf + 1.5) return false;
                return true;
            }
            for (double v = Mid - Edge; v <= Mid + Edge; v += .5) if (Good(v) && Math.Abs(v - x) < least) { least = Math.Abs(v - x); best = v; }
            return best;
        }

        /// <summary>雲梯車停好時，車的中心離牆多遠；梯子的轉軸在車頭上方。</summary>
        public double CartAt => 3 + (Top + .4) * .4452 + 1.6;

        /// <summary>在 x 架一座雲梯：上車，爬梯，翻過女牆。</summary>
        internal Stair Lean(double x)
        {
            double c = CartAt;
            return new Stair(true, 2, (x, ZOf(c + 2.5), 0), (x, ZOf(c + 1.8), 1), (x, ZOf(c - 1.6), 1), (x, ZOf(2.9), Top + 1.5), (x, ZOf(1.5), Top));
        }

        /// <summary>站在地上的人撞到牆、馬道、房子就推出來。shut：城門對這個人是關著的。有推就回傳 true。</summary>
        public bool Clear(ref double x, ref double z, double body, bool shut)
        {
            double o = O(z), px = x, po = o;
            if (Alone && o <= Block + body)
            {
                if (x < West || x > East)
                {
                    if (o < -Back - body || x < West - body || x > East + body) return false;
                    x = x < West ? West - body : East + body;      // 貼著側牆的外面
                    return true;
                }
                if (o < -Back - body) return false;
                if (Beyond(x, z) && o <= 0)
                {
                    // 撞到側牆、後牆：從最近的一面推出去
                    double w = x - West, e = East - x, b = o + Back, least = Math.Min(b, Math.Min(w, e));
                    if (least == b) o = -Back - body; else x = least == w ? West - body : East + body;
                    z = ZOf(o);
                    return true;
                }
                if (o <= 0) { x = M.Clamp(x, Mid - Edge, Mid + Edge); o = Math.Max(o, -Rear); }      // 城裡能走的就這麼大
            }
            else if (Alone && (x < West || x > East)) return false;
            if (o < -(Half + Street) - .01 && Math.Abs(x - Mid) > Plaza - body)
            {
                // 民居：往廣場或馬路推，看哪邊近
                double side = Math.Abs(x - Mid) - (Plaza - body), back = -(Half + Street - body) - o;
                if (side < back) x = Mid + Math.Sign(x - Mid) * (Plaza - body); else o = -(Half + Street - body);
            }
            else if (InDoor(x) && Math.Abs(o) < Block + body)
            {
                x = M.Clamp(x, Gate - Door + body, Gate + Door - body);
                if (shut && Math.Abs(o - Leaf) < body + .15) o = Leaf + (o > Leaf ? 1 : -1) * (body + .15);
            }
            else
            {
                double face = Math.Abs(x - Gate) < GateHalf ? Block : Half;
                if (o > 0) o = Math.Max(o, face + body); else o = Math.Min(o, -face - body);
                if (o > 0) { foreach (double t in Towers) Juts(ref x, ref o, t - TowerHalf, t + TowerHalf, TowerOut, 1, body); }
                else foreach (Stair r in Ramps) { double far = r.X + Math.Sign(r.X - Gate) * 1.5; Juts(ref x, ref o, Math.Min(r.Path[0].X, far), Math.Max(r.Path[0].X, far), RampOut, -1, body); }
            }
            if (x == px && o == po) return false;
            z = ZOf(o);
            return true;
        }

        /// <summary>從牆面凸出來的敵樓、馬道：從最近的一邊推出去；貼在側面的順便往外讓一點，才繞得過去。</summary>
        private static void Juts(ref double x, ref double o, double lo, double hi, double far, int way, double body)
        {
            double a = x - lo + body, b = hi + body - x, c = far + body - o * way;
            if (a <= 0 || b <= 0 || c <= 0) return;
            if (c <= a && c <= b) { o = (far + body) * way; return; }
            x = a < b ? lo - body : hi + body;
            o += way * Math.Min(c, .05);
        }
    }
}
