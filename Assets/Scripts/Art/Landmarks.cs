using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>
    /// 戰場外的營寨、村子、田地、城牆、烽火台。全部在邊界外，只給人看，不影響規則。
    /// </summary>
    public sealed class Landmarks
    {
        private const int Earth = 0xb3936a, Thatch = 0x9c8450, Wood = 0x5f4330, Dark = 0x33241b, Tile = 0x4b4a50, Canvas = 0xd8c8a4, Red = 0xa8331f, Iron = 0x3a3a40;

        /// <summary>自由會戰的邊界，東西都從這裡往外算。</summary>
        private const double OutX = Map.FieldX, OutZ = Map.FieldZ;

        public readonly MeshData Mesh;
        /// <summary>已經有東西的地方，不種樹。</summary>
        public readonly List<(double X, double Z, double R)> Taken = new List<(double, double, double)>();
        /// <summary>河上的船，跟著水面高度。</summary>
        private readonly List<Piece> all = new List<Piece>();
        private readonly MeshData soil = new MeshData();
        private readonly Func<double, double, double> rise;
        private readonly Lehmer r;

        public Landmarks(FieldArt f, Func<double, double> path)
        {
            rise = f.Rise;
            r = new Lehmer(f.Map.Id.Length * 7919 + f.Map.Id[0] + f.Map.Seed % 9973);
            switch (f.Map.Id)
            {
                case "plain":
                    CityWall(-64, 64, -OutZ - 47, path(-OutZ - 47));
                    Camp(-62, OutZ + 32, 40, 24, 0x6a3a2c); Camp(96, OutZ + 30, 30, 20, 0x6a3a2c); Camp(-190, OutZ + 32, 34, 22, 0x6a3a2c);
                    Village(-OutX - 40, 52, 6); Farm(-OutX - 34, 2, 34, 46, .1); Farm(-OutX - 38, -58, 30, 40, -.06); Farm(-OutX - 36, 130, 32, 44, .08); Village(-OutX - 40, 200, 6);
                    Village(OutX + 41, -66, 6); Farm(OutX + 35, -14, 34, 44, -.08); Farm(OutX + 38, 44, 28, 40, .1); Farm(OutX + 36, -140, 32, 44, -.08); Village(OutX + 40, -210, 6);
                    Camp(112, -OutZ - 34, 30, 20, 0x3c4a5c); Camp(-112, -OutZ - 34, 30, 20, 0x3c4a5c); Camp(200, -OutZ - 34, 34, 22, 0x3c4a5c);
                    break;
                case "pass":
                    LongWall(-OutX - 42, -96, 100); LongWall(OutX + 42, -96, 100);
                    CityWall(-34, 34, -OutZ - 46, path(-OutZ - 46));
                    Camp(-64, OutZ + 32, 40, 24, 0x6a3a2c); Camp(62, OutZ + 32, 34, 22, 0x6a3a2c); Camp(190, OutZ + 32, 34, 22, 0x6a3a2c);
                    Camp(88, -OutZ - 34, 32, 20, 0x3c4a5c); Camp(-88, -OutZ - 34, 32, 20, 0x3c4a5c); Camp(-190, -OutZ - 34, 34, 22, 0x3c4a5c);
                    break;
                case "river":
                    Village(-OutX - 38, 70, 7); Farm(-OutX - 36, 118, 34, 34, .1); Farm(-OutX - 34, 34, 26, 22, 0); Village(-OutX - 38, -120, 6); Farm(-OutX - 36, -170, 34, 34, .1);
                    Village(OutX + 40, -72, 7); Farm(OutX + 36, -120, 34, 34, -.1); Farm(OutX + 38, -34, 26, 20, 0); Village(OutX + 40, 120, 6); Farm(OutX + 36, 170, 34, 34, -.1);
                    Camp(-40, OutZ + 32, 40, 24, 0x6a3a2c); Camp(48, OutZ + 32, 32, 20, 0x6a3a2c); Camp(-170, OutZ + 32, 34, 22, 0x6a3a2c);
                    Camp(40, -OutZ - 34, 40, 24, 0x3c4a5c); Camp(-52, -OutZ - 34, 32, 20, 0x3c4a5c); Camp(170, -OutZ - 34, 34, 22, 0x3c4a5c);
                    foreach ((double x, double side, double turn) in new[] { (OutX + 20, 3.0, .25), (OutX + 31, -3.5, .1), (-OutX - 22, -3, -.2), (-OutX - 36, 2.5, .15), (OutX + 48, 2, 0) }) Boat(x, f.Map.River(x) + side, turn);
                    break;
                case "siege":      // 攻方的大營在陣後
                    foreach ((double x, double o, double w, double d) in new[] { (-62.0, 250.0, 40.0, 24.0), (64, 252, 34, 22), (-140, 244, 34, 22), (142, 246, 34, 22) }) Camp(x, f.Map.Fort.ZOf(o), w, d, 0x6a3a2c);
                    break;
                default:      // 馬陵：孫臏減灶，路旁留下的一圈圈舊灶
                    for (int i = 0; i < 26; i++)
                    {
                        double z = f.Edge.Z1 + 9 + r.Next() * 58, s = i % 2 == 0 ? 1 : -1;
                        Stove(path(z) + s * (12 + r.Next() * 12), z);
                    }
                    LongWall(-118, -74, 74, .8); LongWall(118, -74, 74, .8);
                    break;
            }
            Mesh = MeshData.Merge(all);
            Mesh.P.AddRange(soil.P); Mesh.N.AddRange(soil.N); Mesh.C.AddRange(soil.C);
            Mesh.Part.Clear(); Mesh.Joint.Clear();
        }

        private double Any(double a, double b) => a + r.Next() * (b - a);

        /// <summary>把一組零件轉向後放到地上。</summary>
        private void Put(double x, double z, double turn, IEnumerable<Piece> parts, double? y = null)
        {
            double h = y ?? rise(x, z);
            foreach (Piece p in parts) { p.Shape.RotY(turn).Move(x, h, z); all.Add(p); }
        }

        private void Keep(double x, double z, double radius) => Taken.Add((x, z, radius));

        /// <summary>兩坡的頂：屋脊沿 z 軸，w 是左右寬、l 是前後長，底在 y。</summary>
        private static Piece Gable(double w, double l, double h, double y, int color, double shade = 1)
        {
            w /= 2; l /= 2;
            V3 a = new V3(-w, y, -l), b = new V3(w, y, -l), c = new V3(0, y + h, -l), d = new V3(-w, y, l), e = new V3(w, y, l), f = new V3(0, y + h, l);
            return new Piece { Shape = new Shape(new[] { a, c, b, d, e, f, b, c, f, b, f, e, a, d, f, a, f, c, a, b, e, a, e, d }), Color = color }.Lit(shade);
        }

        /// <summary>四坡的頂。</summary>
        private static Piece Hip(double w, double l, double h, double y, int color, double ridge = .45)
        {
            w /= 2; l /= 2;
            V3 a = new V3(-w, y, -l), b = new V3(w, y, -l), c = new V3(w, y, l), d = new V3(-w, y, l), p = new V3(0, y + h, -l * ridge), q = new V3(0, y + h, l * ridge);
            return new Piece { Shape = new Shape(new[] { a, p, b, b, p, q, b, q, c, c, q, d, d, q, p, d, p, a, a, b, c, a, c, d }), Color = color };
        }

        private static Piece Box(double w, double h, double d, double x, double y, double z, int color, double shade = 1) => Piece.Box(w, h, d, x, y, z, color).Lit(shade);

        // ---- 營寨 ----

        private void Camp(double x, double z, double w, double d, int banner)
        {
            Keep(x, z, Math.Max(w, d) / 2 + 5);
            double turn = z > 0 ? 0 : Math.PI;      // 營門朝戰場（往中間）
            double c = Math.Cos(turn), s = Math.Sin(turn);
            (double X, double Z) At(double dx, double dz) => (x + dx * c + dz * s, z + dz * c - dx * s);
            // 木柵，正面中間留門
            for (int side = 0; side < 4; side++)
            {
                double len = side % 2 == 0 ? w : d;
                int n = (int)(len / .46);
                for (int i = 0; i < n; i++)
                {
                    double t = -len / 2 + (i + .5) * len / n;
                    if (side == 0 && Math.Abs(t) < 3) continue;
                    (double px, double pz) = side == 0 ? At(t, -d / 2) : side == 1 ? At(w / 2, t) : side == 2 ? At(t, d / 2) : At(-w / 2, t);
                    double h = Any(2.1, 2.6);
                    all.Add(Piece.Cyl(.05, .2, h + .8, px, rise(px, pz) + h / 2 - .4, pz, Wood, 0, 4, Any(-.05, .05), Any(-.05, .05)).Lit(Any(.8, 1.15)));
                }
            }
            foreach (double k in new[] { -1.0, 1 }) { (double tx, double tz) = At(k * 5.4, -d / 2 + 2.6); Tower(tx, tz, turn, banner); }
            // 帳篷分兩三列，中間是主帳
            int cols = (int)((w - 8) / 6.2), rows = (int)((d - 9) / 6.4);
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    double dx = (i - (cols - 1) / 2.0) * 6.2, dz = 1.4 + (j - (rows - 1) / 2.0) * 6.4;
                    if (Math.Abs(dx) < 3.6 && j == rows / 2) continue;
                    (double tx, double tz) = At(dx + Any(-.3, .3), dz + Any(-.3, .3));
                    Tent(tx, tz, turn + Any(-.08, .08));
                }
            (double mx, double mz) = At(0, 1.4 + (rows / 2 - (rows - 1) / 2.0) * 6.4);
            Marquee(mx, mz, turn, banner);
            for (int i = 0; i < 3; i++) { (double fx, double fz) = At(Any(-w / 3, w / 3), -d / 2 + 4.2 + Any(0, 1.5)); Fire(fx, fz); }
            foreach (double k in new[] { -1.0, 1 }) { (double fx, double fz) = At(k * 9.5, -d / 2 + 2.4); Flag(fx, fz, turn, banner, 6.5); }
        }

        private void Tent(double x, double z, double turn)
        {
            double k = Any(.82, 1.05);
            Put(x, z, turn, new[]
            {
                Gable(4, 4.6, 2.5, -.5, Canvas, k), Box(4.06, .5, 4.4, 0, -.55, 0, Canvas, k * .8),
                new Piece { Shape = new Shape(new[] { new V3(-.55, -.3, -2.32), new V3(0, 1.45, -2.32), new V3(.55, -.3, -2.32) }), Color = Dark },
                Piece.Cyl(.05, .05, 3.1, 0, .75, -2.4, Wood, 0, 4), Piece.Cyl(.05, .05, 3.1, 0, .75, 2.4, Wood, 0, 4),
            });
        }

        /// <summary>主將的大帳：圓身、尖頂、彩色鑲邊。</summary>
        private void Marquee(double x, double z, double turn, int banner) => Put(x, z, turn, new[]
        {
            Piece.Cyl(3, 3.1, 3.4, 0, .9, 0, Canvas, 0, 12), Piece.Cyl(3.18, 3.18, .4, 0, 2.5, 0, banner, 0, 12), Piece.Cyl(.12, 3.7, 1.9, 0, 3.65, 0, Canvas, 0, 12).Lit(1.08),
            Piece.Cyl(.05, .07, 2, 0, 5.2, 0, Wood, 0, 5), Box(.06, .7, 1.3, 0, 5.75, .65, banner), Box(1.3, 2.1, .2, 0, 1, -3, Dark),
        });

        private void Tower(double x, double z, double turn, int banner)
        {
            var l = new List<Piece>();
            foreach (double a in new[] { -1.0, 1 })
                foreach (double b in new[] { -1.0, 1 }) l.Add(Piece.Rod(new V3(a * 1.1, 6.6, b * 1.1), new V3(a * 1.5, -1.2, b * 1.5), .12, .15, Wood));
            foreach (double b in new[] { -1.0, 1 })
            {
                l.Add(Piece.Rod(new V3(-1.4, 1, b * 1.4), new V3(1.2, 4.4, b * 1.2), .06, .06, Wood, 0, 4)); l.Add(Piece.Rod(new V3(b * 1.4, 1, 1.4), new V3(b * 1.2, 4.4, -1.2), .06, .06, Wood, 0, 4));
                l.Add(Box(2.8, .9, .1, 0, 5.2, b * 1.35, Wood, 1.15)); l.Add(Box(.1, .9, 2.8, b * 1.35, 5.2, 0, Wood, 1.05));
            }
            l.Add(Box(2.9, .18, 2.9, 0, 4.7, 0, Wood)); l.Add(Hip(3.7, 3.7, 1.4, 6.5, Thatch, .1));
            l.Add(Piece.Cyl(.04, .05, 2, 0, 8.6, 0, Wood, 0, 4)); l.Add(Box(.05, .65, 1.1, 0, 9.1, .55, banner));
            Put(x, z, turn, l);
        }

        private void Flag(double x, double z, double turn, int color, double h) => Put(x, z, turn, new[] { Piece.Cyl(.05, .08, h + 1, 0, h / 2 - .5, 0, Wood, 0, 5), Box(.06, h * .42, 1.15, 0, h * .74, .62, color), Piece.Cyl(0, .1, .4, 0, h + .2, 0, 0xc9a34e, 0, 4) });

        private void Fire(double x, double z)
        {
            var l = new List<Piece> { Piece.Cyl(.34, .22, .3, 0, .75, 0, Iron, 0, 7) };
            for (int i = 0; i < 3; i++) { double a = i * 2.1; l.Add(Piece.Rod(new V3(0, 1.5, 0), new V3(Math.Cos(a) * .7, -.1, Math.Sin(a) * .7), .035, .04, Wood, 0, 4)); }
            for (int i = 0; i < 6; i++) l.Add(Piece.Ball(.17, Math.Cos(i * 1.05) * .55, .03, Math.Sin(i * 1.05) * .55, 0x77706a));
            Put(x, z, 0, l);
        }

        private void Stove(double x, double z)
        {
            var l = new List<Piece> { Piece.Cyl(.42, .5, .06, 0, .05, 0, 0x2a2420, 0, 7) };
            for (int i = 0; i < 7; i++) { if (i == 3) continue; l.Add(Piece.Box(.36, .3, .26, Math.Cos(i * .9) * .62, .1, Math.Sin(i * .9) * .62, 0x7d6a58, 0, Any(-.2, .2), -i * .9 + 1.57).Lit(Any(.8, 1.1))); }
            Put(x, z, Any(0, 6), l);
            Keep(x, z, 1.5);
        }

        // ---- 村子和田 ----

        private void Village(double x, double z, int houses)
        {
            Keep(x, z, 25);
            for (int i = 0; i < houses; i++)
            {
                double a = i * Math.PI * 2 / houses + Any(-.2, .2), d = i == 0 ? 0 : Any(11, 16), hx = x + Math.Cos(a) * d, hz = z + Math.Sin(a) * d * 1.15;
                House(hx, hz, i == 0 ? (x > 0 ? 1.57 : -1.57) : Any(-.4, .4) + (i % 2) * 1.57, i == 0);
            }
            for (int i = 0; i < 3; i++) { double hx = x + Any(-8, 8), hz = z + Any(-20, 20); if (houses > 0) Stack(hx, hz); }
        }

        private void House(double x, double z, double turn, bool big)
        {
            double w = big ? 6.4 : Any(4.2, 5), l = big ? 9.5 : Any(6, 7.6), h = big ? 3.2 : 2.5;
            int wall = r.Next() < .5 ? Earth : 0xc4aa80;
            var p = new List<Piece>
            {
                Box(w, h + 2, l, 0, h / 2 - 1, 0, wall), big ? Hip(w + 2, l + 2, 2.6, h - .1, Tile) : Gable(w + 1.3, l + 1.2, 2.2, h - .15, Thatch, Any(.9, 1.1)),
                Box(.14, 1.9, 1.1, w / 2 + .02, .85, 0, Dark), Box(.12, .7, .8, w / 2 + .02, 1.5, l * .3, Dark), Box(.12, .7, .8, w / 2 + .02, 1.5, -l * .3, Dark),
            };
            foreach (double k in new[] { -.5, -.17, .17, .5 }) p.Add(Box(.16, h + .1, .16, w / 2 + .55, h / 2, k * (l + .4), Wood));
            if (big) { p.Add(Box(w + 2.4, .9, l + 2.4, 0, -.35, 0, 0x8f8574)); p.Add(Box(.5, .35, (l + 2) * .5, 0, h + 2.55, 0, Tile, .8)); }
            Put(x, z, turn, p);
        }

        private void Stack(double x, double z) => Put(x, z, 0, new[] { Piece.Cyl(1.1, 1.4, 1.5, 0, .55, 0, 0xc4a552, 0, 8), Piece.Cyl(.1, 1.5, 1.3, 0, 1.9, 0, 0xcfb062, 0, 8) });

        /// <summary>田：一壟一壟順著地勢，相鄰幾塊種的東西不同。</summary>
        private void Farm(double x, double z, double w, double d, double turn)
        {
            Keep(x, z, Math.Max(w, d) / 2 + 1);
            int[] crop = { 0xb9a23f, 0x8d9a3e, 0xc7ab4a, 0x7a8b3a, 0x9a7a4c };
            double c = Math.Cos(turn), s = Math.Sin(turn);
            V3 At(double u, double v, double lift) { double px = x + u * c + v * s, pz = z + v * c - u * s; return new V3(px, rise(px, pz) + lift, pz); }
            int beds = (int)Math.Round(d / 11);
            for (int b = 0; b < beds; b++)
                for (int half = 0; half < 2; half++)
                {
                    var color = new Rgb(crop[(int)(r.Next() * crop.Length)]);
                    double v0 = -d / 2 + b * d / beds + .7, v1 = v0 + d / beds - 1.4, u0 = half == 0 ? -w / 2 : .7, u1 = half == 0 ? -.7 : w / 2, h = Any(.25, .6);
                    int rows = (int)((v1 - v0) / 1.15), n = (int)((u1 - u0) / 3);
                    for (int i = 0; i < rows; i++)
                        for (int k = 0; k < n; k++)
                        {
                            double a = v0 + i * 1.15, m = a + .42, e = a + .84, p = u0 + (u1 - u0) * k / n, q = u0 + (u1 - u0) * (k + 1) / n;
                            Rgb tone = color * Any(.88, 1.08), low = tone.Lerp(new Rgb(0x6f5a3a), .5);
                            Quad(At(p, a, .02), At(q, a, .02), At(p, m, h), At(q, m, h), low, tone);
                            Quad(At(p, m, h), At(q, m, h), At(p, e, .02), At(q, e, .02), tone, low);
                        }
                }
            void Quad(V3 a, V3 b, V3 f, V3 g, Rgb near, Rgb top)
            {
                soil.Tri(a, f, b, near, top, near); soil.Tri(b, f, g, near, top, top);
            }
        }

        private void Boat(double x, double z, double turn)
        {
            const double w = .85, l = 3.4;
            V3 P(double u, double y, double v) => new V3(u, y, v);
            V3[] side = { P(-l, .75, 0), P(-l * .6, .42, w), P(l * .6, .42, w), P(l, .75, 0), P(l * .6, .42, -w), P(-l * .6, .42, -w) }, keel = side.Select(q => new V3(q.X * .82, -.4, q.Z * .55)).ToArray();
            var tris = new List<V3>();
            for (int i = 0; i < 6; i++) { V3 a = side[i], b = side[(i + 1) % 6], c = keel[i], d = keel[(i + 1) % 6]; tris.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c }); }
            for (int i = 1; i < 5; i++) tris.AddRange(new[] { keel[0] + P(0, .15, 0), keel[i] + P(0, .15, 0), keel[i + 1] + P(0, .15, 0) });
            Put(x, z, turn, new[]
            {
                new Piece { Shape = new Shape(tris.ToArray()), Color = Wood }, Box(.5, .08, 1.5, -.9, .38, 0, Wood, 1.2), Box(.5, .08, 1.5, 1.3, .38, 0, Wood, 1.2),
                Piece.Cyl(.75, .75, 2, .15, .55, 0, Thatch, 0, 10, Math.PI / 2), Piece.Rod(P(-2.6, 1.7, .5), P(-3.3, -.6, 1.6), .04, .04, Wood),
            }, -.5);
        }

        // ---- 城牆 ----

        /// <summary>一段夯土牆，兩端高度各依地勢，頂上有垛口。</summary>
        private void Wall(double x0, double z0, double x1, double z1, double high, double thick)
        {
            double dx = x1 - x0, dz = z1 - z0, len = M.Hyp(dx, dz), turn = -Math.Atan2(dz, dx), mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
            double low = Math.Min(rise(x0, z0), rise(x1, z1)), top = Math.Max(rise(x0, z0), rise(x1, z1)) + high;
            var l = new List<Piece>();
            double h = top - low + 1;
            const int layers = 4;      // 一層一層夯上去，越往上越窄
            for (int i = 0; i < layers; i++) l.Add(Box(len + .02, h / layers + .01, thick * (1.25 - i * .09), 0, -1 + h * (i + .5) / layers, 0, Earth, i % 2 == 0 ? 1 : .9));
            foreach (double k in new[] { -1.0, 1 })
            {
                l.Add(Box(len, .5, .4, 0, h - .8, k * thick * .46, Earth, 1.05));
                int n = (int)(len / 1.9);
                for (int i = 0; i < n; i++) l.Add(Box(1.1, .75, .4, -len / 2 + (i + .5) * len / n, h - .2, k * thick * .46, Earth, Any(.95, 1.1)));
            }
            Put(mx, mz, turn, l, low);
        }

        private void CityWall(double x0, double x1, double z, double gate)
        {
            for (double k = x0; k <= x1; k += 12) Keep(k, z, 11);
            const double open = 5.5;
            foreach ((double a, double b) in new[] { (x0, gate - open), (gate + open, x1) })
            {
                int n = Math.Max(1, (int)Math.Round((b - a) / 9));
                for (int i = 0; i < n; i++) Wall(a + (b - a) * i / n, z, a + (b - a) * (i + 1) / n, z, 7.5, 4.6);
                Keep2(a, b, z);
            }
            GateHouse(gate, z);
            Watch(x0, z, 10.5); Watch(x1, z, 10.5);
        }

        private void Keep2(double a, double b, double z) => Keep((a + b) / 2, z, 9);

        /// <summary>城門樓：夯土門台、兩層瓦頂、紅柱。</summary>
        private void GateHouse(double x, double z)
        {
            var l = new List<Piece>
            {
                Box(4.2, 11, 6.6, -4.4, 3.5, 0, Earth), Box(4.2, 11, 6.6, 4.4, 3.5, 0, Earth), Box(13, 3.6, 6.6, 0, 7.3, 0, Earth, .95), Box(4.7, 5.6, .5, 0, 2.7, 1.2, 0x3d2519),
                Box(13.6, .5, 7.2, 0, 9.3, 0, 0x8f8574), Box(9, 3, 4.6, 0, 11, 0, 0xc9b48c), Hip2(13.2, 7.8, 2.2, 12.4), Box(6.4, 2, 3, 0, 15, 0, 0xc9b48c), Hip2(9.4, 5.6, 2.3, 15.9),
                Box(5.2, .35, .4, 0, 18.25, 0, Tile, .8),
            };
            foreach (double s in new[] { -1.0, 1 })
            {
                for (int i = 0; i < 6; i++) l.Add(Piece.Cyl(.16, .16, 3, -5 + i * 2, 11, s * 2.7, Red, 0, 6));
                l.Add(Box(11, .5, .14, 0, 9.9, s * 3.1, Red, .8)); l.Add(Box(1.4, 1.2, .1, 0, 11, s * 2.36, Dark));
            }
            Put(x, z, 0, l);
            Flag(x - 8, z + 3.6, 1.57, Red, 7); Flag(x + 8, z + 3.6, 1.57, Red, 7);
        }

        private static Piece Hip2(double w, double l, double h, double y) { Piece p = Hip(l, w, h, y, Tile); p.Shape.RotY(Math.PI / 2); return p; }

        private void Watch(double x, double z, double h) => Put(x, z, 0, new[]
        {
            Box(6, h + 2, 6, 0, h / 2 - 1, 0, Earth), Box(6.6, .8, 6.6, 0, h + .3, 0, Earth, .9), Box(3.8, 2.4, 3.8, 0, h + 1.8, 0, 0xc9b48c), Hip(6.4, 6.4, 2, h + 2.9, Tile, .3), Box(1.1, 1, 4, 0, h + 1.9, 0, Dark),
        });

        /// <summary>沿山脊走的長城，每隔一段一座烽火台。k 是大小。</summary>
        private void LongWall(double x, double z0, double z1, double k = 1)
        {
            int n = (int)Math.Round((z1 - z0) / 9);
            double At(double z) => x + Math.Sin(z * .05) * 5;
            for (int i = 0; i < n; i++)
            {
                double a = z0 + (z1 - z0) * i / n, b = z0 + (z1 - z0) * (i + 1) / n;
                Wall(At(a), a, At(b), b, 4.2 * k, 3.2 * k);
                Keep((At(a) + At(b)) / 2, (a + b) / 2, 7);
            }
            for (int i = 0; i <= n; i += 5) Beacon(At(z0 + (z1 - z0) * i / n), z0 + (z1 - z0) * i / n, k);
        }

        private void Beacon(double x, double z, double k)
        {
            var l = new List<Piece> { Piece.Cyl(2.9, 4.2, 12, 0, 4, 0, Earth, 0, 4), Piece.Cyl(3.4, 3.2, .9, 0, 10.2, 0, Earth, 0, 4).Lit(.9) };
            for (int i = 0; i < 4; i++) { double a = i * Math.PI / 2 + Math.PI / 4; l.Add(Piece.Rod(new V3(Math.Cos(a) * .9, 11.9, Math.Sin(a) * .9), new V3(Math.Cos(a) * 1.4, 10.2, Math.Sin(a) * 1.4), .08, .08, Wood, 0, 4)); }
            l.Add(Piece.Cyl(1.1, .6, 1, 0, 12.2, 0, Iron, 0, 7)); l.Add(Piece.Ball(.8, 0, 12.7, 0, 0x4a3524, 0, .6));
            foreach (Piece p in l) p.Shape.Scale(k, k, k);
            Put(x, z, Math.PI / 4, l);
        }
    }
}
