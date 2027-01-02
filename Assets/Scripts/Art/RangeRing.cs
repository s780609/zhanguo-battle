using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 地上的射程圈：一段一段的虛線。好幾隊的圈疊在一起時只留外圍，才看得出整群打得到哪裡。
    /// 射程從隊伍中心算起（Battle.StepMen），弓弩隊會自己轉向，不分前後；平地上是一個圓，坡上往低處伸、往高處縮。
    /// </summary>
    public static class RangeRing
    {
        public readonly struct Circle
        {
            public readonly double X, Z, R;
            private readonly double[] far;      // 各個方向射得多遠，從東邊開始繞一圈；平地上省略
            public Circle(double x, double z, double r, double[] far = null) { X = x; Z = z; R = r; this.far = far; }

            /// <summary>往 a 的方向射得多遠。</summary>
            public double Far(double a)
            {
                if (far == null) return R;
                double k = a / (2 * Math.PI) * far.Length;
                int i = (int)Math.Floor(k), n = far.Length;
                return M.Mix(far[(i % n + n) % n], far[((i + 1) % n + n) % n], k - i);
            }
        }

        /// <summary>一小段弧，角度從 A0 到 A1。</summary>
        public readonly struct Dash
        {
            public readonly Circle On;
            public readonly double A0, A1;
            public Dash(Circle on, double a0, double a1) { On = on; A0 = a0; A1 = a1; }
        }

        private const double Long = 3.6, Gap = 2.4;

        /// <summary>這一隊現在射得多遠；不會射、箭射完了、潰逃、還沒開始的伏兵都是 0。</summary>
        public static double Of(Unit u) => u.Live && u.T.Range > 0 && u.Ammo > 0 ? u.T.Range : 0;

        /// <summary>這一隊的射程圈，照地的高低伸縮：往低處射得遠，往高處射不遠。</summary>
        public static Circle Around(Battle w, Unit u)
        {
            const int n = 48;
            double r = Of(u), h = w.Map.Height(u.Cx, u.Cz);
            if (r <= 0 || u.Up) return new Circle(u.Cx, u.Cz, r);
            var far = new double[n];
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, c = M.Cos(a), s = M.Sin(a), lo = r * .7, hi = r * 1.4;
                for (int k = 0; k < 9; k++)
                {
                    double d = (lo + hi) / 2;
                    if (d < Battle.Reach(u.T, h - w.Map.Height(u.Cx + c * d, u.Cz + s * d))) lo = d; else hi = d;
                }
                far[i] = lo;
            }
            return new Circle(u.Cx, u.Cz, r, far);
        }

        public static List<Dash> Dashes(List<Circle> all)
        {
            var list = new List<Dash>();
            foreach (Circle c in all)
            {
                int n = Math.Max(12, (int)Math.Round(2 * Math.PI * c.R / (Long + Gap)));
                double step = 2 * Math.PI / n, part = step * Long / (Long + Gap);
                for (int i = 0; i < n; i++)
                {
                    double a = i * step;
                    if (!Inside(all, c, a) && !Inside(all, c, a + part)) list.Add(new Dash(c, a, a + part));
                }
            }
            return list;
        }

        private static bool Inside(List<Circle> all, Circle c, double a)
        {
            double r = c.Far(a), x = c.X + M.Cos(a) * r, z = c.Z + M.Sin(a) * r;
            foreach (Circle o in all)
            {
                double dx = x - o.X, dz = z - o.Z;
                if (M.Hyp(dx, dz) < o.Far(M.Atan2(dz, dx)) - .5) return true;
            }
            return false;
        }
    }
}
