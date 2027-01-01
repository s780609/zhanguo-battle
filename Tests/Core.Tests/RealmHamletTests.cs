using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;

namespace Zhanguo.Tests
{
    /// <summary>鄉間的小村子：只是好看，但不能蓋在水裡、路上、城裡。</summary>
    public class RealmHamletTests
    {
        private static RealmLand L => RealmLandTests.L;

        [Test]
        public void Hamlets_lie_on_dry_even_farmland_away_from_everything_else()
        {
            List<(double X, double Z)> all = L.Hamlets;
            Assert.That(all.Count, Is.InRange(250, 1200));
            Assert.Multiple(() =>
            {
                foreach ((double x, double z) in all)
                {
                    double[] around = Enumerable.Range(0, 8).Select(k => L.Height(x + RealmHamlets.Wide * Math.Cos(k * Math.PI / 4), z + RealmHamlets.Wide * Math.Sin(k * Math.PI / 4))).Append(L.Height(x, z)).ToArray();
                    string at = $"({x:F0},{z:F0})";
                    Assert.That(around.Min(), Is.GreaterThan(.2), at + "泡在水裡"); Assert.That(around.Max() - around.Min(), Is.LessThan(1), at + "在坡上");
                    int c = (int)Math.Round(z / 2) * L.CoverW + (int)Math.Round(x / 2);
                    Assert.That(L.Cover[c * 4 + 1], Is.GreaterThan(60), at + "旁邊沒有田"); Assert.That(L.Cover[c * 4], Is.LessThan(60), at + "在樹林裡");
                    foreach (Place p in Atlas.Places.Where(p => p.Town)) Assert.That(M.Hyp(x - p.X, z - p.Z), Is.GreaterThan(RealmProps.TownWide(p.Kind == PlaceKind.Capital) + RealmHamlets.Wide), at + "擠到" + p.Name);
                    foreach (var s in Atlas.Sites.Values) Assert.That(M.Hyp(x - s.X, z - s.Z), Is.GreaterThan(RealmProps.SiteWide + RealmHamlets.Wide), at + "擠到資源地");
                    foreach ((float X, float Z)[] r in L.Roads) Assert.That(r.Min(q => M.Hyp(q.X - x, q.Z - z)), Is.GreaterThan(RealmHamlets.Wide * .8), at + "蓋在路上");
                }
            });
            for (int i = 0; i < all.Count; i++) for (int j = 0; j < i; j++) Assert.That(M.Hyp(all[i].X - all[j].X, all[i].Z - all[j].Z), Is.GreaterThan(RealmHamlets.Wide * 2));
            Assert.That(RealmLandTests.Fresh().Hamlets, Is.EqualTo(all), "每次開都一樣");
        }

        [Test]
        public void A_hamlet_is_a_few_small_houses([Range(0, 5)] int seed)
        {
            MeshData m = RealmHamlets.Houses(seed);
            Assert.That(m.P.Count / 3, Is.InRange(150, 900));
            Assert.That(m.P.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Z))), Is.LessThanOrEqualTo(RealmHamlets.Wide));
            Assert.That(m.P.Max(p => p.Y), Is.InRange(.2, .8)); Assert.That(m.P.Min(p => p.Y), Is.InRange(-.5, 0));
        }

        /// <summary>一塊地的村子合成一個模型，原點在這塊地的西北角，每一點跟著地面高低。</summary>
        [Test]
        public void A_plot_of_hamlets_follows_the_ground()
        {
            double x0 = 1104, z0 = 736;
            (double X, double Z)[] mine = L.Hamlets.Where(h => h.X >= x0 && h.X < x0 + 92 && h.Z >= z0 && h.Z < z0 + 92).ToArray();
            Assert.That(mine.Length, Is.GreaterThan(4), "大梁一帶要有村子");
            MeshData m = RealmHamlets.Build(L, x0, z0, 92);
            Assert.That(m.P.Count, Is.GreaterThan(mine.Length * 400));
            foreach (V3 p in m.P)
            {
                double x = x0 + p.X, z = z0 - p.Z;
                Assert.That(mine.Min(h => Math.Max(Math.Abs(h.X - x), Math.Abs(h.Z - z))), Is.LessThanOrEqualTo(RealmHamlets.Wide + 1e-6));
                Assert.That(p.Y - L.Stand(x, z), Is.InRange(-.5, .8));
            }
            Assert.That(RealmHamlets.Build(L, 0, 0, 92).P, Is.Empty, "荒野上沒有");
        }
    }
}
