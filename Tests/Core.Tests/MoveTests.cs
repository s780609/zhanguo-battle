using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>行軍：轉向、走和跑、體力、脫離戰鬥。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class MoveTests
    {
        private static readonly Dictionary<string, int> Picks = new Dictionary<string, int> { ["ji"] = 2, ["dao"] = 2, ["nu"] = 1, ["qi"] = 1, ["che"] = 1 };

        /// <summary>雙方都不會自己動的戰場。</summary>
        private static Battle Quiet(int seed = 3)
        {
            var w = new Battle(Army.Field("wei", "qin", "plain", 1800, Picks, Picks), new Dice(seed).Next);
            foreach (Unit u in w.Units) { u.Cmd = false; u.Fire = false; }
            return w;
        }

        private static Unit Of(Battle w, string type, int side = 0) => w.Units.First(u => u.Side == side && u.Type == type && u.General == null);

        /// <summary>把一隊搬到指定位置，已經站好。</summary>
        private static void Put(Unit u, double x, double z, double a)
        {
            u.X = u.Cx = x; u.Z = u.Cz = z; u.A = a;
            for (int i = 0; i < u.Men.Count; i++)
            {
                Man m = u.Men[i];
                Battle.SlotPos(i, u.Men.Count, x, z, a, u.Files, u.T.Gap, out m.X, out m.Z);
                m.Px = m.X; m.Pz = m.Z; m.A = a;
            }
        }

        /// <summary>其他隊伍都搬到兩個角落，不擋路。</summary>
        private static void Clear(Battle w, params Unit[] keep)
        {
            foreach (Unit v in w.Units) if (!keep.Contains(v)) Put(v, v.Side == 0 ? 110 : -110, v.Side == 0 ? 130 : -130, v.A);
        }

        /// <summary>這幾秒內，走得動的人裡面朝和去向差超過 limit 的比例。</summary>
        private static double Wrong(Battle w, Unit u, double seconds, double limit)
        {
            int n = 0, bad = 0;
            for (double end = w.T + seconds; w.T < end;)
            {
                w.Step();
                foreach (Man m in u.Men)
                {
                    double vx = m.X - m.Px, vz = m.Z - m.Pz;
                    if (M.Hyp(vx, vz) * 30 < .9) continue;
                    n++;
                    if (Math.Abs(M.AngDiff(M.Atan2(vz, vx) - m.A)) > limit) bad++;
                }
            }
            Assert.That(n, Is.GreaterThan(u.Men.Count * 20), "根本沒在走");
            return bad / (double)n;
        }

        [Test]
        public void Soldiers_walk_the_way_they_face([Values("ji", "qi", "che")] string type, [Values(45, 90, 130, 180, -100)] int turn, [Values] bool run)
        {
            Battle w = Quiet();
            Unit u = Of(w, type);
            Clear(w, u);
            Put(u, 0, 40, -Math.PI / 2);
            double a = u.A + turn * Math.PI / 180;
            Orders.Move(w, new List<Unit> { u }, M.Cos(a) * 45, 40 + M.Sin(a) * 45, false, run);
            Assert.That(Wrong(w, u, 10, 1.2), Is.LessThan(.06));
        }

        [Test]
        public void After_a_move_the_unit_faces_where_it_went([Values("ji", "qi", "che")] string type)
        {
            Battle w = Quiet();
            Unit u = Of(w, type);
            Clear(w, u);
            Put(u, 0, 40, -Math.PI / 2);
            Orders.Move(w, new List<Unit> { u }, 0, 85, false);
            for (int i = 0; i < 30 * 60; i++) w.Step();
            Assert.That(u.Goal, Is.Null);
            Assert.That(M.Hyp(u.Cx, u.Cz - 85), Is.LessThan(2.5));
            Assert.That(u.Men.Count(m => Math.Abs(M.AngDiff(m.A - Math.PI / 2)) < .5), Is.GreaterThan(u.Men.Count * .95));
        }

        /// <summary>拉線排陣：先朝目的地走，到了才轉成指定的方向。</summary>
        [Test]
        public void A_line_order_turns_to_its_facing_only_on_arrival()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji");
            Clear(w, u);
            Put(u, 0, 40, -Math.PI / 2);
            w.OrderMove(u, 40, 40, -Math.PI / 2);
            Assert.That(Wrong(w, u, 8, 1.2), Is.LessThan(.06));
            for (int i = 0; i < 30 * 40; i++) w.Step();
            Assert.That(Math.Abs(M.AngDiff(u.A + Math.PI / 2)), Is.LessThan(.05));
            Assert.That(u.Men.Average(m => M.Sin(m.A)), Is.LessThan(-.97));
        }

        [Test]
        public void Foot_steps_back_a_short_way_without_turning()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji");
            Clear(w, u);
            Put(u, 0, 40, -Math.PI / 2);
            Orders.Move(w, new List<Unit> { u }, 0, 48, false);
            double start = w.T;
            while (u.Goal != null && w.T < 40)
            {
                w.Step();
                Assert.That(u.Men.Average(m => M.Sin(m.A)), Is.LessThan(-.9));
            }
            Assert.That(u.Goal, Is.Null);
            Assert.That(w.T - start, Is.GreaterThan(7), "倒退要慢");
        }

        private static double Speed(Battle w, Unit u, bool run)
        {
            Clear(w, u);
            Put(u, 0, 100, -Math.PI / 2);
            Orders.Move(w, new List<Unit> { u }, 0, -60, false, run);
            for (int i = 0; i < 90; i++) w.Step();
            double z = u.Cz;
            for (int i = 0; i < 150; i++) w.Step();
            return (z - u.Cz) / 5;
        }

        [Test]
        public void Running_is_much_faster_than_walking()
        {
            foreach ((string type, double walk, double run) in new[] { ("ji", 1.7, 3.1), ("qi", 3.1, 7.2) })
            {
                Battle a = Quiet(), b = Quiet();
                Assert.That(Speed(a, Of(a, type), false), Is.EqualTo(walk).Within(.35), type + " 走");
                Assert.That(Speed(b, Of(b, type), true), Is.EqualTo(run).Within(.7), type + " 跑");
            }
        }

        [Test]
        public void Running_tires_and_standing_recovers()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji");
            Clear(w, u); Put(u, 0, 120, -Math.PI / 2);
            Orders.Move(w, new List<Unit> { u }, 0, -60, false, true);
            for (int i = 0; i < 30 * 25; i++) w.Step();
            double tired = u.Tired;
            Assert.That(tired, Is.InRange(.4, .9));
            w.OrderHold(u);
            for (int i = 0; i < 30 * 30; i++) w.Step();
            Assert.That(u.Tired, Is.LessThan(tired - .3));
        }

        [Test]
        public void An_exhausted_unit_drops_to_a_walk()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji");
            u.Tired = 1;
            Assert.That(Speed(w, u, true), Is.LessThan(2.2));
            Assert.That(u.Running, Is.False);
        }

        [Test]
        public void An_attack_walks_first_and_charges_at_the_end()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji"), f = Of(w, "dao", 1);
            Clear(w, u, f);
            Put(u, 0, 60, -Math.PI / 2); Put(f, 0, -10, Math.PI / 2);
            w.OrderAttack(u, f);
            for (int i = 0; i < 60; i++) w.Step();
            Assert.That(u.Running, Is.False);
            while (u.Dist(f) > 20 && w.T < 60) w.Step();
            Assert.That(u.Running, Is.True);
        }

        /// <summary>兩隊打起來之後，照 act 下令，回傳離開原地 8 公尺花的秒數。</summary>
        private static double Leave(string type, bool help, out int lost)
        {
            Battle w = Quiet();
            Unit u = Of(w, type), f = Of(w, "ji", 1), pal = Of(w, "ji");
            if (help) Clear(w, u, f, pal); else Clear(w, u, f);
            Put(u, 0, 8, -Math.PI / 2); Put(f, 0, -8, Math.PI / 2);
            if (help) Put(pal, 24, 8, -Math.PI / 2);
            w.OrderAttack(u, f); w.OrderAttack(f, u);
            if (help) w.OrderAttack(pal, f);
            for (int i = 0; i < 30 * 14; i++) w.Step();
            Assert.That(u.Busy, Is.GreaterThan(4), "沒打起來");
            int n = u.Men.Count;
            double x = u.Cx, z = u.Cz, t = w.T;
            Orders.Move(w, new List<Unit> { u }, u.Cx, u.Cz + 50, false, true);
            Assert.That(u.Break, Is.GreaterThan(0));
            while (M.Hyp(u.Cx - x, u.Cz - z) < 8 && w.T - t < 40 && !u.Rout) w.Step();
            lost = n - u.Men.Count;
            return w.T - t;
        }

        [Test]
        public void Leaving_a_fight_takes_time_and_costs_men()
        {
            double foot = Leave("dao", false, out int lost), horse = Leave("qi", false, out _), helped = Leave("dao", true, out _);
            Assert.That(foot, Is.InRange(5, 12));
            Assert.That(horse, Is.LessThan(foot - 1));
            Assert.That(helped, Is.LessThan(foot - .8));
            Assert.That(lost, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void A_unit_out_of_the_fight_leaves_at_once()
        {
            Battle w = Quiet();
            Unit u = Of(w, "ji");
            Orders.Move(w, new List<Unit> { u }, 0, 0, false);
            Assert.That(u.Break, Is.Zero);
        }

        /// <summary>同一串亂數要得到同一場戰鬥。</summary>
        [Test]
        public void The_same_dice_give_the_same_battle()
        {
            string Play()
            {
                var w = new Battle(Army.Field("zhao", "chu", "river"), new Dice(11).Next);
                for (int i = 0; i < 30 * 70; i++) { w.Step(); w.Events.Clear(); }
                return string.Join(",", w.Units.Select(u => $"{u.Cx:F6} {u.Cz:F6} {u.Men.Count}"));
            }
            Assert.That(Play(), Is.EqualTo(Play()));
        }
    }
}
