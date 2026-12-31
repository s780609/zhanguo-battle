using System;
using System.Collections.Generic;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Art
{
    /// <summary>大地圖上各國的顏色，和城、關的暫用模型（正式模型到了就換掉）。一單位一公里。</summary>
    public static class RealmProps
    {
        private static readonly Dictionary<string, int> Minor = new Dictionary<string, int>
        {
            ["zhou"] = 0x8a7a2c, ["song"] = 0x4d8f8a, ["wey"] = 0x9a5f8c, ["lu"] = 0x6f8f3a, ["zhongshan"] = 0x8a5a3a, ["yue"] = 0x2f6f6a, ["yiqu"] = 0x7a6a5a, ["shu"] = 0x8f4a5a, ["ba"] = 0x5a5f8f, [Lords.Rebels] = 0x4a4038,
        };

        /// <summary>國色，白字放在上面看得清楚。</summary>
        public static int Dye(string realm) => Minor.TryGetValue(realm, out int c) ? c : Palette.Of[realm].Ui;

        /// <summary>夯土城牆、四面城門樓、裡面的屋子。都城大一圈，中間多一座高臺宮殿。wall 是城牆等級。</summary>
        public static MeshData Town(bool capital, int wall, int seed)
        {
            const int earth = 0xb59a70, earth2 = 0xa0865e, roof = 0x4c4640, wood = 0x7a4634, plaster = 0xcdbb98;
            var o = new List<Piece>();
            var d = new Random(seed * 77 + 5);
            double r = capital ? 5.4 : 3.7, h = .75 + wall * .28, t = .42 + wall * .08;
            void House(double x, double z, double w, double l, double tall, double turn)
            {
                o.Add(Piece.Box(w, tall, l, x, tall / 2, z, plaster, 0, 0, turn));
                o.Add(Piece.Box(w * 1.25, .13, l * 1.2, x, tall + .06, z, roof, 0, 0, turn));
                o.Add(Piece.Box(w * .8, .16, l * 1.1, x, tall + .2, z, roof, 0, 0, turn));
            }
            for (int s = 0; s < 4; s++)
            {
                double a = s * Math.PI / 2, c = Math.Cos(a), n = Math.Sin(a);
                bool side = s % 2 == 1;
                foreach (int k in new[] { -1, 1 })      // 城門兩邊各一段牆，往地下多伸一點，坡上才不會懸空
                {
                    double at = k * (r / 2 + .3), len = r - .6;
                    o.Add(Piece.Box(side ? len : t, h + 2, side ? t : len, c * r + (side ? at : 0), h / 2 - 1, n * r + (side ? 0 : at), earth));
                }
                o.Add(Piece.Box(side ? 1.5 : t * 1.5, h + 2.15, side ? t * 1.5 : 1.5, c * r, h / 2 - .92, n * r, earth2));
                o.Add(Piece.Box(side ? 1.3 : t * 1.3, .5, side ? t * 1.3 : 1.3, c * r, h + .4, n * r, wood));
                o.Add(Piece.Box(side ? 1.8 : t * 2.2, .14, side ? t * 2.2 : 1.8, c * r, h + .72, n * r, roof));
                o.Add(Piece.Box(side ? 1.2 : t * 1.3, .16, side ? t * 1.3 : 1.2, c * r, h + .86, n * r, roof));
                double q = r * (s < 2 ? 1 : -1), z = r * (s == 0 || s == 3 ? 1 : -1);      // 角樓
                o.Add(Piece.Box(t * 1.8, h + 2.3, t * 1.8, q, h / 2 - .85, z, earth2));
                o.Add(Piece.Box(t * 2.2, .16, t * 2.2, q, h + .38, z, roof));
            }
            double step = 1.25;
            for (double x = -r + 1.2; x <= r - 1.1; x += step)
                for (double z = -r + 1.2; z <= r - 1.1; z += step)
                {
                    if (Math.Abs(x) < .5 || Math.Abs(z) < .5 || capital && Math.Abs(x) < 1.7 && Math.Abs(z) < 1.7 || d.NextDouble() < .12) continue;
                    House(x + (d.NextDouble() - .5) * .3, z + (d.NextDouble() - .5) * .3, .55 + d.NextDouble() * .25, .75 + d.NextDouble() * .3, .26 + d.NextDouble() * .12, d.Next(2) * Math.PI / 2);
                }
            if (capital)
            {
                o.Add(Piece.Box(2.9, .7, 2.9, 0, .35, 0, earth));
                o.Add(Piece.Box(2.1, .6, 2.1, 0, .95, 0, earth2));
                o.Add(Piece.Box(1.5, .55, 1.2, 0, 1.5, 0, wood));
                o.Add(Piece.Box(2.1, .18, 1.8, 0, 1.86, 0, roof));
                o.Add(Piece.Box(1.5, .3, .9, 0, 2.08, 0, roof));
            }
            return MeshData.Merge(o);
        }

        /// <summary>關：兩座夯土墩夾一道門，上面有樓。</summary>
        public static MeshData Gate()
        {
            const int earth = 0xa88d64, roof = 0x4c4640, wood = 0x7a4634;
            return MeshData.Merge(new[]
            {
                Piece.Box(1.1, 3.4, 1.5, -1.3, .2, 0, earth), Piece.Box(1.1, 3.4, 1.5, 1.3, .2, 0, earth), Piece.Box(1.7, 1.1, 1.1, 0, 1.35, 0, earth),
                Piece.Box(2.8, .75, 1.1, 0, 2.25, 0, wood), Piece.Box(3.6, .16, 1.9, 0, 2.7, 0, roof), Piece.Box(2.8, .34, 1.1, 0, 2.92, 0, roof),
            });
        }

        /// <summary>軍旗的杆，高 1。</summary>
        public static MeshData Pole() => MeshData.Merge(new[] { Piece.Cyl(.013, .017, 1, 0, .5, 0, 0x5a3620, 0, 7), Piece.Cyl(.001, .03, .1, 0, 1.05, 0, 0xddb65a, 0, 6), Piece.Cyl(.03, .012, .03, 0, .99, 0, 0xc9a24e, 0, 6) });
    }
}
