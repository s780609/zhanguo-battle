using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    public class SiegeTests
    {
        private static readonly Terrain T = Terrain.Shared;
        private static int Cell(string name) { Place p = Atlas.Of(name); return T.At(p.X, p.Z); }

        /// <summary>秦軍圍住韓的宜陽。</summary>
        private static World Ring(int wall, out Host q, out Town y)
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason();
            q = First(w, "qin"); y = At(w, "宜陽");
            y.Wall = wall; y.Stores = World.Food[wall];
            q.Cell = T.Around(Cell("宜陽")).First(c => T.Lands[c] == Land.Trail || T.Lands[c] == Land.Road);
            Assert.That(w.Besiege(q.Id, y.Place), Is.Null);
            return w;
        }

        internal static Outcome Fight(Clash c, bool won, double a, double b) => new Outcome
        {
            Won = won, LeadAlive = new[] { true, true }, Guard = new[] { (int)(c.Sides[0].Guard * a), (int)(c.Sides[1].Guard * b) },
            Left = new[] { c.Sides[0].Troops.Select(t => (int)(t.N * a)).ToArray(), c.Sides[1].Troops.Select(t => (int)(t.N * b)).ToArray() },
        };

        [TestCase(0, 2)] [TestCase(1, 3)] [TestCase(2, 4)] [TestCase(3, 6)]
        public void The_garrison_comes_out_when_the_food_is_gone(int wall, int seasons)
        {
            World w = Ring(wall, out Host q, out Town y);
            q.Troops = q.Troops.Take(3).ToList();      // 守軍還有得打，不會直接投降
            for (int left = seasons; left > 0;)
            {
                if (w.Season % 4 != World.Autumn) left--;      // 秋天搶收，那一季不減糧
                Assert.That(w.Pending, Is.Empty, $"第 {w.Season} 季"); w.EndSeason();
            }
            Clash c = w.Pending.Single();
            Assert.That(c.Kind, Is.EqualTo(ClashKind.Last));
            w.Settle(w.Next(), Fight(c, false, 0, .8));
            Assert.That(y.Realm, Is.EqualTo("qin"));
            Assert.That(w.TownAt(q), Is.SameAs(y));
            Assert.That(y.Taken, Is.EqualTo(w.Season));
        }

        /// <summary>右鍵點敵人：遠就走過去，走到旁邊的那一季不能打，下一季再點才動手。</summary>
        [Test]
        public void Striking_a_far_town_walks_there_first()
        {
            World w = Open(); Host q = First(w, "qin"); Town y = At(w, "少梁");
            Assert.That(w.Strike(q.Id, -1, y.Place), Is.Not.Null, "還沒宣戰");
            w.Declare("qin", "wei"); w.EndSeason();
            for (int i = 0; i < 12 && !World.Close(Cell("少梁"), q.Cell); i++) { Assert.That(w.Strike(q.Id, -1, y.Place), Is.Null); Assert.That(q.Siege, Is.EqualTo(-1)); w.EndSeason(); }
            Assert.That(World.Close(Cell("少梁"), q.Cell), "十二季內走得到");
            Assert.That(w.Strike(q.Id, -1, y.Place), Is.Null);
            Assert.That(q.Siege, Is.EqualTo(y.Place));
            Assert.That(w.Strike(q.Id, -1, y.Place), Is.Null, "已經圍著，再點就是強攻");
            Assert.That(w.Pending.Single().Kind, Is.EqualTo(ClashKind.Storm));
        }

        [Test]
        public void Striking_an_army_attacks_when_close_and_a_garrison_means_its_town()
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason();
            Host q = First(w, "qin"), h = First(w, "han");
            q.Cell = T.Around(Cell("新鄭")).First(c => !double.IsInfinity(T.Cost(c)));
            Assert.That(w.Strike(q.Id, h.Id, -1), Is.Null);
            Assert.That(q.Siege, Is.EqualTo(At(w, "新鄭").Place), "敵軍在城裡就是圍城");
            q.Points = 100;
            w.March(q.Id, Cell("咸陽"));
            h.Cell = T.Around(q.Cell).First(c => World.Close(c, q.Cell)); q.Points = 100;
            Assert.That(w.Strike(q.Id, h.Id, -1), Is.Null);
            Assert.That(w.Pending.Single().Foe, Is.EqualTo(h.Id));
        }

        [Test]
        public void A_weak_garrison_surrenders()
        {
            World w = Ring(0, out _, out Town y);
            y.Watch[0].N = 10; y.Watch[1].N = 5;
            Peaceful(w, 3);      // 夏、秋、冬，秋天不減糧
            Assert.That(w.Pending, Is.Empty);
            Assert.That(y.Realm, Is.EqualTo("qin"));
        }

        [Test]
        public void Walking_away_lifts_the_siege_and_refills_the_stores()
        {
            World w = Ring(2, out Host q, out Town y);
            w.EndSeason();
            Assert.That(y.Stores, Is.EqualTo(3));
            Assert.That(w.IncomeOf(y), Is.Zero, "被圍的城沒有收入");
            Assert.That(w.March(q.Id, Cell("洛陽")), Is.Null);
            Assert.That(w.Besieged(y), Is.False);
            Assert.That(y.Stores, Is.EqualTo(4));
        }

        [Test]
        public void Inside_a_town_the_army_and_the_watch_fight_together_up_to_ten()
        {
            World w = Ring(1, out Host q, out Town y);
            Host h = First(w, "han"); h.Cell = Cell("宜陽");
            while (h.Troops.Count < 9) h.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 });
            Assert.That(w.March(h.Id, Cell("新鄭")), Is.Not.Null, "被圍著走不出去");
            Assert.That(w.Storm(q.Id), Is.Null);
            Clash c = w.Next();
            Assert.That(c.Wall, Is.EqualTo(1.5));
            Assert.That(c.Sides[1].Troops.Count, Is.EqualTo(10));
            Assert.That(c.Sides[1].Troops.Count(t => y.Watch.Any(v => v.Id == t.Id)), Is.EqualTo(1));
            w.Settle(c, Fight(c, false, .2, .5));
            Assert.That(y.Watch.Count(t => t.N == 80), Is.EqualTo(1), "沒上場的留在城裡");
            Assert.That(w.TownAt(q)?.Realm, Is.EqualTo("qin"), "攻方退回自己的城，逃命時不管國界");
            Assert.That(w.Besieged(y), Is.False);
        }

        [Test]
        public void Some_of_the_lost_come_back_three_tenths_for_the_winner_one_for_the_loser()
        {
            World w = Ring(1, out Host q, out _);
            q.Troops = new List<Troop> { new Troop { Id = 9001, Type = "ji", N = 80 } };
            Host h = First(w, "han"); h.Troops = new List<Troop> { new Troop { Id = 9002, Type = "ji", N = 80 } }; h.Hero = null;
            h.Cell = T.Around(q.Cell).First(c => T.Lands[c] == Land.Trail || T.Lands[c] == Land.Road);
            q.Siege = -1; q.Points = 100;
            Assert.That(w.Attack(q.Id, h.Id), Is.Null);
            w.Settle(w.Next(), Fight(w.Pending[0], true, .5, .25));
            Assert.That(q.Troops[0].N, Is.EqualTo(52));
            Assert.That(h.Troops[0].N, Is.EqualTo(26));
            Assert.That(w.TownAt(h)?.Realm, Is.EqualTo("han"));
        }

        [Test]
        public void A_beaten_army_with_nowhere_to_go_is_destroyed()
        {
            World w = Open(); w.Declare("qin", "yan"); w.EndSeason();
            Host q = First(w, "qin"), y = First(w, "yan");
            q.Cell = Cell("雍"); y.Cell = Cell("雍") + 2;
            foreach (string n in Atlas.Start350["yan"]) At(w, n).Realm = "qi";
            w.Attack(q.Id, y.Id); w.Settle(w.Next(), Fight(w.Pending[0], true, .9, .3));
            Assert.That(w.Hosts, Has.No.Member(y));
        }

        [Test]
        public void A_taken_town_loses_a_level_of_everything_and_stops_building()
        {
            World w = Open(); Town y = At(w, "雍");
            y.Farm = 3; y.Camp = 1; y.Wall = 0; w.Build(y.Place, World.Wall); w.Hire(y.Place, "ji");
            w.Capture(y, "wei", null);
            Assert.That((y.Farm, y.Camp, y.Wall, y.Building, y.Coming.Count), Is.EqualTo((2, 0, 0, 0, 0)));
            Peaceful(w, 2);
            Assert.That(y.Wall, Is.Zero);
        }

        [Test]
        public void A_general_without_troops_can_still_fight()
        {
            World w = Ring(0, out Host q, out _);
            q.Troops.Clear();
            Assert.That(w.Storm(q.Id), Is.Null);
            Clash c = w.Next();
            Assert.That(c.Sides[0].Troops, Is.Empty); Assert.That(c.Sides[0].Guard, Is.EqualTo(World.GuardMost(q)));
            Outcome o = Fight(c, false, 0, 1); o.LeadAlive[0] = false;
            w.Settle(c, o);
            Assert.That(w.Hosts, Has.No.Member(q), "主將戰死又沒有兵，就沒有這支軍隊了");
        }

        [Test]
        public void Two_armies_in_a_fallen_town_both_get_out()
        {
            World w = Ring(0, out Host q, out Town y);
            Host a = First(w, "han"); a.Cell = Cell("宜陽"); w.Raise(y.Place);
            var b = new Host { Id = w.NextId++, Realm = "han", Cell = a.Cell, Guard = 8 }; b.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 });
            w.Hosts.Add(b);
            w.Storm(q.Id); Clash c = w.Next(); w.Settle(c, Fight(c, true, .8, .3));
            Assert.That(y.Realm, Is.EqualTo("qin"));
            Assert.That(w.TownAt(a)?.Realm, Is.EqualTo("han")); Assert.That(w.TownAt(b)?.Realm, Is.EqualTo("han"));
        }

        [Test]
        public void The_defender_may_fall_back_once_a_season()
        {
            World w = Open(); w.Declare("qin", "han"); w.EndSeason();
            Host q = First(w, "qin"), h = First(w, "han");
            h.Cell = Cell("新鄭") + T.W * 6; q.Cell = h.Cell + 2;
            Assert.That(w.Attack(q.Id, h.Id), Is.Null);
            int before = h.Cell;
            Assert.That(w.Withdraw(w.Next()), Is.Null);
            Assert.That(w.Pending, Is.Empty); Assert.That(h.Cell, Is.Not.EqualTo(before));
            q.Cell = T.Around(h.Cell).First(c => !double.IsInfinity(T.Cost(c)) && c != Cell("新鄭")); q.Points = 100;
            if (w.TownAt(h) == null) { Assert.That(w.Attack(q.Id, h.Id), Is.Null); Assert.That(w.Withdraw(w.Next()), Is.Not.Null, "一季只能退一次"); }
        }

        [Test]
        public void Leaving_the_field_gets_an_army_half_a_season_away_not_all_the_way_home()
        {
            World w = Open(); w.Declare("qin", "wei"); w.EndSeason();
            Host q = First(w, "qin"), f = First(w, "wei");
            q.Cell = Cell("洛陽"); f.Cell = World.ZoneOf(q.Cell).First(c => c != q.Cell && !double.IsInfinity(T.Cost(c)));
            int from = q.Cell;
            Assert.That(w.Strike(q.Id, f.Id, -1), Is.Null);
            Clash c = w.Next();
            Outcome o = Fight(c, false, 1, 1); o.Fled = true;
            w.Settle(c, o);
            Assert.That(q.Cell, Is.Not.EqualTo(from));
            Assert.That(World.Apart(q.Cell, from), Is.LessThanOrEqualTo(Marching.Season / 2 + 1), "收兵只退半季的路，不能拿來當傳送");
        }

        [Test]
        public void Storming_walls_is_never_fought_by_hand()
        {
            World w = Ring(2, out Host q, out Town y);
            Assert.That(w.Storm(q.Id), Is.Null);
            Assert.That(w.Next().ByHand, Is.False, "戰場上還沒有城牆，親自打等於牆不見了");
            Assert.That(new Clash { Kind = ClashKind.Field }.ByHand, Is.True);
        }

        [Test]
        public void A_dead_general_is_replaced_by_a_nameless_one()
        {
            World w = Ring(0, out Host q, out _);
            Assert.That(q.General, Is.EqualTo("商鞅"));
            w.Storm(q.Id); Clash c = w.Next(); Outcome o = Fight(c, true, .8, 0); o.LeadAlive[0] = false;
            w.Settle(c, o);
            Assert.That(q.General, Is.Null); Assert.That(q.Guard, Is.EqualTo(8));
        }

        [Test]
        public void A_realm_without_towns_is_gone()
        {
            World w = Open();
            foreach (string n in Atlas.Start350["han"]) w.Capture(At(w, n), "wei", null);
            Assert.That(Of(w, "han").Dead);
            Assert.That(w.Hosts.Any(h => h.Realm == "han"), Is.False);
        }

        [Test]
        public void The_ground_decides_the_field()
        {
            Assert.That(Clash.FieldAt(Cell("函谷")), Does.StartWith("pass:"));
            Assert.That(Clash.FieldAt(Cell("井陘")), Does.StartWith("pass:"));
            Assert.That(Clash.FieldAt(Cell("平原津")), Does.StartWith("river:"));
            Assert.That(Clash.FieldAt(Cell("睢陽") - 3), Does.StartWith("plain:"));
            Assert.That(Clash.FieldAt(Cell("函谷")), Is.EqualTo(Clash.FieldAt(Cell("函谷"))));
            Assert.That(Clash.FieldAt(Cell("函谷")), Is.Not.EqualTo(Clash.FieldAt(Cell("井陘"))));
        }

        [Test]
        public void A_fight_in_the_woods_has_more_trees()
        {
            double Trees(int c) => Clash.Trees(Clash.FieldAt(c));
            int[] plain = Enumerable.Range(0, T.Lands.Length).Where(c => T.Lands[c] == Land.Plain && Clash.FieldAt(c).StartsWith("plain")).ToArray();
            Assert.That(plain.Where(c => T.Wood[c]).Take(30).Average(Trees), Is.GreaterThan(plain.Where(c => !T.Wood[c]).Take(30).Average(Trees) * 1.4));
        }
    }
}
