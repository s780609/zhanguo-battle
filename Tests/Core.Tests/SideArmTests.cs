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

        /// <summary>進攻時停下來齊射一輪就衝，不站在原地等第二支箭裝好，讓友軍先單獨接戰。</summary>
        [Test]
        public void On_the_attack_they_halt_for_one_volley_only()
        {
            Battle w = Set(58, out Unit u, out Unit f);
            w.OrderAttack(u, f);
            double halted = 0;
            int men = u.Men.Count;
            while (u.Dist(f) > Pace.Drop && w.T < 40)
            {
                double x = u.X, z = u.Z;
                Run(w, Pace.Dt);
                if (M.Hyp(u.X - x, u.Z - z) < .5 * Pace.Dt) halted += Pace.Dt;
            }
            Assert.That(w.Shots, Is.InRange(men * .6, men * 1.15), "一人一箭");
            Assert.That(halted, Is.LessThan(4), "停下來的秒數");
        }

        /// <summary>射完馬上往前衝：收起弩就能揮戈，不必等走路時停下來的裝填跑完。</summary>
        [Test]
        public void Swapping_to_the_halberd_does_not_wait_for_the_reload()
        {
            Battle w = Quiet(3, new System.Collections.Generic.Dictionary<string, int> { ["wuzu"] = 1, ["dao"] = 1 });
            Unit u = Of(w, "wuzu"), f = Of(w, "ji", 1);
            Drill.Face(w, u, f, 34);
            u.Fire = true;
            Run(w, 1.5);
            Assert.That(u.Men.Count(m => m.Reload > 0), Is.GreaterThan(u.Men.Count / 3), "先要射過一輪");
            w.OrderAttack(u, f, true);
            int fought = 0;
            Run(w, 14, () =>
            {
                foreach (Man m in u.Men)
                    if (m.Foe != null) { fought++; Assert.That(m.Cd, Is.LessThan(Pace.Swing * 1.7), "碰上敵人了還在等弩裝填"); }
            });
            Assert.That(fought, Is.GreaterThan(100));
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
            Assert.That(w.Shots, Is.InRange(u.N0 * .6, u.N0 * 1.15), "敵人站著不動也只齊射一輪");
            Assert.That(stop, Is.InRange(.3, 4));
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
