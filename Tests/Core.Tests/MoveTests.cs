using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using static Zhanguo.Tests.Drill;

namespace Zhanguo.Tests
{
    /// <summary>行軍：轉向、走和跑、體力、脫離戰鬥。</summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class MoveTests
    {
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

        private struct Exit { public double Turn, Far, Step; public int Lost, Hits; }

        /// <summary>
        /// 兩隊打得正熱時下令後撤。Turn：幾秒後才轉身走；Far：離開原地 8 公尺花幾秒；Step：還沒轉身時每秒退幾公尺；Hits：退的時候挨了幾下。
        /// chase：敵人追上來，不然敵人也往回退。
        /// </summary>
        private static Exit Leave(string type, bool help = false, bool chase = true, int seed = 1)
        {
            Battle w = Quiet(seed);
            Unit u = Of(w, type), f = Of(w, "ji", 1), pal = Of(w, "ji");
            if (help) Clear(w, u, f, pal); else Clear(w, u, f);
            Put(u, 0, 8, -Math.PI / 2); Put(f, 0, -8, Math.PI / 2);
            if (help) Put(pal, 24, 8, -Math.PI / 2);
            w.OrderAttack(u, f); w.OrderAttack(f, u);
            if (help) w.OrderAttack(pal, f);
            for (int i = 0; i < 30 * 14 || i < 30 * 25 && u.Busy <= 4; i++) w.Step();      // 有對手的人數一直在變，等到打得正熱才下令
            Assert.That(u.Busy, Is.GreaterThan(4), "沒打起來");
            if (!chase) w.OrderMove(f, f.Cx, f.Cz - 40);
            int n = u.Men.Count;
            double x = u.Cx, z = u.Cz, t = w.T;
            var e = new Exit();
            Orders.Move(w, new List<Unit> { u }, u.Cx, u.Cz + 50, false, true);
            Assert.That(u.Break, Is.GreaterThan(0));
            while (w.T - t < 60 && !u.Rout && (e.Far == 0 || e.Turn == 0))
            {
                bool was = u.Break > 0;
                w.Events.Clear(); w.Step();
                if (u.Break > 0) e.Hits += w.Events.Count(v => (v.Kind == EventKind.Hit || v.Kind == EventKind.Parry) && u.Men.Any(m => Math.Abs(m.X - v.X) + Math.Abs(m.Z - v.Z) < .3));
                double off = M.Hyp(u.Cx - x, u.Cz - z);
                if (was && u.Break <= 0) { e.Turn = w.T - t; e.Step = off / e.Turn; }
                if (off >= 8 && e.Far == 0) e.Far = w.T - t;
            }
            if (e.Far == 0) e.Far = 60;
            e.Lost = n - u.Men.Count;
            TestContext.WriteLine($"{type} 友軍{(help ? "在旁" : "不在")} 敵人{(chase ? "追" : "不追")}：{e.Turn:0.0} 秒後轉身，每秒退 {e.Step:0.00} 公尺，{e.Far:0.0} 秒離開 8 公尺，挨 {e.Hits} 下，陣亡 {e.Lost}");
            return e;
        }

        /// <summary>交戰中不能說走就走：先面向敵人邊擋邊退，慢慢拉開才轉身；退的時候會挨打。</summary>
        [Test]
        public void Leaving_a_fight_is_slow_and_costly()
        {
            Exit foot = Leave("dao"), horse = Leave("qi");
            Assert.That(foot.Turn, Is.InRange(9, 20));
            Assert.That(foot.Step, Is.InRange(.3, .9), "倒退著走，走不快");
            Assert.That(foot.Hits, Is.GreaterThan(8), "退的時候敵人還在打");
            Assert.That(horse.Turn, Is.InRange(5, foot.Turn - 1), "騎馬走得快一些，但也不是馬上");
        }

        /// <summary>有友軍在旁邊纏住敵人會快一點，但不會變成馬上走。</summary>
        [Test]
        public void A_friend_nearby_helps_but_not_much()
        {
            double alone = Leave("dao").Turn, helped = Leave("dao", help: true).Turn;
            Assert.That(helped, Is.InRange(6, alone));
        }

        /// <summary>敵人緊追不放就退得更久；敵人也退開的話，拉開了就能走，不會乾耗。</summary>
        [Test]
        public void It_ends_when_the_enemy_lets_go()
        {
            double chased = Leave("dao").Turn, free = Leave("dao", chase: false).Turn;
            Assert.That(free, Is.InRange(7, 11));
            Assert.That(chased, Is.GreaterThan(free + 1));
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
