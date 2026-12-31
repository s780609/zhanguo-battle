using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zhanguo.Core;
using Zhanguo.Core.Campaign;
using static Zhanguo.Tests.WorldTests;

namespace Zhanguo.Tests
{
    /// <summary>補給與糧道。</summary>
    public class SupplyTests
    {
        private static Terrain T => Terrain.Shared;

        /// <summary>秦軍到了少梁城外，正在和魏打，魏的軍隊都不在。</summary>
        private static (World W, Host Q) Away(int supply = 100)
        {
            World w = Bare(); w.Declare("qin", "wei"); w.EndSeason();
            foreach (Host e in w.HostsOf("wei").ToArray()) w.Hosts.Remove(e);
            Host q = First(w, "qin"); int town = World.CellOf(At(w, "少梁").Place);
            q.Cell = T.Around(town).First(c => World.Close(town, c) && w.Lord(c) == "wei"); q.Supply = supply;
            return (w, q);
        }

        [Test]
        public void Supply_fills_at_home_and_runs_down_abroad()
        {
            (World w, Host q) = Away(20);
            q.Cell = World.CellOf(At(w, "雍").Place); Assert.That(w.Ration(q), Is.EqualTo(80)); w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(100), "在城裡一季補滿");
            q.Supply = 20; q.Cell = Enumerable.Range(0, T.Lands.Length).First(c => w.Lord(c) == "qin" && T.Lands[c] == Land.Plain && World.Apart(c, World.CellOf(At(w, "雍").Place)) is > 30 and < 60);
            Assert.That(w.Ration(q), Is.EqualTo(50)); w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(70)); w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(100));

            (w, q) = Away(); Assert.That(w.Season, Is.EqualTo(1)); Assert.That(w.Source(q).Name, Is.EqualTo("咸陽"));
            foreach (int left in new[] { 85, 70, 45, 30 }) { w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(left), $"第 {w.Season} 季，冬天多吃 10"); }
        }

        /// <summary>放一支魏軍到糧道上切得斷的地方。平原上擋不住，會繞過去。</summary>
        private static Host Cut(World w, Host q)
        {
            var e = new Host { Id = w.NextId++, Realm = "wei" }; e.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 }); w.Hosts.Add(e);
            e.Cell = World.CellOf(At(w, "大梁").Place);
            int[] road = w.Haulage(q).ToArray(), shut = road.Where(c => { e.Cell = c; return w.Source(q) == null; }).ToArray();
            Assert.That(shut, Is.Not.Empty); Assert.That(shut.Length, Is.LessThan(road.Length), "平原上繞得過去"); e.Cell = shut[0];
            return e;
        }

        [Test]
        public void An_enemy_army_across_the_road_cuts_the_line()
        {
            (World w, Host q) = Away(); List<int> road = w.Haulage(q);
            Assert.That(road.Last(), Is.EqualTo(World.CellOf(At(w, "咸陽").Place))); Assert.That(road.Count, Is.InRange(8, 25));
            Host e = Cut(w, q); Assert.That(w.Haulage(q), Is.Null); Assert.That(w.Ration(q), Is.EqualTo(-30));
            w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(70));
            e.Realm = "zhao"; Assert.That(w.Source(q), Is.Not.Null, "沒有開戰的軍隊不擋路"); e.Realm = "wei";
            e.Cell = World.CellOf(At(w, "大梁").Place); Assert.That(w.Source(q)?.Name, Is.EqualTo("咸陽"), "走開就通了"); Assert.That(w.Ration(q), Is.EqualTo(-15));
            Assert.That(w.Lord(road[road.Count - 3]), Is.EqualTo("qin")); q.Cell = road[road.Count - 3]; foreach (Town t in w.TownsOf("qin")) if (t.Name != "狄道") t.Realm = "shu";
            q.Cell = T.Around(World.CellOf(At(w, "狄道").Place)).First(); At(w, "狄道").Realm = "qin"; First(w, "yiqu").Siege = At(w, "狄道").Place; Assert.That(w.Lord(q.Cell), Is.EqualTo("qin"));
            Assert.That(w.Source(q), Is.Null, "只剩一座城，又被圍著"); Assert.That(w.Ration(q), Is.EqualTo(-10), "自己的地界還有得吃一點");
        }

        [Test]
        public void The_line_has_a_length_and_goes_round_the_towns_of_the_enemy()
        {
            (World w, Host q) = Away(); w.Declare("qin", "zhao"); w.EndSeason();
            q.Cell = T.Around(World.CellOf(At(w, "邯鄲").Place)).First(c => World.Close(World.CellOf(At(w, "邯鄲").Place), c)); Assert.That(w.Source(q), Is.Null, "太遠了");
            (w, q) = Away(); int at = q.Cell; var zones = w.TownsOf("wei").Select(t => World.CellOf(t.Place)).ToArray();
            foreach (int c in w.Haulage(q)) foreach (int z in zones) if (World.ZoneOf(z).Contains(c)) Assert.That(World.Apart(z, c), Is.GreaterThan(World.Apart(z, at)), "離開圍著的城以外，不經過敵城旁邊");
        }

        [Test]
        public void An_army_shut_up_in_a_town_lives_on_the_stores_of_the_town()
        {
            (World w, Host q) = Away(40); Host e = new Host { Id = w.NextId++, Realm = "wei", Cell = q.Cell, Siege = At(w, "咸陽").Place }; w.Hosts.Add(e); q.Cell = World.CellOf(At(w, "咸陽").Place);
            Assert.That(w.Ration(q), Is.Zero); int stores = At(w, "咸陽").Stores; Assert.That(stores, Is.GreaterThan(1)); w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(40));
            Host s = First(w, "shu"); s.Cell = q.Cell + 5; w.EndSeason(); Assert.That(s.Supply, Is.EqualTo(100), "小國不算");
        }

        [Test]
        public void When_it_runs_out_a_tenth_of_the_men_walk_away_every_season()
        {
            (World w, Host q) = Away(10); q.Troops = new List<Troop> { new Troop { Id = 9001, Type = "ji", N = 80 }, new Troop { Id = 9002, Type = "nu", N = 1 }, new Troop { Id = 9003, Type = "dao", N = 5 } };
            w.EndSeason(); Assert.That((q.Supply, w.News.Any(n => n.Text.Contains("斷糧"))), Is.EqualTo((0, true)));
            Assert.That(q.Troops.Select(t => (t.Id, t.N)), Is.EqualTo(new[] { (9001, 72), (9003, 4) })); w.EndSeason(); Assert.That(q.Troops.Select(t => t.N), Is.EqualTo(new[] { 65, 3 }));
            Hero h = new Hero { Name = "甲", Home = "qin", Realm = "qin" }; w.Heroes.Add(h); q.Hero = h; q.Troops = new List<Troop> { new Troop { Id = 9004, Type = "nu", N = 1 } }; w.EndSeason();
            Assert.That(w.Find(q.Id), Is.Null, "人都走光，軍隊就散了"); Assert.That((w.HostOf(h), w.Heroes.Contains(h)), Is.EqualTo(((Host)null, true)));
            (w, q) = Away(15); int men = q.Troops.Sum(t => t.N); w.EndSeason(); Assert.That((q.Supply, q.Troops.Sum(t => t.N)), Is.EqualTo((0, men)), "剛好吃完還不會逃");
        }

        [Test]
        public void Nobody_deserts_twice_in_one_season()
        {
            (World w, Host q) = Away(5); q.Troops = new List<Troop> { new Troop { Id = 9001, Type = "ji", N = 80 } }; Of(w, "qin").Gold = -9000;
            w.EndSeason(); Assert.That(Of(w, "qin").Broke); Assert.That((q.Supply, q.Troops[0].N), Is.EqualTo((0, 72)));
        }

        [Test]
        public void Clever_and_thrifty_generals_eat_less()
        {
            (World w, Host q) = Away(); int Eats(int wit, Trait t) { q.Hero = new Hero { Name = "甲", Skill = new[] { 30, 30, wit, 30 }, Trait = t }; return w.Ration(q); }
            Assert.That((Eats(30, Trait.None), Eats(90, Trait.None), Eats(30, Trait.Thrift), Eats(90, Trait.Thrift)), Is.EqualTo((-15, -11, -10, -7)));
        }

        /// <summary>規格 4.3：糧道斷了，在敵境待四季就打不過同樣的軍隊；通的話沒有影響。</summary>
        [TestCase(true)] [TestCase(false)]
        public void Four_seasons_without_a_line_ruin_an_army(bool open)
        {
            (World w, Host q) = Away(); q.Troops = Army.AutoPicks("qin", 1500).SelectMany(e => Enumerable.Repeat(e.Key, e.Value)).Select((t, i) => new Troop { Id = 9000 + i, Type = t, N = Army.UnitSize(t) }).ToList();
            Side fresh = World.SideOf(new Host { Realm = "wei", Troops = q.Troops.Select(t => new Troop { Id = t.Id, Type = t.Type, N = t.N }).ToList() });
            if (!open) Cut(w, q);
            for (int i = 0; i < 4; i++) w.EndSeason();
            double win = Odds.Chance(World.SideOf(q), fresh);
            if (open) Assert.That(win, Is.EqualTo(.5).Within(1e-9)); else Assert.That(win, Is.LessThan(.25));
        }
    }
}
