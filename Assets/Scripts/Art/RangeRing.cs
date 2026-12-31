using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 地上的射程圈：一段一段的虛線。好幾隊的圈疊在一起時只留外圍，才看得出整群打得到哪裡。
    /// 射程從隊伍中心算起（Battle.StepMen），所以是一個圓；弓弩隊會自己轉向，不分前後。
    /// </summary>
    public static class RangeRing
    {
        public readonly struct Circle
        {
            public readonly double X, Z, R;
            public Circle(double x, double z, double r) { X = x; Z = z; R = r; }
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
            double x = c.X + M.Cos(a) * c.R, z = c.Z + M.Sin(a) * c.R;
            foreach (Circle o in all) if (M.Hyp(x - o.X, z - o.Z) < o.R - .5) return true;
            return false;
        }
    }
}
