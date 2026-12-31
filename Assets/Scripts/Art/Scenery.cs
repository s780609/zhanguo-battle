using System;
using System.Collections.Generic;
using System.Linq;

namespace Zhanguo.Art
{
    /// <summary>
    /// 樹、石頭、草木的模型。全部用算的，每種幾個樣子，擺的時候再轉向、縮放、染色。
    /// 每個點帶搖晃的幅度（根部 0、梢頭最大），風吹動由著色器做。樹和石頭另有給遠處用的簡化版。
    /// </summary>
    public static class Scenery
    {
        public const int Pines = 3, Leaves = 3, Rocks = 4, Bushes = 2, Grasses = 2, Crags = 3;

        /// <summary>拿來堆三角形的工具。</summary>
        private sealed class Sculpt
        {
            public readonly MeshData M = new MeshData();
            public readonly Lehmer R;
            public Sculpt(int seed) { R = new Lehmer(seed * 9301 + 49297); }

            public double Any(double a, double b) => a + R.Next() * (b - a);

            public void Tri(V3 a, V3 b, V3 c, Rgb ca, Rgb cb, Rgb cc, double sa = 0, double sb = 0, double sc = 0)
            {
                if (V3.Cross(c - b, a - b).Length < 1e-7) return;
                M.Tri(a, b, c, ca, cb, cc);
                M.Sway.Add((float)sa); M.Sway.Add((float)sb); M.Sway.Add((float)sc);
            }

            /// <summary>沿著一串點拉出一根有粗細的枝幹，每一面顏色略有深淺。</summary>
            public void Limb(V3[] at, double[] r, int sides, Rgb root, Rgb tip, double sway = 0)
            {
                V3[] before = null;
                for (int i = 0; i < at.Length; i++)
                {
                    V3 d = (at[Math.Min(i + 1, at.Length - 1)] - at[Math.Max(i - 1, 0)]).Normalized;
                    V3 u = V3.Cross(d, Math.Abs(d.X) < .9 ? new V3(1, 0, 0) : new V3(0, 0, 1)).Normalized, w = V3.Cross(d, u);
                    var ring = new V3[sides];
                    for (int k = 0; k < sides; k++) { double a = k * Math.PI * 2 / sides; ring[k] = at[i] + u * (Math.Cos(a) * r[i]) + w * (Math.Sin(a) * r[i]); }
                    if (before != null)
                        for (int k = 0; k < sides; k++)
                        {
                            int n = (k + 1) % sides;
                            double shade = .86 + (k * 7 + i * 3) % 5 * .06, s0 = sway * (i - 1) / (at.Length - 1), s1 = sway * i / (at.Length - 1);
                            Rgb a = root.Lerp(tip, (i - 1) / (at.Length - 1.0)) * shade, b = root.Lerp(tip, i / (at.Length - 1.0)) * shade;
                            Tri(before[k], before[n], ring[k], a, a, b, s0, s0, s1);
                            Tri(before[n], ring[n], ring[k], a, b, b, s0, s1, s1);
                        }
                    before = ring;
                }
            }

            /// <summary>針葉樹的一層：一圈往外垂的枝條，每枝中間有稜，枝和枝之間凹進去。</summary>
            public void Skirt(V3 top, double rise, double r, double drop, int n, Rgb inner, Rgb outer, double sway)
            {
                double turn = R.Next() * 6;
                V3 At(double a, double q, double y) => new V3(top.X + Math.Sin(a) * q, top.Y + y, top.Z + Math.Cos(a) * q);
                double w = Math.PI * 2 / n;
                var tip = new V3[n]; var mid = new V3[n]; var gap = new V3[n];
                for (int i = 0; i < n; i++)
                {
                    double a = turn + i * w + Any(-.12, .12), q = r * Any(.84, 1.14);
                    tip[i] = At(a, q, -rise - drop * Any(.8, 1.25));
                    mid[i] = At(a, q * .55, -rise * .52);
                    gap[i] = At(turn + (i - .5) * w, r * .56, -rise * .92);
                }
                Rgb under = inner * .55;
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    Rgb o = outer * Any(.9, 1.12), m = inner.Lerp(outer, .45);
                    Tri(gap[i], mid[i], top, inner, m, inner, sway * .5, sway * .5, sway * .3);
                    Tri(mid[i], gap[k], top, m * .93, inner * .93, inner * .93, sway * .5, sway * .5, sway * .3);
                    Tri(gap[i], tip[i], mid[i], inner, o, m, sway * .5, sway, sway * .5);
                    Tri(tip[i], gap[k], mid[i], o * .93, inner * .93, m * .93, sway, sway * .5, sway * .5);
                    var c = new V3(top.X, top.Y - rise * .8, top.Z);
                    Tri(tip[i], gap[i], c, under, under, under, sway, sway * .5, sway * .3);
                    Tri(gap[k], tip[i], c, under, under, under, sway * .5, sway, sway * .3);
                }
            }

            /// <summary>一團樹葉：表面起伏的球，上亮下暗；再插一些翹出來的葉簇，輪廓才不會太圓。</summary>
            public void Clump(V3 at, double r, double tall, Rgb low, Rgb high, double sway, int tufts, bool fine = true)
            {
                int seed = (int)(R.Next() * 1000);
                V3 Put(V3 p)
                {
                    double k = r * (1 + .16 * Math.Sin(p.X * 5.1 + seed) * Math.Sin(p.Y * 4.3 + seed * .7) + .13 * Math.Sin(p.Z * 6.7 + seed * 1.3));
                    return new V3(p.X * k, p.Y * k * tall, p.Z * k);
                }
                Rgb Tone(V3 p, double j) => low.Lerp(high, M1(.5 + p.Y * .5)) * j;
                V3[] g = fine ? Fine(Shape.Ico(1).P) : Shape.Ico(1).P;
                for (int i = 0; i < g.Length; i += 3)
                {
                    double j = Any(.92, 1.08);
                    Tri(at + Put(g[i]), at + Put(g[i + 1]), at + Put(g[i + 2]), Tone(g[i], j), Tone(g[i + 1], j), Tone(g[i + 2], j), sway, sway, sway);
                }
                for (int i = 0; i < tufts; i++)
                {
                    double y = Any(-.55, .95), a = R.Next() * 6.283, q = Math.Sqrt(1 - y * y);
                    var d = new V3(Math.Cos(a) * q, y, Math.Sin(a) * q);
                    V3 u = V3.Cross(d, new V3(.3, 1, .2)).Normalized, w = V3.Cross(d, u), b = at + Put(d) * .9, t = at + Put(d) * Any(1.18, 1.34) + new V3(0, -.05 * r, 0);
                    double s = r * Any(.16, .26), j = Any(.95, 1.15);
                    Rgb c0 = Tone(d, .9), c1 = Tone(d, j).Lerp(high, .35);
                    var ring = new V3[3];
                    for (int k = 0; k < 3; k++) { double e = k * 2.0944 + a; ring[k] = b + u * (Math.Cos(e) * s) + w * (Math.Sin(e) * s); }
                    for (int k = 0; k < 3; k++) Tri(ring[k], ring[(k + 1) % 3], t, c0, c0, c1, sway, sway, sway * 1.2);
                }
            }

            /// <summary>兩面都看得到的細長葉片，沿一串點拉開，最後收成尖。</summary>
            public void Blade(V3[] at, double width, V3 side, Rgb root, Rgb tip, double sway, bool up, bool both)
            {
                int n = at.Length - 1;
                for (int i = 0; i < n; i++)
                {
                    double t0 = i / (double)n, t1 = (i + 1) / (double)n, w0 = width * (1 - t0 * t0), w1 = width * (1 - t1 * t1), s0 = sway * t0 * t0, s1 = sway * t1 * t1;
                    Rgb c0 = root.Lerp(tip, t0), c1 = root.Lerp(tip, t1);
                    V3 a = at[i] - side * w0, b = at[i] + side * w0, c = at[i + 1] - side * w1, d = at[i + 1] + side * w1;
                    int from = M.P.Count;
                    Tri(a, b, d, c0, c0, c1, s0, s0, s1);
                    if (i < n - 1) Tri(a, d, c, c0, c1, c1, s0, s1, s1);
                    if (both)
                    {
                        Tri(b, a, d, c0, c0, c1, s0, s0, s1);
                        if (i < n - 1) Tri(d, a, c, c1, c0, c1, s1, s0, s1);
                    }
                    if (up) for (int k = from; k < M.P.Count; k++) M.N[k] = new V3(0, 1, 0);
                }
            }
        }

        private static double M1(double v) => Math.Max(0, Math.Min(1, v));

        /// <summary>每個三角形切成四個，頂點推回球面。</summary>
        private static V3[] Fine(V3[] p)
        {
            var o = new List<V3>();
            for (int i = 0; i < p.Length; i += 3)
            {
                V3 a = p[i], b = p[i + 1], c = p[i + 2], d = (a + b).Normalized, e = (b + c).Normalized, f = (c + a).Normalized;
                o.AddRange(new[] { a, d, f, d, b, e, f, e, c, d, e, f });
            }
            return o.ToArray();
        }

        private static V3[] Path(V3 from, V3 to, V3 bend, int n)
        {
            var p = new V3[n + 1];
            for (int i = 0; i <= n; i++) { double t = i / (double)n; p[i] = from + (to - from) * t + bend * (4 * t * (1 - t)); }
            return p;
        }

        private static double[] Taper(double a, double b, int n) => Enumerable.Range(0, n + 1).Select(i => a + (b - a) * i / n).ToArray();

        /// <summary>針葉樹：0 矮胖的雲杉、1 高瘦的杉、2 老松——樹幹彎曲、枝葉一層一層平鋪，像山水畫裡的松。</summary>
        public static MeshData Pine(int v, bool far = false)
        {
            var s = new Sculpt(v + 3);
            if (v == 2) return Old(s, far);
            double h = v == 1 ? 8.6 : 6.4, wide = v == 1 ? 1.65 : 2.1;
            int layers = far ? 4 : v == 1 ? 8 : 6;
            Rgb bark = new Rgb(0x4a3328), inner = new Rgb(v == 1 ? 0x24423a : 0x294a3a), outer = new Rgb(v == 1 ? 0x47705a : 0x55794f);
            s.Limb(new[] { new V3(0, -.3, 0), new V3(0, .35, 0), new V3(.05, h * .4, .03), new V3(0, h * .9, 0) }, new[] { .36, .22, .15, .04 }, far ? 4 : 6, bark * .85, bark * 1.2, .15);
            for (int i = 0; i < layers; i++)
            {
                double t = i / (layers - 1.0), y = h * (.36 + .64 * Math.Pow(t, .92)), r = wide * (1 - .8 * t) * s.Any(.94, 1.06);
                s.Skirt(new V3(s.Any(-.07, .07), y, s.Any(-.07, .07)), h * (far ? .2 : v == 1 ? .15 : .19) * (1 - .25 * t), r, .21 * r, far ? 5 : i > layers - 3 ? 5 : 7, inner * (.85 + t * .3), outer * (.82 + t * .32), .12 + t * .3);
            }
            return s.M;
        }

        private static MeshData Old(Sculpt s, bool far)
        {
            Rgb bark = new Rgb(0x5d3d2c), low = new Rgb(0x1f3a2c), high = new Rgb(0x5c7f4b);
            var p = new[] { new V3(0, -.3, 0), new V3(.1, .5, 0), new V3(.55, 1.9, .1), new V3(.45, 3.2, -.1), new V3(-.15, 4.5, 0), new V3(-.05, 5.7, .1) };
            s.Limb(p, new[] { .5, .32, .27, .22, .16, .07 }, far ? 4 : 7, bark * .8, bark * 1.25, .12);
            var pads = new[] { (new V3(2.1, 3.3, .5), 1.15), (new V3(-1.7, 4, -.6), 1.2), (new V3(.5, 4.5, 1.7), 1.0), (new V3(.7, 4.9, -1.5), 1.0), (new V3(-1.1, 5.4, 1), .95), (new V3(.1, 6.1, .1), 1.3) };
            for (int i = 0; i < pads.Length; i++)
            {
                (V3 at, double r) = pads[i];
                V3 from = p[i < 1 ? 2 : i < 4 ? 3 : 4];
                if (!far && i < 5) s.Limb(Path(from, at + new V3(0, -.12, 0), new V3(0, -.18, 0), 3), Taper(.13, .04, 3), 5, bark, bark * 1.15, .15);
                s.Clump(at, r, .34, low, high, .2, far ? 0 : 12, !far);
                if (!far) s.Clump(at + new V3(s.Any(-.7, .7) * r, s.Any(-.1, .12), s.Any(-.7, .7) * r), r * .62, .36, low, high * .95, .2, 6);
            }
            return s.M;
        }

        /// <summary>闊葉樹：0 圓冠大樹、1 高而窄的楊樹、2 垂柳。</summary>
        public static MeshData Leaf(int v, bool far = false)
        {
            var s = new Sculpt(v + 21);
            Rgb bark = new Rgb(v == 1 ? 0x8a7a66 : 0x5a4030);
            if (v == 2) return Willow(s, bark, far);
            Rgb low = new Rgb(v == 1 ? 0x4d6b2c : 0x3f5f28), high = new Rgb(v == 1 ? 0x9db352 : 0x8aa648);
            double h = v == 1 ? 7.4 : 4.6;
            s.Limb(new[] { new V3(0, -.3, 0), new V3(0, .4, 0), new V3(.12, h * .35, .05), new V3(-.05, h * .75, 0) }, new[] { .46, .27, .21, .08 }, far ? 4 : 7, bark * .82, bark * 1.15, .1);
            (double X, double Y, double Z, double R)[] c = v == 1
                ? new[] { (0.0, 3.0, .1, .95), (.45, 4.0, -.2, .9), (-.4, 4.7, .25, .95), (.15, 5.7, .1, .9), (-.1, 6.7, -.1, .72), (.05, 7.5, 0, .5) }
                : new[] { (0.0, 4.7, 0.0, 1.45), (1.35, 3.9, .35, 1.1), (-1.2, 4.0, -.55, 1.15), (.35, 3.8, -1.35, 1.0), (-.45, 3.7, 1.3, 1.05), (.9, 4.9, -.7, .85), (-.6, 5.3, .5, .9) };
            foreach (var b in c)
            {
                if (!far && v == 0 && b.X != 0) s.Limb(Path(new V3(.1, 1.7, .03), new V3(b.X, b.Y - .3, b.Z), new V3(b.X * .2, -.2, b.Z * .2), 3), Taper(.14, .05, 3), 5, bark, bark * 1.1, .1);
                s.Clump(new V3(b.X, b.Y, b.Z), b.R, v == 1 ? 1.15 : .82, low * (.82 + b.Y * .04), high * (.8 + b.Y * .045), .16 + b.Y * .025, far ? 0 : 12, !far);
            }
            return s.M;
        }

        private static MeshData Willow(Sculpt s, Rgb bark, bool far)
        {
            Rgb low = new Rgb(0x55702f), high = new Rgb(0xa3b85c);
            s.Limb(new[] { new V3(0, -.3, 0), new V3(.05, .4, 0), new V3(.3, 1.5, .1), new V3(.1, 2.9, 0) }, new[] { .55, .34, .28, .17 }, far ? 4 : 7, bark * .85, bark * 1.15, .05);
            (double X, double Y, double Z, double R)[] c = { (.1, 4.4, 0, 1.25), (1.3, 3.9, .4, .95), (-1.1, 4.0, -.4, 1.0), (.3, 3.9, -1.2, .9), (-.3, 3.9, 1.2, .95) };
            foreach (var b in c)
            {
                if (!far && b.X != .1) s.Limb(Path(new V3(.15, 2.4, 0), new V3(b.X, b.Y - .1, b.Z), new V3(0, .25, 0), 3), Taper(.14, .05, 3), 5, bark, bark * 1.1, .1);
                s.Clump(new V3(b.X, b.Y, b.Z), b.R, .72, low, high, .25, far ? 0 : 6, !far);
                int n = far ? 4 : 15;
                for (int i = 0; i < n; i++)      // 垂下來的柳條
                {
                    double a = i * 6.283 / n + s.Any(-.2, .2), q = b.R * s.Any(.7, 1.05), len = s.Any(1.3, 2.9);
                    var o = new V3(Math.Cos(a), 0, Math.Sin(a));
                    V3 top = new V3(b.X, b.Y, b.Z) + o * q + new V3(0, .1, 0);
                    s.Blade(new[] { top, top + o * .22 + new V3(0, -len * .4, 0), top + o * .26 + new V3(0, -len * .75, 0), top + o * .2 + new V3(0, -len, 0) }, far ? .3 : .13, new V3(-o.Z, 0, o.X), high * .85, low.Lerp(high, s.R.Next()), .9, false, true);
                }
            }
            return s.M;
        }

        /// <summary>林下灌木：0 圓叢、1 散開帶枝的。</summary>
        public static MeshData Bush(int v)
        {
            var s = new Sculpt(v + 41);
            Rgb low = new Rgb(v == 1 ? 0x44562a : 0x3a5a30), high = new Rgb(v == 1 ? 0x93994e : 0x7c9c4a);
            for (int i = 0; i < 4; i++)
            {
                double a = i * 1.7 + v, q = i == 0 ? 0 : .42;
                if (v == 1) s.Limb(Path(new V3(0, 0, 0), new V3(Math.Cos(a) * q * 1.3, .75, Math.Sin(a) * q * 1.3), new V3(0, .1, 0), 2), Taper(.04, .02, 2), 4, new Rgb(0x5a4030), new Rgb(0x6b5140));
                s.Clump(new V3(Math.Cos(a) * q * (1 + v * .4), (i == 0 ? .5 : .34) + v * .3, Math.Sin(a) * q * (1 + v * .4)), (i == 0 ? .52 : .38) * (v == 1 ? .8 : 1), .8, low, high, .15, 7, false);
            }
            return s.M;
        }

        /// <summary>石頭：從圓球一刀一刀削出來，稜角分明。0 扁石、1 立石、2 圓石、3 一堆。朝上的面顏色淺、帶一點苔。</summary>
        public static MeshData Rock(int v, bool far = false)
        {
            var s = new Sculpt(v + 61);
            if (v == 3)
            {
                Boulder(s, new V3(0, 0, 0), new V3(.95, .7, .8), far);
                Boulder(s, new V3(1.05, -.1, .4), new V3(.5, .4, .55), far);
                Boulder(s, new V3(-.55, -.1, .95), new V3(.42, .36, .4), far);
            }
            else Boulder(s, default, v == 0 ? new V3(1.35, .6, 1) : v == 1 ? new V3(.8, 1.35, .75) : new V3(1.05, .85, .95), far);
            return s.M;
        }

        /// <summary>山壁上露出來的岩層：幾塊扁石一層一層往上疊、往後退。0 寬、1 高、2 斜。</summary>
        public static MeshData Crag(int v, bool far = false)
        {
            var s = new Sculpt(v + 91);
            double w = v == 1 ? .75 : 1.1, lean = v == 2 ? .5 : .12;
            Boulder(s, new V3(0, -.15, 0), new V3(2.7 * w, 1.05, 1.35), far, .55);
            Boulder(s, new V3(-.35 + lean, .55, -.3), new V3(2.3 * w, v == 1 ? 1.75 : .95, 1.15), far, .55);
            Boulder(s, new V3(.55 + lean, v == 1 ? 1.5 : 1.05, -.55), new V3(1.65 * w, v == 1 ? 1.3 : .8, .95), far, .55);
            if (v != 1) Boulder(s, new V3(-2.1 * w, -.2, .35), new V3(.95, .75, .8), far, .7);
            return s.M;
        }

        /// <summary>square 越小越方：1 是圓石，.55 是有稜有角的岩塊。</summary>
        private static void Boulder(Sculpt s, V3 at, V3 size, bool far, double square = 1)
        {
            V3[] g = Fine(Shape.Ico(1).P);
            if (!far) g = Fine(g);
            var cuts = new (V3 N, double D)[13];
            for (int i = 0; i < cuts.Length; i++)
            {
                double y = s.Any(-.35, 1), a = i * 2.4 + s.Any(-.4, .4), q = Math.Sqrt(1 - y * y);
                cuts[i] = (new V3(Math.Cos(a) * q, y, Math.Sin(a) * q), s.Any(.66, .86));
            }
            V3 Cut(V3 p)
            {
                foreach ((V3 n, double d) in cuts) { double k = p.X * n.X + p.Y * n.Y + p.Z * n.Z - d; if (k > 0) p = p - n * k; }
                if (square < 1) p = new V3(Bulge(p.X), Bulge(p.Y), Bulge(p.Z));
                return at + new V3(p.X * size.X, Math.Max(-.35 - Math.Max(0, at.Y), p.Y * (p.Y < 0 && at.Y > 0 ? Math.Max(size.Y, at.Y + .8) : size.Y)), p.Z * size.Z);
            }
            double Bulge(double x) => Math.Sign(x) * Math.Pow(Math.Abs(x), square);
            Rgb stone = new Rgb(0x8b857c) * s.Any(.93, 1.07), moss = new Rgb(0x7f8a5c);
            for (int i = 0; i < g.Length; i += 3)
            {
                V3 a = Cut(g[i]), b = Cut(g[i + 1]), c = Cut(g[i + 2]), n = V3.Cross(c - b, a - b).Normalized;
                Rgb Tone(V3 p)
                {
                    // 同一個平面的三角形法線相同，顏色只看法線和高度，削面才會是完整的一片
                    double k = .88 + n.Y * .2 + Math.Sin(n.X * 9 + n.Z * 7) * .05 + M1(p.Y / size.Y) * .06;
                    return stone.Lerp(moss, M1(n.Y * 1.6 - .8) * .55) * k;
                }
                s.Tri(a, b, c, Tone(a), Tone(b), Tone(c));
            }
        }

        /// <summary>樹樁和倒木，散在樹林裡。</summary>
        public static MeshData Stump()
        {
            var s = new Sculpt(81);
            Rgb bark = new Rgb(0x54392a), wood = new Rgb(0xb08a5c);
            s.Limb(new[] { new V3(0, -.3, 0), new V3(0, .12, 0), new V3(0, .55, 0) }, new[] { .52, .34, .29 }, 8, bark * .85, bark * 1.1);
            Disc(s, new V3(0, .55, 0), new V3(0, 1, 0), .29, wood);
            for (int i = 0; i < 4; i++) { double a = i * 1.6 + .3; s.Limb(new[] { new V3(Math.Cos(a) * .2, .2, Math.Sin(a) * .2), new V3(Math.Cos(a) * .75, -.1, Math.Sin(a) * .75) }, new[] { .13, .05 }, 4, bark, bark * .85); }
            return s.M;
        }

        public static MeshData Log()
        {
            var s = new Sculpt(83);
            Rgb bark = new Rgb(0x5a4030), wood = new Rgb(0xa8845a), moss = new Rgb(0x6d7c46);
            V3[] p = Path(new V3(-1.9, .2, 0), new V3(1.8, .17, .15), new V3(0, .05, .1), 4);
            s.Limb(p, Taper(.3, .2, 4), 7, bark, bark * 1.1);
            Disc(s, p[0], (p[0] - p[1]).Normalized, .3, wood);
            Disc(s, p[4], (p[4] - p[3]).Normalized, .2, wood);
            s.Limb(new[] { new V3(.4, .3, 0), new V3(.75, .8, .35) }, new[] { .08, .04 }, 4, bark, bark);
            s.Limb(new[] { new V3(-.7, .25, 0), new V3(-.45, .45, -.7) }, new[] { .09, .04 }, 4, bark, bark);
            s.Clump(new V3(-.5, .42, .05), .3, .3, moss * .7, moss, 0, 0, false);
            s.Clump(new V3(.9, .34, .08), .24, .3, moss * .7, moss, 0, 0, false);
            return s.M;
        }

        private static void Disc(Sculpt s, V3 c, V3 n, double r, Rgb color)
        {
            V3 u = V3.Cross(n, Math.Abs(n.X) < .9 ? new V3(1, 0, 0) : new V3(0, 0, 1)).Normalized, w = V3.Cross(n, u);
            for (int k = 0; k < 8; k++)
            {
                V3 At(int i) { double a = i * Math.PI / 4; return c + u * (Math.Cos(a) * r) + w * (Math.Sin(a) * r); }
                s.Tri(At(k), At(k + 1), c, color * .8, color * .8, color * 1.1);
            }
        }

        /// <summary>龐涓死在這棵樹下：削了皮的白幹，頂上是沒有葉子的枯枝。</summary>
        public static MeshData White()
        {
            var s = new Sculpt(91);
            Rgb pale = new Rgb(0xe9dcc0), bark = new Rgb(0x6b5140);
            s.Limb(new[] { new V3(0, -.3, 0), new V3(0, 0, 0), new V3(0, 7, 0), new V3(.15, 8.1, .1), new V3(-.1, 9.4, 0) }, new[] { 1.05, .85, .45, .3, .12 }, 9, pale, pale * .92, .05);
            for (int i = 0; i < 7; i++)
            {
                double a = i * 2.4, y = 6 + i * .42, l = 3 - i * .24;
                var from = new V3(0, y, 0);
                V3 to = from + new V3(Math.Cos(a) * l, l * .75, Math.Sin(a) * l), bend = new V3(0, -.35, 0);
                V3[] p = Path(from, to, bend, 4);
                s.Limb(p, Taper(.24 - i * .015, .05, 4), 5, bark, bark * 1.15, .12);
                for (int k = 2; k < 5; k++) { double b = a + (k % 2 == 0 ? .8 : -.8); s.Limb(new[] { p[k], p[k] + new V3(Math.Cos(b) * .9, .75, Math.Sin(b) * .9) }, new[] { .06, .015 }, 4, bark, bark * 1.2, .2); }
            }
            for (int i = 0; i < 6; i++) { double a = i * 1.05; s.Limb(new[] { new V3(Math.Cos(a) * .55, .5, Math.Sin(a) * .55), new V3(Math.Cos(a) * 1.7, -.2, Math.Sin(a) * 1.7) }, new[] { .26, .08 }, 5, pale * .85, bark); }
            return s.M;
        }

        /// <summary>白樹上寫字的那一塊：多寬、多高、底邊離地多少（公尺）。</summary>
        public const double WritingWide = .8, WritingHigh = 5.4, WritingFoot = .9;

        /// <summary>白樹的樹幹表面離樹心多遠，字就貼在這裡（往外推兩公分）。x 是離中線的橫向距離，y 是離地高度；south 是朝南那面，不然是朝北那面。</summary>
        public static double Bole(double x, double y, bool south)
        {
            const double one = Math.PI * 2 / 9;      // 樹幹是九角柱，朝北是一條稜，朝南是一個面
            double r = .85 + (.45 - .85) * y / 7, side = Math.Abs(x);
            for (double a = south ? one / 2 : 0; ; a += one)
            {
                double x1 = Math.Sin(a) * r, z1 = Math.Cos(a) * r, x0 = Math.Sin(a - one) * r, z0 = Math.Cos(a - one) * r;
                if (side <= x1 || a > Math.PI / 2) return z0 + (z1 - z0) * Math.Min(1, (side - x0) / (x1 - x0)) + .02;
            }
        }

        // ---- 草：法線一律朝上，受光才會和地面一致；材質兩面都畫，所以只給一面。顏色由每叢再染一次 ----

        private static Rgb Grey(double k) => new Rgb(k, k, k);

        /// <summary>草叢：0 短草、1 結穗的長草。</summary>
        public static MeshData Grass(int v)
        {
            var s = new Sculpt(v + 101);
            int n = v == 1 ? 7 : 10;
            for (int i = 0; i < n; i++)
            {
                double a = i * 2.4 + s.Any(-.3, .3), h = v == 1 ? s.Any(.45, .8) : s.Any(.18, .42), lean = h * s.Any(.2, .6), q = Math.Sqrt(i / (double)n) * (v == 1 ? .22 : .34);
                var d = new V3(Math.Cos(a), 0, Math.Sin(a));
                V3 b = d * q, tip = b + d * lean + new V3(0, h, 0);
                s.Blade(new[] { b, b + d * (lean * .3) + new V3(0, h * .62, 0), tip }, v == 1 ? .024 : .034, new V3(-d.Z, 0, d.X), Grey(.78), Grey(1.06 + s.Any(-.08, .08)), v == 1 ? .35 : .18, true, false);
                if (v == 1 && i % 2 == 0) s.Blade(new[] { tip + new V3(0, -.03, 0), tip + d * .03 + new V3(0, .07, 0), tip + d * .07 + new V3(0, .15, 0) }, .026, new V3(-d.Z, 0, d.X), Grey(1.08), Grey(1.22), .35, true, false);
            }
            return s.M;
        }

        /// <summary>林下的蕨：一圈往外彎的羽葉。</summary>
        public static MeshData Fern()
        {
            var s = new Sculpt(111);
            for (int i = 0; i < 7; i++)
            {
                double a = i * .9 + s.Any(-.15, .15), l = s.Any(.42, .62);
                var d = new V3(Math.Cos(a), 0, Math.Sin(a));
                s.Blade(new[] { new V3(0, .02, 0), d * (l * .35) + new V3(0, l * .62, 0), d * (l * .75) + new V3(0, l * .72, 0), d * l + new V3(0, l * .5, 0) }, .1, new V3(-d.Z, 0, d.X), Grey(.55), Grey(1.05), .15, true, false);
            }
            return s.M;
        }

        /// <summary>河邊的蘆葦，頂上有穗。</summary>
        public static MeshData Reed()
        {
            var s = new Sculpt(113);
            for (int i = 0; i < 8; i++)
            {
                double a = i * 2.4, h = s.Any(1.1, 1.9), q = s.Any(.05, .3);
                V3 d = new V3(Math.Cos(a), 0, Math.Sin(a)), side = new V3(-d.Z, 0, d.X), b = d * q, t = b + d * (h * .12) + new V3(0, h, 0);
                s.Blade(new[] { b, b + d * (h * .04) + new V3(0, h * .55, 0), t }, .03, side, Grey(.55), Grey(1), .55, true, false);
                if (i % 2 == 0) s.Blade(new[] { t + new V3(0, -.08, 0), t + d * .05 + new V3(0, .12, 0), t + d * .14 + new V3(0, .3, 0) }, .05, side, new Rgb(1.2, 1, 1.15), new Rgb(1.42, 1.22, 1.5), .6, true, false);
                else s.Blade(new[] { b + new V3(0, h * .4, 0), b + d * .22 + new V3(0, h * .62, 0), b + d * .5 + new V3(0, h * .6, 0) }, .035, side, Grey(.75), Grey(1.1), .5, true, false);
            }
            return s.M;
        }

        /// <summary>野花：三枝，每朵五瓣。花瓣亮度超過 1，染色後才夠鮮。</summary>
        public static MeshData Flower()
        {
            var s = new Sculpt(117);
            var green = new Rgb(1.05, 1.5, .75);
            for (int i = 0; i < 3; i++)
            {
                double a = i * 2.1 + .4, h = s.Any(.22, .36);
                V3 d = new V3(Math.Cos(a), 0, Math.Sin(a)), side = new V3(-d.Z, 0, d.X), t = d * (.05 + h * .25) + new V3(0, h, 0);
                s.Blade(new[] { d * .03, d * .05 + new V3(0, h * .6, 0), t }, .012, side, green * .6, green, .18, true, false);
                s.Blade(new[] { d * .03, d * .12 + new V3(0, h * .3, 0), d * .2 + new V3(0, h * .34, 0) }, .025, side, green * .6, green * 1.1, .1, true, false);
                for (int k = 0; k < 5; k++)
                {
                    double e = k * 1.2566 + a;
                    var o = new V3(Math.Cos(e), .25, Math.Sin(e));
                    s.Blade(new[] { t, t + o * .035, t + o * .06 }, .02, new V3(-o.Z, 0, o.X), Grey(1.7), Grey(2.4), .18, true, false);
                }
            }
            return s.M;
        }
    }
}
