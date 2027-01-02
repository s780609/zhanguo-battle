using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    /// <summary>第二支軍隊中途進場。</summary>
    public class ReliefTests
    {
        private static readonly Dictionary<string, int> Main = new Dictionary<string, int> { ["ji"] = 2, ["dao"] = 2, ["nu"] = 1, ["qi"] = 1 };
        private static readonly Dictionary<string, int> Second = new Dictionary<string, int> { ["ji"] = 1, ["dao"] = 2, ["nu"] = 1, ["qi"] = 1 };

        private static Scenario Field(int side, double at, Approach from)
        {
            Scenario s = Army.Field("qin", "chu", "plain:7", 1500, Main, Main);
            Army.Reinforce(s, side, "han", Second, at, from, "裨將");
            return s;
        }

        private static void Run(Battle w, double until) { while (w.T < until && w.Won == null) { w.Step(); w.Events.Clear(); } }

        [Test]
        public void Relief_is_off_the_field_until_its_time_then_joins_with_an_event()
        {
            var w = new Battle(Field(0, 20, Approach.Same), new Dice(3).Next);
            int before = w.Units.Count, men = w.Total[0];
            Assert.That(w.Coming.Count, Is.EqualTo(1));
            Assert.That(w.Coming[0].Side, Is.EqualTo(0));
            Run(w, 19);
            Assert.That(w.Units.Count, Is.EqualTo(before));
            Assert.That(w.Total[0], Is.EqualTo(men));
            bool told = false;
            while (w.T < 21) { w.Events.Clear(); w.Step(); told |= w.Events.Any(e => e.Kind == EventKind.Arrive && e.U.Side == 0); }
            Assert.That(told, Is.True);
            Assert.That(w.Coming, Is.Empty);
            Assert.That(w.Units.Count, Is.EqualTo(before + 6), "五隊加主將");
            Assert.That(w.Total[0], Is.EqualTo(men + w.Units.Where(u => u.Army == 1).Sum(u => u.N0)));
            Assert.That(w.Men.Select(m => m.Id).Distinct().Count(), Is.EqualTo(w.Men.Count), "編號重複");
            Assert.That(w.Units.Last().State, Is.EqualTo("han"));
        }

        [Test]
        public void Relief_enters_from_the_side_it_was_told([Values(0, 1)] int side, [Values] Approach from)
        {
            var w = new Battle(Field(side, 5, from), new Dice(3).Next);
            Run(w, 5.1);
            List<Unit> us = w.Units.Where(u => u.Army == 1).ToList();
            double south = side == 0 ? 1 : -1;      // 自己那一邊的 z
            foreach (Unit u in us)
            {
                double into = from == Approach.Same ? -M.Sin(u.A) * south : from == Approach.Behind ? M.Sin(u.A) * south : M.Cos(u.A) * (from == Approach.Left ? south : -south);
                Assert.That(into, Is.GreaterThan(.99), $"{u.Name} 沒有面向場內");
                double edge = from == Approach.Same ? u.Cz * south : from == Approach.Behind ? -u.Cz * south : u.Cx * (from == Approach.Left ? -south : south);
                Assert.That(edge, Is.GreaterThan((from == Approach.Left || from == Approach.Right ? Map.FieldX : Map.FieldZ) - 75), u.Name);
                foreach (Man m in u.Men) Assert.That(w.Sc.Bounds.Outside(m.X, m.Z), Is.LessThanOrEqualTo(0));
            }
        }

        [Test]
        public void Relief_never_lands_on_top_of_the_enemy()
        {
            var w = new Battle(Field(0, 5, Approach.Behind), new Dice(3).Next);
            List<Unit> foes = w.Units.Where(u => u.Side == 1).ToList();
            double dz = -Map.FieldZ + 20 - foes.Average(u => u.Z);
            foreach (Unit u in foes) { u.Z += dz; u.Cz += dz; foreach (Man m in u.Men) { m.Z += dz; m.Pz += dz; } }
            Run(w, 5.1);
            double near = w.Men.Where(m => m.U.Army == 1).Min(m => w.Men.Where(o => o.U.Side == 1).Min(o => M.Hyp(m.X - o.X, m.Z - o.Z)));
            Assert.That(near, Is.GreaterThan(25));
        }

        [Test]
        public void A_beaten_army_holds_out_while_relief_is_on_its_way_but_not_after()
        {
            var w = new Battle(Field(0, 30, Approach.Same), new Dice(3).Next);
            foreach (Unit u in w.Units.Where(u => u.Side == 0)) { u.Rout = true; u.Rallied = true; }
            Run(w, 29);
            Assert.That(w.Won, Is.Null);
            Run(w, 31);
            foreach (Unit u in w.Units.Where(u => u.Side == 0)) { u.Rout = true; u.Rallied = true; }
            Run(w, 32);
            Assert.That(w.Won, Is.False);
        }

        [Test]
        public void Losing_one_general_only_shakes_his_own_army()
        {
            var w = new Battle(Field(0, 1, Approach.Same), new Dice(3).Next);
            Run(w, 2);
            w.Units.Single(u => u.Side == 0 && u.Army == 1 && u.General != null).Rout = true;
            Run(w, 2.2);
            Assert.That(w.Units.Where(u => u.Side == 0 && u.Army == 1 && u.Live).Max(u => u.Morale), Is.LessThan(100 - Pace.Forsaken + 1));
            Assert.That(w.Units.Where(u => u.Side == 0 && u.Army == 0 && u.Live).Min(u => u.Morale), Is.GreaterThan(95));
        }

        [Test]
        public void Results_cover_both_armies_even_before_relief_arrives()
        {
            Scenario s = Field(0, 500, Approach.Left);
            int id = 1;
            foreach (ArmyPlan a in s.Armies) foreach (Squad q in a.Units) q.Id = id++;
            var w = new Battle(s, new Dice(3).Next);
            Run(w, 5);
            w.Retreat(0);
            List<UnitResult> r = w.Result(0);
            Assert.That(r.Select(x => x.Id), Is.EquivalentTo(s.Armies.Where(a => a.Side == 0).SelectMany(a => a.Units).Select(q => q.Id)));
            Assert.That(r.Where(x => s.Armies[2].Units.Any(q => q.Id == x.Id)).All(x => x.Left == x.Start && !x.Routed), Is.True);
        }

        [Test]
        public void The_computer_sends_its_relief_into_the_fight([Values(Approach.Behind, Approach.Left)] Approach from)
        {
            var w = new Battle(Field(1, 10, from), new Dice(3).Next);
            Run(w, 11);
            List<Unit> us = w.Units.Where(u => u.Army == 1 && !u.T.Archer && u.General == null).ToList();
            Assert.That(us.Count, Is.EqualTo(4));
            double D(Unit u) => w.Units.Where(v => v.Side == 0 && v.Live).Min(v => u.Dist(v));
            Dictionary<Unit, double> was = us.ToDictionary(u => u, D);
            Run(w, 45);
            Assert.That(us.Count(u => D(u) < was[u] - 30), Is.GreaterThanOrEqualTo(3), "援軍沒有往敵人走");
        }

        [Test]
        public void A_relief_army_outside_the_city_attacks_the_besiegers_from_behind()
        {
            Scenario s = Army.Siege("qin", "chu", "siege:12:2:1", 1800, Main, Main);
            Army.Reinforce(s, 1, "han", Second, 10, Approach.Behind, "裨將");
            var w = new Battle(s, new Dice(3).Next);
            Run(w, 11);
            List<Unit> us = w.Units.Where(u => u.Army == 1).ToList();
            foreach (Unit u in us) Assert.That(w.Fort.O(u.Cz), Is.GreaterThan(Fort.Start), "從圍城的人背後來");
            Run(w, 60);
            Assert.That(us.Count(u => u.Foe != null || u.Busy > 0 || w.Fort.O(u.Cz) < Fort.Start), Is.GreaterThanOrEqualTo(3));
        }

        /// <summary>守軍面向城外，援軍說從左邊來，就要出現在守軍的左手邊。</summary>
        [Test]
        public void Left_and_right_are_seen_from_their_own_side([Values(0, 1)] int holder, [Values(0, 1)] int side, [Values(Approach.Left, Approach.Right)] Approach from)
        {
            Scenario s = Army.Siege("qin", "chu", $"siege:12:2:{holder}", 1800, Main, Main);
            Army.Reinforce(s, side, "han", Second, 5, from, "裨將");
            var w = new Battle(s, new Dice(3).Next);
            Run(w, 5.2);
            double x = w.Units.Where(u => u.Army == 1).Average(u => u.Cx), left = side == 0 ? -1 : 1;
            Assert.That(x * left * (from == Approach.Left ? 1 : -1), Is.GreaterThan(30));
        }

        [Test]
        public void Besiegers_do_not_give_up_while_relief_is_on_its_way()
        {
            var none = new Dictionary<string, int> { ["qi"] = 2 };      // 步兵只有一隊後戟，打光以後騎兵爬不了牆也撞不了門
            Battle Siege(bool help)
            {
                Scenario s = Army.Siege("qin", "chu", "siege:12:2:0", 1800, Main, none);
                if (help) Army.Reinforce(s, 1, "han", Second, 400, Approach.Same, "裨將");
                var w = new Battle(s, new Dice(3).Next);
                Run(w, 160);
                return w;
            }
            Assert.That(Siege(false).Won, Is.True, "沒有援軍就退兵");
            Assert.That(Siege(true).Won, Is.Null, "等援軍");
        }

        /// <summary>雲梯已經架上牆、牆下還在排隊時攻方援軍進場：電腦主將要接手新來的隊伍，不能出錯。</summary>
        [Test]
        public void Relief_arriving_while_the_ladders_are_up_gets_its_orders([Values(145, 150, 155)] int at)
        {
            Scenario s = Army.Siege("qin", "chu", "siege:12:1:1", 1800, Main, Main);
            Army.Reinforce(s, 0, "han", Second, at, Approach.Left, "裨將");
            var w = new Battle(s, new Dice(3).Next);
            w.Appoint(0, w.General(0, Skill.Hard)); w.Appoint(1, w.General(1, Skill.Hard));
            Run(w, at - 1);
            Assert.That(w.Units.Any(u => u.Side == 0 && u.Via != null), "援軍到之前已經有人在爬牆");
            Assert.That(() => Run(w, at + 15), Throws.Nothing);
            Assert.That(w.Units.Any(u => u.Army == 1), "援軍進場了");
        }

        [Test]
        public void Relief_for_the_besiegers_gathers_outside_the_wall([Values] Approach from)
        {
            Scenario s = Army.Siege("qin", "chu", "siege:12:2:1", 1800, Main, Main);
            Army.Reinforce(s, 0, "han", Second, 5, from, "裨將");
            var w = new Battle(s, new Dice(3).Next);
            Run(w, 5.2);
            foreach (Man m in w.Men.Where(m => m.U.Army == 1)) Assert.That(w.Fort.O(m.Z), Is.GreaterThan(30));
        }
    }
}
