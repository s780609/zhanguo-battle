using System;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 一隊的軍旗：由隊裡一個真的士兵扛著（戰車隊插在車上）。他倒下就由最近的人接手；潰逃時斜扛著破旗跑，沒有人了才倒在地上。
    /// 這裡只算旗杆在哪裡，畫的部分在 FlagView。
    /// </summary>
    public sealed class Standard
    {
        public readonly Unit U;
        /// <summary>扛旗的人。</summary>
        public Man Bearer { get; private set; }
        /// <summary>旗杆的底和頂，Unity 的座標。</summary>
        public V3 Foot, Top;

        private const double Droop = .38;     // 潰逃時旗杆往後斜幾弧度
        private const double Hand = .7;      // 接手要幾秒
        private double hand, fallen, side = 1;
        private V3 foot0, top0;
        private bool placed;

        public Standard(Unit u) { U = u; }

        /// <summary>旗手用的模型，雙手握著旗杆。戰車隊是 null，照原來的樣子。</summary>
        public string Model => U.T.Big || Bearer == null || Bearer.Lead ? null : ModelOf(U);

        public static string ModelOf(Unit u) => u.T.Big ? null : u.T.Cav ? "bearerqi" : "bearer";

        /// <summary>旗杆底在模型裡的位置（x 向前、z 向右）。要和 tools/models 裡旗手的握點一致。</summary>
        public static V3 Grip(bool horse, bool car) => car ? new V3(-1.15, .75, .72) : horse ? new V3(.292, .95, .47) : new V3(.31, .62, .05);

        /// <summary>旗杆多長（公尺，放大前）。</summary>
        public double Length => U.T.Big ? 4.6 : U.T.Cav ? 4.1 : 4.2;

        private static bool Fit(Man m) => m != null && m.Hp > 0 && m.Dead <= 0 && !m.Gone;

        private Man Next()
        {
            int n = U.Men.Count;
            if (n == 0) return null;
            Man best = null;
            double bs = 1e18;
            // 一開始站在第二排中間，前面有人護著；之後由離旗子最近的人接
            Man middle = U.Men[Math.Min(n - 1, U.Files < n ? U.Files + Math.Min(U.Files, n - U.Files) / 2 : n / 2)];
            double x = Bearer?.X ?? middle.X, z = Bearer?.Z ?? middle.Z;
            foreach (Man m in U.Men)
            {
                if (!Fit(m)) continue;
                double s = M.Hyp(m.X - x, m.Z - z) + (m.Lead ? 1e6 : 0) + (m.Down > 0 ? 3 : 0);
                if (s < bs) { bs = s; best = m; }
            }
            return best;
        }

        public void Update(Func<Man, Figure> figure, double dt, double now)
        {
            if (!Fit(Bearer) || Bearer.U != U)
            {
                Man next = Next();
                if (next != null)
                {
                    if (placed) { hand = Hand; foot0 = Foot; top0 = Top; }
                    Bearer = next;
                }
            }
            bool up = Fit(Bearer);
            Torn = Math.Max(0, Math.Min(1, Torn + dt * (U.Rout ? 1.6 : -1.6)));
            if (up)
            {
                // 有人把旗子撿起來
                if (fallen > 0) { fallen = 0; hand = Hand; foot0 = Foot; top0 = Top; }
                Figure f = figure(Bearer);
                V3 g = Grip(U.T.Cav, U.T.Big);
                double tilt = Droop * Torn, c = Math.Cos(tilt), n = Math.Sin(tilt), low = U.T.Big ? 0 : .58;      // 繞著握旗的手往後斜
                V3 a = f.Point(new V3(g.X + n * low, g.Y + low - c * low, g.Z)), b = f.Point(new V3(g.X - n * (Length - low), g.Y + low + c * (Length - low), g.Z));
                hand = Math.Max(0, hand - dt);
                double k = hand / Hand;
                k = k * k * (3 - 2 * k);
                Foot = a + (foot0 - a) * k; Top = b + (top0 - b) * k;
                double l = (Top - Foot).Length, want = (b - a).Length;
                if (k > 0 && l > .01) Top = Foot + (Top - Foot) * (want / l);      // 換手時旗杆不會縮短
                placed = true;
                return;
            }
            if (!placed) return;
            if (fallen == 0) { foot0 = Foot; top0 = Top; side = (U.Cx + U.Cz) % 2 < 1 ? 1 : -1; }
            fallen = Math.Min(1, fallen + dt / 1.1);
            double t = fallen * fallen * 1.5, len = (top0 - foot0).Length, drop = fallen * Math.Max(0, foot0.Y - Ground - .12);
            Foot = new V3(foot0.X, foot0.Y - drop, foot0.Z);
            Top = Foot + new V3(Math.Sin(t) * len * side, Math.Cos(t) * len, 0);
        }

        /// <summary>旗子腳下的地面高度，由畫面填。</summary>
        public double Ground;
        /// <summary>旗面破成什麼樣子：0 完整，1 是潰逃後邊緣撕裂、滿是破洞。重整回來就恢復。</summary>
        public double Torn { get; private set; }
        /// <summary>倒在地上了：0 是立著，1 是躺平。</summary>
        public double Fallen => fallen;
    }

    /// <summary>部隊頭上的旗號疊在一起時往上錯開。</summary>
    public static class Spread
    {
        /// <summary>at 是每面旗想要的位置（y 向下），回傳各要往上移多少，讓寬 w、高 h 的格子互不重疊。最多移 most，再擠就讓它們疊著。</summary>
        public static double[] Up((double X, double Y)[] at, double w, double h, double most = double.MaxValue)
        {
            var up = new double[at.Length];
            var order = new int[at.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => at[a].Y != at[b].Y ? at[b].Y.CompareTo(at[a].Y) : a.CompareTo(b));      // 靠近鏡頭的先佔位置
            for (int i = 1; i < order.Length; i++)
            {
                int me = order[i];
                for (int again = 0; again <= i; again++)
                {
                    bool hit = false;
                    for (int j = 0; j < i; j++)
                    {
                        int o = order[j];
                        double y = at[me].Y - up[me], yo = at[o].Y - up[o];
                        if (Math.Abs(at[me].X - at[o].X) >= w || Math.Abs(y - yo) >= h - 1e-6) continue;
                        up[me] = at[me].Y - yo + h;
                        hit = true;
                    }
                    if (!hit) break;
                }
            }
            for (int i = 0; i < up.Length; i++) up[i] = Math.Min(up[i], most);
            return up;
        }
    }
}
