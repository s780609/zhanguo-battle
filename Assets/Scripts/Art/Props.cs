using System;
using System.Collections.Generic;
using Zhanguo.Core;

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

        /// <summary>地平線上的兩層山脈：稜線連綿，山腳化進霧裡。hills 是舊的一圈尖山，只留著和網頁版對照。</summary>
        public static MeshData Mountains(Look look, int seed)
        {
            var m = new MeshData();
            Rgb sky = new Rgb(look.Sky), rock = new Rgb(look.Rock).Lerp(new Rgb(look.High), .35), foot = new Rgb(look.Floor).Lerp(sky, .45);
            V3 sun = look.SunAt.Normalized;
            Range(m, seed, 430, 96, 80, sky.Lerp(rock, .30), sky, sun);
            Range(m, seed + 5, 350, 40, 62, sky.Lerp(rock, .55), foot, sun);
            return m;
        }

        private static double Noise(double x, int seed)
        {
            double At(int i) { double s = Math.Sin(i * 127.1 + seed * 311.7) * 43758.5453; return s - Math.Floor(s); }
            int k = (int)Math.Floor(x);
            double t = x - k;
            t = t * t * (3 - 2 * t);
            return At(k) + (At(k + 1) - At(k)) * t;
        }

        private static void Range(MeshData m, int seed, double radius, double height, double depth, Rgb body, Rgb foot, V3 sun)
        {
            const int n = 220, rows = 6;
            V3 At(int i, int j)
            {
                int q = i % n;      // 繞一圈要接得起來
                double a = Math.PI * 2 * q / n, t = j / (double)rows, u = 2 * Math.PI * q / n;
                // 用圓周上的點取雜訊，頭尾才連續
                double cx = Math.Cos(u) * 5 + 9, cz = Math.Sin(u) * 5 + 9;
                double ridge = Math.Pow(1 - Math.Abs(Noise(cx * 3.1 + cz * 2.2, seed) * 2 - 1), 1.4), big = Noise(cx + cz * 1.3, seed + 1), small = Noise(q * .73, seed + 2) * Smoothed(q);
                double top = height * (.2 + .5 * ridge * (.35 + big * .65) + .2 * big + .1 * small);
                double shake = Noise(q * 3.7 + j * 11.3, seed + 3) - .5, side = Noise(q * 5.1 + j * 7.7, seed + 4) - .5;
                double r = radius - (1 - t) * depth + (j == 0 || j == rows ? 0 : shake * depth * .28), y = -8 + (top + 8) * (j == rows ? 1 : Math.Pow(t, 1.25) * (1 + side * .22));
                a += (j == 0 ? 0 : side) * .02;
                return new V3(Math.Cos(a) * r, y, Math.Sin(a) * r);
            }
            double Smoothed(int q) => Math.Min(1, Math.Min(q, n - q) / 6.0);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < rows; j++)
                {
                    V3 a = At(i, j), b = At(i + 1, j), c = At(i, j + 1), d = At(i + 1, j + 1);
                    if ((i + j) % 2 == 0) { Face(a, b, c); Face(b, d, c); } else { Face(a, b, d); Face(a, d, c); }
                }
            void Face(V3 a, V3 b, V3 c)
            {
                V3 g = V3.Cross(c - b, a - b).Normalized;
                if (g.X * a.X + g.Z * a.Z > 0) { V3 q = b; b = c; c = q; g = g * -1; }      // 正面朝戰場
                double light = .9 + .2 * Math.Max(0, g.X * sun.X + g.Y * sun.Y + g.Z * sun.Z);
                Rgb Tone(V3 p) => foot.Lerp(body * light, M.Smooth(-6, height * .5, p.Y));
                m.Tri(a, b, c, Tone(a), Tone(b), Tone(c));
            }
        }

        /// <summary>天邊的雲：幾團壓扁的多面體，頂亮底暗。</summary>
        public static MeshData Clouds(Look look, int seed)
        {
            Lehmer r = Rand(seed);
            var m = new MeshData();
            Rgb sky = new Rgb(look.Sky).Lerp(new Rgb(look.Top), .35), lit = new Rgb(1, 1, 1).Lerp(new Rgb(look.Sun), .35).Lerp(sky, .3);
            for (int i = 0; i < 15; i++)
            {
                double a = i * 2.4 + r.Next() * .8, d = 470 + r.Next() * 60, y = 128 + r.Next() * 95, size = 15 + r.Next() * 17;
                int n = 4 + (int)(r.Next() * 4);
                for (int k = 0; k < n; k++)
                {
                    double q = (k - (n - 1) / 2.0) / n, w = size * (1.15 - Math.Abs(q) * 1.3) * (.8 + r.Next() * .4);
                    var at = new V3(Math.Cos(a) * d - Math.Sin(a) * q * size * 5.2, y + (r.Next() - .5) * size * .22, Math.Sin(a) * d + Math.Cos(a) * q * size * 5.2);
                    V3[] g = Shape.Ico(1).RotY(r.Next() * 6).P;
                    for (int t = 0; t < g.Length; t += 3)
                    {
                        V3 P(int o) { V3 p = g[t + o]; return at + new V3(p.X * w * 1.5, (p.Y < 0 ? p.Y * .22 : p.Y * .62) * w, p.Z * w * 1.5); }
                        double up = V3.Cross(P(2) - P(1), P(0) - P(1)).Normalized.Y;
                        Rgb c = sky.Lerp(lit, M.Clamp(.5 + up * .55, 0, 1));
                        m.Tri(P(0), P(1), P(2), c, c, c);
                    }
                }
            }
            return m;
        }
    }
}
