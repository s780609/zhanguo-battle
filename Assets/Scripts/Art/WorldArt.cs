using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;
using Zhanguo.Core.Theater;

namespace Zhanguo.Art
{
    /// <summary>
    /// 一張天下的樣子。整塊地切成一塊一塊（Tile），遠的用粗的地形和一團一團的樹冠，近的才做細的地形、真的樹和草。
    /// 只算資料，不碰引擎，可以在背景執行緒做。
    /// </summary>
    public sealed class WorldArt
    {
        /// <summary>一塊地多大；草更密，切得更小。</summary>
        public const int Tile = 320, Lawn = 64, Stand = 80;
        public const int Wide = (int)((Ground.WideX + Ground.Skirt) * 2 / Tile), Deep = 14;

        public readonly Ground Land;
        public readonly Look Look = new Look { Top = 0x6f9fc4, Grass = 0x8b9c48, Sky = 0xbccdd0, HemiSky = 0xe2eef4, HemiGround = 0x9a8350, HemiPower = .64, Sun = 0xfff0cc, SunPower = .62, SunAt = new V3(-60, 80, 40), Floor = 0xaca257, High = 0x8b9350, Rock = 0x94845f, Path = 0xd0b67c, Blob = .3 };

        private readonly MeshData[] pines, farPines, leaves, farLeaves, grasses, bushes, clumps;
        private readonly MeshData flower;
        private readonly Rgb floor, high, rock, path, wood, tint, bank, mud;

        public WorldArt(Ground land)
        {
            Land = land;
            floor = new Rgb(Look.Floor); high = new Rgb(Look.High); rock = new Rgb(Look.Rock); path = new Rgb(Look.Path); tint = new Rgb(Look.Grass); bank = new Rgb(0xc2b282); mud = new Rgb(0xb49a72);
            wood = (high * .66).Lerp(new Rgb(0x6b5634), .3);
            pines = Make(Scenery.Pines, v => Scenery.Pine(v)); farPines = Make(Scenery.Pines, v => Scenery.Pine(v, true));
            leaves = Make(Scenery.Leaves - 1, v => Scenery.Leaf(v)); farLeaves = Make(Scenery.Leaves - 1, v => Scenery.Leaf(v, true));
            grasses = Make(Scenery.Grasses, Scenery.Grass); bushes = Make(Scenery.Bushes, Scenery.Bush);
            flower = Scenery.Flower();
            clumps = Make(4, Clump);
        }

        private static MeshData[] Make(int n, Func<int, MeshData> make) { var o = new MeshData[n]; for (int i = 0; i < n; i++) o[i] = make(i); return o; }

        /// <summary>這一塊的西北角。</summary>
        public static (double X, double Z) Corner(int i, int j) => (i * Tile - Ground.WideX - Ground.Skirt, j * Tile - Ground.WideZ - Ground.Skirt);

        /* ---- 地面 ---- */

        private double Ruffle(double x, double z) => Math.Sin(x * .31 + z * .12) * .5 + Math.Sin(z * .37 - x * .15 + 2) * .3 + Math.Sin(x * .83 + z * .71) * .2;

        /// <summary>城裡和牆腳踩實的程度。</summary>
        private double Trodden(double x, double z)
        {
            double k = 0;
            foreach (Fort f in Land.Forts) { double d = f.Off(x, z); if (d < 20) k = Math.Max(k, 1 - M.Smooth(2, 13, d + Ruffle(x, z) * 2)); }
            return k;
        }

        public Rgb Colour(double x, double z)
        {
            double h = Land.Height(x, z), steep = Land.Steep(x, z), damp = Land.Damp(x, z);
            // 一大片一大片的深淺：黃土、草坡、河邊的綠地
            double broad = Ground.Noise(x * .0042, z * .0042, 71), mid = Ground.Noise(x * .017, z * .017, 72);
            Rgb c = floor.Lerp(new Rgb(0xbfa768), M.Smooth(.45, .8, broad) * .7).Lerp(new Rgb(0x7f9146), M.Smooth(.5, .85, mid) * .45 + damp * .35);
            c = c.Lerp(high, M.Smooth(6, 26, h) * .7).Lerp(rock, M.Smooth(.3, .7, steep));
            c = c.Lerp(path, Land.Road(x, z) * .85);
            c = c.Lerp(wood, M.Clamp(Land.Wood(x, z), 0, 1) * .74);
            c = c.Lerp(bank, M.Smooth(.5, .95, damp) * .85);
            c = c.Lerp(mud, Trodden(x, z));
            double o = M.Smooth(0, Ground.Skirt, Land.Map == null ? 0 : Math.Max(Math.Abs(x) - Ground.WideX, Math.Abs(z) - Ground.WideZ));
            return c.Lerp(new Rgb(Look.Sky), o * .35).Lighten((mid - .5) * .05 + (Ground.Noise(x * .9, z * .9, 73) - .5) * .03);
        }

        /// <summary>草有多密，0 是泥土。</summary>
        private double Green(double x, double z) => 1 - M.Clamp(Math.Max(Math.Max(Land.Road(x, z), Trodden(x, z)), Math.Max(Math.Max(M.Smooth(.3, .6, Land.Steep(x, z)), Land.Wood(x, z) * .55), M.Smooth(.6, .95, Land.Damp(x, z)))), 0, 1);

        /// <summary>這一塊有沒有河。有河的遠景要用細一點的格子，河床才不會被粗格子蓋掉。</summary>
        public bool Wet(int ti, int tj)
        {
            (double x0, double z0) = Corner(ti, tj);
            for (int j = 0; j <= 20; j++) for (int i = 0; i <= 20; i++) if (Land.Damp(x0 + i * 16, z0 + j * 16) > 0) return true;
            return false;
        }

        /// <summary>從高空看的路：地面的格子太粗，所以另外鋪一條。</summary>
        public Block Tracks()
        {
            var o = new List<Vtx>();
            Rgb c = path * .97;
            foreach ((double X, double Z)[] r in Land.Roads)
                for (int i = 2; i + 3 < r.Length; i += 2)
                {
                    Vtx At(int k, double side)
                    {
                        (double x0, double z0) = r[k - 1]; (double x1, double z1) = r[k + 1];
                        double dx = x1 - x0, dz = z1 - z0, l = Math.Max(1e-6, M.Hyp(dx, dz)), x = r[k].X - dz / l * side, z = r[k].Z + dx / l * side;
                        return new Vtx { X = (float)x, Y = (float)Land.Height(x, z) + 1.1f, Z = (float)-z, Ny = 1, R = B(c.R), G = B(c.G), B = B(c.B), A = 255 };
                    }
                    if (Land.Damp(r[i].X, r[i].Z) > .9) continue;
                    Vtx a = At(i, -3.6), b = At(i, 3.6), d = At(i + 2, -3.6), e = At(i + 2, 3.6);
                    o.Add(a); o.Add(d); o.Add(b); o.Add(b); o.Add(d); o.Add(e);
                }
            return new Block(o.ToArray());
        }

        private static byte B(double v) => (byte)Math.Max(0, Math.Min(255, v * 255 + .5));

        /// <summary>一塊地形，一格 step 公尺。四邊往下折一段，粗細相接的地方才不會露縫。</summary>
        public Block Soil(int ti, int tj, int step)
        {
            (double x0, double z0) = Corner(ti, tj);
            int n = Tile / step, w = n + 1;
            var at = new Vtx[w * w];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    double x = x0 + i * step, z = z0 + j * step, e = Math.Max(4, step * .5);
                    double gx = (Land.Height(x + e, z) - Land.Height(x - e, z)) / (2 * e), gz = (Land.Height(x, z + e) - Land.Height(x, z - e)) / (2 * e), l = Math.Sqrt(gx * gx + gz * gz + 1);
                    Rgb c = Colour(x, z);
                    at[i + j * w] = new Vtx { X = (float)x, Y = (float)Land.Height(x, z), Z = (float)-z, Nx = (float)(-gx / l), Ny = (float)(1 / l), Nz = (float)(gz / l), R = B(c.R), G = B(c.G), B = B(c.B), A = B(Green(x, z)) };
                }
            var o = new Vtx[(n * n * 2 + n * 8) * 3];
            int k = 0;
            void Tri(Vtx a, Vtx b, Vtx c) { o[k++] = a; o[k++] = b; o[k++] = c; }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    Vtx a = at[i + j * w], b = at[i + 1 + j * w], c = at[i + (j + 1) * w], d = at[i + 1 + (j + 1) * w];
                    if (((i + j) & 1) == 0) { Tri(a, b, c); Tri(b, d, c); } else { Tri(a, d, c); Tri(a, b, d); }
                }
            Vtx Low(Vtx v) { v.Y -= step * .25f + 1; return v; }
            void Fold(Vtx a, Vtx b) { Tri(a, b, Low(a)); Tri(b, Low(b), Low(a)); }
            for (int i = 0; i < n; i++)
            {
                Fold(at[i + 1], at[i]); Fold(at[i + n * w], at[i + 1 + n * w]);
                Fold(at[i * w], at[(i + 1) * w]); Fold(at[n + (i + 1) * w], at[n + i * w]);
            }
            return new Block(o);
        }

        /// <summary>這一塊上的河面，沒有河是 null。頂點的 A 記水深，Water 著色器用。</summary>
        public Block Stream(int ti, int tj)
        {
            const int step = 8, n = Tile / step;
            (double x0, double z0) = Corner(ti, tj);
            var deep = new double[(n + 1) * (n + 1)];
            bool any = false;
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    double d = (Ground.Level - Land.Height(x0 + i * step, z0 + j * step)) / FieldArt.Deepest;
                    deep[i + j * (n + 1)] = d;
                    any |= d > 0;
                }
            if (!any) return null;
            var o = new List<Vtx>();
            Vtx At(int i, int j) => new Vtx { X = (float)(x0 + i * step), Y = (float)Ground.Level, Z = (float)-(z0 + j * step), Ny = 1, R = 255, G = 255, B = 255, A = B(1 - M.Clamp(deep[i + j * (n + 1)], 0, 1)) };
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double a = deep[i + j * (n + 1)], b = deep[i + 1 + j * (n + 1)], c = deep[i + (j + 1) * (n + 1)], d = deep[i + 1 + (j + 1) * (n + 1)];
                    if (Math.Max(Math.Max(a, b), Math.Max(c, d)) <= 0) continue;
                    o.Add(At(i, j)); o.Add(At(i + 1, j)); o.Add(At(i, j + 1)); o.Add(At(i + 1, j)); o.Add(At(i + 1, j + 1)); o.Add(At(i, j + 1));
                }
            return new Block(o.ToArray());
        }

        /* ---- 草木 ---- */

        /// <summary>從高空看的一團樹冠：矮矮的多邊形，四片連在一起看就是一片林子。</summary>
        private static MeshData Clump(int v)
        {
            var r = new Lehmer(4001 + v * 977);
            var m = new MeshData();
            var dark = new Rgb(v < 2 ? 0x4c6136 : 0x5d6e38);
            for (int b = 0; b < 3; b++)
            {
                double a0 = b * 2.1 + r.Next(), cx = Math.Cos(a0) * 5.5, cz = Math.Sin(a0) * 5.5, rad = 5.2 + r.Next() * 2.4, top = 7 + r.Next() * 3.5;
                const int n = 6;
                var tip = new V3(cx, top, cz);
                for (int i = 0; i < n; i++)
                {
                    V3 P(int k, double s, double y) { double a = (k % n) * Math.PI * 2 / n + b; return new V3(cx + Math.Cos(a) * rad * s, y, cz + Math.Sin(a) * rad * s); }
                    Rgb hi = dark * 1.28, lo = dark * .72;
                    V3 p = P(i, .62, top * .78), q = P(i + 1, .62, top * .78), s = P(i, 1, top * .2), t = P(i + 1, 1, top * .2);
                    m.Tri(tip, q, p, hi, hi, hi); m.Tri(p, q, s, hi, hi, lo); m.Tri(q, t, s, hi, lo, lo);
                }
            }
            return m;
        }

        private static bool Dry(Ground g, double x, double z) => g.Damp(x, z) < .6 && g.Road(x, z) < .3 && g.Steep(x, z) < .75;

        private bool Clear(double x, double z, double far)
        {
            foreach (Fort f in Land.Forts) if (f.Off(x, z) < far) return false;
            return true;
        }

        private static Block Plant(List<(MeshData M, Spot S)> all)
        {
            if (all.Count == 0) return null;
            var v = new Vtx[all.Sum(p => p.M.P.Count)];
            int at = 0;
            foreach ((MeshData m, Spot s) in all) at = Packing.Plant(v, at, m, s);
            return new Block(v);
        }

        private static Lehmer Dice(int a, int b, int c) => new Lehmer(Math.Abs((a * 7919 + b * 104729 + c * 31 + 977) % 2147483) + 11);      // 座標可以是負的，種子不行

        /// <summary>遠看的樹林。</summary>
        public Block Canopy(int ti, int tj)
        {
            (double x0, double z0) = Corner(ti, tj);
            Lehmer r = Dice(ti, tj, 1);
            var all = new List<(MeshData, Spot)>();
            const int n = 17;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    double x = x0 + (i + r.Next()) * Tile / n, z = z0 + (j + r.Next()) * Tile / n, pick = r.Next(), size = .8 + r.Next() * .55, turn = r.Next() * 7, k = Land.Wood(x, z);
                    if (k < .35 && !(pick < .035) || !Dry(Land, x, z) || !Clear(x, z, 14) || Built(x, z)) continue;
                    if (k < .35) size *= .45;
                    all.Add((clumps[(int)(pick * 97) % clumps.Length], new Spot { X = x, Z = z, Y = Land.Height(x, z) - 1, Turn = turn, Size = size, Tall = size * (.85 + r.Next() * .4), Tint = new Rgb(1, 1, 1) * (.84 + r.Next() * .3) }));
                }
            return Plant(all);
        }

        /// <summary>一小塊樹，Stand 公尺見方。遠看的做好放著；近看的點很多（密林一塊十幾萬個），走近了才做。</summary>
        public sealed class Grove
        {
            /// <summary>中心。</summary>
            public double X, Z;
            public Block Far { get; internal set; }
            internal readonly List<(MeshData, Spot)> Fine = new List<(MeshData, Spot)>(), Rough = new List<(MeshData, Spot)>();
            public Block Near() => Plant(Fine);
        }

        /// <summary>一塊地上的樹，分成一小塊一小塊，沒有樹的不列。林子裡密，田野裡偶爾一棵。</summary>
        public List<Grove> Trees(int ti, int tj)
        {
            (double x0, double z0) = Corner(ti, tj);
            Lehmer r = Dice(ti, tj, 2);
            const int n = 42, side = Tile / Stand;
            var all = new Grove[side * side];
            for (int c = 0; c < all.Length; c++) all[c] = new Grove { X = x0 + (c % side + .5) * Stand, Z = z0 + (c / side + .5) * Stand };
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    double x = x0 + (i + .1 + r.Next() * .8) * Tile / n, z = z0 + (j + .1 + r.Next() * .8) * Tile / n, pick = r.Next(), size = .85 + r.Next() * .7, turn = r.Next() * 7, kind = r.Next(), k = Land.Wood(x, z);
                    if (pick > (k > .3 ? .4 + k * .6 : .012) || !Dry(Land, x, z) || !Clear(x, z, 10) || Built(x, z)) continue;
                    bool pine = kind < .5;
                    int v = (int)(kind * 1000) % (pine ? pines.Length : leaves.Length);
                    var s = new Spot { X = x, Z = z, Y = Land.Height(x, z) - .15, Turn = turn, Size = size, Tall = size * (.85 + r.Next() * .4), Tint = new Rgb(1, 1, 1) * (.86 + r.Next() * .24) };
                    Grove g = all[(int)((x - x0) / Stand) + (int)((z - z0) / Stand) * side];
                    g.Fine.Add((pine ? pines[v] : leaves[v], s)); g.Rough.Add((pine ? farPines[v] : farLeaves[v], s));
                    if (k > .3 && r.Next() < .25) g.Fine.Add((bushes[v % bushes.Length], new Spot { X = x + 2.4, Z = z + 1.1, Y = Land.Height(x + 2.4, z + 1.1) - .05, Turn = turn, Size = .7 + size * .3, Tall = .9, Tint = s.Tint }));
                }
            foreach (Grove g in all) { g.Far = Plant(g.Rough); g.Rough.Clear(); }
            return all.Where(g => g.Far != null).ToList();
        }

        /// <summary>建設的地，不長野樹。</summary>
        private bool Built(double x, double z)
        {
            foreach (Fort f in Land.Forts) foreach (var p in Plots(f)) if (Math.Abs(x - p.X) < p.Rx + 4 && Math.Abs(z - p.Z) < p.Rz + 4) return true;
            return false;
        }

        private static IEnumerable<(double X, double Z, double Rx, double Rz)> Plots(Fort f) { for (int k = 0; k < 3; k++) yield return City.Plot(f, (Work)k); }

        /// <summary>腳邊的草和花，一塊 Lawn 公尺。</summary>
        public Block Meadow(int li, int lj)
        {
            double x0 = li * Lawn, z0 = lj * Lawn;
            Lehmer r = Dice(li, lj, 3);
            var all = new List<(MeshData, Spot)>();
            int[] petal = { 0xf4efe0, 0xf0d36a, 0xd9b8e0 };
            for (int i = 0; i < 620; i++)
            {
                double x = x0 + r.Next() * Lawn, z = z0 + r.Next() * Lawn, a = r.Next(), b = r.Next(), c = r.Next(), turn = r.Next() * 7;
                double thick = Math.Sin(x * .083 + 2) * Math.Sin(z * .071) + Math.Sin(x * .21 + z * .17) * .4;
                if (thick < .05 && a > .16 || Green(x, z) < .55 + b * .3 || Built(x, z)) continue;
                double y = Land.Height(x, z);
                if (a > .97) { all.Add((flower, new Spot { X = x, Z = z, Y = y, Turn = turn, Size = .9 + b * .6, Tall = .9 + b * .6, Tint = new Rgb(petal[(int)(c * 2.99)]) * .42 })); continue; }
                double size = .85 + b * .9;
                all.Add((grasses[thick > .5 && c < .3 ? 1 % grasses.Length : (int)(c * grasses.Length * .999)], new Spot { X = x, Z = z, Y = y, Turn = turn, Size = size, Tall = size * (.85 + c * .4), Tint = Colour(x, z).Lerp(tint, .5) * (.96 + c * .3) }));
            }
            return Plant(all);
        }

        /// <summary>遠山：圍在地的外面，照這塊地的大小放大。</summary>
        public static MeshData Far(MeshData m, double wide, double tall) { for (int i = 0; i < m.P.Count; i++) m.P[i] = new V3(m.P[i].X * wide, m.P[i].Y * tall, m.P[i].Z * wide); return m; }

        /// <summary>一座獨立的城。零件照標準的城（中線在 0、牆在 z=0）排，畫的時候整座移過去。</summary>
        public static FortArt Town(Fort f) => new FortArt(new Map { Id = "siege", Seed = 5 + (int)Math.Abs(f.Mid) % 97, Height = (_, __) => 0, Fort = Fort.Stand(f.Level, f.Holder, f.Out, 0, 0) });
    }
}
