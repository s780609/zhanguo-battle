using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>武卒帶的弩：接戰前先射一兩輪，貼上來就換戈。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class SideArmTests
    {
        private static Battle Set(double gap, out Unit u, out Unit f, string foe = "ji")
        {
            Battle w = Quiet(3, new System.Collections.Generic.Dictionary<string, int> { ["wuzu"] = 1, ["dao"] = 1 });
            u = Of(w, "wuzu"); f = Of(w, foe, 1);
            Face(w, u, f, gap);
            u.Fire = true;
            return w;
        }

        [Test]
        public void They_carry_two_bolts_each_and_still_count_as_infantry()
        {
            Battle w = Set(60, out Unit u, out _);
            Assert.That(u.Ammo, Is.EqualTo(2 * u.N0));
            Assert.That(Orders.Shooter(u), Is.False);
            Assert.That(u.T.Range, Is.LessThan(Units.Types["nu"].Range * .65));
            Run(w, 12);
            Assert.That(w.Shots, Is.EqualTo(0), "六十公尺外射不到");
        }

        [Test]
        public void They_shoot_a_closing_enemy_then_fight_hand_to_hand()
        {
            Battle w = Set(75, out Unit u, out Unit f);
            w.OrderAttack(f, u);
            int before = 0;
            while (u.Touch == 0 && w.T < 60) { w.Step(); before = w.Shots; }
            Assert.That(before, Is.InRange(40, 2 * u.N0));
            Run(w, 25);
            Assert.That(w.Shots, Is.LessThan(before + 8), "近身就不再放箭");
            Assert.That(u.Busy, Is.GreaterThan(8));
        }

        [Test]
        public void An_attack_stops_to_shoot_and_then_closes_in()
        {
            Battle w = Set(75, out Unit u, out Unit f);
            w.OrderHold(f);
            w.OrderAttack(u, f);
            double stop = 0, z = u.Cz;
            int touch = 0;
            Run(w, 60, () => { if (Math.Abs(u.Cz - z) < .004 && u.Touch == 0) stop += 1 / 30.0; z = u.Cz; touch = Math.Max(touch, u.Touch); });
            Assert.That(w.Shots, Is.GreaterThan(u.N0));
            Assert.That(stop, Is.GreaterThan(5));
            Assert.That(touch, Is.GreaterThan(7), "射完要上去打");
        }

        [Test]
        public void A_running_attack_skips_the_volley()
        {
            Battle w = Set(75, out Unit u, out Unit f);
            w.OrderHold(f);
            w.OrderAttack(u, f, true);
            while (u.Touch == 0 && w.T < 60) w.Step();
            Assert.That(w.T, Is.LessThan(26));
            Assert.That(w.Shots, Is.EqualTo(0));
        }

        [Test]
        public void The_crossbow_is_raised_to_shoot_and_put_away_in_melee()
        {
            Battle w = Set(70, out Unit u, out Unit f);
            w.OrderAttack(f, u);
            var g = new Figure(u.Men[5]);
            float low = 0, high = 0;
            while (w.T < 45) { w.Step(); g.Update(1, 1 / 30.0, w.T); if (u.Touch == 0) low = Math.Min(low, g.Ready); else high = Math.Max(high, g.Ready); }
            Assert.That(low, Is.LessThan(-.9f), "負的是端弩瞄準");
            Assert.That(high, Is.GreaterThan(.9f), "正的是持戈戒備");
        }

        [Test]
        public void The_model_has_a_separate_crossbow()
        {
            MeshData m = ModelFile.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "wuzu.bytes")))[0][0];
            Assert.That(m.Part.Count(p => p == Part.Crossbow), Is.GreaterThan(200));
        }
    }
}
