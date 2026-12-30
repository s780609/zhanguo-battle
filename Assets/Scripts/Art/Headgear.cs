using System;
using System.Collections.Generic;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>加在 Blender 模型頭上的國別飾物：模型是七國共用的，遠看靠這個和衣服顏色分國家。</summary>
    internal static class Headgear
    {
        private const int Bronze = 0xb08a42, Hair = 0x1d1614, Leather = 0x5e3a22, Fur = 0x8c7350, White = 0xf2ead8, Red = 0xb02a1c;

        /// <summary>top 是頭頂（盔頂或髮髻頂），helmet 是有沒有戴盔，level 是精細度（0 最細）。</summary>
        public static MeshData Build(string state, bool lead, V3 top, bool helmet, int level)
        {
            int n = level == 0 ? 14 : level == 1 ? 9 : 6, trim = Palette.Of[state].Trim, plate = Palette.Of[state].Plate;
            // 盔口在盔頂下方約 14 公分，沒戴盔的頭頂再低一點
            double x = top.X, z = top.Z, y = top.Y - (helmet ? .035 : .04), rim = y - .1;
            V3 At(double dx, double dy, double dz) => new V3(x + dx, y + dy, z + dz);
            Piece Band(double r, double h, int color) => Piece.Cyl(r, r * 1.03, h, x, rim, z, color, 0, n, 0, 0, 1.13, true);
            var l = new List<Piece>();
            if (lead)      // 主將：高冠、橫簪、紅纓往後披
            {
                l.Add(Band(.111, .035, 0xd8b45a));
                l.Add(Piece.Box(.12, .13, .09, x - .01, y + .07, z, 0xd8b45a)); l.Add(Piece.Box(.17, .03, .10, x - .03, y + .145, z, Leather, 0, .25));
                l.Add(Piece.Rod(At(-.01, .06, -.15), At(-.01, .06, .15), .009, .009, White));
                Plume(l, At(-.02, .13, 0), trim == White || state == "han" ? Red : trim, level, .30, .055);
                return MeshData.Merge(l);
            }
            switch (state)
            {
                case "qin":      // 偏右的髮髻，紅帶
                    l.Add(Band(.110, .026, trim)); l.Add(Piece.Ball(.058, x - .02, y + .045, z + .045, Hair, 0, 1.15)); l.Add(Piece.Cyl(.056, .060, .024, x - .02, y + .012, z + .043, trim, 0, n));
                    foreach (double s in new[] { -.02, .03 }) l.Add(Piece.Box(.012, .17, .026, x - .145, rim - .08, z + s, trim, 0, -.25));
                    break;
                case "chu":      // 兩根高羽
                    l.Add(Band(.111, .03, trim));
                    foreach (double s in new[] { -1.0, 1 })
                    {
                        V3 a = At(-.02, .0, s * .04), b = At(-.08, .24, s * .085), c = At(-.20, .43, s * .11);
                        l.Add(Piece.Rod(a, b, .008, .022, White, 0, 4)); l.Add(Piece.Rod(b, c, .022, .006, 0x7a3b20, 0, 4));
                    }
                    break;
                case "qi":       // 圓頂銅冑
                    l.Add(Dome(.112, .125, x, rim + .005, z, 0xa88a48, n)); l.Add(Band(.114, .03, trim)); l.Add(Piece.Ball(.022, x, rim + .135, z, trim));
                    break;
                case "yan":      // 毛皮帽
                    l.Add(Piece.Cyl(.112, .134, .085, x, rim + .02, z, Fur, 0, n, 0, 0, 1.1)); l.Add(Dome(.108, .10, x, rim + .055, z, trim, n));
                    foreach (double s in new[] { -1.0, 1 }) l.Add(Piece.Box(.09, .13, .035, x - .01, rim - .06, z + s * .118, Fur, 0, 0, 0, -s * .12));
                    l.Add(Piece.Box(.035, .15, .17, x - .135, rim - .07, z, Fur, 0, -.12));
                    break;
                case "zhao":     // 胡服尖帽
                    l.Add(Piece.Cyl(.045, .118, .15, x, rim + .075, z, 0x6a3c1e, 0, n, 0, 0, 1.12)); l.Add(Piece.Cyl(.006, .046, .15, x - .012, rim + .218, z, 0x6a3c1e, 0, n, .16)); l.Add(Band(.120, .036, trim));
                    break;
                case "wei":      // 銅冑、馬鬃紅纓
                    l.Add(Dome(.110, .120, x, rim + .005, z, Bronze, n)); l.Add(Band(.113, .028, trim)); l.Add(Piece.Cyl(.012, .02, .05, x, rim + .14, z, Bronze, 0, n));
                    Plume(l, At(0, .065, 0), Red, level, .26, .05);
                    break;
                default:         // 韓：平頂皮弁
                    l.Add(Piece.Cyl(.125, .112, .13, x, rim + .06, z, Leather, 0, n, 0, 0, 1.1)); l.Add(Piece.Cyl(.135, .135, .016, x, rim + .132, z, 0x3a2416, 0, n, 0, 0, 1.1)); l.Add(Band(.120, .032, trim));
                    l.Add(Piece.Rod(At(-.01, -.02, -.155), At(-.01, -.02, .155), .008, .008, Bronze));
                    break;
            }
            return MeshData.Merge(l);
        }

        /// <summary>半圓的盔頂。</summary>
        private static Piece Dome(double r, double h, double x, double y, double z, int color, int n)
        {
            var p = new List<V3>();
            int rows = n > 9 ? 4 : n > 6 ? 3 : 2;
            V3 P(int i, int k) { double a = Math.PI / 2 * i / rows, b = Math.PI * 2 * k / n, q = Math.Cos(a) * r; return new V3(x + Math.Cos(b) * q * 1.13, y + Math.Sin(a) * h, z + Math.Sin(b) * q); }
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < n; k++)
                {
                    p.Add(P(i, k)); p.Add(P(i + 1, k)); p.Add(P(i, k + 1));
                    if (i < rows - 1) { p.Add(P(i + 1, k)); p.Add(P(i + 1, k + 1)); p.Add(P(i, k + 1)); }
                }
            return new Piece { Shape = new Shape(p.ToArray()), Color = color };
        }

        /// <summary>往上再往後垂的馬鬃。</summary>
        private static void Plume(List<Piece> l, V3 at, int color, int level, double length, double r)
        {
            int k = level == 0 ? 6 : level == 1 ? 4 : 3;
            V3 Along(double t) => new V3(at.X - length * .95 * Math.Pow(t, 1.3), at.Y + length * .62 * Math.Sin(t * 2.5) - length * .25 * t * t, at.Z);
            for (int i = 0; i < k; i++)
            {
                double a = (double)i / k, b = (i + 1.0) / k;
                double W(double t) => r * (.35 + .8 * Math.Sin(Math.Min(1, t * 1.15) * Math.PI * .85));
                l.Add(new Piece { Shape = Shape.Rod(Along(a), Along(b), W(a), W(b), level == 0 ? 7 : 5), Color = color, Shade = i % 2 == 0 ? 1 : .86 });
            }
        }
    }
}
