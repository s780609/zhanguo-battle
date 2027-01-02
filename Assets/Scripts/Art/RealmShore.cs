using System;
using System.Collections.Generic;
using System.Linq;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>渡口：路進水的地方，岸邊一座碼頭。位置和方向的說法同 RealmKit.Gate，turn 是 0 時朝北。</summary>
    public static class RealmFerries
    {
        /// <summary>兩座至少隔多遠。</summary>
        public const double Apart = 4;
        private const int Least = 3, Broad = 9, Strand = 7;      // 幾公里的水才要渡口、多寬兩岸才各放一座（窄的一座就佔去半條河）、中途上岸不到幾公里還算同一次渡河
        private const double Shore = .08;      // 碼頭的原點放在比水面高這麼多的岸邊

        /// <summary>一條路渡了幾次河：從第幾點進水、第幾點上岸。貼著河走的路會一下進水一下出水，隔得近的算同一次。</summary>
        public static List<(int From, int To)> Crossings(RealmLand land, (float X, float Z)[] road)
        {
            var o = new List<(int From, int To)>();
            for (int i = 0; i < road.Length; i++)
            {
                if (land.Height(road[i].X, road[i].Z) >= 0) continue;
                if (o.Count > 0 && i - o[o.Count - 1].To < Strand) o[o.Count - 1] = (o[o.Count - 1].From, i + 1);
                else o.Add((i, i + 1));
            }
            return o;
        }

        public static List<(double X, double Z, double Turn)> Spots(RealmLand land)
        {
            var o = new List<(double X, double Z, double Turn)>();
            foreach ((float X, float Z)[] r in land.Roads)
                foreach ((int from, int i) in Crossings(land, r))
                {
                    if (i - from < Least || from == 0 || i == r.Length) continue;
                    bool near = Add(r[from - 1], r[from]);
                    if (!near || i - from >= Broad) Add(r[i], r[i - 1]);
                }
            return o;

            // dry 在岸上、wet 在水裡，碼頭放在兩點之間的水邊
            bool Add((float X, float Z) dry, (float X, float Z) wet)
            {
                double t = 0, x = dry.X, z = dry.Z;
                for (double half = .5; half > .001; half /= 2)
                {
                    double nx = M.Mix(dry.X, wet.X, t + half), nz = M.Mix(dry.Z, wet.Z, t + half);
                    if (land.Height(nx, nz) >= Shore) { t += half; x = nx; z = nz; }
                }
                double road = Math.Atan2(wet.X - dry.X, dry.Z - wet.Z), best = double.MaxValue, turn = 0;
                // 順著路，但往水深的地方偏，碼頭才不會斜斜貼著岸
                for (int k = -14; k <= 14; k++)
                {
                    double at = road + k * Math.PI / 30, s = Math.Sin(at), c = Math.Cos(at), sum = Math.Abs(k) * .01;
                    for (double d = .5; d <= 3; d += .5) foreach (double w in new[] { -.8, 0, .8 }) sum += land.Height(x + s * d + c * w, z - c * d + s * w) / 18;
                    for (double d = 1; d <= 2; d++) if (land.Height(x + s * d, z - c * d) >= 0) sum += 10;
                    if (land.Height(x - s, z + c) <= 0) sum += 10;
                    if (sum < best) { best = sum; turn = at; }
                }
                if (best > 5 || o.Any(f => M.Hyp(f.X - x, f.Z - z) < Apart)) return false;
                if (Atlas.Places.Any(p => p.Town && M.Hyp(x - p.X, z - p.Z) < RealmProps.TownWide(p.Kind == PlaceKind.Capital) + .5)) return false;
                o.Add((x, z, turn));
                return true;
            }
        }
    }

    /// <summary>圍城營：被圍的城外一座，紮在軍隊來的那一邊，營門朝著城。</summary>
    public static class RealmCamps
    {
        /// <summary>從中心到邊多遠。</summary>
        public const double Wide = 3;

        /// <summary>(hostX, hostZ) 是圍城的軍隊站的地方。在城外繞一圈，挑乾、平、少樹，又離軍隊最近但不壓到它的一塊地。</summary>
        public static (double X, double Z, double Turn) Spot(RealmLand land, Place town, double hostX, double hostZ)
        {
            double wide = RealmProps.TownWide(town.Kind == PlaceKind.Capital) + Wide, from = Math.Atan2(hostZ - town.Z, hostX - town.X), best = double.MaxValue;
            (double X, double Z, double Turn) o = default;
            for (int ring = 1; ring <= 5; ring++)
                for (int k = -24; k < 24; k++)
                {
                    double a = from + k * Math.PI / 24, d = wide + ring, x = town.X + Math.Cos(a) * d, z = town.Z + Math.Sin(a) * d, low = double.MaxValue, high = double.MinValue, trees = 0;
                    for (int i = -2; i <= 2; i++)
                        for (int j = -2; j <= 2; j++)
                        {
                            double px = x + i * Wide / 2, pz = z + j * Wide / 2, h = land.Height(px, pz);
                            low = Math.Min(low, h); high = Math.Max(high, h);
                            trees += land.Cover[((int)Math.Round(M.Clamp(pz / RealmLand.Step / 2, 0, land.CoverH - 1)) * land.CoverW + (int)Math.Round(M.Clamp(px / RealmLand.Step / 2, 0, land.CoverW - 1))) * 4] / 6375.0;
                        }
                    double cost = Math.Abs(k) * .08 + ring * .1 + (high - low) * .8 + trees * 3 + (low < .1 ? 50 : 0) + Math.Max(0, Wide + 1 - M.Hyp(x - hostX, z - hostZ)) * .4;
                    if (Atlas.Sites.Values.Any(s => M.Hyp(x - s.X, z - s.Z) < Wide + RealmProps.SiteWide + .5)) cost += 50;
                    if (land.Hamlets.Any(h => M.Hyp(x - h.X, z - h.Z) < Wide + RealmHamlets.Wide)) cost += 2;
                    if (cost < best) { best = cost; o = (x, z, Math.Atan2(town.X - x, z - town.Z)); }
                }
            return o;
        }
    }
}
