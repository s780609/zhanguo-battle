using System;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>攻城地圖的形狀：牆、城門、馬道、敵樓和城內能走的地方。</summary>
    public class FortTests
    {
        private static Fort City(int seed = 12, int level = 2, int holder = 1) => Map.Of($"siege:{seed}:{level}:{holder}").Fort;

        [Test]
        public void The_same_name_is_always_the_same_city()
        {
            Assert.That(Map.Of("siege:12:2"), Is.SameAs(Map.Of("siege:12:2")));
            Assert.That(Map.Of("siege:12:2").Fort.Gate, Is.EqualTo(City().Gate), "沒寫守方就是北邊的敵軍");
            Assert.That(Enumerable.Range(1, 20).Select(s => Math.Round(City(s).Gate)).Distinct().Count(), Is.GreaterThan(8), "不同的城，城門不在同一個地方");
            Assert.That(new[] { 1, 2, 3 }.Select(l => City(12, l).Top), Is.EqualTo(new[] { 5, 7.5, 10 }));
            foreach (string field in new[] { "plain", "pass:3", "river", "maling" }) Assert.That(Map.Of(field).Fort, Is.Null);
        }

        [Test]
        public void The_city_turns_around_when_we_hold_it()
        {
            Fort theirs = City(), ours = City(holder: 0);
            Assert.That(theirs.Z, Is.EqualTo(-60)); Assert.That(ours.Z, Is.EqualTo(60));
            Assert.That(ours.Gate, Is.EqualTo(-theirs.Gate).Within(1e-9), "同一座城轉半圈");
            Assert.That(ours.Towers.Select(t => -t).OrderBy(t => t), Is.EqualTo(theirs.Towers.OrderBy(t => t)).Within(1e-9));
            Assert.That(theirs.O(0), Is.EqualTo(60), "戰場中央在城外"); Assert.That(ours.O(0), Is.EqualTo(60));
            Assert.That(M.Sin(theirs.Facing), Is.EqualTo(1).Within(1e-6), "牆上的人朝南看"); Assert.That(M.Sin(ours.Facing), Is.EqualTo(-1).Within(1e-6));
        }

        [Test]
        public void Wall_pieces_meet_without_gaps([Range(1, 12)] int seed)
        {
            Fort f = City(seed);
            var all = f.Pieces.OrderBy(p => p.X).ToArray();
            double Half(string k) => k == "gate" ? 10 : k == "tower" ? 5 : 6;
            for (int i = 1; i < all.Length; i++) Assert.That(all[i].X - Half(all[i].Kind), Is.EqualTo(all[i - 1].X + Half(all[i - 1].Kind)).Within(1e-9));
            Assert.That(all[0].X, Is.LessThan(-150)); Assert.That(all[^1].X, Is.GreaterThan(150), "伸到畫面外");
            Assert.That(all.Count(p => p.Kind == "gate"), Is.EqualTo(1));
            Assert.That(f.Towers.Count(t => Math.Abs(t) < Fort.Edge), Is.InRange(5, 7));
        }

        [Test]
        public void Ladders_only_go_up_on_plain_wall([Range(1, 12)] int seed)
        {
            Fort f = City(seed);
            for (double x = -130; x <= 130; x += 1.7)
            {
                double at = f.Hook(x);
                Assert.That(Math.Abs(at - f.Gate), Is.GreaterThan(10 + 1.2), "不架在城樓上");
                Assert.That(f.Towers.Min(t => Math.Abs(t - at)), Is.GreaterThan(5 + 1.2), "不架在敵樓上");
                Assert.That(Math.Abs(at), Is.LessThan(Fort.Edge));
                if (Math.Abs(x) < Fort.Edge - 4) Assert.That(Math.Abs(at - x), Is.LessThan(12), "離要去的地方不遠");
            }
        }

        [Test]
        public void Ramps_climb_from_the_street_to_the_walk([Values(1, 2, 3)] int level, [Values(0, 1)] int holder)
        {
            Fort f = City(5, level, holder);
            Assert.That(f.Ramps, Has.Length.EqualTo(4));
            Assert.That(f.Ramps.Count(r => Math.Abs(r.Path[0].X - f.Gate) < 40), Is.EqualTo(2), "城門兩側各一條");
            foreach (Stair r in f.Ramps)
            {
                Assert.That(r.Ladder, Is.False);
                r.At(0, out double x, out double z, out double h);
                Assert.That(h, Is.EqualTo(0)); Assert.That(f.O(z), Is.EqualTo(-5.5).Within(1e-9));
                r.At(r.Long, out double tx, out double tz, out double th);
                Assert.That(th, Is.EqualTo(f.Top)); Assert.That(f.O(tz), Is.InRange(Fort.WalkIn, 0));
                Assert.That(Math.Abs(tx), Is.LessThan(Fort.Edge));
                Assert.That(r.X, Is.EqualTo(tx));
            }
        }

        /// <summary>走道內側的矮欄只在 wallgap 那一段有缺口，馬道頂的平臺要正對著它（docs/models.md「攻城零件」）。</summary>
        [Test]
        public void Ramps_end_at_a_gap_in_the_inner_rail([Values(1, 2, 3)] int level, [Range(1, 6)] int seed)
        {
            Fort f = Map.Of($"siege:{seed}:{level}").Fort;
            double[] gaps = f.Pieces.Where(p => p.Kind == "wallgap").Select(p => p.X).ToArray();
            Assert.That(gaps, Is.EquivalentTo(f.Ramps.Select(r => r.X)));
            foreach (Stair r in f.Ramps)
            {
                double way = Math.Sign(r.X - r.Path[0].X);
                Assert.That(Math.Abs(r.X - r.Path[0].X), Is.EqualTo(2 * f.Top + 1.5).Within(1e-9), "斜坡一比二，上面再半個平臺");
                Assert.That(way, Is.EqualTo(Math.Sign(r.X - f.Gate)), "往外走上去");
                r.At(2 * f.Top * Math.Sqrt(1.25) + .7, out double x, out _, out double h);
                Assert.That(h, Is.EqualTo(f.Top).Within(1e-9), "平臺是平的"); Assert.That(Math.Abs(r.X - x), Is.LessThan(1));
            }
        }

        [Test]
        public void A_ladder_reaches_over_the_parapet([Values(1, 2, 3)] int level)
        {
            Fort f = City(5, level);
            Stair l = f.Lean(f.Hook(40));
            Assert.That(l.Ladder); Assert.That(l.Lanes, Is.EqualTo(2));
            l.At(0, out _, out double z, out double h);
            Assert.That(f.O(z), Is.GreaterThan(7)); Assert.That(h, Is.EqualTo(0));
            double top = 0;
            for (double s = 0; s <= l.Long; s += .1) { l.At(s, out _, out double az, out double ah); top = Math.Max(top, ah); if (f.O(az) < 3 && f.O(az) > 2.5) Assert.That(ah, Is.GreaterThan(f.Top + .9), "從女牆上面翻過去"); }
            Assert.That(top, Is.InRange(f.Top + 1.2, f.Top + 1.9));
            l.At(l.Long, out _, out double tz, out double th);
            Assert.That(th, Is.EqualTo(f.Top)); Assert.That(f.O(tz), Is.InRange(0, Fort.WalkOut - .4), "落在走道上");
        }

        [Test]
        public void The_wall_stops_people_on_the_ground([Values(0, 1)] int holder)
        {
            Fort f = City(7, 2, holder);
            bool Through(double x, bool shut)
            {
                double z = f.ZOf(20);
                for (int i = 0; i < 400; i++) { z -= .12 * f.Out; f.Clear(ref x, ref z, .45, shut); }
                return f.O(z) < 0;
            }
            for (double x = -120; x <= 120; x += 2.3)
            {
                bool door = Math.Abs(x - f.Gate) < Fort.Door;
                Assert.That(Through(x, false), Is.EqualTo(door), $"x = {x}");
                Assert.That(Through(x, true), Is.False, "門關著");
            }
        }

        [Test]
        public void Houses_leave_a_street_and_a_square()
        {
            Fort f = City(9);
            for (double x = -Fort.Edge; x <= Fort.Edge; x += 4)
                for (double o = -Fort.Rear; o <= -8; o += 4)
                {
                    double px = x, pz = f.ZOf(o);
                    f.Clear(ref px, ref pz, .45, false);
                    double q = f.O(pz);
                    bool open = q > -(Fort.Half + Fort.Street) || Math.Abs(px) < Fort.Plaza;
                    Assert.That(open, $"({x}, {o}) 被推到 ({px}, {q})，還在房子裡");
                    if (Math.Abs(x) < Fort.Plaza - 1) Assert.That(M.Hyp(px - x, q - o), Is.LessThan(1e-6), "廣場上不擋路");
                }
            double fx = f.FlagX, fz = f.FlagZ;
            f.Clear(ref fx, ref fz, 9, false);
            Assert.That(fx, Is.EqualTo(f.FlagX)); Assert.That(f.O(fz), Is.InRange(-90, -50));
        }

        [Test]
        public void The_ground_is_flat_where_the_city_stands([Values(1, 8, 33)] int seed)
        {
            Map m = Map.Of($"siege:{seed}:3");
            for (double x = -124; x <= 124; x += 7)
                for (double o = -110; o <= 12; o += 3.5) Assert.That(Math.Abs(m.Height(x, m.Fort.ZOf(o))), Is.LessThan(.02), "零件照平地做");
            Assert.That(m.Woods, Is.Not.Null); Assert.That(m.Text, Is.Not.Empty);
            foreach (Grove g in m.Woods) Assert.That(m.Fort.O(g.Z) - g.Rz, Is.GreaterThan(24), "樹不長在城牆邊");
            foreach (Rock r in m.Rocks) Assert.That(m.Fort.O(r.Z), Is.GreaterThan(30));
        }
    }
}
