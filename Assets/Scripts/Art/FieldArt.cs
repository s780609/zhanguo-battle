using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
            ["plain"] = new Look { Top = 0x6f9fc4, Grass = 0x8fa04a, Sky = 0xbdd0d6, HemiSky = 0xcfe0f2, HemiGround = 0x8f7d52, HemiPower = .58, Sun = 0xffeabb, SunPower = .88, SunAt = new V3(-78, 62, 44), Floor = 0x98994f, High = 0xa09a52, Rock = 0x8c8370, Path = 0xd0b67c, Blob = .3 },
            ["siege"] = new Look { Top = 0x7c98b4, Grass = 0x949a4c, Sky = 0xcfc4ab, HemiSky = 0xdde0e6, HemiGround = 0x96794c, HemiPower = .58, Sun = 0xffe0a8, SunPower = .86, SunAt = new V3(-78, 62, 44), Floor = 0xa09a50, High = 0x98954c, Rock = 0x94845f, Path = 0xd0b67c, Blob = .3 },
            ["pass"] = new Look { Top = 0x8fa9c2, Grass = 0xa39a52, Sky = 0xd8c3a2, HemiSky = 0xd6d9e4, HemiGround = 0x8a6444, HemiPower = .58, Sun = 0xffdca6, SunPower = .9, SunAt = new V3(-90, 58, 24), Floor = 0xa69458, High = 0x918a4e, Rock = 0x94826a, Path = 0xcdb082, Blob = .34 },
            ["river"] = new Look { Top = 0x76a0b6, Grass = 0x7f9a48, Sky = 0xb9ccce, HemiSky = 0xd0e2f0, HemiGround = 0x6f7450, HemiPower = .6, Sun = 0xfff0cc, SunPower = .8, SunAt = new V3(-76, 62, -38), Floor = 0x86964e, High = 0x8d934e, Rock = 0x8a8468, Path = 0xb9a878, Blob = .28 },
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
        /// <summary>自由會戰的遠山和雲推遠幾倍，才在戰場外面。</summary>
        public const double Horizon = 1.6;
        /// <summary>中間這一塊（兩軍起始和多半交戰的地方）草最密，外圍長這麼多成。</summary>
        private const double Sparse = .2;

        public readonly Map Map;
        public readonly Look Look;
        public readonly Bounds2 Edge;
        public readonly MeshData Land = new MeshData(), Border = new MeshData(), Ruts = new MeshData();
        public MeshData Water, Hills, Sky, Clouds;
        /// <summary>界外的營寨、村子、城牆。</summary>
        public readonly MeshData Marks;
        /// <summary>水面頂點記的水深，1 等於這麼多公尺。</summary>
        public const double Deepest = 2;
        /// <summary>界樁、鹿砦、白樹之類不重複的實物。</summary>
        public readonly List<Piece> Props = new List<Piece>();
        public readonly List<Planting> Plants = new List<Planting>();
        public int Wooded, Stray;

        /// <summary>攻城地圖的城；其他地圖沒有。</summary>
        public readonly FortArt City;
        private readonly Fort fort;

        private readonly Lehmer rnd;
        private readonly bool mal;
        private readonly int threads;
        private int trees;      // 馬陵：前幾種是樹
        private readonly double fx, fz0, fz1;
        private readonly List<(double X, double Z, double R)> taken;
        private readonly Dictionary<(int, int), double> shade = new Dictionary<(int, int), double>();

        private static double Hash(double x, double z)
        {
            double s = Math.Sin(x * 127.1 + z * 311.7) * 43758.5453;
            return s - Math.Floor(s);
        }

        private readonly Func<string, byte[]> read;
        private readonly Dictionary<string, (MeshData Near, MeshData Far)> kit = new Dictionary<string, (MeshData, MeshData)>();

        /// <summary>樹和石頭的模型：有模型檔就用檔案（FieldKit），沒有就用程式捏的（Scenery）。</summary>
        private (MeshData Near, MeshData Far) Model(string name, Func<bool, MeshData> made)
        {
            if (!kit.TryGetValue(name, out var m))
            {
                byte[] b = read?.Invoke(name);
                kit[name] = m = b != null ? FieldKit.Read(b) : (made(false), made(true));
            }
            return m;
        }

        private (MeshData Near, MeshData Far) Pine(int v) => Model("field-pine" + v, far => Scenery.Pine(v, far));
        private (MeshData Near, MeshData Far) Leaf(int v) => Model(v == 2 ? FieldKit.Willow : "field-leaf" + v, far => Scenery.Leaf(v, far));
        private (MeshData Near, MeshData Far) Bush(int v) => Model("field-bush" + v, far => Scenery.Bush(v));
        private (MeshData Near, MeshData Far) Rock(int v) => Model("field-rock" + v, far => Scenery.Rock(v, far));
        private (MeshData Near, MeshData Far) Crag(int v) => Model("field-crag" + v, far => Scenery.Crag(v, far));

        /// <summary>read 讀模型檔，讀不到的用程式捏的。</summary>
        public FieldArt(Map map, int threads = 1, Func<string, byte[]> read = null)
        {
            this.threads = threads; this.read = read;
            Map = map; rnd = new Lehmer(11 + map.Seed % 100000); Look = Look.Of[map.Id]; mal = map.Id == "maling";
            fort = map.Fort;
            Edge = mal ? Army.Maling().Bounds : fort != null ? fort.Bounds : new Bounds2(-Map.FieldX, Map.FieldX, -Map.FieldZ, Map.FieldZ);
            double x1 = mal ? 141 : Map.FieldX + 70, z0 = mal ? -240 : -Map.FieldZ - 70, z1 = mal ? 210 : Map.FieldZ + 70, step = mal ? 1.5 : 2;
            fx = mal ? 90 : Map.FieldX + 6; fz1 = mal ? 114 : Map.FieldZ + 6; fz0 = mal ? -168 : -fz1;
            if (fort != null)      // 攻城的戰場比較小；細格和粗格的線要對得上
            {
                fx = 132; x1 = 228;
                fz0 = fort.Out > 0 ? -176 : -152; fz1 = fz0 + 328; z0 = fz0 - (fort.Out > 0 ? 64 : 80); z1 = fz1 + (fort.Out > 0 ? 80 : 64);
                City = new FortArt(map);
            }
            Sky = Art.Props.Sky(Look.Top, Look.Sky);
            Hills = Art.Props.Mountains(Look, map.Id.Length + map.Seed % 97);
            Clouds = Art.Props.Clouds(Look, map.Id.Length + 3 + map.Seed % 97);
            if (!mal) foreach (MeshData m in new[] { Hills, Clouds }) for (int i = 0; i < m.P.Count; i++) m.P[i] *= Horizon;
            var marks = new Landmarks(this, PathX);
            Marks = marks.Mesh;
            taken = marks.Taken;
            MakeRuts(z0, z1);
            MakeBorder();
            if (mal) PlantMaling(); else PlantField(x1, z0, z1);
            PlantGround();
            Crags();
            Scree();
            // 地面最後做：樹和石頭的腳下要壓暗。戰場範圍內細格，外圍粗一倍
            Shade();
            Grid(-fx, fx, fz0, fz1, step, true);
            Grid(-x1, x1, z0, z1, step * 2, false);
        }

        /// <summary>畫面上的地面高度。界內就是規則用的高度；渡河那張圖在界外挖開山坡，讓河流得出去。</summary>
        public double Rise(double x, double z)
        {
            double h = Map.Height(x, z), o = Map.HasRiver ? Edge.Outside(x, z) : 0;
            if (o <= 0) return h;
            double d = Math.Abs(z - Map.River(x)), k = 1 - M.Smooth(6, 13, d);
            return h + (.7 - k * 2.7 - h) * M.Smooth(0, 6, o) * (1 - M.Smooth(15, 46, d));
        }

        private double PathX(double z) => Map.Track(z);

        /// <summary>城裡和牆腳：夯實的泥土，不長野草。</summary>
        private double Trodden(double x, double z) => fort == null ? 0 : 1 - M.Smooth(Fort.Half + 1, Fort.Half + 11, City.Beyond(x, z) + Wobble(x, z) * 2);

        /// <summary>城裡或緊貼著牆，野外的東西不放在這裡。</summary>
        private bool Inner(double x, double z) => fort != null && City.Beyond(x, z) < Fort.Half + 12;

        private double Steep(double x, double z) => M.Hyp(Rise(x + 1, z) - Rise(x - 1, z), Rise(x, z + 1) - Rise(x, z - 1)) / 2;

        private double Wobble(double x, double z) => Math.Sin(x * .31 + z * .12) * .5 + Math.Sin(z * .37 - x * .15 + 2) * .3 + Math.Sin(x * .83 + z * .71) * .2;

        /// <summary>林地的深淺：和規則的林緣大致相同，邊上參差、慢慢淡掉，不是一個硬邊的橢圓。</summary>
        private double Forest(double x, double z)
        {
            double k = 0;
            if (mal) return M.Smooth(14, 30, Math.Abs(x - Map.Road(z)) - Map.HalfWidth(z) + Wobble(x, z) * 5) * .5;
            foreach (Grove g in Map.Woods) k = Math.Max(k, 1 - M.Smooth(.78, 1.2, M.Hyp((x - g.X) / g.Rx, (z - g.Z) / g.Rz) + Wobble(x, z) * .13));
            return k;
        }

        /// <summary>泥土露出來的程度：路、河灘、陡坡、林地。其餘是草。</summary>
        private double Bare(double x, double z)
        {
            double d = Math.Abs(x - PathX(z)) + Math.Sin(z * .3) * .7, k = mal ? 1 - M.Smooth(3.2, 6, d) : (1 - M.Smooth(2.5, 5, d)) * .9;
            if (Map.HasRiver) k = Math.Max(k, 1 - M.Smooth(8, 13, Math.Abs(z - Map.River(x)) + Math.Sin(x * .4) * .8));
            return M.Clamp(Math.Max(Math.Max(k, Trodden(x, z)), Math.Max(M.Smooth(.3, .6, Steep(x, z)), Forest(x, z) * .55)), 0, 1);
        }

        /// <summary>草長得多茂盛，0 到 1：路上、水邊、陡坡、牆腳都不長，林子裡稀疏。</summary>
        public double Lush(double x, double z)
        {
            if (Rise(x, z) < -.3 || Edge.Outside(x, z) > 40) return 0;
            return 1 - Bare(x, z);
        }

        /// <summary>這一點地面的顏色，樹石腳下的陰影也算進去。</summary>
        public Rgb Soil(double x, double z) => Ground(x, z) * (1 - (shade.TryGetValue(((int)Math.Floor(x), (int)Math.Floor(z)), out double k) ? k : 0));

        /// <summary>地面朝哪裡。起伏加重一半，和 Ground 著色器的受光一致。</summary>
        public V3 Slope(double x, double z) => new V3((Rise(x - 1, z) - Rise(x + 1, z)) * .75, 1, (Rise(x, z - 1) - Rise(x, z + 1)) * .75).Normalized;

        /// <summary>地面顏色。同一點永遠同色，相鄰三角形才接得起來。</summary>
        private Rgb Ground(double x, double z)
        {
            double h = Rise(x, z), steep = Steep(x, z), d = Math.Abs(x - PathX(z));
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
                double town = Trodden(x, z);
                if (town > 0)
                {
                    // 街和廣場踩得白，院子裡顏色深；牆腳常年背光、潮
                    double away = fort.O(z), yard = away < -Fort.Half - Fort.Street && Math.Abs(x) > Fort.Plaza ? 1 : 0, foot = 1 - M.Smooth(0, 5, Math.Abs(Math.Abs(away) - Fort.Half));
                    c = c.Lerp(new Rgb(0xb49a72).Lerp(new Rgb(0x8f7750), yard * .7 + foot * .35), town);
                }
                if (Map.HasRiver) c = c.Lerp(new Rgb(0xc2b282), 1 - M.Smooth(8, 14, Math.Abs(z - Map.River(x)) + Math.Sin(x * .4) * .8));
            }
            c = c.Lerp((high * .66).Lerp(new Rgb(0x6b5634), .3), Forest(x, z) * .72);      // 林地落葉多，顏色深，遠看也分得出範圍
            double o = M.Smooth(0, 2.5, Edge.Outside(x, z));
            if (o > 0) c = c.Lerp(new Rgb(Look.Sky), o * .1) * (1 - o * .16);      // 界外稍暗、偏霧色
            return c.Lighten((Math.Sin(x * .07 + 1) * Math.Sin(z * .06) * .6 + Math.Sin(x * .23 + z * .31) * .25 + (Hash(x, z) - .5) * .6) * .026);
        }

        /// <summary>樹和大石頭腳下一圈暗，才像長在地上。</summary>
        private void Shade()
        {
            foreach (Planting p in Plants.Where(p => p.Shadow))
                foreach (Spot s in p.Spots)
                {
                    double r = 2.6 * s.Size;
                    for (int i = (int)Math.Floor(s.X - r); i <= s.X + r; i++)
                        for (int j = (int)Math.Floor(s.Z - r); j <= s.Z + r; j++)
                        {
                            double k = 1 - M.Hyp(i + .5 - s.X, j + .5 - s.Z) / r;
                            if (k > 0) shade[(i, j)] = Math.Min(.42, (shade.TryGetValue((i, j), out double was) ? was : 0) + k * .34);
                        }
                }
        }

        /// <summary>格子上的點往旁邊挪一些，三角形大小不一，才不會看出棋盤。交界線上的點不動，奇數點取兩側平均，細格和粗格才接得上。</summary>
        private void Grid(double x0, double x1, double z0, double z1, double s, bool fine)
        {
            int nx = (int)Math.Round((x1 - x0) / s), nz = (int)Math.Round((z1 - z0) / s), w = nx + 1;
            var p = new V3[w * (nz + 1)];
            var c = new Rgb[p.Length];
            var dry = new float[p.Length];
            Parallel.For(0, nx + 1, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, threads) }, i =>
            {
                for (int j = 0; j <= nz; j++)
                {
                    double x = x0 + i * s, z = z0 + j * s, h;
                    if (fine && (i == 0 || i == nx) && j % 2 == 1) h = (Rise(x, z - s) + Rise(x, z + s)) / 2;
                    else if (fine && (j == 0 || j == nz) && i % 2 == 1) h = (Rise(x - s, z) + Rise(x + s, z)) / 2;
                    else
                    {
                        bool still = i == 0 || i == nx || j == 0 || j == nz || (!fine && x >= -fx - .01 && x <= fx + .01 && z >= fz0 - .01 && z <= fz1 + .01);
                        if (!still) { double a = Hash(x + 3.1, z) - .5, b = Hash(x, z + 7.7) - .5; x += a * s * .4; z += b * s * .4; }
                        h = Rise(x, z);
                    }
                    p[i + j * w] = new V3(x, h, z);
                    double dark = shade.TryGetValue(((int)Math.Floor(x), (int)Math.Floor(z)), out double k) ? k : 0;
                    c[i + j * w] = Ground(x, z) * (1 - dark);
                    dry[i + j * w] = (float)Bare(x, z);
                }
            });
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    double x = x0 + i * s, z = z0 + j * s;
                    if (!fine && x >= -fx - .01 && x + s <= fx + .01 && z >= fz0 - .01 && z + s <= fz1 + .01) continue;
                    int a = i + j * w, b = a + w;
                    if (Hash(x * .7, z * 1.3) < .5) { Face(a, b, a + 1); Face(a + 1, b, b + 1); }      // 對角線隨機換方向
                    else { Face(a, b, b + 1); Face(a, b + 1, a + 1); }
                }
            void Face(int a, int b, int d)
            {
                double k = .975 + Hash(p[a].X + p[b].Z, p[d].X) * .05;      // 每一面深淺略有不同
                Land.Tri(p[a], p[b], p[d], c[a] * k, c[b] * k, c[d] * k);
                Land.Sway.Add(dry[a]); Land.Sway.Add(dry[b]); Land.Sway.Add(dry[d]);
            }
        }

        private V3 On(double x, double z, double lift) => new V3(x, Rise(x, z) + lift, z);

        private static void Strip(MeshData m, V3 a0, V3 a1, V3 b0, V3 b1, Rgb c)
        {
            m.Tri(a0, b0, a1, c, c, c);
            m.Tri(a1, b0, b1, c, c, c);
        }

        /// <summary>路走到這裡是在河裡，或在兩條路中間。</summary>
        private bool Wet(double z) => Math.Abs(PathX(z)) > 1e3 || Math.Abs(z - Map.River(PathX(z))) < 13;

        /// <summary>路上的兩道車轍。</summary>
        private void MakeRuts(double z0, double z1)
        {
            var c = new Rgb(0x1c120c);
            foreach (int s in new[] { -1, 1 })
                for (double z = z0 + 20; z < z1 - 20; z += 2)
                {
                    if (Map.HasRiver && (Wet(z) || Wet(z + 2))) continue;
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
                for (int i = 0; i < n; i++) if (!Inner(x0 + dx * s * i, z0 + dz * s * i) && !Inner(x0 + dx * s * (i + 1), z0 + dz * s * (i + 1))) Strip(Border, At(i, -.22), At(i, .22), At(i + 1, -.22), At(i + 1, .22), red);
                for (int i = 0; i < m; i++)
                {
                    double x = x0 + dx * len / m * i, z = z0 + dz * len / m * i, h = Map.Height(x, z);
                    if (Inner(x, z)) continue;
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
                set.Spots.Add(new Spot { X = x, Z = z, Y = Rise(x, z) - sink, Turn = turn, Tint = c, Size = size, Tall = size * (.85 + rnd.Next() * .4) });
            }
            Plants.Add(set);
        }

        private void Put((MeshData Near, MeshData Far) m, int n, Func<(double X, double Z, double Size, Rgb? Tint)?> pick, double sink = .15)
        {
            Put(m.Near, n, pick, sink, far: m.Far);
            if (read == null) return;
            // 半人高以下的小樹小石頭、界外很遠的，走近也看不出差別，一直用簡化版，顯示卡的記憶體才夠
            Planting all = Plants[Plants.Count - 1];
            bool Rough(Spot q) => q.Size < .5 || Edge.Outside(q.X, q.Z) > 14;
            Plants.Add(new Planting { Mesh = m.Far, Far = m.Far, Shadow = true, Spots = all.Spots.Where(Rough).ToList() });
            all.Spots.RemoveAll(Rough);
        }

        private static bool Middle(double x, double z, double fx = 140, double fz = 160) => Math.Abs(x) < fx && Math.Abs(z) < fz;

        private bool Used(double x, double z) => taken.Any(t => M.Hyp(t.X - x, t.Z - z) < t.R);

        /// <summary>山壁上的岩層，只長在陡坡，順著坡面。</summary>
        private void Crags()
        {
            if (!mal) { Boulders(); return; }
            List<Man> men = new Battle(Army.Maling(), () => .5).Men.Where(m => m.U.Side == 0).ToList();
            for (int v = 0; v < Scenery.Crags; v++)
            {
                var set = new Planting { Mesh = Crag(v).Near, Far = Crag(v).Far, Shadow = true };
                for (int i = 0; i < 1500 && set.Spots.Count < 46; i++)
                {
                    double x = (rnd.Next() - .5) * 2 * (fx - 4), z = fz0 + 4 + rnd.Next() * (fz1 - fz0 - 8);
                    double size = 1 + rnd.Next() * 1.3, side = Math.Sign(x - Map.Road(z));
                    if (Steep(x, z) < .5 || Used(x, z) || men.Any(m => Math.Abs(m.Z - z) < 2 + 2 * size && Math.Sign(m.X - Map.Road(m.Z)) == side)) continue;      // 伏兵衝下來的路要空著
                    if (Plants.Take(trees).Any(p => p.Spots.Any(q => M.Hyp(q.X - x, q.Z - z) < 2.2))) continue;      // 不壓在樹上
                    double gx = Rise(x + 1, z) - Rise(x - 1, z), gz = Rise(x, z + 1) - Rise(x, z - 1);
                    // 模型的正面朝 +z，轉到下坡的方向
                    set.Spots.Add(new Spot { X = x, Z = z, Y = Rise(x, z) - size * .6, Turn = Math.Atan2(-gx, -gz) + (rnd.Next() - .5) * .5, Size = size, Tall = size * (.9 + rnd.Next() * .5), Tint = new Rgb(Look.Rock).Lerp(new Rgb(1, 1, 1), .25) * (1.3 + rnd.Next() * .3) });
                }
                Plants.Add(set);
            }
        }

        /// <summary>擋路的大岩石。位置由規則決定（Map.Rocks），這裡只是照著畫。</summary>
        private void Boulders()
        {
            for (int kind = 0; kind < Scenery.Rocks + Scenery.Crags; kind++)
            {
                int v = kind - Scenery.Rocks;
                bool crag = v >= 0;
                var (near, far) = crag ? Crag(v) : Rock(kind);
                var set = new Planting { Mesh = near, Far = far, Shadow = true };
                foreach (Rock r in Map.Rocks.Where(r => r.Kind == kind))
                    set.Spots.Add(new Spot { X = r.X, Z = r.Z, Y = Rise(r.X, r.Z) - (crag ? r.Size * .6 : .15), Turn = r.Turn, Size = r.Size, Tall = r.Size * (.9 + rnd.Next() * .4),
                        Tint = new Rgb(Look.Rock).Lerp(new Rgb(1, 1, 1), crag ? .25 : .55) * ((crag ? 1.3 : 1.1) + rnd.Next() * .25) });
                Plants.Add(set);
            }
        }

        /// <summary>岩壁腳下的碎石，往下坡攤開。很平，不擋路。</summary>
        private void Scree()
        {
            if (read == null) return;
            var m = Model(FieldKit.Scree, far => Scenery.Rock(2, far));
            var set = new Planting { Mesh = m.Near, Far = m.Far, Shadow = true };
            foreach (Spot q in Plants.Where(p => Enumerable.Range(0, Scenery.Crags).Any(v => p.Mesh == Crag(v).Near)).SelectMany(p => p.Spots).ToList())
            {
                if (rnd.Next() < .35) continue;
                double size = q.Size * (.6 + rnd.Next() * .4), x = q.X + Math.Sin(q.Turn) * q.Size * 1.9, z = q.Z + Math.Cos(q.Turn) * q.Size * 1.9;
                if (Steep(x, z) > .6 || Used(x, z) || Map.HasRiver && Math.Abs(z - Map.River(x)) < 9) continue;      // 太陡的地方平的一片會懸空
                set.Spots.Add(new Spot { X = x, Z = z, Y = Rise(x, z) - .06, Turn = rnd.Next() * 7, Size = size, Tall = size, Tint = q.Tint });
            }
            Plants.Add(set);
        }

        /// <summary>模型檔的針葉偏藍，和這裡黃綠的草地不搭，染暖一點。</summary>
        private (double, double, double, Rgb?)? Warm((double X, double Z, double Size, Rgb? Tint)? p)
        {
            if (p == null) return null;
            double k = .9 + rnd.Next() * .24;
            return (p.Value.X, p.Value.Z, p.Value.Size, new Rgb(1.22 * k, 1.03 * k, .68 * k));
        }

        private void Trees(int n, Func<(double, double, double, Rgb?)?> pick, double leafy)
        {
            for (int v = 0; v < Scenery.Pines; v++) Put(Pine(v), (int)Math.Round(n * (1 - leafy) / Scenery.Pines), read == null ? pick : () => Warm(pick()));
            // 柳樹（2）只長在河邊那張圖；櫟（3）只有模型檔，程式捏的沒有
            var kinds = new List<(MeshData, MeshData)> { Leaf(0), Leaf(1) };
            if (read != null) kinds.Add(Model("field-leaf2", far => Scenery.Leaf(1, far)));
            if (Map.HasRiver) kinds.Add(Leaf(2));
            foreach (var k in kinds) Put(k, (int)Math.Round(n * leafy / kinds.Count), pick);
        }

        private void Rocks(int n, Func<(double X, double Z, double Size, Rgb? Tint)?> place)
        {
            var local = new Rgb(Look.Rock).Lerp(new Rgb(1, 1, 1), .55);      // 石頭染一點當地岩石的顏色
            (double, double, double, Rgb?)? pick()
            {
                var p = place();
                if (p == null) return null;
                double size = !mal && Edge.Outside(p.Value.X, p.Value.Z) < 0 ? .16 + p.Value.Size * .1 : p.Value.Size;      // 界內擋路的大石頭另外放（Boulders），這些小到踩得過去
                return (p.Value.X, p.Value.Z, size, local * (1.1 + rnd.Next() * .25));
            }
            for (int v = 0; v < Scenery.Rocks; v++) Put(Rock(v), (int)Math.Round(n / (double)Scenery.Rocks), pick);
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
            trees = Plants.Count;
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
            double[] area = Map.Woods.Select(g => Math.PI * g.Rx * g.Rz * (Middle(g.X, g.Z) ? 1 : .45)).ToArray();
            double total = area.Sum();
            var set = new List<(double X, double Z)>();
            string id = Map.Id;
            Trees((int)Math.Min(id == "river" ? 560 : 760, Math.Round(total / 22)), () =>
            {
                double k = rnd.Next() * total;
                int i = 0;
                while (k > area[i] && i < area.Length - 1) k -= area[i++];
                Grove g = Map.Woods[i];
                double q = Math.Sqrt(rnd.Next()) * .97, th = rnd.Next() * Math.PI * 2, x = g.X + Math.Cos(th) * g.Rx * q, z = g.Z + Math.Sin(th) * g.Rz * q;
                if (set.Any(p => M.Hyp(p.X - x, p.Z - z) < 3.2) || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 11)) return null;
                set.Add((x, z));
                if (Map.Wood(x, z) > .3) Wooded++; else Stray++;
                return (x, z, .75 + rnd.Next() * .6, null);
            }, id == "pass" ? .15 : .45);
            Trees(260, () =>
            {
                double x = -x1 + 8 + rnd.Next() * (x1 * 2 - 16), z = z0 + 8 + rnd.Next() * (z1 - z0 - 16);
                if (Edge.Outside(x, z) < 9 || Inner(x, z) || Used(x, z) || Math.Abs(x - PathX(z)) < 9 || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 11)) return null;
                return (x, z, .8 + rnd.Next() * .8, null);
            }, .2);
            Trees((int)(total / 200), () =>      // 林緣的小樹，樹林的邊才不會一刀切齊
            {
                Grove g = Map.Woods[(int)(rnd.Next() * Map.Woods.Length)];
                double q = .88 + rnd.Next() * .18, th = rnd.Next() * Math.PI * 2, x = g.X + Math.Cos(th) * g.Rx * q, z = g.Z + Math.Sin(th) * g.Rz * q, k = Map.Wood(x, z);
                if (k < .04 || k > .75 || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 11)) return null;
                return (x, z, .26 + rnd.Next() * .24, null);
            }, .6);
            Rocks(id == "plain" ? 130 : id == "river" ? 140 : 170, () =>
            {
                double x = (rnd.Next() - .5) * 2 * (Edge.X1 + 35), z = (rnd.Next() - .5) * 2 * (Edge.Z1 + 40);
                if (id == "river")
                {
                    z = Map.River(x) + (rnd.Next() < .5 ? -1 : 1) * (7.5 + rnd.Next() * 5.5);
                    if (Map.FordAt(x) > .1) return null;
                    return (x, z, .4 + rnd.Next() * rnd.Next() * 1.6, null);
                }
                if (id == "pass")
                {
                    z = (rnd.Next() - .5) * 88;      // 多半在中間的山口，其餘在兩側的缺口
                    double d = 17 + rnd.Next() * 23, side = rnd.Next() < .5 ? -1 : 1;
                    x = rnd.Next() < .7 ? PathX(z) + side * d : Map.Gaps[(int)(rnd.Next() * Map.Gaps.Length)] + side * (d - 5);
                    z += Map.Ridge(x);
                    return (x, z, .5 + rnd.Next() * rnd.Next() * 3, null);
                }
                if (Edge.Outside(x, z) < 0 && rnd.Next() < .8 || Inner(x, z)) return null;
                return (x, z, .4 + rnd.Next() * 1.3, null);
            });
            if (Map.HasRiver) MakeWater();
            if (City == null) return;
            // 院子裡的樹
            for (int v = 0; v < Scenery.Leaves - 1; v++)
            {
                var yard = new Planting { Mesh = Scenery.Leaf(v), Far = Scenery.Leaf(v, true), Shadow = true };
                for (int i = v; i < City.Yards.Count; i += Scenery.Leaves - 1)
                {
                    (double x, double z) = City.Yards[i];
                    double size = .6 + rnd.Next() * .4;
                    yard.Spots.Add(new Spot { X = x, Z = z, Y = -.1, Turn = rnd.Next() * 7, Size = size, Tall = size * (.9 + rnd.Next() * .3), Tint = new Rgb(1, 1, 1) * (.86 + rnd.Next() * .24) });
                }
                Plants.Add(yard);
            }
        }

        /// <summary>河面跟著河道彎，每一點記著水有多深；深淺的顏色、岸邊的泡沫和水波都由 Water 著色器依水深畫。</summary>
        private void MakeWater()
        {
            Water = new MeshData();
            const double far = Map.FieldX + 70;
            const int nx = 528, nz = 34;
            var p = new V3[(nx + 1) * (nz + 1)];
            var deep = new float[p.Length];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    double x = -far + far * 2 * i / nx, z = -17 + 34.0 * j / nz + Map.River(x);
                    p[i + j * (nx + 1)] = new V3(x, -.5, z);
                    // 淺灘和深水之間抹開一段，邊上參差，遠看才不會像切齊的色塊
                    double bed = 0, off = Wobble(x * .6, z * 1.3) * 5;
                    for (int k = -2; k <= 2; k++) bed += Rise(x + k * 4 + off, z - Map.River(x) + Map.River(x + k * 4 + off)) / 5;
                    deep[i + j * (nx + 1)] = Rise(x, z) > -.5 ? 0 : (float)M.Clamp((-.5 - bed) / Deepest, .02, 1);
                }
            var c = new Rgb(1, 1, 1);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = i + j * (nx + 1), b = a + nx + 1;
                    foreach ((int q, int t, int u) in new[] { (a, b, a + 1), (a + 1, b, b + 1) })
                    {
                        if (deep[q] + deep[t] + deep[u] <= 0 && Math.Abs(p[q].Z - Map.River(p[q].X)) < 13) continue;
                        Water.Tri(p[q], p[t], p[u], c, c, c);
                        Water.Sway.Add(deep[q]); Water.Sway.Add(deep[t]); Water.Sway.Add(deep[u]);
                    }
                }
        }

        /// <summary>草叢、碎石、野花。路上、水裡、陡坡不長。</summary>
        private void PlantGround()
        {
            (double X, double Z)? Wild()
            {
                double x = (rnd.Next() - .5) * 2 * (fx + 10), z = fz0 - 8 + rnd.Next() * (fz1 - fz0 + 16);
                if (Math.Abs(x - PathX(z)) < 3.4 || (Map.HasRiver && Math.Abs(z - Map.River(x)) < 9.5) || Steep(x, z) > .55) return null;
                if (Inner(x, z) || !mal && fort == null && !Middle(x, z) && rnd.Next() > Sparse) return null;
                return (x, z);
            }
            var tint = new Rgb(Look.Grass);
            bool pass = Map.Id == "pass";
            double more = mal || fort != null ? 1 : 1 + 3 * Sparse;      // 面積是四倍，外圍疏一點
            for (int v = 0; v < Scenery.Grasses; v++)
            {
                bool high = v == 1;
                Put(Scenery.Grass(v), (int)((high ? 6000 : 15000) * more), () =>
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
            Put(Rock(2).Far, (int)(520 * more), () =>
            {
                double x = (rnd.Next() - .5) * 2 * (fx + 10), z = fz0 + rnd.Next() * (fz1 - fz0), size = .07 + rnd.Next() * .14;
                if (fort != null && Math.Abs(fort.O(z)) < Fort.TowerOut + 1) return null;
                return (x, z, size, Ground(x, z).Lerp(new Rgb(.8, .78, .74), .35) * (1.4 + rnd.Next() * .7));
            }, .03, false);
            // 空地上零星的矮叢，不到膝蓋高，和林子裡的灌木分得出來；沒有效果，踩得過去
            if (!mal) for (int v = 0; v < Scenery.Bushes; v++) Put(Bush(v).Far, (int)(fort != null ? 90 : 112), () =>
            {
                var p = Wild();
                if (p == null || Map.Wood(p.Value.X, p.Value.Z) > .02) return null;
                double x = p.Value.X, z = p.Value.Z;
                if (Math.Sin(x * .047 + v) * Math.Sin(z * .053 + 2) + Math.Sin(x * .19 + z * .23) * .5 < .35) return null;
                return (x, z, .22 + rnd.Next() * rnd.Next() * .34, new Rgb(.95, .82, .62) * (.72 + rnd.Next() * .3));
            }, .04, false, true);
            if (mal || pass) return;
            int[] f = { 0xf4efe0, 0xf0d36a, 0xd9b8e0 };
            Put(Scenery.Flower(), (int)(900 * more), () =>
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
            for (int v = 0; v < Scenery.Bushes; v++) Put(Bush(v), mal ? 150 : 170, In(.7, .8, false), .05);
            Put(Scenery.Fern(), mal ? 900 : 1400, In(.8, .8, true), 0, false, true);
            Put(Scenery.Stump(), mal ? 26 : 44, In(.8, .5, false), .02);
            Put(Scenery.Log(), mal ? 30 : 50, In(.8, .5, false), .04);
            if (Map.HasRiver)
                Put(Scenery.Reed(), 1700, () =>
                {
                    double x = (rnd.Next() - .5) * 2 * (fx + 10), side = rnd.Next() < .5 ? -1 : 1, z = Map.River(x) + side * (7.2 + rnd.Next() * 2.6);
                    if (Map.FordAt(x) > .1 || Math.Sin(x * .19) + Math.Sin(x * .07 + side) < -.1) return null;
                    return (x, z, .75 + rnd.Next() * .5, new Rgb(0x8f9a55) * (.85 + rnd.Next() * .3));
                }, .1, false, true);
        }
    }
}
