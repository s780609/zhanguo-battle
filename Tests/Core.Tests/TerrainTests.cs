using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>地形加成：居高的弓弩射得遠、步兵打得準推得動，車騎往下衝更猛；往上爬又慢又累。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class TerrainTests
    {
        /// <summary>往南越來越高的斜坡，每公尺升 k 公尺。</summary>
        private static Func<double, double, double> Ramp(double k) => (x, z) => z * k;

        /// <summary>南半邊是高 h 的台地，離中線三十公尺的地方已經到頂。</summary>
        private static Func<double, double, double> Mesa(double h) => (x, z) => h * M.Smooth(0, 30, z);

        [Test]
        public void High_ground_shoots_farther_and_low_ground_shorter()
        {
            foreach (string t in new[] { "nu", "jinnu", "qishe", "wuzu" })
            {
                UnitType u = Units.Types[t];
                Assert.That(Battle.Reach(u, 0), Is.EqualTo(u.Range));
                Assert.That(Battle.Reach(u, 8), Is.InRange(u.Range * 1.18, u.Range * 1.3), t);
                Assert.That(Battle.Reach(u, -8), Is.InRange(u.Range * .8, u.Range * .92), t);
                Assert.That(Battle.Reach(u, 100), Is.LessThan(u.Range * 1.36), "再高也有個限度");
                Assert.That(Battle.Reach(u, -100), Is.GreaterThan(u.Range * .79));
            }
        }

        /// <summary>同樣的距離，從台地上射得到，從平地和從台地下往上射不到。</summary>
        [TestCase(8, true), TestCase(0, false), TestCase(-8, false)]
        public void Crossbows_on_a_hill_outrange_the_ones_below(double high, bool shot)
        {
            Battle w = Quiet(5, land: Mesa(high));
            Unit nu = Of(w, "nu"), foe = Of(w, "ji", 1);
            Face(w, nu, foe, nu.T.Range * 1.12);
            nu.Fire = true;
            int before = nu.Ammo;
            Run(w, 12);
            Assert.That(nu.Ammo < before, Is.EqualTo(shot));
        }

        [Test]
        public void Bolts_from_above_hit_harder()
        {
            double Hurt(double high)
            {
                double all = 0;
                foreach (int seed in new[] { 1, 2, 3, 4 })
                {
                    Battle w = Quiet(seed, land: Mesa(high));
                    Unit nu = Of(w, "nu"), foe = Of(w, "ji", 1);
                    Face(w, nu, foe, 60);
                    nu.Fire = true;
                    Run(w, 22);
                    all += foe.N0 * foe.T.Hp - foe.Men.Sum(m => m.Hp);
                }
                return all;
            }
            double flat = Hurt(0);
            Assert.That(Hurt(9), Is.GreaterThan(flat * 1.06));
            Assert.That(Hurt(-9), Is.LessThan(flat * .97));
        }

        /// <summary>射程圈照實際的高低畫：往下坡的那一邊伸出去，往上坡的那一邊縮回來。</summary>
        [Test]
        public void The_ring_bulges_downhill()
        {
            Battle w = Quiet(5, land: Ramp(.1));
            Unit nu = Of(w, "nu");
            Put(nu, 0, 0, -Math.PI / 2);
            RangeRing.Circle c = RangeRing.Around(w, nu);
            double down = c.Far(-Math.PI / 2), up = c.Far(Math.PI / 2), flat = c.Far(0);
            Assert.That(flat, Is.EqualTo(nu.T.Range).Within(.5));
            Assert.That(down, Is.GreaterThan(flat * 1.15));
            Assert.That(up, Is.LessThan(flat * .92));
            foreach (double a in new[] { -1.5, -.6, .3, 1.5 })
            {
                double x = M.Cos(a) * c.Far(a), z = M.Sin(a) * c.Far(a);
                Assert.That(Battle.Reach(nu.T, w.Map.Height(0, 0) - w.Map.Height(x, z)), Is.EqualTo(c.Far(a)).Within(1), "圈上的點剛好是射程");
            }
        }

        private static double Duel(string a, string b, Func<double, double, double> land, int seeds, double gap, double seconds, bool run = false)
        {
            double all = 0;
            for (int seed = 1; seed <= seeds; seed++)
            {
                Battle w = Quiet(seed, land: land);
                Unit u = Of(w, a), v = w.Units.First(k => k.Side == 1 && k.Type == b && k.General == null);
                Face(w, u, v, gap);
                w.OrderAttack(u, v, run);
                if (!run) w.OrderAttack(v, u);
                Run(w, seconds);
                all += v.Men.Sum(m => m.Hp) / (v.N0 * v.T.Hp) - u.Men.Sum(m => m.Hp) / (u.N0 * u.T.Hp);
            }
            return -all / seeds;      // 正的是 u 佔上風
        }

        [Test]
        public void Infantry_uphill_of_the_enemy_wins_the_push()
        {
            double up = Duel("ji", "ji", Ramp(.2), 4, 24, 70), down = Duel("ji", "ji", Ramp(-.2), 4, 24, 70);
            Assert.That(up, Is.GreaterThan(.1), "站在上坡");
            Assert.That(down, Is.LessThan(-.1), "站在下坡");
        }

        [TestCase("qi"), TestCase("che")]
        public void A_charge_downhill_hits_harder_than_one_uphill(string horse)
        {
            double down = Duel(horse, "dao", Ramp(.18), 4, 70, 15, true), flat = Duel(horse, "dao", Ramp(0), 4, 70, 15, true), up = Duel(horse, "dao", Ramp(-.18), 4, 70, 15, true);
            Assert.That(down, Is.GreaterThan(flat + .02));
            Assert.That(up, Is.LessThan(flat - .02));
        }

        [TestCase("ji"), TestCase("qi")]
        public void Running_uphill_is_slower_and_more_tiring(string type)
        {
            (double Far, double Tired) Go(double k)
            {
                Battle w = Quiet(3, land: Ramp(k));
                Unit u = Of(w, type);
                Clear(w, u);
                Put(u, 0, 60, -Math.PI / 2);
                w.OrderMove(u, 0, -140, null, 0, false, true);
                Run(w, 12);
                return (60 - u.Cz, u.Tired);
            }
            var flat = Go(0); var up = Go(-.2); var down = Go(.2);
            Assert.That(up.Far, Is.LessThan(flat.Far * .92));
            Assert.That(down.Far, Is.GreaterThan(flat.Far * 1.04));
            Assert.That(up.Tired, Is.GreaterThan(flat.Tired * 1.2));
            Assert.That(down.Tired, Is.LessThan(flat.Tired * .95));
        }

        /// <summary>部隊牌上的說明：現在佔了什麼便宜、吃了什麼虧。</summary>
        [Test]
        public void The_card_says_who_has_the_high_ground()
        {
            Battle w = Quiet(5, land: Mesa(8));
            Unit nu = Of(w, "nu"), foe = Of(w, "ji", 1);
            Face(w, nu, foe, 70);
            Run(w, .1);
            Assert.That(w.Footing(nu, foe), Is.EqualTo(Footing.High));
            Assert.That(w.Footing(foe, nu), Is.EqualTo(Footing.Low));
            Assert.That(w.Terrain(nu, foe), Does.Contain("居高 8 公尺").And.Contain("射程加 24%"));
            Assert.That(w.Terrain(foe, nu), Does.Contain("仰攻 8 公尺"));
            Battle flat = Quiet(5, land: Mesa(0));
            Assert.That(flat.Footing(Of(flat, "nu"), Of(flat, "ji", 1)), Is.EqualTo(Footing.Level));
            Assert.That(flat.Terrain(Of(flat, "nu"), Of(flat, "ji", 1)), Is.Null);
        }

        /// <summary>電腦的弩兵會往旁邊的小丘上站，平地就不挪。</summary>
        [Test]
        public void The_enemy_puts_his_crossbows_on_the_hill()
        {
            Map Land(double h) => new Map { Id = "plain", Key = "丘", Woods = new Grove[0], Track = _ => 1e4, Height = (x, z) => h * (1 - M.Smooth(0, 30, M.Hyp(x - 24, z))) };
            Assert.That(Battle.Perch(Land(7), 0, 0).X, Is.GreaterThan(14));
            Assert.That(Battle.Perch(Land(0), 0, 0), Is.EqualTo((0.0, 0.0)));
            Assert.That(Battle.Perch(Land(7), 90, 0).X, Is.EqualTo(90), "太遠就不去");
        }

        /// <summary>隨機地圖的小丘要高到看得出來、用得上：至少比四周高六公尺。</summary>
        [Test]
        public void Hills_are_high_enough_to_matter()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                Map m = Map.Of("plain:" + seed);
                double top = -9, low = 99;
                for (double x = -200; x <= 200; x += 8) for (double z = -200; z <= 200; z += 8) { double h = m.Height(x, z); top = Math.Max(top, h); low = Math.Min(low, h); }
                Assert.That(top - low, Is.GreaterThan(8), m.Key);
            }
        }
    }
}
