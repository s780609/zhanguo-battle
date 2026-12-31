using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;

namespace Zhanguo.Art
{
    /// <summary>旗徽，順序和 emblems.bytes 裡的圖相同（tools/build_flags.py）。</summary>
    public enum Emblem { Tiger, Hound, Dragon, Bird, Plumes, Halberds, Mask }

    /// <summary>一面旗的顏色：底色、靠杆的深邊、金線和旗徽、字、旗杆的漆。</summary>
    public struct Colours { public int Cloth, Dark, Trim, Ink, Wood; }

    /// <summary>旗布的一個頂點，只說它是布上的哪一點，真正的位置由著色器依風來算（Flag.cginc）。</summary>
    public struct ClothVtx
    {
        /// <summary>旗面：U 從旗杆往外、V 由下往上，都是 0 到 1。飄帶：U 是離根部幾成，V 是寬的 -1 到 1。</summary>
        public float U, V;
        /// <summary>0 是旗面，其餘是第幾條飄帶，由上往下從 1 數起。</summary>
        public float Tail;
        /// <summary>飄帶接在旗面外緣多高、半寬多少（旗面高的幾成），長度是標準的幾倍。</summary>
        public float Root, Half, Long;
    }

    public sealed class ClothMesh { public ClothVtx[] V; public int[] T; }

    /// <summary>
    /// 軍旗的樣子：方形的旗面，上面是國名或主將的姓，下面是兵種的旗徽，外緣拖著長飄帶。尺寸是公尺。
    /// 設計見 docs/superpowers/specs/2026-12-31-army-flags-design.md。
    /// </summary>
    public static class FlagArt
    {
        /// <summary>旗面的寬和高、飄帶多長、旗面上緣離杆頂多遠、主將的旗整面放大幾倍。</summary>
        public const double Wide = 1.30, High = 1.72, Tail = 1.5, Hang = .12, Grand = 1.22;

        private const int Bronze = 0xc9a24e, OldBronze = 0x8f6d2e, Gold = 0xddb65a, White = 0xf0e6cc, Black = 0x2a1c14;
        /// <summary>每條飄帶長短不一，擺動才不會一個樣子。</summary>
        private static readonly float[] Longs = { 1, .86f, 1.06f, .80f, .98f, .84f };
        /// <summary>羽毛從根到尖，每一節多寬。</summary>
        private static readonly double[] Vane = { .25, .62, .86, 1, .92, .6, .02 };
        private static readonly Dictionary<string, int> Inks = new Dictionary<string, int> { ["qin"] = 0xf4e2bd, ["chu"] = 0xfaeecb, ["qi"] = 0xfaeecb, ["yan"] = 0xfdf6e6, ["zhao"] = 0x521209, ["wei"] = 0xfbe9bf, ["han"] = 0x2a1c14 };

        /// <summary>主將的旗飄帶多兩條。</summary>
        public static int Tails(bool lead) => lead ? 6 : 4;

        /// <summary>杆頂插幾根羽毛，0 是裝矛頭。</summary>
        public static int PlumesOf(Emblem mark) => mark == Emblem.Mask ? 7 : mark == Emblem.Halberds ? 5 : 0;

        public static Emblem MarkOf(string type, bool lead) => lead ? Emblem.Mask : MarkOf(Units.Types[type], States.All.Values.Any(s => s.Elite == type));

        /// <summary>《墨子．旗幟》：弩為狗旗、車為龍旗、騎為鳥旗、劍盾為羽旗、竟士（精銳）為虎旗。戟兵書上沒有，用交叉的戟。elite 是某一國的招牌兵種。</summary>
        public static Emblem MarkOf(UnitType t, bool elite) =>
            t.Big ? Emblem.Dragon : t.Cav ? Emblem.Bird : t.Arm == Arm.Bow ? Emblem.Hound : elite ? Emblem.Tiger : t.Arm == Arm.Pole ? Emblem.Halberds : Emblem.Plumes;

        /// <summary>七國照戰場的配色。大地圖上的小國只有一個國色，配深一階的邊和金線。</summary>
        public static Colours Of(string realm)
        {
            if (Palette.Of.TryGetValue(realm, out Palette p)) return new Colours { Cloth = p.Cloth, Dark = p.Dark, Trim = p.Trim, Ink = Inks[realm], Wood = realm == "qin" ? 0x4a1c16 : 0x35191a };
            int dye = RealmProps.Dye(realm);
            return new Colours { Cloth = dye, Dark = (new Rgb(dye) * .55).Hex, Trim = 0xe2bd74, Ink = 0xfbe9bf, Wood = 0x35191a };
        }

        /// <summary>旗布的格子：一塊旗面，加上 tails 條從外緣長出去的飄帶。</summary>
        public static ClothMesh Cloth(int tails)
        {
            var v = new List<ClothVtx>();
            var t = new List<int>();
            void Sheet(int nx, int ny, Func<float, float, ClothVtx> at)
            {
                int from = v.Count, row = nx + 1;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++) v.Add(at(i / (float)nx, j / (float)ny));
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = from + j * row + i;
                        t.AddRange(new[] { a, a + row, a + 1, a + 1, a + row, a + row + 1 });
                    }
            }
            Sheet(16, 14, (x, y) => new ClothVtx { U = x, V = y });
            for (int k = 0; k < tails; k++)
            {
                int n = k;
                Sheet(20, 1, (x, y) => new ClothVtx { U = x, V = y * 2 - 1, Tail = n + 1, Root = 1 - (n + .5f) / tails, Half = .4f / tails, Long = Longs[n % Longs.Length] });
            }
            return new ClothMesh { V = v.ToArray(), T = t.ToArray() };
        }

        /// <summary>
        /// 旗杆，底在原點，x 往下風處、y 向上：髹漆的木杆纏著繩，一根橫木撐住旗面的上緣，杆頂是銅箍、兩圈纓，再裝矛頭或插 plumes 根羽毛。
        /// wide、high 是旗面放大後的大小，big 是杆頂和纓放大幾倍，thick 是杆子加粗幾倍（大地圖要遠遠地看）。
        /// </summary>
        public static MeshData Staff(Colours c, double length, double wide, double high, double big, int plumes, double thick = 1)
        {
            var m = new MeshData();
            Rgb wood = new Rgb(c.Wood), trim = new Rgb(c.Trim), dark = new Rgb(c.Dark), bronze = new Rgb(Bronze);
            if (dark.R + dark.G + dark.B < .5) dark = new Rgb(c.Cloth);      // 秦的深色近乎黑，纓會看不見

            void Face(Rgb color, (V3 P, double Sway) p, (V3 P, double Sway) q, (V3 P, double Sway) r)
            {
                m.Tri(p.P, q.P, r.P, color, color, color);
                m.Sway.Add((float)p.Sway); m.Sway.Add((float)q.Sway); m.Sway.Add((float)r.Sway);
            }

            // 一圈一圈接起來的管子：每一圈的中心、兩個方向的半徑、風吹時晃多少。半徑是 0 就收成一點
            void Tube(Rgb color, int n, params (V3 At, double Rx, double Rz, double Sway)[] ring)
            {
                V3 d = (ring[ring.Length - 1].At - ring[0].At).Normalized, s = V3.Cross(d, new V3(0, 0, 1)).Normalized, u = V3.Cross(d, s);
                (V3, double) At(int j, int k)
                {
                    double a = k * 2 * Math.PI / n;
                    return (ring[j].At + s * (Math.Cos(a) * ring[j].Rx) + u * (Math.Sin(a) * ring[j].Rz), ring[j].Sway);
                }
                for (int j = 0; j + 1 < ring.Length; j++)
                    for (int k = 0; k < n; k++)
                    {
                        if (ring[j].Rx > 0) Face(color, At(j, k), At(j, k + 1), At(j + 1, k + 1));
                        if (ring[j + 1].Rx > 0) Face(color, At(j, k), At(j + 1, k + 1), At(j + 1, k));
                    }
            }
            void Collar(Rgb color, double y0, double r0, double y1, double r1) => Tube(color, 8, (new V3(0, y0, 0), r0 * thick, r0 * thick, 0), (new V3(0, y1, 0), r1 * thick, r1 * thick, 0));

            // 纓：一束往下垂的毛，被風吹得往外斜。每一根的長短、深淺都不一樣，但法線幾乎都朝外，整束看起來才是蓬鬆的一團
            void Tassel(V3 at, double tall, double r, Rgb color, int n, double blow)
            {
                for (int i = 0; i < n; i++)
                {
                    double a = i * 2.399, q = r * Math.Sqrt((i + .5) / n), l = tall * (.74 + .26 * (i * 7 % 10) / 9), x = Math.Cos(a) * q, z = Math.Sin(a) * q;
                    V3 root = at + new V3(x * .4, 0, z * .4), puff = new V3(Math.Cos(a), .35, Math.Sin(a));
                    int from = m.N.Count;
                    Tube(color * (.66 + .34 * (i * 5 % 7) / 6), 3, (root, .008 * thick, .008 * thick, 0), (root + new V3(x + blow * l * .4, -l * .5, z), .011 * thick, .011 * thick, .07), (root + new V3(x * 1.1 + blow * l, -l, z * 1.1), 0, 0, .2));
                    for (int k = from; k < m.N.Count; k++) m.N[k] = (puff + m.N[k] * .5).Normalized;
                }
            }

            // 羽毛：對摺的長葉子，中間的羽軸深一點
            void Feather(V3 root, double a, double lean, double tall, double half, Rgb vane, Rgb tip)
            {
                V3 way = new V3(Math.Sin(a), Math.Cos(a), lean).Normalized, side = V3.Cross(way, new V3(0, 0, 1)).Normalized, fold = V3.Cross(side, way);
                int last = Vane.Length - 1;
                (V3, double) At(int i, int j)
                {
                    double k = i / (double)last, w = half * Vane[i] * j;
                    return (root + way * (tall * k) + new V3(1, -.6, 0) * (.10 * k * k) + side * w + fold * (.25 * Math.Abs(w)), .25 * k * k);
                }
                for (int i = 0; i < last; i++)
                    for (int j = -1; j < 1; j++)
                    {
                        Rgb color = (i + .5) / last > .7 ? tip : vane;
                        if (j < 0) color *= .86;      // 兩半一深一淺，摺的地方才看得出來
                        Face(color, At(i, j), At(i, j + 1), At(i + 1, j + 1)); Face(color, At(i, j), At(i + 1, j + 1), At(i + 1, j));
                        Face(color, At(i, j), At(i + 1, j + 1), At(i, j + 1)); Face(color, At(i, j), At(i + 1, j), At(i + 1, j + 1));
                    }
            }

            double yard = length - Hang, top = length + .02;
            Collar(wood, 0, .034, length, .027);
            for (double y = .9; y < yard - high; y += .22) Collar(trim * .9, y, .0365, y + .03, .0365);

            // 橫木：往外微微翹起，頭上包銅、垂一小束纓
            V3 Yard(double x) => new V3(x, yard + .012 + .035 * x, 0);
            Tube(wood, 6, (Yard(-.06 * big), .019 * thick, .019 * thick, 0), (Yard(wide + .10 * big), .015 * thick, .015 * thick, 0));
            V3 end = Yard(wide + .10 * big);
            Tube(bronze, 6, (end - new V3(.05, 0, 0), .024 * thick, .024 * thick, 0), (end + new V3(.03, 0, 0), .024 * thick, .024 * thick, 0), (end + new V3(.036, 0, 0), 0, 0, 0));
            Tassel(end + new V3(.01, -.01, 0), .26 * big, .025 * thick, trim, 10, .5);
            Collar(bronze, yard - .03, .042, yard + .05, .042);

            // 杆頂
            Collar(new Rgb(OldBronze), top - .05, .040, top + .03, .050);
            Tassel(new V3(0, top - .02, 0), .44 * big, .115 * big, trim, 48, .18);
            Tassel(new V3(0, top + .03, 0), .22 * big, .085 * big, dark, 28, .18);
            Collar(bronze, top + .03, .052, top + .09, .034);
            Collar(bronze, top + .09, .030, top + .13, .044);
            if (plumes == 0) Tube(new Rgb(Gold), 4, (new V3(0, top + .13, 0), .012 * thick, .012 * thick, 0), (new V3(0, top + .22, 0), .055 * thick, .016 * thick, 0), (new V3(0, top + .46, 0), 0, 0, 0));
            for (int i = 0; i < plumes; i++)
            {
                double a = plumes == 1 ? 0 : (i * 2 / (plumes - 1.0) - 1) * (plumes > 5 ? 1.0 : .85);
                bool pale = i % 2 == 0;
                Feather(new V3(0, top + .10, 0), a, pale ? .12 : -.12, (plumes > 5 ? .59 : .50) * big * (1 - .10 * Math.Abs(a)), .042 * big, pale ? new Rgb(White) : trim, pale ? new Rgb(Black) : dark);
            }
            return m;
        }
    }
}
