using System;
using System.Collections.Generic;
using static Zhanguo.Art.Piece;

namespace Zhanguo.Art
{
    /// <summary>可重現的亂數：同一張地圖每次長得一樣。</summary>
    public sealed class Lehmer
    {
        private double s;
        public Lehmer(double seed) { s = seed; }
        public double Next() { s = s * 16807 % 2147483647; return s / 2147483647; }
    }

    /// <summary>戰場景物：樹、石、草叢、野花、天空、遠山。</summary>
    public static class Props
    {
        private static Lehmer Rand(int seed) => new Lehmer(seed * 9301 + 49297);

        /// <summary>松樹三種樹形：矮胖、中等、高瘦。</summary>
        public static MeshData Pine(int v)
        {
            Lehmer r = Rand(v + 3);
            int n = 3 + v;
            double slim = v == 2 ? .8 : 1;
            var l = new List<Piece> { Cyl(.14, .24, 2.2, 0, 1.1, 0, 0x4a3328, 0, 5) };
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)(n - 1), x = (r.Next() - .5) * .16, z = (r.Next() - .5) * .16;
                l.Add(Cyl(.15, (1.9 - 1.15 * t) * slim, 1.5, x, 2.3 + i * 1.05, z, i % 2 == 1 ? 0x3a5c48 : 0x2e4c40).Lit(.9 + t * .25));
            }
            l.Add(Cyl(0, .5 * slim, 1, 0, 2.5 + n * 1.05, 0, 0x4a6e54));
            return MeshData.Merge(l);
        }

        /// <summary>闊葉樹：圓冠、高冠。</summary>
        public static MeshData Leaf(int v)
        {
            var l = new List<Piece> { Cyl(.16, .28, v == 1 ? 3 : 2.4, 0, v == 1 ? 1.5 : 1.2, 0, 0x5a4030, 0, 5) };
            double[][] blobs = v == 1 ? new[] { new[] { 0, 4.2, 0, 1.25 }, new[] { .3, 5.5, .2, 1 }, new[] { -.2, 6.5, -.1, .7 } }
                : new[] { new[] { 0, 3.6, 0, 1.6 }, new[] { 1, 3.1, .4, 1.1 }, new[] { -.9, 3.3, -.5, 1.2 }, new[] { .2, 4.5, -.3, 1.1 } };
            foreach (double[] b in blobs) l.Add(Ball(b[3], b[0], b[1], b[2], v == 1 ? 0x7a9440 : 0x6a8a3a, 0, v == 1 ? 1.15 : .8).Lit(.78 + b[1] * .055));
            return MeshData.Merge(l);
        }

        /// <summary>石頭三種形狀：扁、尖、圓。</summary>
        public static MeshData Rock(int v)
        {
            Shape g = Shape.Ico(1);
            double sy = new[] { .62, 1.05, .8 }[v % 3];
            for (int i = 0; i < g.P.Length; i++)
            {
                V3 p = g.P[i];
                g.P[i] = new V3(p.X * (1.15 + Math.Sin(i * (v + 1.7)) * .22), Math.Max(-.3, p.Y * sy * (1 + Math.Cos(i * 2.3 + v) * .15)), p.Z * (1 + Math.Sin(i * 1.3 + v * 2) * .15));
            }
            return MeshData.Merge(new[] { new Piece { Shape = g, Color = v % 2 == 1 ? 0x968c82 : 0x8b8088 } });
        }

        /// <summary>草叢直接組頂點：根部深、葉尖亮，法線一律朝上，受光才會和地面一致。顏色由每叢再染一次。</summary>
        private static MeshData Tuft(double[][] blades, double[] flower)
        {
            var m = new MeshData();
            void Add(V3 a, V3 b, V3 c, double ka, double kb, double kc)
            {
                m.P.Add(a); m.P.Add(b); m.P.Add(c);
                foreach (double k in new[] { ka, kb, kc }) { m.C.Add(new Rgb(k, k, k)); m.N.Add(new V3(0, 1, 0)); }
            }
            for (int i = 0; i < blades.Length; i++)
            {
                double c = Math.Cos(blades[i][0]), s = Math.Sin(blades[i][0]), h = blades[i][1], lean = blades[i][2], w = .045, ox = c * .05 * (i % 3 - 1), oz = s * .05 * (i % 2 == 1 ? 1 : -1);
                var a = new V3(ox - s * w, 0, oz + c * w);
                var b = new V3(ox + s * w, 0, oz - c * w);
                var t = new V3(ox + c * lean, h, oz + s * lean);
                Add(a, b, t, .74, .74, 1.08); Add(b, a, t, .74, .74, 1.08);      // 正反各一片
            }
            if (flower != null)
            {
                double x = flower[0], y = flower[1], z = flower[2], r = flower[3];
                V3[] q = { new V3(x, y + r, z), new V3(x - r, y - r * .4, z - r), new V3(x + r, y - r * .4, z - r), new V3(x, y - r * .4, z + r) };
                foreach (int[] f in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 }, new[] { 0, 3, 1 }, new[] { 1, 3, 2 } }) Add(q[f[0]], q[f[1]], q[f[2]], 2.4, 2.4, 2.4);
            }
            return m;
        }

        public static MeshData Grass() => Tuft(new[] { new[] { 0, .3, .08 }, new[] { 1.5, .24, .1 }, new[] { 3.1, .34, .06 }, new[] { 4.6, .22, .11 } }, null);

        public static MeshData Flower() => Tuft(new[] { new[] { .4, .22, .05 }, new[] { 2.6, .18, .07 } }, new[] { .02, .3, 0, .05 });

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
