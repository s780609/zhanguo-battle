using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>目的地畫在地上的框：一隊一個，前緣有箭頭指著到了以後的朝向。</summary>
    public static class Footprint
    {
        /// <summary>一段一段的帶子，每段四個角：內、外、下一段的內、外。half 是線寬的一半。</summary>
        public static List<V3[]> Frame(Map map, Unit u, double x, double z, double a, int files, double half)
        {
            Orders.Size(u, files, out double wide, out double deep);
            double c = Math.Cos(a), s = Math.Sin(a);
            var bands = new List<V3[]>();
            V3 At(double fwd, double side)
            {
                double px = x + c * fwd - s * side, pz = z + s * fwd + c * side;
                return new V3(px, map.Surface(px, pz) + .2, pz);
            }
            // 分成小段，才會跟著地面起伏
            void Line(double f0, double s0, double f1, double s1, double h)
            {
                double df = f1 - f0, ds = s1 - s0, l = Math.Sqrt(df * df + ds * ds), nf = -ds / l * h, ns = df / l * h;
                int n = Math.Max(1, (int)Math.Ceiling(l / 2.5));
                for (int i = 0; i < n; i++)
                {
                    double k = i / (double)n, q = (i + 1) / (double)n;
                    bands.Add(new[] { At(f0 + df * k - nf, s0 + ds * k - ns), At(f0 + df * k + nf, s0 + ds * k + ns), At(f0 + df * q - nf, s0 + ds * q - ns), At(f0 + df * q + nf, s0 + ds * q + ns) });
                }
            }
            double tip = Math.Max(1.6, Math.Min(4, wide * .35)), open = Math.Min(wide, tip * 1.4);
            Line(-deep, -wide, -deep, wide, half * .7);
            Line(-deep, -wide, deep, -wide, half * .7);
            Line(-deep, wide, deep, wide, half * .7);
            Line(deep, -wide, deep, wide, half * 1.3);      // 前緣粗一點
            Line(deep + half * 2, -open, deep + half * 2 + tip, 0, half * 1.3);
            Line(deep + half * 2, open, deep + half * 2 + tip, 0, half * 1.3);
            return bands;
        }
    }
}
