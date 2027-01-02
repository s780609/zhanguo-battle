using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>地上的射程圈。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class RangeRingTests
    {
        private static List<RangeRing.Dash> Of(params (double X, double Z, double R)[] c) => RangeRing.Dashes(c.Select(v => new RangeRing.Circle(v.X, v.Z, v.R)).ToList());

        [Test]
        public void Every_unit_that_can_shoot_has_one_as_far_as_its_range()
        {
            foreach (string t in Units.Types.Keys)
            {
                var u = new Unit { Type = t, T = Units.Types[t], Ammo = Units.Types[t].Ammo };
                u.Men.Add(new Man());
                Assert.That(RangeRing.Of(u), Is.EqualTo(Units.Types[t].Range), t);
            }
            Assert.That(Units.Types.Values.Count(t => t.Range > 0), Is.EqualTo(4), "弩兵、勁弩、騎射、武卒");
        }

        [Test]
        public void No_arrows_no_ring()
        {
            var u = new Unit { Type = "nu", T = Units.Types["nu"], Ammo = 0 };
            u.Men.Add(new Man());
            Assert.That(RangeRing.Of(u), Is.Zero);
        }

        /// <summary>畫的圈就是真的射得到的距離：站在圈裡會中箭，圈外不會。</summary>
        [TestCase(-3, true), TestCase(3, false)]
        public void The_ring_is_where_the_arrows_really_reach(double past, bool shot)
        {
            Battle w = Quiet(5);
            Unit nu = Drill.Of(w, "nu"), foe = Drill.Of(w, "ji", 1);
            Face(w, nu, foe, RangeRing.Of(nu));
            for (int i = 0; i < 4; i++) Face(w, nu, foe, RangeRing.Around(w, nu).Far(-Math.PI / 2) + past);      // 平原也有一點起伏
            nu.Fire = true;
            int before = nu.Ammo;
            Run(w, 12);
            Assert.That(nu.Ammo < before, Is.EqualTo(shot));
        }

        [Test]
        public void A_lone_ring_is_a_whole_dashed_circle()
        {
            List<RangeRing.Dash> d = Of((10, 20, 78));
            Assert.That(d.Sum(v => v.A1 - v.A0), Is.EqualTo(2 * Math.PI * .6).Within(.05));
            Assert.That(d.Min(v => v.A0), Is.LessThan(.1));
            Assert.That(d.Max(v => v.A1), Is.GreaterThan(6.1));
        }

        [Test]
        public void Overlapping_rings_leave_only_the_outline()
        {
            List<RangeRing.Dash> d = Of((0, 0, 78), (30, 0, 78), (15, 5, 20));
            Assert.That(d.All(v => v.On.R > 50), "整個包在裡面的不畫");
            foreach (RangeRing.Dash v in d)
            {
                double other = v.On.X == 0 ? 30 : 0;
                Assert.That(M.Hyp(v.On.X + M.Cos(v.A0) * 78 - other, M.Sin(v.A0) * 78), Is.GreaterThan(77));
            }
        }
    }
}
