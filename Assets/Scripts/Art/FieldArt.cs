using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>一張地圖的光線與配色。</summary>
    public sealed class Look
    {
        public int Top, Grass, Sky, HemiSky, HemiGround, Sun, Floor, High, Rock, Path;
        public double HemiPower, SunPower, Blob;
        public V3 SunAt;

        public static readonly Dictionary<string, Look> Of = new Dictionary<string, Look>
        {
            ["maling"] = new Look { Top = 0x3d3558, Grass = 0x6f7a42, Sky = 0x6d4c63, HemiSky = 0x9d8fd0, HemiGround = 0x5c4038, HemiPower = .78, Sun = 0xffbd84, SunPower = .98, SunAt = new V3(-80, 46, 24), Floor = 0x9d8a52, High = 0x56683f, Rock = 0x74645a, Path = 0xc9ab7c, Blob = .42 },
            ["plain"] = new Look { Top = 0x6f9fc4, Grass = 0x8fa04a, Sky = 0xb9cdd2, HemiSky = 0xe2eef4, HemiGround = 0x9a8350, HemiPower = .62, Sun = 0xfff0cc, SunPower = .62, SunAt = new V3(-60, 80, 40), Floor = 0xb5a655, High = 0x8c9a4a, Rock = 0x94845f, Path = 0xd0b67c, Blob = .3 },
            ["pass"] = new Look { Top = 0x8fa9c2, Grass = 0xa39a52, Sky = 0xd3b68e, HemiSky = 0xf2e2c4, HemiGround = 0x8a6444, HemiPower = .62, Sun = 0xffd9a0, SunPower = .7, SunAt = new V3(-90, 60, 20), Floor = 0xc49c60, High = 0x9a8a4c, Rock = 0xa8714a, Path = 0xdcbb82, Blob = .34 },
            ["river"] = new Look { Top = 0x76a0b6, Grass = 0x7f9a48, Sky = 0xb4c6c2, HemiSky = 0xdfeeea, HemiGround = 0x6f7450, HemiPower = .66, Sun = 0xfff2d6, SunPower = .52, SunAt = new V3(-70, 70, -30), Floor = 0x8f9c52, High = 0x6e8a48, Rock = 0x8a8468, Path = 0xb9a878, Blob = .28 },
        };
    }

    /// <summary>一棵樹、一塊石頭或一叢草的位置、轉向、大小、顏色。</summary>
    public struct Spot
    {
        public double X, Y, Z, Turn, Size, Tall;
        public Rgb Tint;
    }

    public sealed class Planting
    {
        /// <summary>Far 是遠處用的簡化版，沒有就一直用 Mesh。</summary>
        public MeshData Mesh, Far;
        public List<Spot> Spots = new List<Spot>();
        public bool Shadow, Grass;
    }

    /// <summary>
    /// 佈置一張地圖：地面、道路、邊界、樹石草木、河水。只算資料，不碰引擎；同一張地圖每次長得一樣。
    /// </summary>
    public sealed class FieldArt
    {
        public const double TreeOffset = 5.5;

        public readonly Map Map;
        public readonly Look Look;
        public readonly Bounds2 Edge;
        public readonly MeshData Land = new MeshData(), Border = new MeshData(), Ruts = new MeshData();
        public MeshData Water, Hills, Sky;
        /// <summary>界樁、鹿砦、白樹之類不重複的實物。</summary>
        public readonly List<Piece> Props = new List<Piece>();
        public readonly List<Planting> Plants = new List<Planting>();
        public int Wooded, Stray;

        private readonly Lehmer rnd = new Lehmer(11);
        private readonly bool mal;
        private readonly double fx, fz0, fz1;

        private static double Hash(double x, double z)
        {
            double s = Math.Sin(x * 127.1 + z * 311.7) * 43758.5453;
            return s - Math.Floor(s);
        }

        public FieldArt(Map map)
        {
            Map = map; Look = Look.Of[map.Id]; mal = map.Id == "maling";
            Edge = mal ? Army.Maling().Bounds : new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ);
            double x1 = mal ? 141 : 200, z0 = mal ? -240 : -220, z1 = mal ? 210 : 220, step = mal ? 1.5 : 2;
            fx = mal ? 90 : 136; fz1 = mal ? 114 : 156; fz0 = mal ? -168 : -156;
            // 地面：戰場範圍內細格，外圍粗一倍
            Grid(-fx, fx, fz0, fz1, step, true);
            Grid(-x1, x1, z0, z1, step * 2, false);
            Sky = Art.Props.Sky(Look.Top, Look.Sky);
            Hills = Art.Props.Hills((new Rgb(Look.Sky).Lerp(new Rgb(Look.Rock), .38) * .92).Hex, map.Id.Length);
            MakeRuts(z0, z1);
            MakeBorder();
            if (mal) PlantMaling(); else PlantField(x1, z0, z1);
            PlantGround();
        }

        private double PathX(double z)
        {
            switch (Map.Id)
            {
                case "maling": return Map.Road(z);
                case "pass": return 5 * Math.Sin(z / 20);
                case "river": return (z > 0 ? Map.Fords[1] : Map.Fords[0]) + Math.Sin(z / 22) * 4;
                default: return 9 * Math.Sin(z / 40);
            }
        }

        private double Steep(double x, double z) => M.Hyp(Map.Height(x + 1, z) - Map.Height(x - 1, z), Map.Height(x, z + 1) - Map.Height(x, z - 1)) / 2;

        /// <summary>地面顏色。同一點永遠同色，相鄰三角形才接得起來。</summary>
        private Rgb Ground(double x, double z)
        {
            double h = Map.Height(x, z), steep = Steep(x, z), d = Math.Abs(x - PathX(z));
            Rgb high = new Rgb(Look.High), rock = new Rgb(Look.Rock), path = new Rgb(Look.Path), c = new Rgb(Look.Floor);
            if (mal)
            {
                double hw = Map.HalfWidth(z);
                c = c.Lerp(high, M.Smooth(hw + 9, hw + 22, d)).Lerp(rock, M.Smooth(.35, .8, steep)).Lerp(path, 1 - M.Smooth(3.2, 6, d + Math.Sin(z * .3) * .7));
            }
            else
            {
                c = c.Lerp(high, M.Clamp(M.Smooth(1.5, 7, h) + Math.Sin(x * .09 + 1) * Math.Sin(z * .07) * .4, 0, 1)).Lerp(rock, M.Smooth(.3, .75, steep));
                c = c.Lerp(path, (1 - M.Smooth(2.5, 5, d + Math.Sin(z * .3) * .7)) * .8);
                if (Map.HasRiver) c = c.Lerp(new Rgb(0xc2b282), 1 - M.Smooth(8, 14, Math.Abs(z - Map.River(x)) + Math.Sin(x * .4) * .8));
            }
            double wood = Map.Wood(x, z);
            if (wood > 0) c = c.Lerp(high * .62, wood * .6);      // 林地顏色深一階，遠看也分得出範圍
            double o = M.Smooth(0, 2.5, Edge.Outside(x, z));
            if (o > 0) c = c.Lerp(new Rgb(Look.Sky), o * .16) * (1 - o * .24);      // 界外壓暗、偏霧色
            return c.Lighten((Math.Sin(x * .07 + 1) * Math.Sin(z * .06) * .6 + Math.Sin(x * .23 + z * .31) * .25 + (Hash(x, z) - .5) * .6) * .026);
        }

        /// <summary>細格邊界上的奇數點取兩側平均，和粗格才接得上、不會裂縫。</summary>
        private void Grid(double x0, double x1, double z0, double z1, double s, bool fine)
        {
            int nx = (int)Math.Round((x1 - x0) / s), nz = (int)Math.Round((z1 - z0) / s), w = nx + 1;
            var p = new V3[w * (nz + 1)];
            var c = new Rgb[p.Length];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    double x = x0 + i * s, z = z0 + j * s;
                    double h = fine && (i == 0 || i == nx) && j % 2 == 1 ? (Map.Height(x, z - s) + Map.Height(x, z + s)) / 2
                        : fine && (j == 0 || j == nz) && i % 2 == 1 ? (Map.Height(x - s, z) + Map.Height(x + s, z)) / 2 : Map.Height(x, z);
                    p[i + j * w] = new V3(x, h, z);
                    c[i + j * w] = Ground(x, z);
                }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = x0 + i * s, z = z0 + j * s;
                    if (!fine && x >= -fx && x + s <= fx && z >= fz0 && z + s <= fz1) continue;
                    int a = i + j * w, b = a + w;
                    Land.Tri(p[a], p[b], p[a + 1], c[a], c[b], c[a + 1]);
                    Land.Tri(p[a + 1], p[b], p[b + 1], c[a + 1], c[b], c[b + 1]);
                }
        }

        private V3 On(double x, double z, double lift) => new V3(x, Map.Height(x, z) + lift, z);

        private static void Strip(MeshData m, V3 a0, V3 a1, V3 b0, V3 b1, Rgb c)
        {
            m.Tri(a0, b0, a1, c, c, c);
            m.Tri(a1, b0, b1, c, c, c);
        }

        /// <summary>路上的兩道車轍。</summary>
        private void MakeRuts(double z0, double z1)
        {
            var c = new Rgb(0x1c120c);
            foreach (int s in new[] { -1, 1 })
                for (double z = z0 + 20; z < z1 - 20; z += 2)
                {
                    if (Map.HasRiver && Math.Abs(z) < 14) continue;
                    V3 At(double zz, double o) { double x = PathX(zz) + s * .9 + o + Math.Sin(zz * .21) * .12; return On(x, zz, .05); }
                    Strip(Ruts, At(z, -.17), At(z, .17), At(z + 2, -.17), At(z + 2, .17), c);
                }
        }

        /// <summary>戰場邊界：貼地一圈紅漆界線，每十二公尺一根掛紅布的界樁。</summary>
        private void MakeBorder()
        {
            var red = new Rgb(0xb23423);
            double w = Edge.X1 - Edge.X0, d = Edge.Z1 - Edge.Z0;
            foreach ((double x0, double z0, int dx, int dz, double len) in new[] { (Edge.X0, Edge.Z0, 1, 0, w), (Edge.X1, Edge.Z0, 0, 1, d), (Edge.X1, Edge.Z1, -1, 0, w), (Edge.X0, Edge.Z1, 0, -1, d) })
            {
                int n = (int)Math.Round(len / 1.5), m = (int)Math.Round(len / 12);
                double s = len / n;
                V3 At(int i, double o) => On(x0 + dx * s * i + dz * o, z0 + dz * s * i - dx * o, .07);
                for (int i = 0; i < n; i++) Strip(Border, At(i, -.22), At(i, .22), At(i + 1, -.22), At(i + 1, .22), red);
                for (int i = 0; i < m; i++)
                {
                    double x = x0 + dx * len / m * i, z = z0 + dz * len / m * i, h = Map.Height(x, z);
                    Props.Add(Piece.Cyl(.09, .13, 1.9, x, h + .85, z, 0x4a3324, 0, 5));
                    Props.Add(Piece.Box(.2, .12, .2, x, h + 1.84, z, 0xb23423));
                    Props.Add(Piece.Box(dx != 0 ? .5 : .04, .32, dx != 0 ? .04 : .5, x + dx * .3, h + 1.5, z + dz * .3, 0xb23423));
                }
            }
        }

        /// <summary>批次擺放。pick 回傳 null 就重抽。</summary>
        private void Put(MeshData mesh, int n, Func<(double X, double Z, double Size, Rgb? Tint)?> pick, double sink = .15, bool shadow = true, bool grass = false, MeshData far = null)
        {
            var set = new Planting { Mesh = mesh, Far = far, Shadow = shadow, Grass = grass };
            for (int i = 0; i < n * 12 && set.Spots.Count < n; i++)
            {
                var p = pick();
                if (p == null) continue;
                (double x, double z, double size, Rgb? tint) = p.Value;
                double turn = rnd.Next() * 7;
                Rgb c = tint ?? new Rgb(1, 1, 1) * (.86 + rnd.Next() * .24);
                set.Spots.Add(new Spot { X = x, Z = z, Y = Map.Height(x, z) - sink, Turn = turn, Tint = c, Size = size, Tall = size * (.85 + rnd.Next() * .4) });
            }
            Plants.Add(set);
        }

        private void Trees(int n, Func<(double, double, double, Rgb?)?> pick, double leafy)
        {
            for (int v = 0; v < Scenery.Pines; v++) Put(Scenery.Pine(v), (int)Math.Round(n * (1 - leafy) / Scenery.Pines), pick, far: Scenery.Pine(v, true));
            int kinds = Map.HasRiver ? Scenery.Leaves : Scenery.Leaves - 1;      // 柳樹只長在河邊那張圖
            for (int v = 0; v < kinds; v++) Put(Scenery.Leaf(v), (int)Math.Round(n * leafy / kinds), pick, far: Scenery.Leaf(v, true));
        }

        private void Rocks(int n, Func<(double, double, double, Rgb?)?> pick)
        {
            for (int v = 0; v < Scenery.Rocks; v++) Put(Scenery.Rock(v), (int)Math.Round(n / (double)Scenery.Rocks), pick, far: Scenery.Rock(v, true));
        }

        /// <summary>白樹的位置，龐涓死在這棵樹下。</summary>
        public static V3 WhiteTree(Map map)
        {
            double x = map.Road(Army.TreeZ) + TreeOffset;
            return new V3(x, map.Height(x, Army.TreeZ), Army.TreeZ);
        }

        private void PlantMaling()
        {
            List<Man> men = new Battle(Army.Maling(), () => .5).Men.Where(m => m.U.Side == 0).ToList();      // 伏兵站的地方不長樹
            bool Taken(double x, double z, double r) => men.Any(m => M.Hyp(m.X - x, m.Z - z) < r);
            Trees(640, () =>
            {
                double x = -135 + rnd.Next() * 270, z = -225 + rnd.Next() * 400, d = Math.Abs(x - Map.Road(z));
                if (d < Map.HalfWidth(z) + 20 || Taken(x, z, 3.4) || (d < 48 && Math.Abs(z) < 60 && rnd.Next() < .4)) return null;
                return (x, z, .8 + rnd.Next() * .75, null);
            }, .08);
            Rocks(150, () =>
            {
                double x = -70 + rnd.Next() * 140, z = -200 + rnd.Next() * 340, d = Math.Abs(x - Map.Road(z)), hw = Map.HalfWidth(z);
                if (d < hw - 2 || d > hw + 14 || Taken(x, z, 3)) return null;
                return (x, z, .5 + rnd.Next() * rnd.Next() * 2.6, null);
            });
            for (int i = 0; i < 9; i++)      // 堵路的倒木
            {
                double z = 61 + rnd.Next() * 3.5, x = Map.Road(z) - 11 + i * 2.7;
                Props.Add(new Piece { Shape = Shape.Cylinder(.3, .38, 5.5, 6).RotZ(1.35 + rnd.Next() * .3).RotY((rnd.Next() - .5) * 1.1).Move(x, Map.Height(x, z) + .4 + i % 3 * .3, z), Color = 0x6b4a34 });
            }
            V3 t = WhiteTree(Map);
            Plants.Add(new Planting { Mesh = Scenery.White(), Shadow = true, Spots = { new Spot { X = t.X, Y = t.Y, Z = t.Z, Size = 1, Tall = 1, Tint = new Rgb(1, 1, 1) } } });
        }

        private void PlantField(double x1, double z0, double z1)
        {
            // 界內的樹只長在樹林裡，看到樹就知道有林中效果；界外的山坡只零星種一些
            double[] area = Map.Woods.Select(g => Math.PI * g.Rx * g.Rz).ToArray();
            double total = area.Sum();
            var set = new List<(double X, double Z)>();
            string id = Map.Id;
            Trees((int)Math.Min(420, Math.Round(total / 30)), () =>
            {
                double k = rnd.Next() * total;
                int i = 0;
                while (k > area[i] && i < area.Length - 1) k -= area[i++];
                Grove g = Map.Woods[i];
                double q = Math.Sqrt(rnd.Next()) * .97, th = rnd.Next() * Math.PI * 2, x = g.X + Math.Cos(th) * g.Rx * q, z = g.Z + Math.Sin(th) * g.Rz * q;
                if (set.Any(p => M.Hyp(p.X - x, p.Z - z) < 3.6) || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 11)) return null;
                set.Add((x, z));
                if (Map.Wood(x, z) > .3) Wooded++; else Stray++;
                return (x, z, .75 + rnd.Next() * .6, null);
            }, id == "pass" ? .15 : .45);
            Trees(90, () =>
            {
                double x = -x1 + 8 + rnd.Next() * (x1 * 2 - 16), z = z0 + 8 + rnd.Next() * (z1 - z0 - 16);
                if (Edge.Outside(x, z) < 9) return null;
                return (x, z, .8 + rnd.Next() * .8, null);
            }, .2);
            Rocks(id == "plain" ? 60 : 170, () =>
            {
                double x = (rnd.Next() - .5) * 2 * (Edge.X1 + 35), z = (rnd.Next() - .5) * 2 * (Edge.Z1 + 40);
                if (id == "river")
                {
                    double d = Math.Abs(z - Map.River(x));
                    if (d < 7.5 || d > 13 || Map.FordAt(x) > .1) return null;
                    return (x, z, .4 + rnd.Next() * rnd.Next() * 1.6, null);
                }
                if (id == "pass")
                {
                    double d = Math.Abs(x - 5 * Math.Sin(z / 20));
                    if (Math.Abs(z) > 44 || d < 17 || d > 40) return null;
                    return (x, z, .5 + rnd.Next() * rnd.Next() * 3, null);
                }
                if (Edge.Outside(x, z) < 0 && rnd.Next() < .8) return null;
                return (x, z, .4 + rnd.Next() * 1.3, null);
            });
            if (Map.HasRiver) MakeWater();
        }

        /// <summary>河面跟著河道彎，淺灘顏色淺，岸邊一圈白沫。起伏在頂點著色器裡。</summary>
        private void MakeWater()
        {
            Water = new MeshData();
            const int nx = 160, nz = 12;
            var p = new V3[(nx + 1) * (nz + 1)];
            var c = new Rgb[p.Length];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    double x = -200 + 400.0 * i / nx, dz = -22 + 44.0 * j / nz;
                    p[i + j * (nx + 1)] = new V3(x, -.5, dz + Map.River(x));
                    c[i + j * (nx + 1)] = new Rgb(0x4f8e9c).Lerp(new Rgb(0x9fcac2), Map.FordAt(x) * .8).Lerp(new Rgb(0xe6f2ea), M.Smooth(6.8, 8.6, Math.Abs(dz) + Math.Sin(x * .9) * .5) * .75);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = i + j * (nx + 1), b = a + nx + 1;
                    Water.Tri(p[a], p[b], p[a + 1], c[a], c[b], c[a + 1]);
                    Water.Tri(p[a + 1], p[b], p[b + 1], c[a + 1], c[b], c[b + 1]);
                }
        }

        /// <summary>草叢、碎石、野花。路上、水裡、陡坡不長。</summary>
        private void PlantGround()
        {
            (double X, double Z)? Wild()
            {
                double x = (rnd.Next() - .5) * 2 * (fx + 10), z = fz0 - 8 + rnd.Next() * (fz1 - fz0 + 16);
                if (Math.Abs(x - PathX(z)) < 3.4 || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 9.5) || Steep(x, z) > .55) return null;
                return (x, z);
            }
            var tint = new Rgb(Look.Grass);
            bool pass = Map.Id == "pass";
            for (int v = 0; v < Scenery.Grasses; v++)
            {
                bool high = v == 1;
                Put(Scenery.Grass(v), high ? 6000 : 15000, () =>
                {
                    var p = Wild();
                    if (p == null || (pass && rnd.Next() < .45)) return null;
                    (double x, double z) = p.Value;
                    // 草一片一片長：長草聚在幾塊，短草到處有但疏密不同
                    double thick = Math.Sin(x * .083 + 2) * Math.Sin(z * .071) + Math.Sin(x * .21 + z * .17) * .4;
                    if (high ? thick < .3 : thick < .05 && rnd.Next() > .14) return null;
                    return (x, z, .85 + rnd.Next() * (high ? .5 : .9), Ground(x, z).Lerp(tint, pass ? .3 : .5) * (.96 + rnd.Next() * .3));
                }, 0, false, true);
            }
            Undergrowth();
            Put(Scenery.Rock(2, true), 520, () =>
            {
                double x = (rnd.Next() - .5) * 2 * (fx + 10), z = fz0 + rnd.Next() * (fz1 - fz0), size = .07 + rnd.Next() * .14;
                return (x, z, size, Ground(x, z) * (.8 + rnd.Next() * .5));
            }, .03, false);
            if (mal || pass) return;
            int[] f = { 0xf4efe0, 0xf0d36a, 0xd9b8e0 };
            Put(Scenery.Flower(), 900, () =>
            {
                var p = Wild();
                if (p == null || Math.Sin(p.Value.X * .11) + Math.Sin(p.Value.Z * .09 + 2) < .3) return null;
                double size = .9 + rnd.Next() * .6;
                return (p.Value.X, p.Value.Z, size, new Rgb(f[(int)(rnd.Next() * 3)]) * .42);
            }, 0, false, true);
        }

        /// <summary>樹林裡的灌木、蕨、樹樁、倒木，河邊的蘆葦。灌木和樹一樣，界內只長在樹林裡。</summary>
        private void Undergrowth()
        {
            Func<(double, double, double, Rgb?)?> In(double low, double more, bool tint) => () =>
            {
                double x = (rnd.Next() - .5) * 2 * fx, z = fz0 + rnd.Next() * (fz1 - fz0);
                bool wood = mal ? Math.Abs(x - Map.Road(z)) > Map.HalfWidth(z) + 20 : Map.Wood(x, z) > .3;
                if (!wood || Steep(x, z) > .7 || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 11)) return null;
                return (x, z, low + rnd.Next() * more, tint ? Ground(x, z).Lerp(new Rgb(Look.Grass), .6) * (.9 + rnd.Next() * .3) : (Rgb?)null);
            };
            for (int v = 0; v < Scenery.Bushes; v++) Put(Scenery.Bush(v), 150, In(.7, .8, false), .05);
            Put(Scenery.Fern(), 900, In(.8, .8, true), 0, false, true);
            Put(Scenery.Stump(), 26, In(.8, .5, false), .02);
            Put(Scenery.Log(), 30, In(.8, .5, false), .04);
            if (Map.HasRiver)
                Put(Scenery.Reed(), 1300, () =>
                {
                    double x = (rnd.Next() - .5) * 2 * (fx + 10), side = rnd.Next() < .5 ? -1 : 1, z = Map.River(x) + side * (7.2 + rnd.Next() * 2.6);
                    if (Map.FordAt(x) > .1 || Math.Sin(x * .19) + Math.Sin(x * .07 + side) < -.1) return null;
                    return (x, z, .75 + rnd.Next() * .5, new Rgb(0x8f9a55) * (.85 + rnd.Next() * .3));
                }, .1, false, true);
        }
    }
}
