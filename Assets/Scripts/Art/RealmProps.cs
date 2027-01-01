using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>大地圖上各國的顏色，和城、關的暫用模型（正式模型到了就換掉）。一單位一公里。</summary>
    public static partial class RealmProps
    {
        private static readonly Dictionary<string, int> Minor = new Dictionary<string, int>
        {
            ["zhou"] = 0x8a7a2c, ["song"] = 0x4d8f8a, ["wey"] = 0x9a5f8c, ["lu"] = 0x6f8f3a, ["zhongshan"] = 0x8a5a3a, ["yue"] = 0x2f6f6a, ["yiqu"] = 0x7a6a5a, ["shu"] = 0x8f4a5a, ["ba"] = 0x5a5f8f, [Lords.Rebels] = 0x4a4038,
        };

        /// <summary>國色，白字放在上面看得清楚。</summary>
        public static int Dye(string realm) => Minor.TryGetValue(realm, out int c) ? c : Palette.Of[realm].Ui;
        /// <summary>畫在深漆底上的圖表用的顏色：七國和軍旗同一種布色，只有秦的黑布在深底上看不見，換成亮一階的。小國一律深棕。</summary>
        public static int Band(string realm) => realm == "qin" ? 0x5c5c70 : Palette.Of.TryGetValue(realm, out Palette p) ? p.Cloth : 0x4a3a32;

        private const int Earth = 0xb59a70, Earth2 = 0xa0865e, Roof = 0x4c4640, Timber = 0x7a4634, Plaster = 0xcdbb98, Thatch = 0xa48a56, Bark = 0x6e5236;

        private static double Wall(bool capital) => capital ? 5.4 : 3.7;
        /// <summary>城連同城外的屋舍，從中心到邊多遠。樹不能長進來。</summary>
        public static double TownWide(bool capital) => Wall(capital) + 3.2;
        /// <summary>城的大小看人口：0 是人少了，都住在城裡；1 是城門外有街；2 是蓋了農田、人口超過沒有農田時的上限，城外一整圈。</summary>
        public static int SizeOf(Town t) => t.People < World.PlainPeople(t) * 3 / 4 ? 0 : t.People <= World.PlainPeople(t) ? 1 : 2;

        /// <summary>一間屋子。往地下多伸一點，坡上才不會懸空。</summary>
        private static void House(List<Piece> o, double x, double z, double w, double l, double tall, double turn, int roof = Roof)
        {
            o.Add(Piece.Box(w, tall + .3, l, x, tall / 2 - .15, z, Plaster, 0, 0, turn));
            o.Add(Piece.Box(w * 1.25, .13, l * 1.2, x, tall + .06, z, roof, 0, 0, turn));
            o.Add(Piece.Box(w * .8, .16, l * 1.1, x, tall + .2, z, roof, 0, 0, turn));
        }

        /// <summary>
        /// 夯土城牆、四面城門樓、裡面的屋子。都城大一圈，中間多一座高臺宮殿。wall 是城牆等級，size 是城外有多少屋舍。
        /// free 說城外這一點能不能蓋（模型座標，+z 朝北），水裡不行。
        /// </summary>
        public static MeshData Town(bool capital, int wall, int seed, int size, Func<double, double, bool> free)
        {
            var o = new List<Piece>();
            var d = new Random(seed * 77 + 5);
            double r = Wall(capital), h = .75 + wall * .28, t = .42 + wall * .08;
            for (int s = 0; s < 4; s++)
            {
                double a = s * Math.PI / 2, c = Math.Cos(a), n = Math.Sin(a);
                bool side = s % 2 == 1;
                foreach (int k in new[] { -1, 1 })      // 城門兩邊各一段牆，往地下多伸一點，坡上才不會懸空
                {
                    double at = k * (r / 2 + .3), len = r - .6;
                    o.Add(Piece.Box(side ? len : t, h + 2, side ? t : len, c * r + (side ? at : 0), h / 2 - 1, n * r + (side ? 0 : at), Earth));
                }
                o.Add(Piece.Box(side ? 1.5 : t * 1.5, h + 2.15, side ? t * 1.5 : 1.5, c * r, h / 2 - .92, n * r, Earth2));
                o.Add(Piece.Box(side ? 1.3 : t * 1.3, .5, side ? t * 1.3 : 1.3, c * r, h + .4, n * r, Timber));
                o.Add(Piece.Box(side ? 1.8 : t * 2.2, .14, side ? t * 2.2 : 1.8, c * r, h + .72, n * r, Roof));
                o.Add(Piece.Box(side ? 1.2 : t * 1.3, .16, side ? t * 1.3 : 1.2, c * r, h + .86, n * r, Roof));
                double q = r * (s < 2 ? 1 : -1), z = r * (s == 0 || s == 3 ? 1 : -1);      // 角樓
                o.Add(Piece.Box(t * 1.8, h + 2.3, t * 1.8, q, h / 2 - .85, z, Earth2));
                o.Add(Piece.Box(t * 2.2, .16, t * 2.2, q, h + .38, z, Roof));
            }
            const double step = .98;
            for (double x = -r + .95; x <= r - .9; x += step)
                for (double z = -r + .95; z <= r - .9; z += step)
                {
                    if (Math.Abs(x) < .42 || Math.Abs(z) < .42 || capital && Math.Abs(x) < 1.8 && Math.Abs(z) < 1.8 || d.NextDouble() < .08) continue;
                    House(o, x + (d.NextDouble() - .5) * .2, z + (d.NextDouble() - .5) * .2, .46 + d.NextDouble() * .18, .62 + d.NextDouble() * .2, .24 + d.NextDouble() * .12, d.Next(2) * Math.PI / 2);
                }
            if (capital)
            {
                o.Add(Piece.Box(2.9, .7, 2.9, 0, .35, 0, Earth));
                o.Add(Piece.Box(2.1, .6, 2.1, 0, .95, 0, Earth2));
                o.Add(Piece.Box(1.5, .55, 1.2, 0, 1.5, 0, Timber));
                o.Add(Piece.Box(2.1, .18, 1.8, 0, 1.86, 0, Roof));
                o.Add(Piece.Box(1.5, .3, .9, 0, 2.08, 0, Roof));
            }
            Suburb(o, r, size, new Random(seed * 131 + 9), free);
            return MeshData.Merge(o);
        }

        /// <summary>城外的屋舍：先沿著城門外的路長出去，再繞成一圈。越外面越稀，大多是草頂。</summary>
        private static void Suburb(List<Piece> o, double r, int size, Random d, Func<double, double, bool> free)
        {
            const double step = .95;
            double most = r + 2.4;
            for (double x = -most; x <= most + .01; x += step)
                for (double z = -most; z <= most + .01; z += step)
                {
                    double off = Math.Max(Math.Abs(x), Math.Abs(z)), road = Math.Min(Math.Abs(x), Math.Abs(z)), roll = d.NextDouble(), px = x + (d.NextDouble() - .5) * .35, pz = z + (d.NextDouble() - .5) * .35;
                    double w = .42 + d.NextDouble() * .2, l = .55 + d.NextDouble() * .25, tall = .2 + d.NextDouble() * .1, turn = d.Next(2) * Math.PI / 2;
                    if (off < r + .85 || road < .55) continue;
                    double far = (off - r) / 2.4;
                    bool street = road < 2.2 && roll < 1.15 - far * .5, ring = roll < .95 - far * .45;
                    if (!(size >= 1 && street || size >= 2 && ring) || !free(px, pz)) continue;
                    House(o, px, pz, w, l, tall, turn, d.NextDouble() < .7 ? Thatch : Roof);
                }
        }

        /// <summary>模型的每一點跟著地面高低走，坡上才不會一邊懸空、一邊埋進土裡。原點還是放在 (x, z) 的地面上；模型的 +z 朝北。</summary>
        public static MeshData Drape(MeshData m, RealmLand land, double x, double z)
        {
            var o = new MeshData();
            double foot = land.Stand(x, z);
            V3 On(V3 p) => new V3(p.X, p.Y + land.Stand(x + p.X, z - p.Z) - foot, p.Z);
            for (int i = 0; i < m.P.Count; i += 3) o.Tri(On(m.P[i]), On(m.P[i + 1]), On(m.P[i + 2]), m.C[i], m.C[i + 1], m.C[i + 2]);
            return o;
        }

        /// <summary>關：兩座夯土墩夾一道門，上面有樓。</summary>
        public static MeshData Gate()
        {
            const int earth = 0xa88d64;
            return MeshData.Merge(new[]
            {
                Piece.Box(1.1, 3.4, 1.5, -1.3, .2, 0, earth), Piece.Box(1.1, 3.4, 1.5, 1.3, .2, 0, earth), Piece.Box(1.7, 1.1, 1.1, 0, 1.35, 0, earth),
                Piece.Box(2.8, .75, 1.1, 0, 2.25, 0, Timber), Piece.Box(3.6, .16, 1.9, 0, 2.7, 0, Roof), Piece.Box(2.8, .34, 1.1, 0, 2.92, 0, Roof),
            });
        }

        /// <summary>軍旗的杆，高 1。</summary>
        public static MeshData Pole() => MeshData.Merge(new[] { Piece.Cyl(.013, .017, 1, 0, .5, 0, 0x5a3620, 0, 7), Piece.Cyl(.001, .03, .1, 0, 1.05, 0, 0xddb65a, 0, 6), Piece.Cyl(.03, .012, .03, 0, .99, 0, 0xc9a24e, 0, 6) });
    }
}
