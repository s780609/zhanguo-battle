using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>鄉間的小村子：農田裡三五成群的草屋，模型在 RealmKit。只是好看，和規則裡的城沒有關係。</summary>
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

        /// <summary>這塊地（西北角 x0、z0，邊長 size）上的村子合成一個模型，原點在西北角的海平面。kinds 是每一種村子的模型。</summary>
        public static RealmKit.Shape Build(RealmKit[] kinds, int level, RealmLand land, double x0, double z0, double size) =>
            RealmKit.Scatter(from i in Enumerable.Range(0, land.Hamlets.Count)
                             let h = land.Hamlets[i]
                             where h.X >= x0 && h.X < x0 + size && h.Z >= z0 && h.Z < z0 + size
                             select (kinds[i % kinds.Length], h.X, h.Z, Lean(i)), level, land, x0, z0);

        // 稍微轉一點，看起來才不會整片都一樣。日照是照原來的方向算好的，不能轉太多
        private static double Lean(int i) => ((i * 37 + 11) % 100 / 50.0 - 1) * .35;
    }
}
