using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>玩家在攻城戰裡點城牆、城門、全軍出擊。</summary>
    public class SiegeOrderTests
    {
        private static Battle City(int holder = 1, int rams = 1, int ladders = 2)
        {
            var pick = new Dictionary<string, int> { ["ji"] = 2, ["dao"] = 2, ["nu"] = 2, ["qi"] = 1 };
            var w = new Battle(Army.Siege("wei", "chu", $"siege:12:2:{holder}", 1800, pick, pick, rams, ladders), new Dice(5).Next);
            foreach (Unit u in w.Units) u.Cmd = false;
            return w;
        }

        [Test]
        public void The_computer_brings_mostly_infantry_to_a_siege([Values(600, 800, 1000, 1800)] int budget)
        {
            foreach (string id in States.Order)
                for (int seed = 1; seed < 25; seed++)
                {
                    Dictionary<string, int> p = Army.SiegePicks(id, budget, new Dice(seed).Next);
                    Assert.That(Army.CostOf(p), Is.LessThanOrEqualTo(budget).And.GreaterThan(budget * .7), id);
                    Assert.That(p.Values.Sum(), Is.LessThanOrEqualTo(Army.MaxUnits));
                    Assert.That(p.Sum(e => Units.Types[e.Key].Cav ? Army.CostOf(e.Key) * e.Value : 0), Is.LessThanOrEqualTo(Army.CostOf(p) * .4), id);
                }
        }

        private static List<Unit> Ours(Battle w, Func<Unit, bool> which) => w.Units.Where(u => u.Side == 0 && which(u)).ToList();

        [Test]
        public void Surface_is_the_wall_top_over_the_wall_and_the_ground_elsewhere([Values(0, 1)] int holder)
        {
            Map m = Map.Of($"siege:12:2:{holder}");
            Fort f = m.Fort;
            Assert.That(m.Surface(60, f.ZOf(0)), Is.EqualTo(f.Top));
            Assert.That(m.Surface(f.Towers[0], f.ZOf(6)), Is.EqualTo(f.Top), "敵樓");
            Assert.That(m.Surface(60, f.ZOf(20)), Is.EqualTo(m.Height(60, f.ZOf(20))));
            foreach (Stair r in f.Ramps)
            {
                r.At(r.Long * .3, out double x, out double z, out double h);
                Assert.That(m.Surface(x, z), Is.EqualTo(h).Within(.3), "馬道");
            }
        }

        [Test]
        public void A_click_on_the_face_of_the_wall_hits_the_wall()
        {
            Map m = Map.Of("siege:12:2:1");
            Fort f = m.Fort;
            double z = f.ZOf(60);
            foreach (double at in new[] { f.Towers[1], f.Towers[1] + 13 })
            {
                Assert.That(CameraRig.Ground(m, at, 20, z, 0, -.28, -f.Out, out double wx, out double wz));
                Assert.That(f.Deck(wx, wz), Is.Not.Null, $"x {at:F0}");
            }
            Assert.That(CameraRig.Ground(m, f.Gate, 20, z, 0, -.33, -f.Out, out double x, out double hit));
            Assert.That(f.AtGate(x, hit), "城門");
        }

        [Test]
        public void Clicking_the_wall_sends_the_infantry_up_side_by_side()
        {
            Battle w = City();
            List<Unit> us = Ours(w, u => u.General == null);
            Orders.Move(w, us, 60, w.Fort.ZOf(1), false);
            List<Unit> foot = us.Where(u => !u.T.Cav).ToList();
            foreach (Unit u in foot) Assert.That(w.Fort.At(u.Goal.Value.X, u.Goal.Value.Z), Is.EqualTo(Ward.Wall), u.Name);
            double[] at = foot.Select(u => u.Goal.Value.X).OrderBy(v => v).ToArray();
            for (int i = 1; i < at.Length; i++) Assert.That(at[i] - at[i - 1], Is.GreaterThan(8));
            foreach (Unit u in us.Where(u => u.T.Cav)) Assert.That(w.Fort.At(u.Goal.Value.X, u.Goal.Value.Z), Is.EqualTo(Ward.Out), "馬不上牆");
        }

        [Test]
        public void Clicking_the_gate_sends_only_the_ram_and_the_rest_wait_behind()
        {
            Battle w = City();
            List<Unit> us = Ours(w, u => true);
            Orders.Move(w, us, w.Fort.Gate, w.Fort.ZOf(Fort.Block), false);
            Assert.That(us.Count(u => u.Breach), Is.EqualTo(1));
            Assert.That(us.Single(u => u.Breach).Engine.Ram, "推衝車的那隊");
            foreach (Unit u in us.Where(u => !u.Breach)) Assert.That(w.Fort.O(u.Goal.Value.Z), Is.GreaterThan(30), u.Name);
        }

        [Test]
        public void All_out_uses_the_ram_and_every_ladder_and_keeps_shooters_outside()
        {
            Battle w = City();
            Orders.AllOut(w);
            List<Unit> us = Ours(w, u => true);
            Assert.That(us.Count(u => u.Breach), Is.EqualTo(1));
            foreach (Unit u in us.Where(u => u.Engine != null && !u.Engine.Ram)) Assert.That(w.Fort.At(u.Goal.Value.X, u.Goal.Value.Z), Is.EqualTo(Ward.Wall), u.Name);
            foreach (Unit u in us.Where(u => u.T.Archer)) Assert.That(w.Fort.O(u.Goal.Value.Z), Is.GreaterThan(40), u.Name);
            Assert.That(us.Single(u => u.General != null).Goal, Is.Null, "主將留在後面");
            double top = 0;
            while (w.T < 200 && w.Won == null && top < 10) { w.Step(); w.Events.Clear(); top = us.Sum(u => u.Men.Count(m => m.Up)); }
            Assert.That(top, Is.GreaterThanOrEqualTo(10), "有人登上城牆");
        }

        [Test]
        public void A_line_drawn_on_the_wall_stays_on_the_wall()
        {
            Battle w = City(0);
            List<Unit> us = Ours(w, u => !u.T.Cav);
            List<LineSlot> plan = Orders.Line(us, 30, w.Fort.ZOf(0), 110, w.Fort.ZOf(.5));
            Orders.Snap(w, plan);
            foreach (LineSlot o in plan) Assert.That(w.Fort.At(o.X, o.Z), Is.EqualTo(Ward.Wall), o.U.Name);
        }
    }
}
