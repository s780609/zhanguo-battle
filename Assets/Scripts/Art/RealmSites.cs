using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>城外資源地的暫用模型：糧田、鐵山、鹽場、馬場、林場。等級越高地方越大；還沒開發的只有一點痕跡。</summary>
    public static partial class RealmProps
    {
        /// <summary>資源地從中心到邊多遠。</summary>
        public const double SiteWide = 3.2;

        /// <summary>season 是 0 春到 3 冬，只有糧田會跟著變。</summary>
        public static MeshData Site(Yield kind, int level, int season, int seed)
        {
            var o = new List<Piece>();
            var d = new Random(seed * 53 + 11);
            switch (kind)
            {
                case Yield.Grain: Grain(o, level, season, d); break;
                case Yield.Iron: Iron(o, level); break;
                case Yield.Salt: Salt(o, level); break;
                case Yield.Horse: Horse(o, level, d); break;
                case Yield.Wood: Wood(o, level, d); break;
            }
            return MeshData.Merge(o);
        }

        /// <summary>土埂圍著一塊塊的田，旁邊是圓倉。</summary>
        private static void Grain(List<Piece> o, int level, int season, Random d)
        {
            int[] crop = { 0x86a848, 0x5d8236, 0xd6aa40, 0x9c855c };
            int nx = level + 2, nz = level + 1;
            const double w = 1.4, l = 1.28;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = (i - (nx - 1) / 2.0) * w, z = j * l - 2.4 + (2 - level) * .8, lit = .9 + d.NextDouble() * .2;
                    o.Add(Piece.Box(w - .02, .6, l - .02, x, -.2, z, 0x8b7750));
                    o.Add(Piece.Box(w - .16, .6, l - .16, x, -.17, z, level == 0 ? 0x8f8a58 : crop[season]).Lit(lit));
                    if (level > 0) for (int k = -2; k <= 2; k++) o.Add(Piece.Box(.1, .06, l - .3, x + k * .23, .15, z, crop[season]).Lit(lit * 1.12));
                }
            for (int i = 0; i < (level == 0 ? 0 : level * 2 - 1); i++)      // 圓倉
            {
                double x = 1.9 - i * .95, z = 2.1;
                o.Add(Piece.Cyl(.33, .33, .85, x, .22, z, Plaster, 0, 9));
                o.Add(Piece.Cyl(.02, .46, .34, x, .8, z, Thatch, 0, 9));
            }
            for (int i = 0; i < level; i++) House(o, -1.5 - i * 1.05, 2.05, .62, .85, .32, Math.PI / 2, Thatch);
        }

        /// <summary>露出鐵鏽色的石山，山腳是礦口、豎爐、炭堆。</summary>
        private static void Iron(List<Piece> o, int level)
        {
            foreach ((double x, double z, double r, double tall) in new[] { (-1.2, 1.5, 1.35, .85), (.35, 1.95, 1.05, .8), (-2.25, .7, .8, .75), (1.4, 2.2, .75, .7) })
            {
                o.Add(Piece.Ball(r, x, .05, z, 0x5f564c, 0, tall));
                o.Add(Piece.Ball(r * .62, x + r * .3, r * tall * .22, z - r * .5, 0x8a4c30, 0, .8));
            }
            if (level == 0) return;
            o.Add(Piece.Box(.62, .7, .3, -.95, .2, .18, 0x1a1512));      // 礦口
            foreach (int s in new[] { -1, 1 }) o.Add(Piece.Box(.12, 1.1, .36, -.95 + s * .34, .2, .16, Bark));
            o.Add(Piece.Box(.95, .13, .42, -.95, .72, .16, Bark));
            void Furnace(double x, double z)
            {
                o.Add(Piece.Cyl(.52, .58, .55, x, -.13, z, 0x6f5a44, 0, 8));
                o.Add(Piece.Cyl(.2, .36, .95, x, .6, z, 0xa8714a, 0, 8));
                o.Add(Piece.Cyl(.24, .24, .1, x, 1.1, z, 0x3a2a22, 0, 8));
                o.Add(Piece.Box(.24, .26, .14, x, .3, z - .32, 0x2a1c16));
                o.Add(Piece.Box(.16, .17, .16, x, .27, z - .33, 0xff8a3c));
            }
            for (int i = 0; i < level * 2 - 1; i++) Furnace(1.6 - i * 1.25, -1.5);
            o.Add(Piece.Cyl(.05, .5, .42, 2.45, .16, -.3, 0x2b2724, 0, 8));      // 炭堆、礦堆
            o.Add(Piece.Cyl(.05, .42, .34, .1, .12, -.45, 0x8a4c30, 0, 8));
            House(o, 1.75, .45, .6, .85, .32, Math.PI / 2);
            if (level < 2) return;
            Shed(o, -2.2, -1.35, 1.3, 1.5);
            o.Add(Piece.Cyl(.05, .5, .42, -2.45, .16, -2.65, 0x2b2724, 0, 8));
            o.Add(Piece.Cyl(.05, .38, .3, .9, .1, -2.75, 0x8a4c30, 0, 8));
            House(o, 2.6, .55, .55, .8, .3, 0);
        }

        /// <summary>土埂隔出來的鹽池，旁邊一堆堆的鹽和煮鹽的棚子。</summary>
        private static void Salt(List<Piece> o, int level)
        {
            if (level == 0)
            {
                foreach ((double x, double z, double r) in new[] { (-.7, .3, 1.1), (.9, -.5, .85), (.4, 1.2, .6) }) o.Add(Piece.Cyl(r, r * 1.05, .6, x, -.22, z, 0xd3cdbb, 0, 10));
                return;
            }
            int nx = level + 2, nz = level + 1;
            const double w = 1.45, l = 1.2;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = (i - (nx - 1) / 2.0) * w, z = j * l - 2.45 + (2 - level) * .7;
                    o.Add(Piece.Box(w - .02, .6, l - .02, x, -.17, z, 0x94866a));
                    o.Add(Piece.Box(w - .2, .6, l - .2, x, -.155, z, (i + j) % 3 == 0 ? 0xf0eee4 : (i + j) % 3 == 1 ? 0xa9c2bd : 0xcfd9d2));
                }
            for (int i = 0; i < level * 2 + 1; i++) o.Add(Piece.Cyl(.04, .42 - i % 2 * .08, .5 - i % 2 * .1, 2.55 - i * .72, .18, 1.55 + i % 2 * .35, 0xf6f4ec, 0, 9));
            House(o, -2.1, 2.2, .6, .9, .32, Math.PI / 2, Thatch);
            if (level > 1) Shed(o, -.35, 2.45, 1.4, .95);
        }

        /// <summary>木欄圍著馬，旁邊是長長的馬廄和草堆。</summary>
        private static void Horse(List<Piece> o, int level, Random d)
        {
            void Fence(double cx, double cz, double rx, double rz, int n, double keep)
            {
                var p = new V3[n];
                for (int i = 0; i < n; i++) { double a = i * Math.PI * 2 / n; p[i] = new V3(cx + Math.Cos(a) * rx, 0, cz + Math.Sin(a) * rz); }
                for (int i = 0; i < n; i++)
                {
                    if (d.NextDouble() > keep) continue;
                    V3 q = p[(i + 1) % n];
                    o.Add(Piece.Box(.07, .8, .07, p[i].X, .05, p[i].Z, Bark));
                    foreach (double y in new[] { .2, .37 }) o.Add(Piece.Rod(new V3(p[i].X, y, p[i].Z), new V3(q.X, y, q.Z), .025, .025, 0x8a6a45, 0, 4));
                }
            }
            void Nag(double x, double z, double turn, int coat)
            {
                double c = Math.Cos(turn), s = Math.Sin(turn);
                void Part(double w, double h, double l, double dx, double y, double dz, double tip = 0, int color = -1) =>
                    o.Add(Piece.Box(w, h, l, x + dx * c + dz * s, y, z - dx * s + dz * c, color < 0 ? coat : color, 0, 0, turn, tip));
                Part(.17, .2, .48, 0, .4, 0);
                Part(.1, .32, .13, 0, .58, .26, .6);
                Part(.09, .1, .24, 0, .71, .4, .35);
                Part(.03, .24, .05, 0, .64, .19, .6, 0x241a14);
                Part(.045, .26, .05, 0, .36, -.27, -.2, 0x241a14);
                foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) Part(.05, .34, .055, i * .055, .15, j * .18);
            }
            int[] coats = { 0x6b3d22, 0x2f2622, 0x8a5a30, 0xcfc6b6, 0x4a2c1c };
            if (level == 0) { Fence(0, 0, 1.9, 1.4, 14, .45); return; }
            if (level == 1) Fence(0, -.7, 2.6, 1.7, 22, 2);
            else foreach (int s in new[] { -1, 1 }) Fence(s * 1.62, -.95, 1.5, 1.95, 18, 2);
            for (int i = 0; i < level * 4 - 1; i++)
            {
                double a = i * 2.4, r = .25 + .6 * d.NextDouble(), cx = level == 1 ? 0 : i % 2 == 0 ? 1.62 : -1.62;
                Nag(cx + Math.Cos(a) * r * (level == 1 ? 1.9 : 1.1), (level == 1 ? -.7 : -.95) + Math.Sin(a) * r * 1.3, d.NextDouble() * 6.28, coats[(i + (int)(r * 10)) % coats.Length]);
            }
            House(o, -1, 2.15, .75, 2.3, .4, Math.PI / 2, Thatch);
            if (level > 1) House(o, 1.75, 2.15, .75, 1.9, .4, Math.PI / 2, Thatch);
            for (int i = 0; i < level * 2; i++) o.Add(Piece.Cyl(.08, .3, .5, 2.75 - i * .62 - (level > 1 ? 2.7 : 0), .15, 2.85 - i % 2 * .2, 0xc9a85a, 0, 8));
        }

        /// <summary>砍過的樹樁、一垛垛的原木。</summary>
        private static void Wood(List<Piece> o, int level, Random d)
        {
            for (int i = 0; i < 6 + level * 6; i++)
            {
                double a = i * 2.399, r = .5 + 2.35 * Math.Sqrt((i + .5) / (6 + level * 6)), x = Math.Cos(a) * r, z = Math.Sin(a) * r - .2, k = .1 + d.NextDouble() * .05;
                if (level > 0 && z > .75) continue;      // 北邊留給木垛和屋子
                o.Add(Piece.Cyl(k, k * 1.25, .5, x, -.06, z, Bark, 0, 7));
                o.Add(Piece.Cyl(k * .92, k * .92, .03, x, .2, z, 0xcfae7c, 0, 7));
            }
            void Pile(double x, double z, double len)
            {
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 4 - row; i++)
                    {
                        double y = .12 + row * .19, at = z + (i - (3 - row) / 2.0) * .22;
                        o.Add(Piece.Cyl(.11, .11, len, x, y, at, row % 2 == 0 ? 0x80603c : 0x745434, 0, 6, Math.PI / 2, 0, 1, true));
                        o.Add(Piece.Cyl(.088, .088, len - .02, x, y, at, 0xd2b283, 0, 5, Math.PI / 2));
                    }
            }
            for (int i = 0; i < level * 2; i++) Pile(2.1 - i % 2 * 1.65, 1.35 + i / 2 * 1.15, 1.35);
            for (int i = 0; i < level; i++) House(o, -1.6 - i * .95, 1.6 + i * .7, .6, .85, .32, 0, Thatch);
        }

        /// <summary>四根柱子撐起來的草棚。</summary>
        private static void Shed(List<Piece> o, double x, double z, double w, double l)
        {
            foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) o.Add(Piece.Box(.09, .95, .09, x + i * (w / 2 - .08), .17, z + j * (l / 2 - .08), Bark));
            o.Add(Piece.Box(w * 1.12, .12, l * 1.12, x, .68, z, Thatch));
            o.Add(Piece.Box(w * .62, .14, l * 1.02, x, .8, z, Thatch));
        }
    }

    /// <summary>四季各佔多少，加起來是 1。換季時慢慢變過去，地上的顏色才不會一下子跳掉。</summary>
    public sealed class RealmYear
    {
        /// <summary>換一季要幾秒。</summary>
        private const double Slow = 3;
        /// <summary>春、夏、秋、冬。</summary>
        public double[] Share { get; } = { 1, 0, 0, 0 };

        /// <summary>直接換到這一季，season 是 0 春到 3 冬。</summary>
        public void Set(int season) { for (int i = 0; i < 4; i++) Share[i] = i == season ? 1 : 0; }

        /// <summary>往這一季變 dt 秒。</summary>
        public void Turn(int season, double dt)
        {
            double left = 1 - Share[season], rest = 0;
            if (left <= 0) return;
            for (int i = 0; i < 4; i++) if (i != season) rest += Share[i] *= Math.Max(0, left - dt / Slow) / left;
            Share[season] = 1 - rest;
        }
    }
}
