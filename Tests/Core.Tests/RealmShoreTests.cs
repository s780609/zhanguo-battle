using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>渡口放在路進水的地方，圍城營紮在被圍的城外。</summary>
    public class RealmShoreTests
    {
        private static RealmLand L => RealmLandTests.L;

        [Test]
        public void Every_road_that_enters_the_water_has_a_ferry()
        {
            List<(double X, double Z, double Turn)> all = RealmFerries.Spots(L);
            Assert.That(all.Count, Is.InRange(30, 90));
            foreach ((float X, float Z)[] r in L.Roads)
                foreach ((int from, int i) in RealmFerries.Crossings(L, r))
                {
                    if (i - from < 4 || from == 0 || i == r.Length) continue;
                    double Off((float X, float Z) q) => all.Min(f => M.Hyp(f.X - q.X, f.Z - q.Z));
                    Assert.That(Math.Min(Off(r[from]), Off(r[i])), Is.LessThan(RealmFerries.Apart + 1), $"({r[from].X:F0},{r[from].Z:F0}) 過河，兩岸都沒有渡口");
                }
            Assert.That(RealmFerries.Spots(L), Is.EqualTo(all), "每次都一樣");
        }

        /// <summary>貼著河走、一下進水一下出水的路，中途不會冒出沒有路通到的渡口。</summary>
        [Test]
        public void A_road_along_the_bank_crosses_once()
        {
            foreach ((float X, float Z)[] r in L.Roads)
            {
                List<(int From, int To)> c = RealmFerries.Crossings(L, r);
                for (int k = 1; k < c.Count; k++) Assert.That(c[k].From - c[k - 1].To, Is.GreaterThanOrEqualTo(7));
                foreach ((int from, int to) in c) { Assert.That(L.Height(r[from].X, r[from].Z), Is.LessThan(0)); if (to < r.Length) Assert.That(L.Height(r[to].X, r[to].Z), Is.GreaterThanOrEqualTo(0)); }
                Assert.That(Enumerable.Range(0, r.Length).Where(i => L.Height(r[i].X, r[i].Z) < 0).All(i => c.Any(q => i >= q.From && i < q.To)));
            }
        }

        /// <summary>碼頭從岸邊伸進水裡：原點在水邊，前面是水，後面是岸；不擠到城、關和別的渡口。</summary>
        [Test]
        public void A_ferry_stands_on_the_shore_and_faces_the_water()
        {
            List<(double X, double Z, double Turn)> all = RealmFerries.Spots(L);
            (double X, double Z, double Turn)[] gates = Atlas.Places.Where(p => !p.Town).Select(p => RealmKit.Gate(L, p.X, p.Z)).ToArray();
            Assert.Multiple(() =>
            {
                for (int i = 0; i < all.Count; i++)
                {
                    (double x, double z, double turn) = all[i];
                    string at = $"({x:F1},{z:F1})";
                    double Ahead(double d) => L.Height(x + Math.Sin(turn) * d, z - Math.Cos(turn) * d);
                    Assert.That(L.Height(x, z), Is.InRange(-.12, .12), at + "不在水邊");
                    Assert.That(Ahead(1), Is.LessThan(0), at + "前面一公里不是水"); Assert.That(Ahead(2), Is.LessThan(0), at + "前面兩公里不是水");
                    Assert.That(Ahead(-1), Is.GreaterThan(0), at + "後面不是岸");
                    foreach (Place p in Atlas.Places.Where(p => p.Town)) Assert.That(M.Hyp(x - p.X, z - p.Z), Is.GreaterThan(RealmProps.TownWide(p.Kind == PlaceKind.Capital)), at + "擠到" + p.Name);
                    foreach (var g in gates) Assert.That(M.Hyp(x - g.X, z - g.Z), Is.GreaterThan(3), at + "擠到關");
                    for (int j = 0; j < i; j++) Assert.That(M.Hyp(x - all[j].X, z - all[j].Z), Is.GreaterThan(RealmFerries.Apart - 1e-9), at + "兩個渡口疊在一起");
                }
            });
        }

        /// <summary>從哪個方向圍都找得到地方：在城外、不壓到城和城外的屋舍，地要乾、要平，門朝著城。</summary>
        [Test]
        public void A_siege_camp_fits_outside_every_town()
        {
            Assert.Multiple(() =>
            {
                foreach (Place p in Atlas.Places.Where(p => p.Town))
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI / 4, hx = p.X + Math.Cos(a) * 12, hz = p.Z + Math.Sin(a) * 12;
                        (double x, double z, double turn) = RealmCamps.Spot(L, p, hx, hz);
                        string at = p.Name + "的圍城營";
                        double wide = RealmProps.TownWide(p.Kind == PlaceKind.Capital), d = M.Hyp(x - p.X, z - p.Z);
                        Assert.That(d, Is.InRange(wide + RealmCamps.Wide, wide + RealmCamps.Wide + 6), at + "離城的距離");
                        Assert.That(Math.Sin(turn) * (p.X - x) / d - Math.Cos(turn) * (p.Z - z) / d, Is.GreaterThan(.999), at + "沒有朝著城");
                        double[] h = (from i in new[] { -1, 0, 1 } from j in new[] { -1, 0, 1 } select L.Height(x + i * RealmCamps.Wide, z + j * RealmCamps.Wide)).ToArray();
                        Assert.That(h.Min(), Is.GreaterThan(0), at + "泡在水裡"); Assert.That(h.Max() - h.Min(), Is.LessThan(4), at + "在陡坡上");
                        if (Atlas.Sites.TryGetValue(p.Id, out var s)) Assert.That(M.Hyp(x - s.X, z - s.Z), Is.GreaterThan(RealmCamps.Wide + RealmProps.SiteWide), at + "壓到資源地");
                    }
            });
        }
    }
}
