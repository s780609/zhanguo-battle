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

        /// <summary>魏的一支軍隊，站在 cell。</summary>
        private static Host Raider(World w, int cell)
        {
            var e = new Host { Id = w.NextId++, Realm = "wei", Cell = cell }; e.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 }); w.Hosts.Add(e);
            return e;
        }
        /// <summary>放一支魏軍到糧道中間。</summary>
        private static Host Cut(World w, Host q) { List<int> road = w.Line(q).Path; return Raider(w, road[road.Count / 2]); }

        [Test]
        public void An_enemy_army_beside_the_road_cuts_the_line_and_we_know_who_did_it()
        {
            (World w, Host q) = Away(); (Town from, List<int> road, Host cut) = w.Line(q);
            Assert.That((from.Name, cut), Is.EqualTo(("咸陽", (Host)null))); Assert.That(road.Last(), Is.EqualTo(World.CellOf(from.Place))); Assert.That(road.Count, Is.InRange(8, 25)); Assert.That(w.Ration(q), Is.EqualTo(-15));
            Host e = Cut(w, q); (from, road, cut) = w.Line(q);
            Assert.That(cut, Is.SameAs(e)); Assert.That((from.Name, road.Last()), Is.EqualTo(("咸陽", World.CellOf(from.Place))), "還是說得出原本從哪裡來"); Assert.That(w.Source(q), Is.Null); Assert.That(w.Ration(q), Is.EqualTo(-30));
            w.EndSeason(); Assert.That(q.Supply, Is.EqualTo(70));
            int beside = T.Around(e.Cell).First(c => !road.Contains(c) && w.Rule(q, c) != Entry.Shut); e.Cell = beside; Assert.That(w.Source(q), Is.Null, "站在路邊也算");
            e.Realm = "zhao"; Assert.That(w.Source(q), Is.Not.Null, "沒有開戰的軍隊不擋路"); e.Realm = "wei";
            List<Troop> men = e.Troops; e.Troops = new List<Troop>(); Assert.That(w.Source(q), Is.Not.Null, "沒有兵的不算"); e.Troops = men; Assert.That(w.Source(q), Is.Null);
            e.Cell = World.CellOf(At(w, "大梁").Place); Assert.That(w.Source(q)?.Name, Is.EqualTo("咸陽"), "走開就通了"); Assert.That(w.Ration(q), Is.EqualTo(-15));
        }

        [Test]
        public void The_player_is_told_whose_road_was_cut_and_by_whom()
        {
            (World w, Host q) = Away(); Host e = Cut(w, q); void Name(Host h, string name) { h.Hero = new Hero { Name = name, Home = h.Realm, Realm = h.Realm }; w.Heroes.Add(h.Hero); }
            Name(q, "甲"); Name(e, "乙"); w.EndSeason();
            Assert.That(w.News.Where(n => n.Season == w.Season || n.Season == w.Season - 1).Select(n => n.Text), Does.Contain("魏的乙截斷了甲的糧道"));
            (w, q) = Away(); e = Raider(w, World.CellOf(At(w, "商").Place)); int home = World.CellOf(At(w, "商").Place); Name(q, "甲"); Name(e, "乙");
            e.Cell = Enumerable.Range(0, T.Lands.Length).Where(c => w.Lord(c) == "qin" && !double.IsInfinity(T.Cost(c)) && World.Apart(c, home) is > 60 and < 120).First(c => { e.Cell = c; return w.Line(e).From != null && w.Line(e).Path.Count > 8; });
            q.Cell = w.Line(e).Path[w.Line(e).Path.Count / 2]; Assert.That(w.Line(e).Cut, Is.SameAs(q)); w.EndSeason();
            Assert.That(w.News.Select(n => n.Text), Does.Contain("甲截斷了魏的乙的糧道")); Assert.That(w.News.Select(n => n.Text), Does.Not.Contain("魏的乙截斷了甲的糧道"));
        }

        [Test]
        public void An_enemy_held_in_check_by_our_town_or_army_cuts_nothing()
        {
            (World w, Host q) = Away(); (Town from, List<int> road, _) = w.Line(q); int home = World.CellOf(from.Place);
            foreach (int c in new[] { road[road.Count - 2], road[0] }) { Host e = Raider(w, c); Assert.That(World.Close(home, c) || World.Close(q.Cell, c)); Assert.That(w.Line(q).Cut, Is.Null, "貼著我方的城或這支軍隊"); w.Hosts.Remove(e); }
            Host raid = Cut(w, q); Assert.That(w.Line(q).Cut, Is.SameAs(raid));
            var help = new Host { Id = w.NextId++, Realm = "qin", Cell = T.Around(raid.Cell).First(c => World.Close(raid.Cell, c)) }; w.Hosts.Add(help); Assert.That(w.Line(q).Cut, Is.SameAs(raid), "沒有兵，牽制不了");
            help.Troops.Add(new Troop { Id = w.NextId++, Type = "ji", N = 80 }); Assert.That(w.Line(q).Cut, Is.Null);
        }

        [Test]
        public void Food_comes_from_the_nearest_town_that_is_not_under_siege_and_from_nowhere_else()
        {
            (World w, Host q) = Away(); At(w, "平陽").Realm = "qin"; Town near = w.Source(q);
            Host g = First(w, "yiqu"); g.Siege = near.Place; Town next = w.Source(q); g.Siege = -1;
            Assert.That(next, Is.Not.Null.And.Not.SameAs(near), "最近的被圍了，換下一座"); Assert.That(new[] { near.Name, next.Name }, Is.EquivalentTo(new[] { "咸陽", "平陽" }));
            Host e = Cut(w, q); Assert.That(w.Line(q).From, Is.SameAs(near)); Assert.That(w.Line(q).Cut, Is.SameAs(e), "路斷了就是斷了，不會自己改道");
        }

        [Test]
        public void Cut_off_in_our_own_land_there_is_still_a_little_to_eat()
        {
            (World w, Host q) = Away(); foreach (Town t in w.TownsOf("qin").ToArray()) if (t.Name != "狄道") t.Realm = "shu";
            q.Cell = T.Around(World.CellOf(At(w, "狄道").Place)).First(c => w.Lord(c) == "qin"); First(w, "yiqu").Siege = At(w, "狄道").Place;
            Assert.That(w.Source(q), Is.Null, "只剩一座城，又被圍著"); Assert.That(w.Ration(q), Is.EqualTo(-10));
        }

        [Test]
        public void The_line_has_a_length_and_goes_round_the_towns_of_the_enemy()
        {
            (World w, Host q) = Away(); w.Declare("qin", "zhao"); w.EndSeason();
            q.Cell = T.Around(World.CellOf(At(w, "邯鄲").Place)).First(c => World.Close(World.CellOf(At(w, "邯鄲").Place), c)); Assert.That(w.Source(q), Is.Null, "太遠了");
            (w, q) = Away(); int at = q.Cell; var zones = w.TownsOf("wei").Select(t => World.CellOf(t.Place)).ToArray();
            foreach (int c in w.Line(q).Path) foreach (int z in zones) if (World.ZoneOf(z).Contains(c)) Assert.That(World.Apart(z, c), Is.GreaterThan(World.Apart(z, at)), "離開圍著的城以外，不經過敵城旁邊");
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
        public void Men_who_change_armies_bring_their_own_food()
        {
            (World w, Host q) = Away(0); q.Guard = 32; q.Troops = new List<Troop> { new Troop { Id = 9001, Type = "ji", N = 80 }, new Troop { Id = 9002, Type = "ji", N = 60 } };
            var one = new Host { Id = w.NextId++, Realm = "qin", Cell = q.Cell, Guard = 8, Supply = 100 }; one.Troops.Add(new Troop { Id = 9003, Type = "nu", N = 1 }); w.Hosts.Add(one);
            Assert.That(w.Shift(q.Id, one.Id, 9001), Is.Null); Assert.That((one.Supply, q.Supply), Is.EqualTo((9 * 100 / 89, 0)), "一個吃飽的人養不活八十個餓的");
            Assert.That(w.Shift(q.Id, one.Id, 9002), Is.Null); Assert.That(one.Supply, Is.InRange(5, 6));
            one.Supply = 90; q.Supply = 10; Assert.That(w.Shift(one.Id, q.Id, 9001), Is.Null); Assert.That((q.Supply, one.Supply), Is.EqualTo(((32 * 10 + 80 * 90) / 112, 90)), "反過來，吃飽的人帶著糧過來");
        }

        [Test]
        public void An_unpaid_army_whose_last_man_leaves_is_gone()
        {
            (World w, Host q) = Away(); Hero h = new Hero { Name = "甲", Home = "qin", Realm = "qin" }; w.Heroes.Add(h); q.Hero = h; q.Troops = new List<Troop> { new Troop { Id = 9004, Type = "nu", N = 1 } }; Of(w, "qin").Gold = -9000;
            w.EndSeason(); Assert.That((w.Find(q.Id), w.HostOf(h), w.Heroes.Contains(h)), Is.EqualTo(((Host)null, (Host)null, true))); Assert.That(w.News.Any(n => n.Text.Contains("全軍散了")));
            (w, q) = Away(); q.Cell = World.CellOf(At(w, "咸陽").Place); q.Troops = new List<Troop> { new Troop { Id = 9004, Type = "nu", N = 1 } }; Of(w, "qin").Gold = -9000;
            w.EndSeason(); Assert.That(w.Find(q.Id)?.Troops.Count, Is.Zero, "在自己城裡的還留著番號，等補新兵");
        }

        [Test]
        public void We_are_told_why_no_food_gets_there()
        {
            (World w, Host q) = Away(); Assert.That(w.NoRoad(q), Is.Null); int by(string town) => T.Around(World.CellOf(At(w, town).Place)).First(c => World.Close(World.CellOf(At(w, town).Place), c));
            q.Cell = by("臨淄"); Assert.That(w.NoRoad(q), Does.Contain("太遠"));
            w.Declare("qin", "han"); q.Cell = by("宜陽"); Assert.That(w.NoRoad(q), Is.Null); w.Peace("qin", "wei"); Assert.That(w.NoRoad(q), Does.Contain("擋住"), "去韓國要過魏的地界，停戰以後糧送不過去");
            foreach (Town t in w.TownsOf("qin").ToArray()) if (t.Name != "狄道") t.Realm = "shu"; First(w, "yiqu").Siege = At(w, "狄道").Place; Assert.That(w.NoRoad(q), Does.Contain("圍"));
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
