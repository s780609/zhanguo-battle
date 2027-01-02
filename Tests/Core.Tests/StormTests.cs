using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>攻城的規則：上牆、撞門、敵樓、勝負。兩邊都不會自己動，下什麼令做什麼。</summary>
    public class StormTests
    {
        private static readonly Dictionary<string, int> Full = new Dictionary<string, int> { ["ji"] = 2, ["dao"] = 2, ["nu"] = 1, ["qi"] = 1 };
        private static readonly Dictionary<string, int> Few = new Dictionary<string, int> { ["ji"] = 1, ["dao"] = 1, ["nu"] = 1, ["qi"] = 1 };

        /// <summary>我方攻、敵方守的城。quiet：守軍全部搬到城的最裡面，不放箭；只放少少幾隊，跑得快。</summary>
        private static Battle City(int level = 2, int rams = 0, int ladders = 1, bool quiet = true, int holder = 1, int seed = 5)
        {
            var w = new Battle(Army.Siege("wei", "chu", $"siege:12:{level}:{holder}", 1800, quiet ? Few : Full, quiet ? Few : Full, rams, ladders), new Dice(seed).Next);
            foreach (Unit u in w.Units) { u.Cmd = false; if (quiet) u.Fire = false; }
            if (quiet)
            {
                w.Quiet = true;
                int i = 0;
                foreach (Unit u in w.Units) if (u.Side == w.Fort.Holder) { Stand(w, u, -45 + i % 4 * 30, -96 - i / 4 * 10); i++; }
                foreach (Engine e in w.Engines) { Stand(w, e.Crew, 40, 44); e.X = 40; e.Z = w.Fort.ZOf(35); }      // 直接從牆前開始，不必走一百公尺
            }
            return w;
        }

        /// <summary>把一隊放到離牆中線 o 公尺的地上；面朝牆。</summary>
        private static void Stand(Battle w, Unit u, double x, double o)
        {
            Drill.Put(u, x, w.Fort.ZOf(o), o > 0 ? -w.Fort.Facing : w.Fort.Facing);
            w.Ground(u);
        }

        private static Unit Of(Battle w, string type, int side = 0) => Drill.Of(w, type, side);
        private static double Up(Unit u) => u.Men.Count(m => m.Up) / (double)u.Men.Count;
        private static double Share(Battle w, Unit u, Ward at) => u.Men.Count(m => w.Place(m) == at) / (double)u.Men.Count;

        private static double Until(Battle w, double most, Func<bool> done)
        {
            double from = w.T;
            while (w.T - from < most && !done()) { w.Step(); w.Events.Clear(); }
            return w.T - from;
        }

        /* ---- 開戰前 ---- */

        [Test]
        public void Defenders_start_on_the_wall_and_attackers_far_away([Values(1, 2, 3)] int level, [Values(0, 1)] int holder)
        {
            Battle w = City(level, 1, 3, false, holder);
            Fort f = w.Fort;
            foreach (Unit u in w.Units)
            {
                if (u.Side != holder) { foreach (Man m in u.Men) Assert.That(f.O(m.Z), Is.InRange(Fort.Start - 3, Fort.Start + 78), u.Name); continue; }
                if (u.T.Arm == Arm.Bow) Assert.That(u.Up, $"{u.Name} 在牆上");
                if (u.T.Cav) Assert.That(u.Up, Is.False, "車騎不上牆");
                foreach (Man m in u.Men)
                {
                    Assert.That(m.Up, Is.EqualTo(u.Up));
                    Assert.That(m.H, Is.EqualTo(u.Up ? f.Top : 0).Within(.02));
                    Assert.That(f.O(m.Z), u.Up ? Is.InRange(Fort.WalkIn, Fort.WalkOut) : Is.InRange(-Fort.Rear, -Fort.Half));
                }
            }
            Assert.That(w.Units.Count(u => u.Side == holder && u.Up && u.T.Arm != Arm.Bow), Is.GreaterThan(0), "步兵也有人守牆");
            Assert.That(w.Units.Count(u => u.Side == holder && !u.Up && !u.T.Cav), Is.GreaterThan(0), "門後留了預備隊");
            Assert.That(Drill.Tangled(w.Units), Is.EqualTo(0), "沒有兩隊疊在一起");
            Assert.That(w.Engines.Count(e => e.Ram), Is.EqualTo(1)); Assert.That(w.Engines.Count(e => !e.Ram), Is.EqualTo(3));
            foreach (Engine e in w.Engines) Assert.That(e.Crew.Side, Is.EqualTo(1 - holder), "器械由攻方的步兵推");
            Assert.That(w.Engines.Select(e => e.Crew).Distinct().Count(), Is.EqualTo(w.Engines.Count), "一隊推一架");
        }

        /* ---- 雲梯 ---- */

        [Test]
        public void A_ladder_crew_climbs_onto_the_wall([Values(1, 2, 3)] int level)
        {
            Battle w = City(level);
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            double x = w.Fort.Hook(40);
            w.OrderMove(u, x, w.Fort.Z);
            bool queued = false;
            double t = Until(w, 200, () =>
            {
                foreach (Man m in u.Men) if (!m.Up && m.On == null) Assert.That(w.Fort.O(m.Z), Is.GreaterThan(Fort.Half), "沒有人穿牆");
                queued |= u.Men.Count(m => m.On != null) > 4;
                return Up(u) == 1;
            });
            Assert.That(Up(u), Is.EqualTo(1), $"{t:0} 秒");
            Assert.That(queued, "一個接一個爬");
            Assert.That(u.Up); Assert.That(u.Men.All(m => Math.Abs(m.H - w.Fort.Top) < 1e-6));
            Until(w, 25, () => false);
            Assert.That(u.Men.All(m => Math.Abs(m.X - x) < 16), "上去之後在牆頭排開");
            Assert.That(u.Men.Count(m => Math.Abs(M.AngDiff(m.A - w.Fort.Facing)) < .6), Is.GreaterThan(u.Men.Count * .9), "面朝城外");
        }

        [Test]
        public void Men_waiting_for_the_ladder_keep_their_ranks()
        {
            Battle w = City();
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            w.OrderMove(u, w.Fort.Hook(40), w.Fort.Z);
            Until(w, 200, () => Up(u) > .3);
            List<Man> wait = u.Men.Where(m => !m.Up && m.On == null).ToList();
            Assert.That(wait.Count, Is.GreaterThan(20));
            double near = wait.Average(m => wait.Where(o => o != m).Min(o => M.Hyp(o.X - m.X, o.Z - m.Z)));
            Assert.That(near, Is.GreaterThan(.85), "不在牆下擠成一團");
        }

        [Test]
        public void From_the_wall_they_go_down_the_ramp_into_the_city()
        {
            Battle w = City();
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            w.OrderMove(u, w.Fort.Hook(50), w.Fort.Z);
            Until(w, 200, () => Up(u) == 1);
            w.OrderMove(u, w.Fort.FlagX, w.Fort.ZOf(-50));
            double t = Until(w, 150, () => Share(w, u, Ward.In) == 1 && u.Goal == null);
            Assert.That(Share(w, u, Ward.In), Is.EqualTo(1), $"{t:0} 秒"); Assert.That(u.Up, Is.False);
            Assert.That(M.Hyp(u.Cx - w.Fort.FlagX, w.Fort.O(u.Cz) + 50), Is.LessThan(4));
            Assert.That(u.Men.All(m => m.H < .05));
        }

        [Test]
        public void An_order_into_the_city_finds_its_own_way_over_the_wall()
        {
            Battle w = City();
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            w.OrderMove(u, w.Fort.FlagX + 20, w.Fort.ZOf(-50));
            double t = Until(w, 320, () => Share(w, u, Ward.In) == 1 && u.Goal == null);
            Assert.That(Share(w, u, Ward.In), Is.EqualTo(1), $"{t:0} 秒，門關著就架梯過去");
        }

        [Test]
        public void Another_unit_can_use_a_ladder_that_is_already_up()
        {
            Battle w = City();
            Unit crew = w.Engines[0].Crew, next = w.Units.First(u => u.Side == 0 && u != crew && !u.T.Cav && u.T.Arm != Arm.Bow);
            w.OrderMove(crew, w.Fort.Hook(40), w.Fort.Z);
            Until(w, 200, () => Up(crew) == 1);
            w.OrderMove(crew, crew.Cx + 26, w.Fort.Z);
            w.OrderMove(next, w.Fort.Hook(40), w.Fort.Z);
            Until(w, 220, () => Up(next) == 1);
            Assert.That(Up(next), Is.EqualTo(1)); Assert.That(w.Ladders, Has.Count.EqualTo(1));
        }

        [Test]
        public void Calling_them_back_halfway_brings_everyone_down()
        {
            Battle w = City();
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            w.OrderMove(u, w.Fort.Hook(40), w.Fort.Z);
            Until(w, 200, () => Up(u) > .4);
            w.OrderMove(u, 40, w.Fort.ZOf(60));
            double t = Until(w, 150, () => Share(w, u, Ward.Out) == 1 && u.Goal == null);
            Assert.That(Share(w, u, Ward.Out), Is.EqualTo(1), $"{t:0} 秒"); Assert.That(w.Fort.O(u.Cz), Is.EqualTo(60).Within(4));
        }

        [Test]
        public void Horses_stay_on_the_ground()
        {
            Battle w = City();
            Unit u = Of(w, "qi");
            w.OrderMove(u, 40, w.Fort.Z);
            Until(w, 60, () => u.Goal == null);
            Assert.That(u.Goal, Is.Null); Assert.That(u.Up, Is.False); Assert.That(w.Fort.O(u.Cz), Is.InRange(5, 20));
        }

        /* ---- 城門 ---- */

        [Test]
        public void A_ram_breaks_the_gate_much_faster_than_swords()
        {
            double Break(int rams)
            {
                Battle w = City(rams: rams, ladders: 0);
                Unit u = rams > 0 ? w.Engines[0].Crew : Of(w, "ji");
                Stand(w, u, w.Fort.Gate, 40);
                foreach (Engine e in w.Engines) { e.X = u.X; e.Z = w.Fort.ZOf(30); }
                w.OrderBreach(u);
                Until(w, 60, () => w.Gate.Hp < w.Gate.Full);
                Assert.That(w.Gate.Broken, Is.False);
                return Until(w, 900, () => w.Gate.Broken);
            }
            double ram = Break(1), swords = Break(0);
            Assert.That(ram, Is.InRange(25, 110)); Assert.That(swords, Is.InRange(ram * 2.5, 700));
        }

        [Test]
        public void A_higher_wall_has_a_stronger_gate()
        {
            Assert.That(new[] { 1, 2, 3 }.Select(l => City(l).Gate.Full), Is.Ordered.Ascending.And.Unique);
        }

        [Test]
        public void Nobody_walks_through_a_shut_gate_but_everyone_through_a_broken_one()
        {
            Battle w = City(ladders: 0);
            Unit u = Of(w, "qi");
            Stand(w, u, w.Fort.Gate, 30);
            w.OrderMove(u, w.Fort.Gate, w.Fort.ZOf(-40));
            Until(w, 30, () => false);
            Assert.That(Share(w, u, Ward.Out), Is.EqualTo(1));
            w.Gate.Hp = 0;
            w.OrderMove(u, w.Fort.Gate, w.Fort.ZOf(-40));
            double t = Until(w, 60, () => Share(w, u, Ward.In) == 1 && u.Goal == null);
            Assert.That(Share(w, u, Ward.In), Is.EqualTo(1), $"{t:0} 秒");
        }

        [Test]
        public void Defenders_open_the_gate_for_themselves_and_shut_it_again()
        {
            Battle w = City();
            Unit u = Of(w, "ji", 1);
            Stand(w, u, w.Fort.Gate, -30);
            w.OrderMove(u, w.Fort.Gate, w.Fort.ZOf(35));
            bool open = false;
            Until(w, 90, () => { open |= w.Gate.Open > .9; return Share(w, u, Ward.Out) == 1 && u.Goal == null; });
            Assert.That(open); Assert.That(Share(w, u, Ward.Out), Is.EqualTo(1));
            Until(w, 15, () => false);
            Assert.That(w.Gate.Open, Is.EqualTo(0), "出去了就關上"); Assert.That(w.Gate.Broken, Is.False);
            w.OrderMove(u, w.Fort.Gate, w.Fort.ZOf(-30));
            Until(w, 90, () => Share(w, u, Ward.In) == 1);
            Assert.That(Share(w, u, Ward.In), Is.EqualTo(1), "回得來");
        }

        [Test]
        public void Attackers_inside_open_the_gate_for_the_others()
        {
            Battle w = City();
            Unit u = Of(w, "dao");
            Stand(w, u, w.Fort.Gate, -30);
            w.OrderBreach(u);
            Until(w, 60, () => w.Gate.Seized);
            Assert.That(w.Gate.Seized, "從裡面把門打開");
            Unit ride = Of(w, "qi");
            Stand(w, ride, w.Fort.Gate, 40);
            w.OrderMove(ride, w.Fort.Gate + 15, w.Fort.ZOf(-50));
            Until(w, 60, () => Share(w, ride, Ward.In) == 1);
            Assert.That(Share(w, ride, Ward.In), Is.EqualTo(1));
        }

        /* ---- 打起來 ---- */

        [Test]
        public void People_below_the_wall_cannot_reach_those_above()
        {
            Battle w = City(ladders: 0);
            Unit a = Of(w, "dao"), d = Of(w, "dao", 1);
            w.Mount(d, 40); Stand(w, a, 40, 8);
            Until(w, 20, () => false);
            Assert.That(a.Men, Has.Count.EqualTo(a.N0)); Assert.That(d.Men, Has.Count.EqualTo(d.N0));
            Assert.That(a.Busy + d.Busy, Is.EqualTo(0));
        }

        [Test]
        public void Holding_the_wall_is_worth_much_more_than_an_open_field()
        {
            (double, double) Fight(bool wall, int seed)
            {
                Battle w = City(seed: seed);
                Unit a = w.Engines[0].Crew, d = w.Units.First(u => u.Side == 1 && u.Type == a.Type);
                double x = w.Fort.Hook(40);
                if (wall) w.Mount(d, x); else { w.Engines.Clear(); a.Engine = null; Stand(w, d, x, 60); d.A = w.Fort.Facing; }
                Stand(w, a, x, 85);
                w.OrderAttack(a, d); if (!wall) w.OrderAttack(d, a);
                Until(w, 170, () => !a.Live || !d.Live);
                return (a.Live ? a.Men.Count / (double)a.N0 : 0, d.Live ? d.Men.Count / (double)d.N0 : 0);
            }
            // 一場的運氣就差一成，打四場平均
            (double, double) Mean(bool wall)
            {
                (double A, double D)[] r = new[] { 5, 6, 7, 8 }.AsParallel().Select(seed => Fight(wall, seed)).ToArray();
                return (r.Average(x => x.A), r.Average(x => x.D));
            }
            (double a0, double d0) = Mean(false); (double a1, double d1) = Mean(true);
            TestContext.WriteLine($"平地 攻 {a0:P0} 守 {d0:P0}；牆上 攻 {a1:P0} 守 {d1:P0}");
            Assert.That(d1 - a1, Is.GreaterThan(d0 - a0 + .2));
            Assert.That(a1, Is.LessThan(1)); Assert.That(d1, Is.LessThan(1), "真的打上去了");
        }

        [Test]
        public void The_parapet_stops_many_bolts()
        {
            double Lost(bool wall)
            {
                Battle w = City(ladders: 0);
                Unit a = Of(w, "nu"), d = Of(w, "dao", 1);
                if (wall) w.Mount(d, 40); else { Stand(w, d, 40, 12); d.A = w.Fort.Facing; }
                Stand(w, a, 40, 62); a.Fire = true;
                w.OrderAttack(a, d);
                Until(w, 60, () => false);
                return 1 - d.Men.Count / (double)d.N0;
            }
            double open = Lost(false), wall = Lost(true);
            Assert.That(open, Is.GreaterThan(.1)); Assert.That(wall, Is.InRange(open * .25, open * .75));
        }

        [Test]
        public void Nobody_shoots_through_the_wall()
        {
            Battle w = City(ladders: 0);
            Unit a = Of(w, "nu"), d = Of(w, "dao", 1);
            Stand(w, d, 60, -16); Stand(w, a, 60, 30); a.Fire = true;
            Until(w, 30, () => false);
            Assert.That(w.Shots, Is.EqualTo(0)); Assert.That(d.Men, Has.Count.EqualTo(d.N0));
        }

        [Test]
        public void Towers_shoot_until_they_are_taken()
        {
            Battle w = City();
            w.Quiet = false;
            Unit a = Of(w, "ji");
            Stand(w, a, w.Fort.Gate + 40, 45);
            Until(w, 40, () => false);
            Assert.That(a.Men.Count, Is.InRange(a.N0 * .5, a.N0 - 1), "站在牆下會挨敵樓的箭");
            double near = w.Fort.Towers.OrderBy(t => Math.Abs(t - a.Cx)).First();
            Assert.That(w.Held(near)); 
            w.Mount(a, near);
            w.Step();
            Assert.That(w.Held(near), Is.False, "被我們的人佔住了");
        }

        /* ---- 逃跑和勝負 ---- */

        [Test]
        public void Broken_attackers_climb_back_down_and_run()
        {
            Battle w = City();
            Unit u = w.Engines.First(e => !e.Ram).Crew;
            w.OrderMove(u, w.Fort.Hook(40), w.Fort.Z);
            Until(w, 200, () => Up(u) == 1);
            u.Rallied = true; u.Rout = true;
            Until(w, 150, () => u.Men.Count == 0);
            Assert.That(u.Men, Is.Empty, "逃出戰場");
        }

        [Test]
        public void Broken_defenders_leave_the_wall_into_the_city()
        {
            Battle w = City();
            Unit d = Of(w, "dao", 1);
            w.Mount(d, 40);
            d.Rallied = true; d.Rout = true;
            Until(w, 110, () => { foreach (Man m in d.Men) Assert.That(w.Place(m), Is.Not.EqualTo(Ward.Out)); return d.Men.Count == 0; });
            Assert.That(d.Men, Is.Empty);
        }

        [Test]
        public void Holding_the_flag_takes_the_city()
        {
            Battle w = City();
            Unit u = Of(w, "dao");
            Stand(w, u, w.Fort.FlagX, -70);
            double t = Until(w, 120, () => w.Won != null);
            Assert.That(w.Won, Is.True); Assert.That(t, Is.InRange(40, 60));
        }

        [Test]
        public void Defenders_near_the_flag_keep_the_city()
        {
            Battle w = City();
            Unit u = Of(w, "dao"), d = Of(w, "ji", 1);
            Stand(w, u, w.Fort.FlagX - 8, -70); Stand(w, d, w.Fort.FlagX + 9, -70); d.Men.ForEach(m => m.Hp = 1e6); u.Men.ForEach(m => m.Hp = 1e6);
            Until(w, 80, () => w.Won != null);
            Assert.That(w.Won, Is.Null);
        }

        [Test]
        public void When_time_runs_out_the_defenders_win([Values(0, 1)] int holder)
        {
            Battle w = City(holder: holder);
            Assert.That(w.Sc.Limit, Is.EqualTo(900));
            w.T = 899;
            Until(w, 3, () => w.Won != null);
            Assert.That(w.Won, Is.EqualTo(holder == 0));
        }

        [Test]
        public void The_same_dice_give_the_same_siege()
        {
            string Play()
            {
                Battle w = City(rams: 1, ladders: 3, quiet: false);
                w.Quiet = false;
                foreach (Engine e in w.Engines) if (e.Ram) w.OrderBreach(e.Crew); else w.OrderMove(e.Crew, e.Crew.Cx, w.Fort.Z);
                Until(w, 150, () => false);
                return string.Join(" ", w.Units.Select(u => $"{u.Men.Count}:{u.Cx:0.000}"));
            }
            Assert.That(Play(), Is.EqualTo(Play()));
        }

        [Test]
        public void Friends_squeeze_past_each_other_on_the_wall()
        {
            Battle w = City();
            List<Unit> d = w.Units.Where(u => u.Side == 1 && !u.T.Cav).Take(3).ToList();
            w.Mount(d[0], -60); w.Mount(d[1], -10); w.Mount(d[2], 18);
            w.OrderMove(d[0], 62, w.Fort.Z);
            Until(w, 100, () => d[0].Goal == null);
            Assert.That(d[0].Cx, Is.InRange(56, 66), "要過得去"); Assert.That(d[0].Men.Max(m => m.X) - d[0].Men.Min(m => m.X), Is.LessThan(26), "隊伍沒有被拆散");
            Assert.That(d[1].Cx, Is.EqualTo(-10).Within(3), "站著的人不會被推走"); Assert.That(d[2].Cx, Is.EqualTo(18).Within(3));
        }
    }
}
