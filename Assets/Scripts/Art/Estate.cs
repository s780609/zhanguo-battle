using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Theater;

namespace Zhanguo.Art
{
    /// <summary>城外的建設長什麼樣子：農田一塊一塊多起來，兵營和市一級比一級大。正在蓋的搭著木架。</summary>
    public static class Estate
    {
        private const int Thatch = 0x9c8450, Wood = 0x5f4330, Dark = 0x33241b, Tile = 0x4b4a50, Canvas = 0xd8c8a4, Earth = 0xb3936a;

        /// <summary>以這塊地的中心為原點。level 0 而且沒有在蓋，就是空的。</summary>
        public static MeshData Make(Work w, int level, bool rising, int banner, int seed)
        {
            var all = new List<Piece>();
            var soil = new MeshData();
            var r = new Lehmer(seed * 131 + (int)w * 17 + 5);
            double Any(double a, double b) => a + r.Next() * (b - a);
            void Put(double x, double z, double turn, params Piece[] parts) { foreach (Piece p in parts) { p.Shape.RotY(turn).Move(x, 0, z); all.Add(p); } }

            void Scaffold(double x, double z, double wide, double deep)
            {
                foreach (double a in new[] { -1.0, 0, 1 })
                    foreach (double b in new[] { -1.0, 1 }) all.Add(Piece.Cyl(.1, .12, 5.2, x + a * wide / 2, 2.4, z + b * deep / 2, Wood, 0, 5));
                foreach (double b in new[] { -1.0, 1 })
                    foreach (double y in new[] { 1.8, 3.8 }) all.Add(Piece.Box(wide + .8, .12, .5, x, y, z + b * deep / 2, 0xa98557));
                all.Add(Piece.Box(wide * .7, 1.6, deep * .6, x, .6, z, Earth));
                for (int i = 0; i < 5; i++) all.Add(Piece.Box(Any(2, 3.4), .25, .25, x + wide / 2 + 3, .2 + i * .22, z + Any(-.4, .4), 0xa98557, 0, 0, Any(-.15, .15)));
            }

            switch (w)
            {
                case Work.Farm:
                {
                    // 三條田，一級一條；正在開的那條只有翻過的土
                    for (int b = 0; b < 3; b++)
                    {
                        if (b >= level + (rising ? 1 : 0)) break;
                        for (int k = 0; k < 4; k++) Field(-50 + b * 50, -61 + k * 41, 45, 37, b >= level);
                    }
                    for (int b = 0; b < level; b++) { House(-50 + b * 50 - 12, 86, Any(-.1, .1), 5, 7); Stack(-50 + b * 50 - 2, 88); Stack(-50 + b * 50 + 2.5, 86); }
                    break;
                }
                case Work.Camp:
                {
                    if (level == 0 && !rising) break;
                    double wide = 24, deep = 26;
                    for (int side = 0; side < 4; side++)
                        for (double t = -(side % 2 == 0 ? wide : deep); t <= (side % 2 == 0 ? wide : deep); t += 1.3)
                        {
                            if (side == 0 && Math.Abs(t) < 4) continue;
                            double x = side == 0 || side == 2 ? t : side == 1 ? wide : -wide, z = side == 0 ? deep : side == 2 ? -deep : t;
                            all.Add(Piece.Cyl(.1, .36, 3, x, 1.2, z, Wood, 0, 4).Lit(Any(.8, 1.15)));
                        }
                    for (int i = 0; i < level; i++)
                        for (int k = 0; k < 4; k++) Tent(-15 + k * 10, -18 + i * 12);
                    if (level > 0) { Put(0, 17, 0, Piece.Cyl(.07, .1, 9, 0, 4.5, 0, Wood, 0, 5), Piece.Box(2.6, 1.7, .08, 1.4, 7.9, 0, banner)); for (int k = 0; k < 2 + level; k++) Dummy(-9 + k * 4.5, 19); }
                    if (rising) Scaffold(level == 0 ? 0 : 9, level == 0 ? 0 : 14, 9, 7);
                    break;
                }
                case Work.Market:
                {
                    if (level == 0 && !rising) break;
                    // 中間一條街，兩邊是棚子；二級蓋瓦房，三級有市樓
                    Slab(0, 0, 54, 50, new Rgb(0xbda57a));
                    for (int i = 0; i < Math.Min(level, 2) * 4; i++) Stall(-19.5 + i % 4 * 13, i < 4 ? 7 : -7, i < 4 ? 0 : Math.PI);
                    if (level > 1) for (int i = 0; i < 3; i++) Hall(-18 + i * 18, -19, 11, 7, 3.4);
                    if (level > 2) { Hall(0, 19, 13, 9, 4); Put(0, 19, 0, Piece.Box(7, 3, 5, 0, 7.6, 0, 0xc9b48c), Roof(9.4, 7.2, 2.4, 9, Tile)); }
                    if (rising) Scaffold(0, level == 0 ? 7 : level == 1 ? -18 : 19, 12, 7);
                    break;
                }
            }
            MeshData m = MeshData.Merge(all);
            m.P.AddRange(soil.P); m.N.AddRange(soil.N); m.C.AddRange(soil.C);
            m.Part.Clear(); m.Joint.Clear();
            return m;

            void Slab(double x, double z, double wide, double deep, Rgb c)
            {
                V3 P(double a, double b) => new V3(x + a * wide / 2, .06, z + b * deep / 2);
                soil.Tri(P(-1, -1), P(-1, 1), P(1, -1), c, c, c); soil.Tri(P(1, -1), P(-1, 1), P(1, 1), c, c, c);
            }

            void Field(double x, double z, double wide, double deep, bool bare)
            {
                int[] crop = { 0xb9a23f, 0x8d9a3e, 0xc7ab4a, 0x7a8b3a };
                Rgb color = bare ? new Rgb(0x8a6b45) : new Rgb(crop[(int)(r.Next() * crop.Length)]);
                double h = bare ? .16 : Any(.35, .7);
                int rows = (int)(deep / 1.5);
                for (int i = 0; i < rows; i++)
                {
                    double a = z - deep / 2 + i * 1.5, b = a + .6, c = a + 1.25, x0 = x - wide / 2, x1 = x + wide / 2;
                    Rgb top = color * Any(.88, 1.1), low = top.Lerp(new Rgb(0x6f5a3a), .55);
                    V3 P(double u, double y, double v) => new V3(u, y, v);
                    void Quad(V3 p, V3 q, V3 s, V3 t, Rgb one, Rgb two) { soil.Tri(p, s, q, one, two, one); soil.Tri(q, s, t, one, two, two); }
                    Quad(P(x0, .04, a), P(x1, .04, a), P(x0, h, b), P(x1, h, b), low, top);
                    Quad(P(x0, h, b), P(x1, h, b), P(x0, .04, c), P(x1, .04, c), top, low);
                }
            }

            Piece Roof(double wide, double deep, double high, double y, int color)
            {
                double a = wide / 2, b = deep / 2, k = a * .45;
                V3 p = new V3(-a, y, -b), q = new V3(a, y, -b), s = new V3(a, y, b), t = new V3(-a, y, b), m0 = new V3(-k, y + high, 0), m1 = new V3(k, y + high, 0);
                return new Piece { Shape = new Shape(new[] { p, m0, q, q, m0, m1, q, m1, s, s, m1, t, t, m1, m0, t, m0, p, p, q, t, q, s, t }), Color = color };
            }

            void House(double x, double z, double turn, double wide, double deep) => Put(x, z, turn, Piece.Box(deep, 2.8, wide, 0, 1.3, 0, Earth), Roof(deep + 1.4, wide + 1.4, 2.2, 2.6, Thatch), Piece.Box(1.1, 1.9, .14, 0, .9, wide / 2 + .02, Dark));
            void Hall(double x, double z, double wide, double deep, double high) => Put(x, z, 0, Piece.Box(wide, high, deep, 0, high / 2, 0, 0xc4aa80), Roof(wide + 2, deep + 2, 2.4, high - .1, Tile), Piece.Box(wide * .5, high * .6, .14, 0, high * .3, deep / 2 + .03, Dark));
            void Stack(double x, double z) => Put(x, z, 0, Piece.Cyl(1.1, 1.4, 1.5, 0, .55, 0, 0xc4a552, 0, 8), Piece.Cyl(.1, 1.5, 1.3, 0, 1.9, 0, 0xcfb062, 0, 8));
            void Tent(double x, double z) => Put(x, z, Any(-.06, .06), Piece.Cyl(.1, 3.3, 3.2, 0, 1.5, 0, Canvas, 0, 8).Lit(Any(.85, 1.05)), Piece.Box(.9, 1.5, .2, 0, .7, 2.6, Dark));
            void Dummy(double x, double z) => Put(x, z, 0, Piece.Cyl(.07, .09, 2, 0, 1, 0, Wood, 0, 4), Piece.Box(1.5, .14, .14, 0, 1.45, 0, Wood), Piece.Cyl(.3, .24, .9, 0, 1.25, 0, 0xcfb062, 0, 6));
            void Stall(double x, double z, double turn)
            {
                int[] cloth = { 0xa8331f, 0x4f6a8a, 0xc9a34e, 0x6b7f3f };
                var p = new List<Piece> { Roof(10.5, 6.5, 1.5, 2.9, cloth[(int)(r.Next() * 4)]), Piece.Box(8, .9, 1.6, 0, .45, 1.4, 0xa98557) };
                foreach (double a in new[] { -1.0, 1 }) foreach (double b in new[] { -1.0, 1 }) p.Add(Piece.Cyl(.08, .1, 3, a * 4.4, 1.5, b * 2.5, Wood, 0, 4));
                for (int i = 0; i < 4; i++) p.Add(Piece.Cyl(.35, .45, .8, -3 + i * 2, .4, -1, i % 2 == 0 ? 0x8a5a36 : 0xcbb58a, 0, 6));
                Put(x, z, turn, p.ToArray());
            }
        }
    }
}
