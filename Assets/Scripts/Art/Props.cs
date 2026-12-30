using System;
using System.Collections.Generic;

namespace Zhanguo.Art
{
    /// <summary>可重現的亂數：同一張地圖每次長得一樣。</summary>
    public sealed class Lehmer
    {
        private double s;
        public Lehmer(double seed) { s = seed; }
        public double Next() { s = s * 16807 % 2147483647; return s / 2147483647; }
    }

    /// <summary>天空和遠山。樹石草木見 Scenery.cs。</summary>
    public static class Props
    {
        private static Lehmer Rand(int seed) => new Lehmer(seed * 9301 + 49297);

        /// <summary>漸層天空球：地平線以下都是地平線色，和霧同色。</summary>
        public static MeshData Sky(int top, int horizon)
        {
            var m = new MeshData();
            Rgb a = new Rgb(top), b = new Rgb(horizon);
            foreach (V3 p in Shape.Sphere(600, 20, 12).P) { m.P.Add(p); m.N.Add(new V3(0, 1, 0)); m.C.Add(b.Lerp(a, Math.Pow(Math.Min(1, Math.Max(0, p.Y / 330)), .8))); }
            return m;
        }

        /// <summary>地平線上一圈低多邊形遠山。</summary>
        public static MeshData Hills(int color, int seed)
        {
            Lehmer r = Rand(seed);
            var l = new List<Piece>();
            for (int i = 0; i < 44; i++)
            {
                double a = i / 44.0 * Math.PI * 2 + r.Next() * .1, d = 330 + r.Next() * 50, h = 24 + r.Next() * 54;
                Shape g = Shape.Cylinder(0, 48 + r.Next() * 50, h, 5).RotY(r.Next() * 3).Move(Math.Cos(a) * d, h / 2 - 6, Math.Sin(a) * d);
                l.Add(new Piece { Shape = g, Color = color }.Lit(.9 + r.Next() * .2));
            }
            return MeshData.Merge(l);
        }
    }
}
