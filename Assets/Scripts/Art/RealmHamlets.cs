using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>鄉間的小村子：農田裡三五成群的草屋。只是好看，和規則裡的城沒有關係。</summary>
    public static class RealmHamlets
    {
        /// <summary>從中心到邊多遠（公里）。</summary>
        public const double Wide = 1.9;
        private const double Cell = 12.5;      // 這麼大一塊頂多一個

        /// <summary>照農田多寡挑地方：要乾、要平，不在樹林裡，不擠到城、資源地和路。</summary>
        public static List<(double X, double Z)> Spots(RealmLand land)
        {
            var o = new List<(double X, double Z)>();
            var d = new Random(411);
            var near = new List<(float X, float Z)>[(int)(land.Wide / Cell) + 2, (int)(land.Deep / Cell) + 2];
            foreach ((float X, float Z)[] r in land.Roads) foreach ((float X, float Z) q in r) (near[(int)(q.X / Cell), (int)(q.Z / Cell)] ??= new List<(float X, float Z)>()).Add(q);
            for (double z = Cell; z < land.Deep - Cell; z += Cell)
                for (double x = Cell; x < land.Wide - Cell; x += Cell)
                {
                    double px = x + (d.NextDouble() - .5) * (Cell - Wide * 2), pz = z + (d.NextDouble() - .5) * (Cell - Wide * 2), roll = d.NextDouble();
                    int c = ((int)Math.Round(pz / RealmLand.Step / 2) * land.CoverW + (int)Math.Round(px / RealmLand.Step / 2)) * 4;
                    double farm = land.Cover[c + 1] / 255.0;
                    if (farm < .28 || roll > farm || land.Cover[c] > 50) continue;
                    if (Atlas.Places.Any(p => p.Town && M.Hyp(px - p.X, pz - p.Z) < RealmProps.TownWide(p.Kind == PlaceKind.Capital) + Wide + 1) || Atlas.Sites.Values.Any(s => M.Hyp(px - s.X, pz - s.Z) < RealmProps.SiteWide + Wide + 1)) continue;
                    int i = (int)(px / Cell), j = (int)(pz / Cell);
                    bool road = false;
                    for (int a = Math.Max(0, i - 1); a <= i + 1 && !road; a++) for (int b = Math.Max(0, j - 1); b <= j + 1 && !road; b++) road = near[a, b] != null && near[a, b].Any(q => M.Hyp(q.X - px, q.Z - pz) < Wide);
                    if (road) continue;
                    double low = land.Height(px, pz), high = low;
                    for (int k = 0; k < 8; k++) { double h = land.Height(px + Wide * Math.Cos(k * Math.PI / 4), pz + Wide * Math.Sin(k * Math.PI / 4)); low = Math.Min(low, h); high = Math.Max(high, h); }
                    if (low > .25 && high - low < .9) o.Add((px, pz));
                }
            return o;
        }

        /// <summary>一個村子：草屋圍著一小塊空地，旁邊幾堆柴草。+z 朝北。</summary>
        public static MeshData Houses(int seed)
        {
            var o = new List<Piece>();
            var d = new Random(seed * 31 + 7);
            var used = new List<(double X, double Z)>();
            double lean = d.NextDouble() * .6 - .3;
            (double X, double Z)? Room(double gap)
            {
                for (int k = 0; k < 30; k++)
                {
                    double a = d.NextDouble() * Math.PI * 2, r = .42 + .95 * Math.Sqrt(d.NextDouble()), x = Math.Cos(a) * r * 1.05, z = Math.Sin(a) * r * .85;
                    if (used.Any(u => M.Hyp(u.X - x, u.Z - z) < gap)) continue;
                    used.Add((x, z));
                    return (x, z);
                }
                return null;
            }
            for (int n = 5 + d.Next(6); n > 0; n--)
                if (Room(.56) is (double x, double z)) RealmProps.Cottage(o, x, z, .30 + d.NextDouble() * .1, .44 + d.NextDouble() * .16, .17 + d.NextDouble() * .05, lean + (d.NextDouble() < .7 ? Math.PI / 2 : 0) + (d.NextDouble() - .5) * .25, d.NextDouble() < .82);
            for (int n = 1 + d.Next(3); n > 0; n--)
                if (Room(.34) is (double x, double z)) RealmProps.Stack(o, x, z, .09 + d.NextDouble() * .05);
            return MeshData.Merge(o);
        }

        /// <summary>這塊地（西北角 x0、z0，邊長 size）上的村子合成一個模型，原點在西北角的海平面。</summary>
        public static MeshData Build(RealmLand land, double x0, double z0, double size)
        {
            var o = new MeshData();
            for (int i = 0; i < land.Hamlets.Count; i++)
            {
                (double x, double z) = land.Hamlets[i];
                if (x < x0 || x >= x0 + size || z < z0 || z >= z0 + size) continue;
                MeshData m = Houses(i);
                V3 On(V3 p) => new V3(x - x0 + p.X, p.Y + land.Stand(x + p.X, z - p.Z), z0 - z + p.Z);
                for (int k = 0; k < m.P.Count; k += 3) o.Tri(On(m.P[k]), On(m.P[k + 1]), On(m.P[k + 2]), m.C[k], m.C[k + 1], m.C[k + 2]);
            }
            return o;
        }
    }

    public static partial class RealmProps
    {
        internal static void Cottage(List<Piece> o, double x, double z, double w, double l, double tall, double turn, bool thatch) => House(o, x, z, w, l, tall, turn, thatch ? Thatch : Roof);
        internal static void Stack(List<Piece> o, double x, double z, double r) { o.Add(Piece.Cyl(r, r * 1.1, r * 1.5, x, r * .5, z, 0x9c8a5e, 0, 7)); o.Add(Piece.Cyl(.01, r * 1.15, r * 1.1, x, r * 1.7, z, 0x8d7a50, 0, 7)); }
    }
}
